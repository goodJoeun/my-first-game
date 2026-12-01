# 3D 손님 만들기: 머리는 신분증 원본 사진(896x1120)에서, 몸은 팔을 벌린 전신 사진에서 따로 만들어 목에서 잇는다.
# 출력: <game>/Assets/Resources/Characters/{id}.bytes (CHR1), {id}_tex.jpg (왼쪽 절반 = 몸, 오른쪽 절반 = 머리)
# 사용: python make_npc.py D:/sdgen/trial [id ...]
import argparse, json, os, re, struct, sys, time
import numpy as np, cv2, torch, rembg, trimesh, xatlas, fast_simplification
from PIL import Image
from scipy.ndimage import binary_erosion, distance_transform_edt
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "TripoSR")); sys.path.insert(0, HERE)
from tsr.system import TSR
from tsr.utils import resize_foreground
from gen_npc import O as OUTFIT

ap = argparse.ArgumentParser(); ap.add_argument("game"); ap.add_argument("ids", nargs="*"); a = ap.parse_args()
J_ = lambda n: json.load(open(os.path.join(HERE, n), encoding="utf-8"))
face_pick, body_pick, desc, manual = J_("picks.json"), J_("npc/picks.json"), J_("faces.json"), J_("manual_eyes.json")
out_dir = os.path.join(a.game, "Assets", "Resources", "Characters"); os.makedirs(out_dir, exist_ok=True)
LONG_HAIR = {"f_05", "f_07", "f_27", "f_31", "f_36", "f_39", "f_43"}
HOOD = {"f_44"}
CAM, T = 1.9, 1024
IPD = 0.0640          # 실제 성인 눈동자 사이 (m). 머리 크기를 이것으로 맞춘다.
sess = rembg.new_session("u2net")
model = TSR.from_pretrained(os.path.join(HERE, "TripoSR-weights"), config_name="config.yaml", weight_name="model.ckpt")
model.renderer.set_chunk_size(8192); model.to("cuda")
cd = cv2.data.haarcascades
FACE = cv2.CascadeClassifier(cd + "haarcascade_frontalface_default.xml")
EYES = [cv2.CascadeClassifier(cd + n) for n in ("haarcascade_eye.xml", "haarcascade_eye_tree_eyeglasses.xml")]


def height_of(t):
    age = int(re.match(r"(\d+)", t).group(1)); f = any(w in t for w in ("woman", "grandmother"))
    return (1.63 if age < 60 else 1.54) if f else (1.74 if age < 60 else 1.69 if age < 75 else 1.65)


def find_eyes(rgb):
    """(사진 왼쪽 눈, 오른쪽 눈) 픽셀. 눈 검출이 얼굴 상자와 어긋나면 상자에서 어림한다."""
    g = cv2.equalizeHist(cv2.cvtColor(rgb, cv2.COLOR_RGB2GRAY)); m = rgb.shape[1] // 7
    fs = FACE.detectMultiScale(g, 1.05, 5, minSize=(m, m))
    if len(fs) == 0: return None
    x, y, w, h = max(fs, key=lambda f: f[2] * f[3]); top = g[y:y + int(h * .6), x:x + w]
    guess = np.array([[x + w * .31, y + h * .40], [x + w * .69, y + h * .40]], float)
    for ec in EYES:
        es = sorted(ec.detectMultiScale(top, 1.05, 6, minSize=(w // 10, w // 10)), key=lambda e: -e[2] * e[3])[:4]
        c = [np.array([x + e[0] + e[2] / 2, y + e[1] + e[3] / 2]) for e in es]
        l = [p for p in c if p[0] < x + w / 2]; r = [p for p in c if p[0] >= x + w / 2]
        if l and r and .28 * w < np.linalg.norm(l[0] - r[0]) < .55 * w and abs(l[0][1] - r[0][1]) < .1 * w: return np.array([l[0], r[0]])
    return guess


def raster(P2, F, W, H, attrs, zkey=None):
    buf = np.full((H, W, attrs.shape[1]), np.nan, np.float32); zb = np.full((H, W), -np.inf, np.float32); tri = P2[F]
    mn = np.floor(tri.min(1)).astype(int); mx = np.ceil(tri.max(1)).astype(int)
    for i in range(len(F)):
        x0, y0, x1, y1 = max(mn[i, 0], 0), max(mn[i, 1], 0), min(mx[i, 0], W - 1), min(mx[i, 1], H - 1)
        if x1 < x0 or y1 < y0: continue
        (ax, ay), (bx, by), (cx, cy) = tri[i]; den = (by - cy) * (ax - cx) + (cx - bx) * (ay - cy)
        if abs(den) < 1e-12: continue
        xs, ys = np.meshgrid(np.arange(x0, x1 + 1) + .5, np.arange(y0, y1 + 1) + .5)
        l0 = ((by - cy) * (xs - cx) + (cx - bx) * (ys - cy)) / den; l1 = ((cy - ay) * (xs - cx) + (ax - cx) * (ys - cy)) / den; l2 = 1 - l0 - l1
        ins = (l0 >= -1e-4) & (l1 >= -1e-4) & (l2 >= -1e-4)
        if zkey is not None:
            z = l0 * zkey[F[i, 0]] + l1 * zkey[F[i, 1]] + l2 * zkey[F[i, 2]]; zs = zb[y0:y1 + 1, x0:x1 + 1]; ins &= z > zs; zs[ins] = z[ins]
        if not ins.any(): continue
        va = attrs[F[i]]; val = l0[..., None] * va[0] + l1[..., None] * va[1] + l2[..., None] * va[2]
        buf[y0:y1 + 1, x0:x1 + 1][ins] = val[ins]
    return buf


def _bl(img, x, y):
    x0 = np.floor(x - .5).astype(int); y0 = np.floor(y - .5).astype(int); fx = (x - .5 - x0)[:, None]; fy = (y - .5 - y0)[:, None]; H, W = img.shape[:2]
    g = lambda b, c: img[np.clip(b, 0, H - 1), np.clip(c, 0, W - 1)]
    return g(y0, x0) * (1 - fx) * (1 - fy) + g(y0, x0 + 1) * fx * (1 - fy) + g(y0 + 1, x0) * (1 - fx) * fy + g(y0 + 1, x0 + 1) * fx * fy


class Recon:
    """사진 한 장 → TripoSR 메시. 좌표 (앞 = 카메라 쪽, 사진 오른쪽, 위)."""
    def __init__(self, rgb, faces, smooth):
        al = np.array(rembg.remove(Image.fromarray(rgb), session=sess))[..., 3]
        n, lab, st, _ = cv2.connectedComponentsWithStats((al > 40).astype(np.uint8))          # 바닥 그림자 같은 조각은 버린다
        al = np.where(lab == 1 + np.argmax(st[1:, 4]), al, 0).astype(np.uint8)
        ys, xs = np.nonzero(al); y1, x1 = ys.min(), xs.min(); hh, ww = ys.max() - y1, xs.max() - x1; size = max(hh, ww)
        S = int(size / .85); pp = (S - size) // 2; self.off = np.array([(size - ww) // 2 + pp - x1, (size - hh) // 2 + pp - y1], float)
        inp = np.array(resize_foreground(Image.fromarray(np.dstack([rgb, al])), .85)).astype(np.float32) / 255
        self.S, self.al = S, inp[..., 3]
        # 가장자리에는 배경색이 섞여 있다: 안쪽 색을 밖으로 밀어내어 투영한다
        core = binary_erosion(self.al > .9, iterations=max(2, S // 300)); idx = distance_transform_edt(~core, return_distances=False, return_indices=True)
        self.front = inp[..., :3][idx[0], idx[1]]
        grey = inp[..., :3] * inp[..., 3:] + (1 - inp[..., 3:]) * .5
        with torch.no_grad(): self.codes = model([Image.fromarray((grey * 255).astype(np.uint8))], device="cuda")
        m = model.extract_mesh(self.codes, False, resolution=288)[0]
        m = max(m.split(only_watertight=False), key=lambda q: len(q.faces))
        if m.volume < 0: m.invert()
        trimesh.smoothing.filter_taubin(m, lamb=.5, nu=-.53, iterations=smooth)
        v, f = fast_simplification.simplify(np.asarray(m.vertices, np.float32), np.asarray(m.faces, np.int32), target_reduction=max(0, 1 - faces / len(m.faces)))
        self.mesh = trimesh.Trimesh(v, f, process=True); V = np.asarray(self.mesh.vertices)
        q = self._p(V); rows = np.nonzero(self.al > .5)[0]; cols = np.nonzero(self.al > .5)[1]
        self.f = (rows.max() - rows.min()) / np.ptp(q[:, 1]); self.c = np.array([S / 2, S / 2])
        self.R = max(1, S // 700); self.pos = raster(self.img(V) / self.R, np.asarray(self.mesh.faces), S // self.R, S // self.R, V, zkey=V[:, 0])

    def _p(self, P): d = CAM - P[:, 0]; return np.stack([P[:, 1] / d, -P[:, 2] / d], 1)
    def img(self, P): return self._p(P) * self.f + self.c
    def at(self, px):
        """사진 픽셀 → 앞 표면의 점"""
        p = (np.asarray(px, float) + self.off) / self.R; x, y = int(round(p[0])), int(round(p[1]))
        for r in (1, 3, 6, 12):
            w = self.pos[max(y - r, 0):y + r + 1, max(x - r, 0):x + r + 1].reshape(-1, 3); w = w[~np.isnan(w[:, 0])]
            if len(w): return np.median(w, 0)
        return None

    def color(self, P):
        o = []
        with torch.no_grad():
            for i in range(0, len(P), 65536):
                o.append(model.renderer.query_triplane(model.decoder, torch.from_numpy(np.array(P[i:i + 65536], np.float32)).cuda(), self.codes[0])["color"].float().cpu().numpy())
        return np.concatenate(o) if o else np.zeros((0, 3))

    def shade(self, P, N, tol):
        """점들의 색: 앞을 보는 면은 사진, 옆·뒤는 TripoSR 색 (사진 밝기에 맞춘다)"""
        tc = self.color(P); uv = self.img(P); ui = np.clip((uv / self.R).astype(int), 0, self.S // self.R - 1)
        seen = self.pos[ui[:, 1], ui[:, 0], 0]; cam = np.array([CAM, 0, 0]) - P; fac = (N * cam).sum(1) / np.linalg.norm(cam, axis=1)
        w = (~np.isnan(seen) & (P[:, 0] > seen - tol)) * np.clip((fac - .22) / .38, 0, 1); w = w * w * (3 - 2 * w)
        fc = _bl(self.front, uv[:, 0], uv[:, 1]); g = w > .9
        if g.sum() > 200: tc = np.clip(tc * np.clip(fc[g].mean(0) / (tc[g].mean(0) + 1e-4), .75, 1.35), 0, 1)
        return w[:, None] * fc + (1 - w[:, None]) * tc


def clip_y(m, y0, keep_above):
    """수평면 y0 에서 메시를 자른다. 걸친 면은 잘라 이어 붙인 새 정점을 공유한다."""
    V, F = np.asarray(m.vertices), np.asarray(m.faces); s = (V[:, 1] - y0) * (1 if keep_above else -1); s = np.where(np.abs(s) < 1e-7, 1e-7, s)
    ins = s > 0; n = ins[F].sum(1); out = [F[n == 3]]; nv, mp = [], {}
    def cut(p, q):
        key = (min(p, q), max(p, q))
        if key not in mp: t = s[p] / (s[p] - s[q]); mp[key] = len(V) + len(nv); nv.append(V[p] + (V[q] - V[p]) * t)
        return mp[key]
    new = []
    for f in F[(n == 1) | (n == 2)]:
        k = [i for i in range(3) if ins[f[i]] == (ins[f].sum() == 1)][0]; p, q, r = f[k], f[(k + 1) % 3], f[(k + 2) % 3]; x, y = cut(p, q), cut(p, r)
        if ins[p]: new.append([p, x, y])
        else: new += [[x, q, r], [x, r, y]]
    F2 = np.vstack([out[0]] + ([np.array(new)] if new else [])); V2 = np.vstack([V] + ([np.array(nv)] if nv else []))
    u, inv = np.unique(F2, return_inverse=True)
    return trimesh.Trimesh(V2[u], inv.reshape(-1, 3), process=False)


def clip_field(V, F, s):
    """정점 값 s>0 인 쪽만 남긴다. 경계에서 면을 잘라 매끈하게."""
    s = np.where(np.abs(s) < 1e-7, 1e-7, s); ins = s > 0; n = ins[F].sum(1); nv, mp, new = [], {}, []
    def cut(p, q):
        key = (min(p, q), max(p, q))
        if key not in mp: mp[key] = len(V) + len(nv); nv.append(V[p] + (V[q] - V[p]) * (s[p] / (s[p] - s[q])))
        return mp[key]
    for f in F[(n == 1) | (n == 2)]:
        k = [i for i in range(3) if ins[f[i]] == (ins[f].sum() == 1)][0]; p, q, r = f[k], f[(k + 1) % 3], f[(k + 2) % 3]; x, y = cut(p, q), cut(p, r)
        new += [[p, x, y]] if ins[p] else [[x, q, r], [x, r, y]]
    F2 = np.vstack([F[n == 3]] + ([np.array(new)] if new else [])); V2 = np.vstack([V] + ([np.array(nv)] if nv else [])); u, inv = np.unique(F2, return_inverse=True)
    return V2[u], inv.reshape(-1, 3)


def smooth_field(F, f, n):
    e = np.vstack([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]])
    for _ in range(n):
        a = np.bincount(e[:, 0], f[e[:, 1]], len(f)) + np.bincount(e[:, 1], f[e[:, 0]], len(f)); c = np.bincount(e[:, 0], minlength=len(f)) + np.bincount(e[:, 1], minlength=len(f)); f = .5 * f + .5 * a / np.maximum(c, 1)
    return f


def unwrap(V, F):
    vm, ind, uv = xatlas.parametrize(V.astype(np.float32), F.astype(np.uint32)); return vm, ind.astype(int), uv


def bake(rc, V, N, F, uv, tol, extra=None):
    tb = raster(uv * T, F, T, T, np.hstack([V, N, (extra if extra is not None else np.full((len(V), 3), -1.0))]))
    ok = ~np.isnan(tb[..., 0]); P, n, ex = tb[ok][:, :3], tb[ok][:, 3:6], tb[ok][:, 6:]; n = n / (np.linalg.norm(n, axis=1, keepdims=True) + 1e-9)
    col = rc.shade(P, n, tol); over = ex[:, 0] > -.01; col[over] = ex[over]
    im = np.zeros((T, T, 3), np.float32); im[ok] = col; idx = distance_transform_edt(~ok, return_distances=False, return_indices=True)
    return im[idx[0], idx[1]]


def loops(F):
    e = np.sort(F[:, [0, 1, 1, 2, 2, 0]].reshape(-1, 2), 1); u, c = np.unique(e, axis=0, return_counts=True); nb = {}
    for x, y in u[c == 1]: nb.setdefault(x, []).append(y); nb.setdefault(y, []).append(x)
    out, seen = [], set()
    for s in nb:
        if s in seen: continue
        lp, cur = [s], s; seen.add(s)
        while True:
            nx = [q for q in nb[cur] if q not in seen]
            if not nx: break
            cur = nx[0]; seen.add(cur); lp.append(cur)
        if len(lp) > 7: out.append(np.array(lp))
    return sorted(out, key=len, reverse=True)


BONES = ["Hips", "Spine", "Chest", "Neck", "Head", "UpperLeg_L", "LowerLeg_L", "UpperLeg_R", "LowerLeg_R", "UpperArm_L", "LowerArm_L", "UpperArm_R", "LowerArm_R"]
PAR = [-1, 0, 1, 2, 3, 0, 5, 0, 7, 2, 9, 2, 11]; B = {b: i for i, b in enumerate(BONES)}
sm = lambda x, lo, hi: (lambda t: t * t * (3 - 2 * t))(np.clip((x - lo) / (hi - lo), 0, 1))


def rig_body(V, H, neck_y, chin_y, long, F):
    """팔을 벌린 자세의 몸 (발 y=0, 앞 +z, 손님 왼쪽 -x). 관절과 가중치."""
    x, y, z = V.T; x0 = np.median(x[(y > .55 * H) & (y < .7 * H)]); zc = np.median(z[(y > .55 * H) & (y < .75 * H)])
    armpit = {}; crotch = None; step = .008 * H; gaps = {-1.0: [], 1.0: []}
    for yy in np.arange(.30 * H, .80 * H, step):
        s = np.sort(x[np.abs(y - yy) < step]) - x0
        if len(s) < 6: continue
        g = np.nonzero(np.diff(s) > (.018 if yy > .56 * H else .008) * H)[0]
        for k in g:
            mid = (s[k] + s[k + 1]) / 2
            if abs(mid) > .06 * H and s[k + 1] - s[k] > .010 * H: gaps[np.sign(mid)].append((yy, abs(mid)))
            if abs(mid) < .045 * H and yy < .56 * H: crotch = yy
            elif yy > .45 * H and abs(mid) > .06 * H: armpit[np.sign(mid)] = (yy, s[k] if mid < 0 else s[k + 1], s[k + 1] if mid < 0 else s[k])
    cr = np.clip(crotch if crotch else .46 * H, .40 * H, .49 * H) if long < .1 else .47 * H; hip = cr + .045 * H
    lg = (y > .1 * H) & (y < .3 * H); J = {}
    for s, n in ((-1, "L"), (1, "R")):
        q = lg & (np.sign(x - x0) == s); lx = np.median(x[q]) if q.any() else x0 + s * .06 * H; lz = np.median(z[q]) if q.any() else zc
        J["UpperLeg_" + n] = (x0 + (lx - x0) * .85, hip, zc); J["LowerLeg_" + n] = (lx, .275 * H, (lz + zc) / 2)
    sh_y = neck_y - .045 * H
    top = np.abs(x[(y > sh_y - .05 * H) & (y < sh_y)] - x0); sw = min(np.percentile(top, 80) if len(top) else .12 * H, .125 * H)
    arm = {}
    for s, n in ((-1, "L"), (1, "R")):
        ap_ = armpit.get(s); S = np.array([x0 + s * sw * .92, sh_y - .012 * H, zc])
        out = (np.sign(x - x0) == s) & (np.abs(x - x0) > (abs(ap_[2]) + .0 if ap_ else sw * 1.25)) & (y > .33 * H) & (y < sh_y + .02 * H)
        if out.sum() > 30:
            far = np.argsort(np.abs(x - x0) * out)[-60:]; tip = np.array([x[far].mean(), y[far].mean(), z[far].mean()])
        else: tip = S + np.array([s * .17 * H, -.33 * H, 0])
        W_ = S + (tip - S) * .80; E = S + (W_ - S) * .52; near = out & (np.linalg.norm(V - E, axis=1) < .06 * H)
        if near.sum() > 10: E = V[near].mean(0) * .7 + E * .3
        J["UpperArm_" + n], J["LowerArm_" + n] = tuple(S), tuple(E)
        pit = np.array([x0 + (ap_[1] if ap_ else s * sw * 1.05), ap_[0] if ap_ else sh_y - .13 * H]); so = np.array([x0 + s * sw * .80, sh_y + .03 * H])
        d = so - pit; nrm = np.array([d[1], -d[0]]); nrm = nrm / np.linalg.norm(nrm); nrm = nrm if nrm[0] * s > 0 else -nrm
        sd = (np.stack([x, y], 1) - pit) @ nrm; below = y < pit[1]
        side = np.where(below, (np.abs(x - x0) - abs(pit[0] - x0)) * 1.0, sd)
        aw = sm(side, -.030 * H, .030 * H) * (np.sign(x - x0) == s)
        gy = {}
        for yy, gm in gaps[float(s)]: gy[round(yy / step)] = min(gm, gy.get(round(yy / step), 9))      # 높이마다 몸통과 팔 사이 빈틈의 자리
        key = np.round(y / step).astype(int); lim = np.full(len(y), 9.0)
        for dk in (0, 1, -1, 2, -2): lim = np.where(lim < 8, lim, np.array([gy.get(q + dk, 9.0) for q in key]))
        tipy = tip[1] + .04 * H; hand_lim = min(gy.values()) if gy else 9; lim = np.where((lim > 8) & (y < tipy) & (y > tip[1] - .08 * H) & (np.linalg.norm(V - tip, axis=1) < .13 * H), abs(tip[0] - x0) - .075 * H, lim)
        aw = np.where(below, (np.abs(x - x0) > lim) & (np.sign(x - x0) == s), aw).astype(float)
        on = aw > .5; e = np.vstack([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]); e = e[on[e].all(1)]          # 팔과 이어진 가장 큰 덩어리만
        if len(e): cc = max(trimesh.graph.connected_components(e, nodes=np.nonzero(on)[0], min_len=1), key=len); drop = on.copy(); drop[cc] = False; aw[drop] = 0
        u = np.array(E) - S; t = ((V - S) @ u) / (u @ u); arm[n] = (aw, sm(t, .86, 1.14))
    J["Hips"] = (x0, hip + .02 * H, zc); J["Spine"] = (x0, .62 * H, zc); J["Chest"] = (x0, .71 * H, zc)
    W = np.zeros((len(V), 13)); tor = np.clip(1 - arm["L"][0] - arm["R"][0], 0, 1); lgw = 1 - sm(y, hip - .045 * H, hip + .055 * H)
    wide = .07 * H if long > .1 else .02 * H; mixw = np.where(y > cr - .02 * H, .06 * H, np.where(y > .5 * H - long * .5 * H, wide, .004 * H)); r = sm(x - x0, -mixw, mixw)
    kn = 1 - sm(y, .275 * H - .035 * H, .275 * H + .035 * H); leg = tor * lgw
    W[:, B["UpperLeg_L"]] = leg * (1 - r) * (1 - kn); W[:, B["LowerLeg_L"]] = leg * (1 - r) * kn; W[:, B["UpperLeg_R"]] = leg * r * (1 - kn); W[:, B["LowerLeg_R"]] = leg * r * kn
    t = tor * (1 - lgw); a1, a2, a3 = sm(y, .57 * H, .65 * H), sm(y, .66 * H, .74 * H), sm(y, neck_y - .03 * H, neck_y + .03 * H)
    W[:, 0] = t * (1 - a1); W[:, 1] = t * a1 * (1 - a2); W[:, 2] = t * a2 * (1 - a3); W[:, 3] = t * a3
    for n in "LR": W[:, B["UpperArm_" + n]] = arm[n][0] * (1 - arm[n][1]); W[:, B["LowerArm_" + n]] = arm[n][0] * arm[n][1]
    J["Neck"] = (x0, neck_y, zc); J["Head"] = (x0, chin_y + .01 * H, zc)
    return J, W, dict(crotch=round(cr / H, 2), pit={int(k): round(v[0] / H, 2) for k, v in armpit.items()})


def marks(e):
    R, L = e; d = np.linalg.norm(L - R); dn = np.array([0, 1.0]); o = {}
    for n, p, w in (("left", L, np.array([1.0, 0])), ("right", R, np.array([-1.0, 0]))):
        o[f"mole_{n}_cheek"] = p + w * .12 * d + dn * .72 * d; o[f"mole_{n}_brow"] = p + w * .05 * d - dn * .55 * d; o[f"scar_{n}_brow"] = p - dn * .3 * d + w * .05 * d
    o["mole_chin"] = (L + R) / 2 + dn * 1.5 * d; o["eye_left"], o["eye_right"] = L, R; return o


for fid in a.ids or list(body_pick):
    t0 = time.time(); H = height_of(desc[fid]); long = OUTFIT[fid][9]
    # ---- 머리
    prgb = np.array(Image.open(f"{HERE}/out3/{fid}_{face_pick[fid]}.png").convert("RGB"))
    eh = np.array(manual[fid]) * [prgb.shape[1], prgb.shape[0]] if fid in manual else find_eyes(prgb)
    hd = Recon(prgb, 16000, 5); e3 = np.array([hd.at(p) for p in eh]); d3 = np.linalg.norm(e3[1] - e3[0]); d2 = np.linalg.norm(eh[1] - eh[0])
    k = IPD * (H / 1.70) ** .35 / abs(e3[1, 1] - e3[0, 1]); k *= {'f_39': .88, 'f_16': .95, 'f_32': .96}.get(fid, 1); mid3 = e3.mean(0)
    Vh = np.asarray(hd.mesh.vertices); chin3 = hd.at((eh[0] + eh[1]) / 2 + [0, 1.78 * d2]); chin_drop = (mid3[2] - chin3[2]) * k
    # ---- 몸
    brgb = np.array(Image.open(f"{HERE}/npc/{fid}_{body_pick[fid]}.png").convert("RGB")); bd = Recon(brgb, 12000, 8); Vb = np.asarray(bd.mesh.vertices)
    al = bd.al > .5; rows = np.nonzero(al.any(1))[0]; rt, rh = rows.min(), np.ptp(rows); wd = al.sum(1).astype(float)
    cols = np.nonzero(al[rt + int(.05 * rh)])[0].mean(); seg = []
    for r in range(rt + int(.06 * rh), rt + int(.24 * rh)):           # 머리 가운데를 지나는 가로 폭: 목에서 가장 좁다
        l = rr = int(cols)
        if not al[r, l]: seg.append(1e9); continue
        while l > 0 and al[r, l - 1]: l -= 1
        while rr < al.shape[1] - 1 and al[r, rr + 1]: rr += 1
        seg.append(rr - l)
    seg = np.convolve(seg, np.ones(5) / 5, "same"); seg[:3] = seg[-3:] = 1e9
    up = cv2.resize(brgb[:int(brgb.shape[0] * .28)], None, fx=4, fy=4, interpolation=cv2.INTER_CUBIC); be = find_eyes(up); bchin = None
    if be is not None:
        bchin = (be.mean(0) + [0, 1.78 * np.linalg.norm(be[1] - be[0])]) / 4 + bd.off
        if not (.085 * rh < bchin[1] - rt < .165 * rh): bchin = None
    r_chin = int(bchin[1]) if bchin is not None else rt + int(.128 * rh); cols = (be.mean(0)[0] / 4 + bd.off[0]) if bchin is not None else cols
    r_neck = r_chin + int(.012 * rh)
    zn = ((bd.c[1] - r_neck) / bd.f * (CAM - np.median(Vb[:, 0])))          # 목의 높이 (TripoSR 좌표)
    low, topb = Vb[:, 2].min(), Vb[:, 2].max(); s = None
    # 키 = 발바닥 ~ (목 + 실제 크기 머리). 몸의 크기를 거기에 맞춘다.
    above = .012 * H; head_top = (Vh[:, 2].max() - chin3[2]) * k; s = (H - head_top - above) / (zn - low)
    ub = lambda P: np.stack([-P[:, 1], P[:, 2], P[:, 0]], 1); cb = np.array([-np.median(Vb[(Vb[:, 2] > zn - .02) & (Vb[:, 2] < zn + .01), 1]), low, np.median(Vb[(Vb[:, 2] > low) & (Vb[:, 2] < low + .1), 0])])
    Ub = lambda P: (ub(P) - cb) * s
    neck_y = (zn - low) * s; chin_y = neck_y + above
    # 몸: 목 위를 잘라 내고 구멍을 막는다
    mb = trimesh.Trimesh(Ub(Vb), np.asarray(bd.mesh.faces)[:, ::-1], process=True)
    if mb.volume < 0: mb.invert()
    inv_b = lambda U: (lambda q: np.stack([q[:, 2], -q[:, 0], q[:, 1]], 1))(U / s + cb)
    Pb, Fb = np.asarray(mb.vertices), np.asarray(mb.faces); ring = np.abs(Pb[:, 1] - neck_y) < .012; axis = np.median(Pb[ring], 0); near = ring & (np.abs(Pb[:, 0] - axis[0]) < .09)
    ncen = np.array([0.0 if bchin is None else (-(bchin[0] - bd.c[0]) / bd.f * (CAM - np.median(Vb[:, 0])) - cb[0]) * s, neck_y, (np.percentile(Pb[near, 2], 4) + np.percentile(Pb[near, 2], 96)) / 2]); ncen[0] = np.clip(ncen[0], -.03, .03)
    bw_, bd_ = np.ptp(np.percentile(Pb[near, 0], [4, 96])) / 2, np.ptp(np.percentile(Pb[near, 2], [4, 96])) / 2
    # ---- 머리를 목 위에 놓는다
    uh = lambda P: np.stack([-P[:, 1], P[:, 2], P[:, 0]], 1) * k
    Uh0 = uh(Vh); chin_u = uh(chin3[None])[0]; mx = uh(mid3[None])[0][0]; hm = np.asarray(hd.mesh.faces)[:, ::-1]
    if trimesh.Trimesh(Uh0, hm, process=False).volume < 0: hm = hm[:, ::-1]
    vc = hd.color(Vh); pk = lambda im, y, x, h_, w_: np.median(im[int(y - h_):int(y + h_), int(x - w_):int(x + w_)].reshape(-1, 3), 0).astype(float)
    skin = pk(prgb, eh[:, 1].mean() + .45 * d2, eh[:, 0].mean(), .18 * d2, .42 * d2) / 255; L = np.array([.3, .59, .11]); lum = vc @ L; ch = vc / (vc.sum(1, keepdims=True) + 1e-3); is_skin = .085 - np.abs(ch - skin / skin.sum()).sum(1)
    tl = eh[:, 1].mean() - 1.35 * d2; hair = pk(prgb, max(tl, 12), eh[:, 0].mean(), .12 * d2, .3 * d2) / 255
    # 목 굵기: 턱 아래 살색 정점의 폭 (옷·머리카락 제외)
    nb_ = (Uh0[:, 1] < chin_u[1] - .018) & (Uh0[:, 1] > chin_u[1] - .04) & (np.abs(Uh0[:, 0] - mx) < .085) & (is_skin > 0)
    # 목: 추정하지 않고 얼굴 가운데와 성인 평균 비율로 둔다 (살색 정점이 적으면 추정이 크게 흔들린다)
    fem = any(w in desc[fid] for w in ("woman", "grandmother")); hw_ = (.047 if fem else .056) * OUTFIT[fid][8] ** .5 * (1.04 if not fem and OUTFIT[fid][8] > 1.1 else 1); nx = mx
    hz = chin_u[2] - .012 - hw_ * 1.25          # 목 축은 턱 끝에서 이만큼 뒤
    shift = np.array([ncen[0] - nx, chin_y - chin_u[1], ncen[2] - .004 - hz]); Uh = lambda P: uh(P) + shift; inv_h = lambda U: (lambda q: np.stack([q[:, 2], -q[:, 0], q[:, 1]], 1) / k)(U - shift)
    Ph = Uh(Vh); ck = neck_y - .012; ax = np.array([ncen[0], 0, ncen[2] - .002]); rad = np.hypot(Ph[:, 0] - ax[0], (Ph[:, 2] - ax[2]) * .9)
    fr_ = sm(Ph[:, 2], ax[2] + hw_ * .3, ax[2] + hw_ * .7); above_ = Ph[:, 1] - (chin_y + .012 - .030 * fr_); neck_ = np.minimum(Ph[:, 1] - ck, hw_ * 1.30 - rad); fld = np.maximum(above_, neck_)
    # 턱 높이 위라도 옷깃·어깨(머리카락도 살도 아닌 색)는 버린다
    cloth = smooth_field(hm, np.minimum(-is_skin, np.where(lum > max(hair @ L, .12) + .16, lum - (max(hair @ L, .12) + .16), -(max(hair @ L, .12) + .16 - lum))), 4)
    if fid not in HOOD: fld = np.where(Ph[:, 1] < chin_y + .055, np.minimum(fld, np.where((rad > hw_ * .9) & (Ph[:, 2] < ax[2] + hw_ * .45), -cloth * .5, fld)), fld)
    if fid not in LONG_HAIR | HOOD:
        big_ = fid in ("f_24", "f_11", "f_16", "f_17", "f_32"); rmax = hw_ * 1.25 + (.085 if big_ else .052) * np.clip((Ph[:, 1] - (chin_y - .01)) / .07, 0, 1) ** .8 + np.where(Ph[:, 1] > chin_y + .06, 9, 0)
        frt = sm(Ph[:, 2], ax[2] + hw_ * .15, ax[2] + hw_ * .55); bck = sm(ax[2] - Ph[:, 2], 0, hw_ * .6) * sm(Ph[:, 1], chin_y - .02, chin_y + .02); fld = np.minimum(fld, rmax + frt * .06 + bck * .035 - np.hypot(Ph[:, 0] - ax[0], Ph[:, 2] - (ax[2] + .012)))
    hl_ = smooth_field(hm, np.where(lum < max(hair @ L, .10) + (.09 if fid in ("f_27", "f_43") else .09), .05, -.05), 5); out_ = np.maximum(rad - hw_ * 1.02, ax[2] - .012 - Ph[:, 2])
    if fid in LONG_HAIR: fld = np.maximum(fld, np.minimum(np.minimum(hl_, out_), Ph[:, 1] - (chin_y - (.17 if fid != "f_05" else .13))))
    if fid in HOOD: yel = smooth_field(hm, np.where((vc[:, 0] > .35) & (vc[:, 1] > .28) & (vc[:, 2] < vc[:, 0] * .62), .05, -.05), 5); fld = np.maximum(above_, np.maximum(neck_, np.minimum(yel, Ph[:, 1] - (chin_y - .075))))
    Ph, Fh = clip_field(Ph, hm, fld); parts = trimesh.Trimesh(Ph, Fh, process=False).split(only_watertight=False); big = max(len(m.faces) for m in parts)
    parts = [m for m in parts if len(m.faces) > (big * .02 if fid in LONG_HAIR | HOOD else big * .5)]
    Fh = np.vstack([np.asarray(m.faces) + sum(len(q.vertices) for q in parts[:i_]) for i_, m in enumerate(parts)]); Ph = np.vstack([np.asarray(m.vertices) for m in parts]); Nh = np.asarray(trimesh.Trimesh(Ph, Fh, process=False).vertex_normals)
    # ---- 몸: 목 위를 잘라 낸다 (뒤쪽 옷깃은 조금 높게 남긴다). 남은 목은 머리의 목보다 조금 가늘게.
    tilt = np.clip(ncen[2] - Pb[:, 2], 0, .07) * .55; rb = np.hypot(Pb[:, 0] - ncen[0], Pb[:, 2] - ncen[2]); bc_ = bd.color(inv_b(Pb)); bsk = pk(bd.front, r_chin - .05 * rh, cols, .010 * rh, .016 * rh); isb = np.abs(bc_ / (bc_.sum(1, keepdims=True) + 1e-3) - bsk / (bsk.sum() + 1e-3)).sum(1)
    clo = smooth_field(Fb, np.where((isb > .075) & (rb > hw_ * .92), 1.0, 0.0), 5) * np.where(bc_ @ L < .10, (rb > hw_ * 1.2), 1); bf = neck_y + .002 + np.maximum(tilt, clo * .040) - Pb[:, 1]
    sc = np.clip(hw_ * .93 / max(bw_, .02), .72, 1.12); wg = sm(Pb[:, 1], neck_y - .055, neck_y - .006) * (1 - sm(rb, bw_ * 1.25, bw_ * 1.7)); Pd = Pb.copy(); Pd[:, 0] = ncen[0] + (Pb[:, 0] - ncen[0]) * (1 + (sc - 1) * wg); Pd[:, 2] = ncen[2] + (Pb[:, 2] - ncen[2]) * (1 + (min(sc, hw_ * 1.0 / max(bd_, .02)) - 1) * wg)
    src = Pb; keep_src = np.hstack([Pd, Pb]); n_ = len(Pb); Pm, Fb = clip_field(keep_src, Fb, bf); Pb, Psrc = Pm[:, :3], Pm[:, 3:]
    q = trimesh.Trimesh(Pb, Fb, process=False); cc = trimesh.graph.connected_components(q.face_adjacency, nodes=np.arange(len(Fb)), min_len=1); Fb = Fb[max(cc, key=len)]; u_, inv_ = np.unique(Fb, return_inverse=True); Pb, Psrc, Fb = Pb[u_], Psrc[u_], inv_.reshape(-1, 3); nl = [0]
    # 목기둥: 머리와 몸 사이 어디서도 속이 보이지 않게 채운다
    tone = pk(prgb, np.clip((eh[:, 1].mean() + 2.02 * d2), 0, prgb.shape[0] - 8), eh[:, 0].mean(), .08 * d2, .25 * d2) / 255; tone = tone if np.abs(tone / (tone.sum() + 1e-3) - skin / skin.sum()).sum() < .12 and tone @ L > .55 * (skin @ L) else skin * .78
    tube = np.full((len(Ph), 3), -1.0); n0 = len(Ph); ys_ = [chin_y + .020, chin_y - .012, neck_y - .014, neck_y - .06]; rs_ = [.45, .80, .90, .72]; R_ = 28
    ctr_ = [ax[2] - .014, ax[2] - .008, ncen[2] * .6 + ax[2] * .4 - .002, ncen[2] + .004]
    for yv, rv, zc_ in zip(ys_, rs_, ctr_):
        an = np.arange(R_) / R_ * 2 * np.pi; Ph = np.vstack([Ph, np.stack([ax[0] + np.cos(an) * hw_ * rv, np.full(R_, yv), zc_ + np.sin(an) * hw_ * .98 * rv], 1)]); Nh = np.vstack([Nh, np.stack([np.cos(an), np.zeros(R_), np.sin(an)], 1)])
        tube = np.vstack([tube, np.clip(tone * .86, .02, 1)[None] * ({0: .55, 1: .80, 2: 1.0, 3: 1.0}[ys_.index(yv)] * (.80 + .20 * np.clip(np.sin(an), -1, 1)))[:, None]])
    ne = len(Ph); hv = Ph[:n0][Ph[:n0, 1] > chin_y + .03]; hc = np.array([ax[0], chin_y + .092, (np.percentile(hv[:, 2], 8) + np.percentile(hv[:, 2], 92)) / 2 - .004]); ra = np.array([np.ptp(np.percentile(hv[:, 0], [10, 90])) * .40, .088, np.ptp(np.percentile(hv[:, 2], [8, 92])) * .42]); ra = np.minimum(ra, [.066, .088, .074])
    for p1 in np.linspace(0, np.pi, 9):
        for p2 in np.linspace(0, 2 * np.pi, 17): v_ = np.array([np.sin(p1) * np.cos(p2), -np.cos(p1), np.sin(p1) * np.sin(p2)]); Ph = np.vstack([Ph, hc + v_ * ra]); Nh = np.vstack([Nh, v_]); tube = np.vstack([tube, np.clip((tone * .60) if (hc + v_ * ra)[1] < chin_y + .045 else hair * .85, .02, 1)])
    ef = []
    for r_ in range(8):
        for c_ in range(16): a_ = ne + r_ * 17 + c_; ef += [[a_, a_ + 17, a_ + 1], [a_ + 1, a_ + 17, a_ + 18]]
    nf = []
    for r_ in range(3):
        for i_ in range(R_): j_ = (i_ + 1) % R_; A_, B_, C_, D_ = n0 + r_ * R_ + i_, n0 + r_ * R_ + j_, n0 + (r_ + 1) * R_ + i_, n0 + (r_ + 1) * R_ + j_; nf += [[A_, B_, C_], [B_, D_, C_]]
    nf = np.array(nf); p_ = Ph[nf]; flip = (np.cross(p_[:, 1] - p_[:, 0], p_[:, 2] - p_[:, 0]) * (p_.mean(1) - [ax[0], 0, ax[2]]) * [1, 0, 1]).sum(1) < 0; nf[flip] = nf[flip][:, ::-1]; ef = np.array(ef); p_ = Ph[ef]; fl_ = (np.cross(p_[:, 1] - p_[:, 0], p_[:, 2] - p_[:, 0]) * (p_.mean(1) - hc)).sum(1) < 0; ef[fl_] = ef[fl_][:, ::-1]; Fh = np.vstack([Fh, nf, ef]); hl = [0]
    # ---- 텍스처: 왼쪽 절반 몸, 오른쪽 절반 머리
    vb, ib, ubv = unwrap(Pb, Fb); vh, ih, uhv = unwrap(Ph, Fh); to = lambda N: np.stack([N[:, 2], -N[:, 0], N[:, 1]], 1)
    Nb = np.asarray(trimesh.Trimesh(Pb, Fb, process=False).vertex_normals)
    fs_ = skin; bs_ = pk(bd.front, r_chin - .05 * rh, cols, .010 * rh, .016 * rh); lum_ = np.clip((bs_ @ L) / (fs_ @ L), .85, 1.45); hd_gain = 1.10 * lum_ ** .75 * np.clip(bs_ / (fs_ * lum_), .9, 1.12) ** .5
    tb = bake(bd, inv_b(Psrc[vb]), to(Nb[vb]), ib, ubv, .02); th = bake(hd, inv_h(Ph[vh]), to(Nh[vh]), ih, uhv, .05, tube[vh])
    th = np.clip(th * hd_gain, 0, 1); tex = np.concatenate([tb, th], 1)[::-1]; Image.fromarray((np.clip(tex, 0, 1) * 255).astype(np.uint8)).save(f"{out_dir}/{fid}_tex.jpg", quality=90)
    # ---- 뼈
    J, Wb, info = rig_body(Pb, H, neck_y, chin_y, long, Fb); yy = Ph[:, 1]; Wh = np.zeros((len(Ph), 13)); hw = sm(yy, chin_y - .05, chin_y + .015); cw = 1 - sm(yy, neck_y - .10, neck_y - .02)
    Wh[:, 4] = hw; Wh[:, 3] = (1 - hw) * (1 - cw); Wh[:, 2] = (1 - hw) * cw
    J["Head"] = (float(ncen[0]), float(chin_y + .02), float(ncen[2] + .005)); J["Neck"] = (float(ncen[0]), float(neck_y - .02), float(ncen[2]))
    V = np.vstack([Pb[vb], Ph[vh]]); N = np.vstack([Nb[vb], Nh[vh]]); UV = np.vstack([ubv * [.5, 1], uhv * [.5, 1] + [.5, 0]]); I = np.vstack([ib, ih + len(vb)]); W = np.vstack([Wb[vb], Wh[vh]])
    top = np.argsort(-W, 1)[:, :4]; w4 = np.take_along_axis(W, top, 1); w4 = w4 / np.maximum(w4.sum(1, keepdims=True), 1e-6)
    spots = {}
    for n, p in marks(eh).items():
        q = hd.at(p)
        if q is not None: spots[n] = Uh(q[None])[0]
    with open(f"{out_dir}/{fid}.bytes", "wb") as fo:
        fo.write(b"CHR1" + struct.pack("<iiii", len(V), len(I), 13, len(spots)))
        for arr, ty in ((V, "<f4"), (N, "<f4"), (UV, "<f4"), (top, np.uint8), (w4, "<f4"), (I, "<i4")): fo.write(arr.astype(ty).tobytes())
        for b, p in zip(BONES, PAR): fo.write(struct.pack("<B", len(b)) + b.encode() + struct.pack("<i3f", p, *J[b]))
        for n, p in spots.items(): fo.write(struct.pack("<B", len(n)) + n.encode() + struct.pack("<3f", *p))
    hh_ = (Ph[:, 1].max() - chin_y); print(f"{fid} H {V[:,1].max():.2f}/{H} head {hh_:.3f} chin {"ok" if bchin is not None else "guess"} neck {hw_:.3f}/{bw_:.3f} skinverts {int(nb_.sum())} spots {len(spots)} verts {len(V)} {info} {time.time()-t0:.0f}s", flush=True)
