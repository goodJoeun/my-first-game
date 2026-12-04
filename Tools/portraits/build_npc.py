# 3D 손님 조립 (2세대): recon/ 의 머리·몸 메시를 실제 인체 비율로 편 뒤 부호거리장에서 하나의 이어진 면으로 합친다.
#  1) 몸: 팔·다리의 중심선을 곧게 펴고 길이를 키에 맞춘다 (팔 = 어깨에서 손목 0.329H, 다리 = 샅 0.47H)
#  2) 머리: 신분증 사진에서 만든 머리와 '그 사진의 목'을 그대로 쓴다. 옷깃 안에서 몸과 부드럽게 이어진다.
#  3) 손: 사진의 손(벙어리장갑처럼 뭉개짐) 대신 만든 손. 뼈 17개 (발목·손목 추가)
# 출력: <game>/Assets/Resources/Characters/{id}.bytes (CHR1), {id}_tex.jpg (왼쪽 절반 = 몸·손, 오른쪽 절반 = 머리·목)
# 사용: python cache_recon.py && python build_npc.py D:/sdgen/trial [id ...]
import os, sys, json, re, struct, time, pickle
import numpy as np, numba as nb, trimesh, xatlas, fast_simplification, torch
from PIL import Image
from scipy.ndimage import distance_transform_edt, gaussian_filter, gaussian_filter1d
from scipy.spatial import cKDTree
from skimage.measure import marching_cubes
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE); sys.path.insert(0, HERE + "/TripoSR")
import npr
from tsr.system import TSR
from gen_npc import O as OUTFIT

game, only = sys.argv[1], [x for x in sys.argv[2:] if not x.startswith("-")]
J_ = lambda n: json.load(open(os.path.join(HERE, n), encoding="utf-8"))
desc, picks, CHIN = J_("faces.json"), J_("npc/picks.json"), J_("npc/body_chin.json")
out_dir = os.path.join(game, "Assets", "Resources", "Characters"); os.makedirs(out_dir, exist_ok=True)
LONG_HAIR = {"f_05", "f_07", "f_27", "f_31", "f_36", "f_39", "f_43"}; HOOD = {"f_44"}
CAM, T, IPD, VOX = 1.9, 1024, .0640, .0032
model = TSR.from_pretrained(os.path.join(HERE, "TripoSR-weights"), config_name="config.yaml", weight_name="model.ckpt"); model.renderer.set_chunk_size(8192); model.to("cuda")
sm = lambda x, lo, hi: (lambda t: t * t * (3 - 2 * t))(np.clip((x - lo) / (hi - lo), 0, 1))
LUM = np.array([.3, .59, .11])
BONES = ["Hips", "Spine", "Chest", "Neck", "Head", "UpperLeg_L", "LowerLeg_L", "UpperLeg_R", "LowerLeg_R", "UpperArm_L", "LowerArm_L", "UpperArm_R", "LowerArm_R", "Foot_L", "Foot_R", "Hand_L", "Hand_R"]
PAR = [-1, 0, 1, 2, 3, 0, 5, 0, 7, 2, 9, 2, 11, 6, 8, 10, 12]; B = {b: i for i, b in enumerate(BONES)}
REST = np.radians(20)      # 기준 자세에서 팔이 벌어진 각도


def height_of(t):
    age = int(re.match(r"(\d+)", t).group(1)); f = any(w in t for w in ("woman", "grandmother"))
    return (1.63 if age < 60 else 1.54) if f else (1.74 if age < 60 else 1.69 if age < 75 else 1.65)


class Rec:
    """cache_recon.py 의 결과 하나. 좌표: (앞, 사진 오른쪽, 위)"""
    def __init__(s, path):
        d = pickle.load(open(path, "rb")); s.__dict__.update(d); s.V = s.V.astype(float); s.F = s.F.astype(int); s.front = s.front / 255.; s.al = s.al / 255.; s.codes = torch.from_numpy(s.codes.astype(np.float32)).cuda()
        n = npr.normals(s.V, s.F)
        if trimesh.Trimesh(s.V, s.F, process=False).volume < 0: s.F = s.F[:, ::-1]; n = -n
        s.N = n; import cv2
        px = s.front[s.al > .9]; px = px[np.random.default_rng(1).choice(len(px), min(len(px), 20000), False)].astype(np.float32); s.pal = cv2.kmeans(px, 14, None, (3, 30, .001), 2, cv2.KMEANS_PP_CENTERS)[2].astype(float)
    def img(s, P): d = CAM - P[:, 0]; return np.stack([P[:, 1] / d, -P[:, 2] / d], 1) * s.f + s.c
    def at(s, px):
        p = (np.asarray(px, float) + s.off) / s.R; x, y = int(round(p[0])), int(round(p[1]))
        for r in (1, 3, 6, 12):
            w = s.pos[max(y - r, 0):y + r + 1, max(x - r, 0):x + r + 1].reshape(-1, 3); w = w[~np.isnan(w[:, 0])]
            if len(w): return np.median(w, 0).astype(float)
    def color(s, P):
        o = []
        with torch.no_grad():
            for i in range(0, len(P), 65536): o.append(model.renderer.query_triplane(model.decoder, torch.from_numpy(np.array(P[i:i + 65536], np.float32)).cuda(), s.codes[0])["color"].float().cpu().numpy())
        return np.concatenate(o).astype(float) if o else np.zeros((0, 3))
    def shade(s, P, N, tol, fix=False):
        tc = s.color(P); uv = s.img(P); ui = np.clip((uv / s.R).astype(int), 0, s.S // s.R - 1); seen = s.pos[ui[:, 1], ui[:, 0], 0]; cam = np.array([CAM, 0, 0]) - P; fac = (N * cam).sum(1) / np.linalg.norm(cam, axis=1)
        w = (~np.isnan(seen) & (P[:, 0] > seen - tol)) * np.clip((fac - .18) / .42, 0, 1); w = w * w * (3 - 2 * w)
        x, y = uv[:, 0], uv[:, 1]; x0 = np.floor(x - .5).astype(int); y0 = np.floor(y - .5).astype(int); fx = (x - .5 - x0)[:, None]; fy = (y - .5 - y0)[:, None]; h, wd = s.front.shape[:2]
        g = lambda b, c: s.front[np.clip(b, 0, h - 1), np.clip(c, 0, wd - 1)]
        fc = g(y0, x0) * (1 - fx) * (1 - fy) + g(y0, x0 + 1) * fx * (1 - fy) + g(y0 + 1, x0) * (1 - fx) * fy + g(y0 + 1, x0 + 1) * fx * fy
        k = w > .9
        if k.sum() > 200: tc = np.clip(tc * np.clip(fc[k].mean(0) / (tc[k].mean(0) + 1e-4), .75, 1.35), 0, 1)
        if fix: g_ = np.exp(-(np.abs(ch(tc)[:, None] - ch(s.pal)[None]).sum(2) * 1.6 + np.abs((tc @ LUM)[:, None] - (s.pal @ LUM)[None]) * .8 + .5 * ((s.pal[:, 0] - s.pal[:, 2] > .13)[None] & ((tc[:, 0] - tc[:, 2]) < .12)[:, None])) / .05); g_ /= g_.sum(1, keepdims=True) + 1e-12; pc = g_ @ s.pal; tc = .35 * tc + .65 * np.clip(pc * ((tc @ LUM) / (pc @ LUM + 1e-3)).clip(.5, 1.6)[:, None], 0, 1)
        return w[:, None] * fc + (1 - w[:, None]) * tc


@nb.njit(cache=True)
def _cross(V, F, o, h, nx, ny, nz, acc):
    for t in range(F.shape[0]):
        a, b, c = F[t]
        x0 = (V[a, 0] - o[0]) / h; y0 = (V[a, 1] - o[1]) / h; z0 = (V[a, 2] - o[2]) / h
        x1 = (V[b, 0] - o[0]) / h; y1 = (V[b, 1] - o[1]) / h; z1 = (V[b, 2] - o[2]) / h
        x2 = (V[c, 0] - o[0]) / h; y2 = (V[c, 1] - o[1]) / h; z2 = (V[c, 2] - o[2]) / h
        den = (y1 - y2) * (x0 - x2) + (x2 - x1) * (y0 - y2)
        if abs(den) < 1e-12: continue
        sg = 1 if den > 0 else -1
        for i in range(max(0, int(np.floor(min(x0, x1, x2)))), min(nx - 1, int(np.ceil(max(x0, x1, x2)))) + 1):
            for j in range(max(0, int(np.floor(min(y0, y1, y2)))), min(ny - 1, int(np.ceil(max(y0, y1, y2)))) + 1):
                px = i + 1.3e-4; py = j + 2.7e-4
                w0 = ((y1 - y2) * (px - x2) + (x2 - x1) * (py - y2)) / den; w1 = ((y2 - y0) * (px - x2) + (x0 - x2) * (py - y2)) / den; w2 = 1 - w0 - w1
                if w0 < 0 or w1 < 0 or w2 < 0: continue
                k = int(np.ceil(w0 * z0 + w1 * z1 + w2 * z2))
                if k < nz: acc[i, j, max(k, 0)] += sg


def sdf(V, F, lo, n, h, sigma=.9):
    """메시 → 부호거리장 (안쪽이 음수, m). 겹친 면은 감김수로 합쳐진다."""
    acc = np.zeros(n, np.int16); _cross(V.astype(float), F.astype(np.int64), np.asarray(lo, float), h, n[0], n[1], n[2], acc); w = np.cumsum(acc, 2)
    ins = (w > 0) if (w > 0).sum() >= (w < 0).sum() else (w < 0)
    d = (distance_transform_edt(~ins) - distance_transform_edt(ins)).astype(np.float32)
    d += np.where(ins, .5, -.5).astype(np.float32)
    return gaussian_filter(d, sigma) * h


def smin(a, b, k):
    q = np.clip(.5 + .5 * (b - a) / k, 0, 1); return b * (1 - q) + a * q - k * q * (1 - q)


def smooth_vals(F, f, n):
    e = np.vstack([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]); m = len(f); c = np.maximum(np.bincount(e[:, 0], minlength=m) + np.bincount(e[:, 1], minlength=m), 1)
    f = np.asarray(f, float); one = f.ndim == 1; f = f.reshape(m, -1).copy()
    for _ in range(n):
        for k in range(f.shape[1]): f[:, k] = .5 * f[:, k] + .5 * (np.bincount(e[:, 0], f[e[:, 1], k], m) + np.bincount(e[:, 1], f[e[:, 0], k], m)) / c
    return f[:, 0] if one else f


def arm_mask(V, F, H, sh_y, x0, sw):
    """팔 정점의 정도(0~1)와 손끝. 옆구리와 팔 사이의 빈틈을 높이마다 찾는다."""
    x, y, z = V.T; step = .008 * H; pit, gaps = {}, {-1: {}, 1: {}}
    for yy in np.arange(.30 * H, .80 * H, step):
        q = np.sort(x[np.abs(y - yy) < step]) - x0
        if len(q) < 6: continue
        for k in np.nonzero(np.diff(q) > (.018 if yy > .56 * H else .008) * H)[0]:
            mid = (q[k] + q[k + 1]) / 2; s = -1 if mid < 0 else 1
            if abs(mid) < .06 * H or q[k + 1] - q[k] < .010 * H: continue
            g = round(yy / step); gaps[s][g] = min(abs(mid), gaps[s].get(g, 9))
            if yy > .45 * H: pit[s] = (yy, abs(q[k + 1] if s < 0 else q[k]), abs(q[k] if s < 0 else q[k + 1]))   # (높이, 몸통 쪽, 팔 쪽)
    out = {}
    for s in (-1, 1):
        p = pit.get(s, (sh_y - .13 * H, sw, sw * 1.1)); side = s * (x - x0)
        pt = np.array([(p[1] + p[2]) / 2, p[0]]); so = np.array([sw * .86, sh_y + .035 * H]); d = so - pt; n = np.array([d[1], -d[0]]) / np.linalg.norm(d); n = n if n[0] > 0 else -n
        above = np.stack([side, y], 1) @ n - pt @ n; aw = sm(above, -.034 * H, .034 * H) * (side > 0)
        key = np.round(y / step).astype(int); lim = np.full(len(y), 9.)
        for dk in (0, 1, -1, 2, -2): lim = np.where(lim < 8, lim, np.array([gaps[s].get(q + dk, 9.) for q in key]))
        sel = (side > max(p[2], sw) + .03 * H) & (y > .30 * H) & (y < sh_y); far = np.argsort(-side * sel)[:80]; tip = V[far].mean(0)
        hand = (lim > 8) & (np.linalg.norm(V - tip, axis=1) < .14 * H) & (y < tip[1] + .05 * H); lim = np.where(hand, abs(tip[0] - x0) - .080 * H, lim)
        aw = np.where(y < p[0], (side > lim).astype(float), aw)
        on = aw > .5; e = np.vstack([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]); e = e[on[e].all(1)]
        if len(e):
            cc = max(trimesh.graph.connected_components(e, nodes=np.nonzero(on)[0], min_len=1), key=len); off = on.copy(); off[cc] = False; aw[off] = 0
        out[s] = (np.where(y < p[0] - .02 * H, aw, smooth_vals(F, aw, 10)), tip, p)
    return out


def centerline(t, off, ts, sig):
    """t 를 따라 단면의 가운데(양 끝의 평균). off: 축에서 벗어난 만큼 (n,3)"""
    c = np.full((len(ts), 3), np.nan); w = ts[1] - ts[0]
    for i, v in enumerate(ts):
        q = off[np.abs(t - v) < w]
        if len(q) > 5: c[i] = (np.percentile(q, 6, 0) + np.percentile(q, 94, 0)) / 2
    for k in range(3):
        g = ~np.isnan(c[:, k])
        c[:, k] = gaussian_filter1d(np.interp(ts, ts[g], c[g, k]) if g.any() else np.zeros(len(ts)), sig, mode="nearest")
    return c


def capsule(P, a, b, ra, rb):
    ab = b - a; t = np.clip(((P - a) @ ab) / (ab @ ab), 0, 1); return np.linalg.norm(P - a - t[:, None] * ab, axis=1) - (ra + (rb - ra) * t)


def make_hand(H, side, fem, thick):
    """손목이 원점, 손끝이 -y, 엄지가 앞(+z), 손바닥이 몸 쪽. 힘을 뺀 손 모양."""
    u = H * (.96 if fem else 1.0); w = u * (.92 if fem else 1.0) * thick; med = -side; q = lambda out, y, z: np.array([med * out * u, y * u, z * w]); h = .0013
    lo = np.array([-.050, -.125 * u, -.052]); n = (int(.100 / h), int((.125 * u + .050) / h), int(.115 / h)); g = np.stack(np.meshgrid(*[lo[k] + np.arange(n[k]) * h for k in range(3)], indexing="ij"), -1).reshape(-1, 3)
    d = capsule(g, q(0, .018, 0), q(0, -.004, 0), .0165 * w, .0150 * w)
    for z0, z1 in ((.013, .0165), (.0055, .0062), (-.0025, -.0042), (-.0105, -.0140)):
        d = smin(d, capsule(g, q(0, -.006, z0 * .75), q(.002, -.047 + abs(z1 - .002) * .18, z1), .0108 * w, .0086 * w), .006 * H)
    d = smin(d, capsule(g, q(.004, -.010, .012), q(.0065, -.030, .0155), .0105 * w, .0078 * w), .006 * H)           # 엄지 두덩
    for z, ln, r, cu in ((.0172, .036, .0052, .30), (.0062, .041, .0054, .38), (-.0046, .038, .0051, .46), (-.0146, .030, .0045, .55)):
        p = q(.002, -.047 + abs(z - .002) * .18, z); c = 0; f = d * 0 + 9
        for seg, sr in ((.46, 1.0), (.30, .93), (.26, .84)):
            c += cu * (.75 if seg == .46 else .55); e = p + np.array([med * np.sin(c) * ln * seg * u, -np.cos(c) * ln * seg * u, z * .03 * u])
            f = np.minimum(f, capsule(g, p, e, r * w * sr, r * w * sr * .93)); p = e
        d = smin(d, f, .0022 * H)
    p = q(.006, -.014, .0180); tb = d * 0 + 9
    for dv, r0, r1 in (((.004, -.020, .0135), .0078, .0064), ((.004, -.0165, .0060), .0062, .0054), ((.002, -.0115, .0015), .0055, .0044)):
        e = p + np.array([med * dv[0] * u, dv[1] * u, dv[2] * w]); tb = np.minimum(tb, capsule(g, p, e, r0 * w, r1 * w)); p = e
    d = smin(d, tb, .005 * H); d = np.maximum(d, g[:, 1] - .024 * u)
    v, f, _, _ = marching_cubes(gaussian_filter(d.reshape(n), 1.0), 0, spacing=(h,) * 3); v = v + lo
    v, f = fast_simplification.simplify(v.astype(np.float32), f.astype(np.int32), target_reduction=1 - 1500 / len(f)); v = v.astype(float); N = npr.normals(v, f)
    if trimesh.Trimesh(v, f, process=False).volume < 0: f = f[:, ::-1]; N = -N
    return v, f.astype(int), N


def marks(e):
    R, L = e; d = np.linalg.norm(L - R); dn = np.array([0, 1.]); o = {}
    for n, p, w in (("left", L, np.array([1., 0])), ("right", R, np.array([-1., 0]))):
        o[f"mole_{n}_cheek"] = p + w * .12 * d + dn * .72 * d; o[f"mole_{n}_brow"] = p + w * .05 * d - dn * .55 * d; o[f"scar_{n}_brow"] = p - dn * .3 * d + w * .05 * d
    o["mole_chin"] = (L + R) / 2 + dn * 1.5 * d; o["eye_left"], o["eye_right"] = L, R; return o


u3 = lambda P: np.stack([-P[:, 1], P[:, 2], P[:, 0]], 1)          # TripoSR (앞, 오른쪽, 위) → 게임 (x, 위, 앞)
i3 = lambda P: np.stack([P[:, 2], -P[:, 0], P[:, 1]], 1)
pk = lambda im, y, x, h_, w_: np.median(im[int(max(y - h_, 0)):int(y + h_) + 1, int(max(x - w_, 0)):int(x + w_) + 1].reshape(-1, 3), 0)
ch = lambda c: c / (c.sum(1, keepdims=True) + 1e-3)


def build(fid):
    t0 = time.time(); H = height_of(desc[fid]); _, topw, _, _, _, _, _, _, bw, long = OUTFIT[fid]; fem = any(w in desc[fid] for w in ("woman", "grandmother"))
    hd, bd = Rec(f"{HERE}/recon/{fid}_head.pkl"), Rec(f"{HERE}/recon/{fid}_body.pkl")
    # ---- 크기: 머리는 눈 사이 거리, 몸은 발바닥~턱
    eh = np.array(hd.eyes, float); e3 = np.array([hd.at(p) for p in eh]); d2 = np.linalg.norm(eh[1] - eh[0])
    k = IPD * (H / 1.70) ** .35 / abs(e3[1, 1] - e3[0, 1]) * {"f_39": .88, "f_16": .95, "f_32": .96}.get(fid, 1); mid3 = e3.mean(0); chin3 = hd.at(eh.mean(0) + [0, 1.78 * d2])
    ht = (hd.V[:, 2].max() - chin3[2]) * k; k *= np.clip(ht, H / 7.5, H / 6.95) / ht          # 7등신 안팎 (머리카락 포함)
    al = bd.al > .5; rows = np.nonzero(al.any(1))[0]; rt, rh = rows.min(), np.ptp(rows); cx = np.nonzero(al[rt + int(.05 * rh)])[0].mean(); bchin = None
    if CHIN.get(fid): bchin = np.array(CHIN[fid][:2]) + bd.off          # 몸 사진의 턱 (body_eyes.py)
    r_chin = bchin[1] if bchin is not None else rt + .132 * rh; cx = bchin[0] if bchin is not None else cx
    Vb = bd.V; low = Vb[:, 2].min(); zc_ = ((bd.c[1] - r_chin) / bd.f) * (CAM - np.median(Vb[:, 0])); head_top = (hd.V[:, 2].max() - chin3[2]) * k; s = (H - head_top) / (zc_ - low); chin_y = H - head_top
    cb = np.array([-np.median(Vb[(Vb[:, 2] > zc_ - .06) & (Vb[:, 2] < zc_), 1]), low, np.median(Vb[Vb[:, 2] < low + .3, 0])]); Pb = (u3(Vb) - cb) * s; Fb = bd.F; x, y, z = Pb.T
    # ---- 몸: 어깨·샅·팔
    x0 = np.median(x[(y > .55 * H) & (y < .7 * H)]); neck_y = chin_y - .030 * H; sh_y = neck_y - .028 * H; sw = np.clip(.101 * H * bw ** .45 * (.93 if fem else 1), .088 * H, .122 * H)
    arms = arm_mask(Pb, Fb, H, sh_y, x0, sw); cr = None
    for yy in np.arange(.36 * H, .56 * H, .006 * H):
        q = np.sort(x[np.abs(y - yy) < .006 * H]) - x0; g = np.nonzero(np.diff(q) > .008 * H)[0]
        if any(abs(q[i] + q[i + 1]) / 2 < .045 * H for i in g): cr = yy
    cr = np.clip(cr if cr and long < .1 else .46 * H, .40 * H, .50 * H)
    # 다리: 중심선을 곧게
    tor = np.clip(1 - arms[-1][0] - arms[1][0], 0, 1); P = Pb.copy(); zb = np.median(z[(y > .5 * H) & (y < .62 * H) & (tor > .5)]); fix, hipx, ankx = {}, {}, {}
    lw = tor * (1 - sm(y, cr - .06 * H, cr + .06 * H)); amt = 1.0 if long < .1 else .6
    for sd in (-1, 1):
        m = (tor > .5) & (sd * (x - x0) > .004 * H) & (y < cr + .02 * H); ts = np.linspace(.02 * H, cr - .01 * H, 26); c = centerline(y[m], np.stack([x[m] - x0, 0 * y[m], z[m]], 1), ts, 2.2)
        kx = sd * .049 * H * bw ** .25; tx = np.interp(ts, [0, .06 * H, cr], [kx, kx, sd * np.clip(abs(np.interp(cr - .02 * H, ts, c[:, 0])), .045 * H, .075 * H)]); tz = np.interp(ts, [0, .07 * H, .28 * H, cr], [zb - .012 * H, zb - .012 * H, zb + .002 * H, zb])
        dx, dz = tx - c[:, 0], tz - c[:, 2]; foot = ts < .07 * H; ax_ = np.interp(.075 * H, ts, c[:, 0]); dx[foot] = np.interp(.075 * H, ts, dx); dz[foot] = np.interp(.075 * H, ts, dz)
        w = lw * amt * sm(sd * (x - x0), -.001, .012 * H); P[:, 0] += w * np.interp(y, ts, dx); P[:, 2] += w * np.interp(y, ts, dz); hipx[sd], ankx[sd] = sd * .052 * H * bw ** .3, kx * amt + ax_ * (1 - amt); fix[sd] = np.abs(dx).max()
    # 세로 비율: 샅을 0.47H 로
    tc = np.clip(.470 * H, cr * .93, cr * 1.09) if long < .1 else cr; ymap = lambda q: np.interp(q, [-1, 0, cr, chin_y - .06 * H, 9], [-1, 0, tc, chin_y - .06 * H, 9]); P[:, 1] = ymap(P[:, 1]); sh_y2 = ymap(sh_y)
    trap = (np.abs(np.abs(P[:, 0] - x0) - .085) < .012) & (P[:, 1] > .70 * H) & (np.abs(P[:, 2] - zb) < .07); low_ = np.clip(np.percentile(P[trap, 1], 90) - (chin_y - .044), 0, .018) if trap.sum() > 10 else 0; P[:, 1] -= low_ * sm(P[:, 1], .64 * H, chin_y - .05) * sm(np.abs(P[:, 0] - x0), .045, .085); sh_y2 -= low_ * sm(sh_y2, .64 * H, chin_y - .05)
    out_ = (np.abs(np.abs(P[:, 0] - x0) - .120) < .015) & (P[:, 1] > .68 * H) & (np.abs(P[:, 2] - zb) < .08); low2 = np.clip(np.percentile(P[out_, 1], 92) - (chin_y - (.070 if not fem else .064)), 0, .055) if out_.sum() > 10 else 0; P[:, 1] -= low2 * sm(P[:, 1], .60 * H, chin_y - .07) * sm(np.abs(P[:, 0] - x0), .035, .105); sh_y2 = min(sh_y2, chin_y - .098 if not fem else chin_y - .090)
    # 팔
    S, armT, wr_t = {}, {}, {}; armW = np.zeros((len(P), 2)); La = .329 * H * (.97 if fem else 1)
    body_skin = pk(bd.front, r_chin - .05 * rh, cx, .010 * rh, .016 * rh); bcol = bd.color(Vb); issk = .075 - np.abs(ch(bcol) - body_skin / body_skin.sum()).sum(1)
    short = ("t-shirt" in topw and "over" not in topw) or "sleeveless" in topw and "long sleeve" not in topw or fid in ("clerk", "haeun", "manager")
    for i, sd in enumerate((-1, 1)):
        aw, tip, pit = arms[sd]; tip = tip.copy(); tip[1] = ymap(tip[1]); m = aw > .9; near = m & (np.abs(P[:, 1] - (sh_y2 - .05 * H)) < .05 * H); sz = np.median(P[near, 2]) if near.sum() > 20 else zb
        S[sd] = np.array([x0 + sd * sw, sh_y2 - .008 * H, sz]); u = tip - S[sd]; L = np.linalg.norm(u); u /= L; t = (P - S[sd]) @ u / L; off = P - S[sd] - t[:, None] * L * u
        ts = np.linspace(.10, 1.0, 30); c = centerline(t[m], off[m], ts, 1.6) * sm(ts, .05, .34)[:, None]; res = np.stack([np.interp(t, ts, c[:, j]) for j in range(3)], 1); tw = .755
        if not short:                                          # 소매 끝(옷 → 살)을 찾는다
            vs = np.linspace(.62, .92, 31); fr = np.array([(issk[q] > 0).mean() if (q := m & (np.abs(t - v) < .02)).sum() > 5 else 0 for v in vs]); up = np.nonzero(gaussian_filter1d(fr, 1.2) > .5)[0]
            if len(up): tw = float(np.clip(vs[up[0]] + .008, .68, .86))
        wr_t[sd] = tw; d_ = np.array([sd * np.sin(REST), -np.cos(REST), 0]); dphi = (np.arctan2(d_[1], d_[0]) - np.arctan2(u[1], u[0]) + np.pi) % (2 * np.pi) - np.pi; ln = La / (tw * L)
        rel = P - res * aw[:, None] - S[sd]; rel = rel + (aw * np.where(t > .12, (ln - 1) * (t - .12 * (1 - np.clip((t - .12) / (tw - .12), 0, 1))) * L, 0))[:, None] * u; rel[:, 2] -= aw * u[2] * np.clip(t, 0, 2) * L * ln
        a_ = aw * dphi; R = np.stack([rel[:, 0] * np.cos(a_) - rel[:, 1] * np.sin(a_), rel[:, 0] * np.sin(a_) + rel[:, 1] * np.cos(a_), rel[:, 2]], 1); g = aw > 0; P[g] = (S[sd] + R)[g]; al_ = (P - S[sd]) @ d_; rr_ = P - S[sd] - al_[:, None] * d_; rn = np.linalg.norm(rr_, axis=1) + 1e-6; lim_ = np.interp(al_ / La, [0, .25, .5, .80, .92, 1.05], [.072, .070, .064, .056, .047, .038] if not short else [.066, .060, .052, .046, .037, .031]) * bw ** .6; q = (aw > .5) & (al_ > -.02); P[q] -= (rr_ * (1 - np.minimum(1, lim_ / rn) ** .85)[:, None])[q] * sm(aw, .5, .95)[q][:, None]; armW[:, i] = aw; armT[sd] = d_
    # ---- 머리: 자리와 목
    Uh0 = u3(hd.V) * k; chin_u = (u3(chin3[None]) * k)[0]; Fh = hd.F; Nh0 = u3(hd.N); skin = pk(hd.front, (eh[:, 1].mean() + .45 * d2) + hd.off[1], eh[:, 0].mean() + hd.off[0], .18 * d2, .42 * d2); vc = hd.color(hd.V)
    isk = .085 - np.abs(ch(vc) - skin / skin.sum()).sum(1); mx = (u3(mid3[None]) * k)[0][0]; ny = chin_u[1] - .022
    ring = (np.abs(Uh0[:, 1] - ny) < .010) & (np.abs(Uh0[:, 0] - mx) < .085) & (Nh0[:, 1] > -.75); rk = ring & (isk > 0)
    nh = np.clip(np.ptp(np.percentile(Uh0[rk, 0], [4, 96])) / 2 if rk.sum() > 30 else .055, *((.047, .053) if fem else (.057, .066 if bw < 1.15 else .072)))
    mid = np.abs(Uh0[:, 0] - mx) < .018; zf = np.percentile(Uh0[mid & ring, 2], 92) if (mid & ring).sum() > 4 else chin_u[2] - .03; zf = np.clip(zf, chin_u[2] - .075, chin_u[2] - .012); zn = zf - nh * 1.02      # 목 앞면과 축
    rb = (np.abs(P[:, 1] - (chin_y - .028)) < .014) & (np.abs(P[:, 0] - x0) < .075); bx = np.clip(np.median(P[rb, 0]) if rb.sum() > 8 else x0, x0 - .02, x0 + .02)
    chest = (np.abs(P[:, 1] - (chin_y - .13)) < .02) & (np.abs(P[:, 0] - x0) < .08); zlo, zhi = np.percentile(P[chest, 2], 5), np.percentile(P[chest, 2], 95); bz = (np.percentile(P[rb, 2], 6) + np.percentile(P[rb, 2], 94)) / 2 if rb.sum() > 8 else (zlo + zhi) / 2; bz = np.clip(bz, zlo + .42 * (zhi - zlo), zlo + .62 * (zhi - zlo))
    shift = np.array([bx - mx, chin_y - chin_u[1], bz + .006 - zn]); Ph = Uh0 + shift; ax = np.array([bx, 0, bz + .006])
    vc = hd.shade(hd.V, hd.N, .05)
    # ---- 부호거리장에서 합치기
    lo = np.minimum(P.min(0), Ph.min(0)) - .03; hi = np.maximum(P.max(0), Ph.max(0)) + .03; lo[1] = -.02; lo[2] = max(lo[2], zb - .30); n = tuple(int(v) for v in np.ceil((hi - lo) / VOX)); gx, gy, gz = [lo[a] + np.arange(n[a], dtype=np.float32) * VOX for a in range(3)]
    X, Y, Z = gx[:, None, None], gy[None, :, None], gz[None, None, :]; DB = sdf(P, Fb, lo, n, VOX); rad = np.sqrt((X - ax[0]) ** 2 + (Z - ax[2]) ** 2)
    top_b = chin_y - .020 + np.clip(ax[2] - Z, -.06, .05) * .42            # 몸에서 남길 목 높이 (뒤가 높다)
    top_o = (chin_y - .036 if fid not in HOOD else chin_y - .050) + np.clip(ax[2] - Z, -.05, .05) * .28; qo = sm(rad, nh * 1.10, nh * 1.22); DB = np.maximum(DB, Y - ((top_b - .012) * (1 - qo) + top_o * qo))
    DB = np.maximum(DB, np.where(Y > chin_y - .20, ax[2] - Z - (.125 + .02 * (bw > 1.1)), -1))                      # 등 뒤로 튀어나온 모자·옷깃 덩어리
    for sd in (-1, 1):                                        # 손목 너머는 만든 손이 대신한다
        d_ = armT[sd]; along = (X - S[sd][0]) * d_[0] + (Y - S[sd][1]) * d_[1]; perp = np.abs((X - S[sd][0]) * -d_[1] + (Y - S[sd][1]) * d_[0]); m = (perp < .15) & (along > 0) & (sd * (X - x0) > .14 * H); DB = np.where(m, np.maximum(DB, along - La), DB)
    ih = int((chin_y - .17 - lo[1]) / VOX); DH = np.full(n, .3, np.float32); DH[:, ih:] = sdf(Ph, Fh, lo + [0, ih * VOX, 0], (n[0], n[1] - ih, n[2]), VOX)
    # 머리에서 남길 곳: 턱선 위 전부 + 목 기둥
    front_ = sm(Z, ax[2] - nh * .2, ax[2] + nh * .9); jaw = chin_y + .030 - .052 * front_             # 뒤통수 아래 ~ 턱 밑
    rneck = nh * 1.06 + .004 * sm(chin_y - .02 - Y, 0, .05); base = chin_y - .085; rneck = rneck * (.97 if fid in LONG_HAIR else 1); base = chin_y - (.05 if fid in LONG_HAIR else .085); keep_neck = np.maximum(rad - rneck, base - Y)
    big_ = fid in ('f_24', 'f_16', 'f_32'); bk_ = sm(ax[2] - Z, nh * .1, nh * .8)
    rmax = np.where(Y > chin_y + .062, 9, nh * 1.16 + (.072 if big_ else .036) * np.clip((Y - (chin_y - .012 + .034 * bk_)) / (.075 - .022 * bk_), 0, 1) ** (1.0 + .4 * bk_) + .075 * front_); up_ = np.maximum(jaw - Y, rad - rmax); wide_ = np.where(Y > chin_y + .062, 9, np.interp(Y, [chin_y - .02, chin_y, chin_y + .022, chin_y + .05, chin_y + .065], [.058, .063, .069, .082, .096]) * (H / 1.74) ** .5 * (1.06 if bw > 1.15 else 1))
    if fid not in LONG_HAIR | HOOD and not big_: up_ = np.maximum(up_, np.abs(X - ax[0]) - wide_)          # 턱 옆으로 튀어나온 모자·옷깃
    if fid in ('f_27', 'f_39'): keep_neck = keep_neck * 0 + 9                      # 사진의 목이 옷깃에 묻혔다: 속기둥만 쓴다
    keep = np.minimum(up_, keep_neck)
    if fid in LONG_HAIR | HOOD:
        hair = pk(hd.front, max(eh[:, 1].mean() - 1.35 * d2 + hd.off[1], 12), eh[:, 0].mean() + hd.off[0], .12 * d2, .3 * d2); lum = vc @ LUM
        ok = (np.where((lum < max(hair @ LUM, .08) + .055) & (np.ptp(vc, axis=1) < max(np.ptp(hair), .05) + .06) & (vc[:, 2] - vc[:, 0] < .03) & (np.hypot(Ph[:, 0] - ax[0], Ph[:, 2] - ax[2]) < (.128 if fid in ('f_27', 'f_39') else .155)), 1., 0.) if fid in LONG_HAIR else ((vc[:, 0] > .35) & (vc[:, 1] > .28) & (vc[:, 2] < vc[:, 0] * .62) & ((np.hypot(Ph[:, 0] - ax[0], Ph[:, 2] - ax[2]) < .118) | (Ph[:, 1] > chin_y + .01))).astype(float)); ok = np.where((fid in LONG_HAIR) & (Ph[:, 2] > ax[2] + nh * .25) & (Ph[:, 1] < chin_y - .004) & (np.abs(Ph[:, 0] - ax[0]) < (.105 if fid in ('f_27', 'f_39') else .050)), 0, ok); ok = smooth_vals(Fh, ok, 6); drop = {"f_05": .13, "f_44": .07, "f_31": .12, "f_43": .12, "f_27": .085, "f_39": .080}.get(fid, .155)
        sel = (Ph[:, 1] > chin_y - drop - .03) & (Ph[:, 1] < chin_y + .12); tr = cKDTree(Ph[sel]); bx_ = np.nonzero((DH < .02) & (Y < chin_y + .075) & (Y > chin_y - drop)); pts = np.stack([gx[bx_[0]], gy[bx_[1]], gz[bx_[2]]], 1); dd, ii = tr.query(pts, k=4); v = (ok[sel][ii] / (dd + .002)).sum(1) / (1 / (dd + .002)).sum(1) - (.12 if fid in LONG_HAIR else 0)
        hk = np.full(n, -1., np.float32); hk[bx_] = v - .5; hk = gaussian_filter(hk, 1.2); keep = np.minimum(jaw - Y if fid in HOOD else up_, keep_neck); keep = np.minimum(keep, np.maximum(-hk * .03, (chin_y - drop) - Y)); keep = np.where(Y > chin_y + .06, -.1, keep)
    hair_ = pk(hd.front, max(eh[:, 1].mean() - 1.35 * d2 + hd.off[1], 12), eh[:, 0].mean() + hd.off[0], .12 * d2, .3 * d2); lv = vc @ LUM; isk2 = .085 - np.abs(ch(vc) - skin / skin.sum()).sum(1); hl = max(hair_ @ LUM, .10)
    isl = ((isk2 > .015) & (lv > .34 * (skin @ LUM))) | ((lv < hl + .10) & (np.ptp(vc, axis=1) < max(np.ptp(hair_), .06) + .045) & (lv < .62 * (skin @ LUM) if hl < .25 else True)); isl = smooth_vals(Fh, np.where(isl | (Ph[:, 1] > chin_y + .10), 1., 0.), 5)
    if fid not in LONG_HAIR | HOOD:
        sel = (Ph[:, 1] > chin_y - .06) & (Ph[:, 1] < chin_y + .16); tr = cKDTree(Ph[sel]); bx_ = np.nonzero((DH < .03) & (Y < chin_y + .085) & (Y > chin_y - .05) & (rad > max(nh * 1.10, .074))); pts = np.stack([gx[bx_[0]], gy[bx_[1]], gz[bx_[2]]], 1); dd, ii = tr.query(pts, k=6); v = (isl[sel][ii] / (dd + .003)).sum(1) / (1 / (dd + .003)).sum(1)
        cl = np.full(n, 1., np.float32); cl[bx_] = v; cl = gaussian_filter(cl, 1.5); face_zone = sm(Z, ax[2] + nh * .2, ax[2] + nh * .7) * sm(Y, chin_y - .030, chin_y - .012) * (np.abs(X - ax[0]) < .068); DH = np.maximum(DH, np.where(face_zone > .5, -1, (.45 - cl) * .06))
    DH = np.maximum(DH, keep)
    # 속기둥: 머리의 목이 얇거나 끊겨도 목이 이어지게 (목의 기울기를 따라 위가 앞으로)
    cz = ax[2] - .004 + np.clip(Y - (chin_y - .03), -.08, .06) * .22; core = np.sqrt((X - ax[0]) ** 2 + (Z - cz) ** 2) - (nh * .90 + .005 * sm(chin_y - .045 - Y, 0, .07)); core = np.maximum(core, np.maximum(Y - (chin_y + .028), (chin_y - .13) - Y)); DH = smin(DH, core.astype(np.float32), .012)
    D = gaussian_filter(smin(DB, DH, .010), .55); v, f, _, _ = marching_cubes(D, 0, spacing=(VOX,) * 3); v = v + lo; tm = trimesh.Trimesh(v, f, process=False); tm = max(tm.split(only_watertight=False), key=lambda q: len(q.faces))
    trimesh.smoothing.filter_taubin(tm, lamb=.5, nu=-.53, iterations=6); v, f = np.asarray(tm.vertices), np.asarray(tm.faces)
    v, f = fast_simplification.simplify(v.astype(np.float32), f.astype(np.int32), target_reduction=1 - 30000 / len(f)); tm = trimesh.Trimesh(v.astype(float), f, process=True); v, f = np.array(tm.vertices), np.array(tm.faces)
    if tm.volume < 0: f = f[:, ::-1]
    it = lambda D_, p: (lambda q: D_[q[:, 0], q[:, 1], q[:, 2]])(np.clip(np.round((p - lo) / VOX).astype(int), 0, np.array(n) - 1)); th, tb = cKDTree(Ph), cKDTree(P)
    # 얼굴의 세부: 머리 메시 표면으로 당긴다
    dh, ihd = th.query(v); nn_ = Nh0[ihd]; mv = ((Ph[ihd] - v) * nn_).sum(1, keepdims=True) * nn_; v = v + mv * ((dh < .008) * sm(v[:, 1], chin_y - .004, chin_y + .012))[:, None] * .9; N = npr.normals(v, f)
    # ---- 손·뼈
    hands, J = [], {}
    for i, sd in enumerate((-1, 1)):
        hv, hf, hn = make_hand(H, sd, fem, 1.0 + .06 * (bw > 1.15)); a_ = sd * REST; R = np.array([[np.cos(a_), -np.sin(a_), 0], [np.sin(a_), np.cos(a_), 0], [0, 0, 1]]); t = (P - S[sd]) @ armT[sd]; sec = (np.abs(t - (La - .02)) < .018) & (armW[:, i] > .9); wr = S[sd] + armT[sd] * (La + .002)
        if sec.sum() > 12: rel = P[sec] - S[sd] - t[sec][:, None] * armT[sd]; wr = wr + np.clip((np.percentile(rel, 10, 0) + np.percentile(rel, 90, 0)) / 2, -.02, .02)
        hands.append((hv @ R.T + wr, hf, hn @ R.T)); n_ = "LR"[i]; J["UpperArm_" + n_] = S[sd]; J["LowerArm_" + n_] = S[sd] + armT[sd] * La * .525; J["Hand_" + n_] = S[sd] + armT[sd] * La
    hip_y = tc + .050 * H; kn_y = .285 * H; an_y = .050 * H
    for i, sd in enumerate((-1, 1)):
        n_ = "LR"[i]; J["UpperLeg_" + n_] = np.array([x0 + hipx[sd], hip_y, zb]); J["LowerLeg_" + n_] = np.array([x0 + (hipx[sd] + ankx[sd]) / 2, kn_y, zb + .002 * H]); J["Foot_" + n_] = np.array([x0 + ankx[sd], an_y, zb - .012 * H])
    J["Hips"] = np.array([x0, hip_y + .02 * H, zb]); J["Spine"] = np.array([x0, .62 * H, zb]); J["Chest"] = np.array([x0, .715 * H, zb]); J["Neck"] = np.array([ax[0], chin_y - .062, ax[2] - .006]); J["Head"] = np.array([ax[0], chin_y + .012, ax[2] + .004])
    # ---- 가중치 (기준 자세에서 바로 계산)
    dd, ii = tb.query(v, k=4); iw = 1 / (dd + .002); iw /= iw.sum(1, keepdims=True); aw2 = np.stack([(armW[ii, i] * iw).sum(1) for i in (0, 1)], 1); aw2[v[:, 1] > chin_y - .06] = 0; aw2[:, 0] *= v[:, 0] < x0; aw2[:, 1] *= v[:, 0] > x0
    X_, Y_, Z_ = v.T; W = np.zeros((len(v), 17)); tw_ = np.clip(1 - aw2.sum(1), 0, 1); lg = 1 - sm(Y_, hip_y - .055 * H, hip_y + .050 * H); wide = .07 * H if long > .1 else .02 * H; mixw = np.where(Y_ > tc - .02 * H, .055 * H, np.where(Y_ > .5 * H - long * .5 * H, wide, .004 * H)); r = sm(X_ - x0, -mixw, mixw)
    kn = 1 - sm(Y_, kn_y - .038 * H, kn_y + .038 * H); an = 1 - sm(Y_, an_y - .022 * H, an_y + .020 * H); leg = tw_ * lg
    for i, rr in enumerate((1 - r, r)):
        n_ = "LR"[i]; sd = (-1, 1)[i]; W[:, B["UpperLeg_" + n_]] = leg * rr * (1 - kn); W[:, B["LowerLeg_" + n_]] = leg * rr * kn * (1 - an); W[:, B["Foot_" + n_]] = leg * rr * kn * an; el = sm((v - S[sd]) @ armT[sd] / La, .455, .595); W[:, B["UpperArm_" + n_]] = aw2[:, i] * (1 - el); W[:, B["LowerArm_" + n_]] = aw2[:, i] * el
    t_ = tw_ * (1 - lg); a1, a2 = sm(Y_, .56 * H, .66 * H), sm(Y_, .66 * H, .76 * H); ra = np.hypot(X_ - ax[0], Z_ - ax[2]); a3 = sm(Y_, chin_y - .10, chin_y - .038) * np.maximum(1 - sm(ra, nh * 1.15, nh * 1.75), sm(Y_, chin_y - .04, chin_y - .015)); a4 = sm(Y_ - .30 * np.clip(Z_ - ax[2], -.06, .06), chin_y - .034, chin_y + .026)
    if fid in LONG_HAIR | HOOD: a4 = np.maximum(a4, sm(it(DB, v) - it(DH, v), .002, .010) * (ra > nh * 1.1) * sm(Y_, chin_y - .17, chin_y - .05)); a3 = np.maximum(a3, a4)
    W[:, 0] = t_ * (1 - a1); W[:, 1] = t_ * a1 * (1 - a2); W[:, 2] = t_ * a2 * (1 - a3); W[:, 3] = t_ * a3 * (1 - a4); W[:, 4] = t_ * a3 * a4; W = smooth_vals(f, W, 3); W /= W.sum(1, keepdims=True)
    # ---- 텍스처
    hgain = np.clip((body_skin @ LUM) / (skin @ LUM), .9, 1.25) ** .7 * 1.06; sk = np.clip(skin * hgain, 0, 1)

    def col_of(p, nrm):
        dh, _ = th.query(p); db, ibd = tb.query(p, k=3); hs, hn = i3((p - shift) / k), i3(nrm); w_ = 1 / (db + .0015); w_ /= w_.sum(1, keepdims=True); d_ = p - (P[ibd] * w_[..., None]).sum(1)
        bs = (Vb[ibd] * w_[..., None]).sum(1) + i3(d_) / s; bn = (bd.N[ibd] * w_[..., None]).sum(1); bn /= np.linalg.norm(bn, axis=1, keepdims=True) + 1e-9      # 몸의 자리 = 이웃 정점의 원래 자리 + 남은 차이
        wh = sm(it(DB, p) - it(DH, p), -.004, .006); wh = np.where(p[:, 1] > chin_y + .012, 1, wh); wh = np.maximum(wh, sm(p[:, 1], chin_y - .052, chin_y - .036) * (1 - sm(np.hypot(p[:, 0] - ax[0], p[:, 2] - ax[2]), nh * 1.40, nh * 1.55))); a, b = wh > .001, wh < .999; c1, c2 = np.zeros((len(p), 3)), np.zeros((len(p), 3))
        if a.any(): c1[a] = hd.shade(hs[a], hn[a], .05)
        if b.any(): c2[b] = bd.shade(bs[b], bn[b], .02, True)
        return c1, c2, wh, dh

    ctr = v[f].mean(1); top = (v[f][:, :, 1].max(1) > chin_y - .075) & (it(DB, ctr) - it(DH, ctr) > -.004); ub, fbm = np.unique(f[~top], return_inverse=True); uh, fhm = np.unique(f[top], return_inverse=True); fbm, fhm = fbm.reshape(-1, 3), fhm.reshape(-1, 3)
    hv = np.vstack([q[0] for q in hands]); hn = np.vstack([q[2] for q in hands]); n0 = len(hands[0][0]); hf = np.vstack([hands[0][1], hands[1][1] + n0]); VB = np.vstack([v[ub], hv]); NB = np.vstack([N[ub], hn]); FB = np.vstack([fbm, hf + len(ub)]); WB = np.vstack([W[ub], np.zeros((len(hv), 17))]); isH = np.r_[np.zeros(len(ub)), np.ones(len(hv))]
    for i in (0, 1):
        sl = slice(len(ub) + i * n0, len(ub) + n0 if i == 0 else None); q = sm((VB[sl] - J["Hand_" + "LR"[i]]) @ armT[(-1, 1)[i]], -.016, .014); WB[sl, B["Hand_" + "LR"[i]]] = q; WB[sl, B["LowerArm_" + "LR"[i]]] = 1 - q

    def unwrap(V_, F_): vm, ind, uv = xatlas.parametrize(V_.astype(np.float32), F_.astype(np.uint32)); return vm.astype(int), ind.astype(int), uv.astype(float)

    def bake(V_, N_, F_, uv, flag):
        o = npr.raster(uv * T, np.zeros(len(uv)), F_, np.hstack([V_, N_, flag[:, None]]), T, T); ok = ~np.isnan(o[..., 0]); p, nr, hnd = o[ok][:, :3], o[ok][:, 3:6], o[ok][:, 6] > .5; nr = nr / (np.linalg.norm(nr, axis=1, keepdims=True) + 1e-9); c = np.zeros((len(p), 3)); pp = p[~hnd]
        c1, c2, wh, dh = col_of(pp, nr[~hnd]); c1 = np.clip(c1 * hgain, 0, 1); r_ = np.hypot(pp[:, 0] - ax[0], pp[:, 2] - ax[2])
        # 속기둥이 드러난 곳과 옷 색이 섞인 목: 얼굴 살색으로 (턱 밑은 조금 어둡게)
        good = (r_ < nh * 1.25) & (wh > .9) & (pp[:, 1] < chin_y - .012) & (pp[:, 1] > chin_y - .06) & (np.abs(ch(c1) - sk / sk.sum()).sum(1) < .13) & (c1 @ LUM > .45 * (sk @ LUM)) & (c1 @ LUM < 1.15 * (sk @ LUM)); ntone = np.median(c1[good], 0) if good.sum() > 300 else sk * np.array([.84, .80, .78]); ntone = ntone * np.clip((ntone @ LUM) / (sk @ LUM), .78, .95) / max((ntone @ LUM) / (sk @ LUM), 1e-3)
        ntone = (ntone @ LUM) / (sk @ LUM) * sk * np.array([1.01, .985, .96])
        shadow = 1.04 - .14 * sm(pp[:, 1], chin_y - .045, chin_y - .005) * sm(pp[:, 2], ax[2] - .01, ax[2] + .05); nk = (1 - sm(pp[:, 1], chin_y - .016 + .052 * sm(ax[2] + nh * .5 - pp[:, 2], 0, nh * .5), chin_y + .010 + .052 * sm(ax[2] + nh * .5 - pp[:, 2], 0, nh * .5))) * (pp[:, 1] > chin_y - .16) * (r_ < nh * 1.35); off_ = np.abs(ch(c1) - sk / sk.sum()).sum(1); lum_ = (c1 @ LUM) / (sk @ LUM); base_ = ntone[None] * shadow[:, None]
        bad = np.maximum(np.maximum(sm(off_, .17, .27), sm(lum_, 1.12, 1.35)), np.maximum(sm(.42 - lum_, 0, .14), sm(dh, .007, .016))); bad = bad * (1 - sm(ax[2] - pp[:, 2], nh * .45, nh * .85) * sm(pp[:, 1], chin_y - .004, chin_y + .022))                     # 뒤통수의 머리카락은 그대로
        side_ = sm(nh * .75 - (pp[:, 2] - ax[2]), 0, nh * .5); bad = np.maximum(bad, sm(chin_y - .022 + .036 * side_ - pp[:, 1], 0, .036) * (1 - sm(ax[2] - pp[:, 2], nh * .3, nh * .8) * sm(pp[:, 1], chin_y - .010, chin_y + .016)))          # 턱 아래로 내려가면 고른 살색
        cloth_ = 1 - isl[th.query(pp)[1]]; bad = np.maximum(bad, sm(cloth_, .12, .40) * (1 - sm(pp[:, 1], chin_y + .022, chin_y + .040)) * (1 - sm(ax[2] - pp[:, 2], nh * .3, nh * .8) * sm(pp[:, 1], chin_y - .004, chin_y + .022)) * (1 - sm(pp[:, 2] - ax[2], nh * .55, nh * .95) * sm(pp[:, 1], chin_y - .030, chin_y - .010)))          # 옷깃 색이 묻은 목
        if fid not in LONG_HAIR | HOOD: hb = (sm(cloth_, .10, .35) * sm(ax[2] - pp[:, 2], nh * .2, nh * .6) * sm(pp[:, 1], chin_y - .006, chin_y + .016) * (1 - sm(pp[:, 1], chin_y + .075, chin_y + .095)))[:, None]; c1 = c1 * (1 - hb) + hair_ * hgain * .85 * hb          # 뒤통수에 붙은 옷깃은 머리카락 색으로
        if fid in LONG_HAIR | HOOD: bad = bad * (1 - sm(r_, nh * 1.06, nh * 1.16))
        bad = (bad * nk)[:, None]; c1 = c1 * (1 - bad) + base_ * bad
        force = (sm(chin_y - .030 + .046 * side_ - pp[:, 1], 0, .016))[:, None]; force = force * (1 - sm(r_, nh * 1.04, nh * 1.12))[:, None] if fid in LONG_HAIR | HOOD else force; c1 = c1 * (1 - force) + base_ * force
        # 살도 머리카락도 아닌 색(옷깃)이 남은 곳: 뒤는 머리카락, 옆은 살색
        odd = np.minimum(sm(np.abs(ch(c1) - sk / sk.sum()).sum(1), .11, .18), np.maximum(sm(np.abs(ch(c1) - hair_ / (hair_.sum() + 1e-3)).sum(1), .12, .20) * sm(c1 @ LUM, .05, .09), sm(c1 @ LUM, hair_ @ LUM + .10, hair_ @ LUM + .18)))
        if fid not in HOOD:
            zb_ = sm(ax[2] - pp[:, 2], nh * .1, nh * .5); o1 = (odd * zb_ * sm(pp[:, 1], chin_y + .002, chin_y + .016) * (1 - sm(pp[:, 1], chin_y + .060, chin_y + .075)))[:, None]; o2 = (odd * (1 - zb_) * (1 - sm(pp[:, 2] - ax[2], nh * .75, nh * 1.05)) * (1 - sm(pp[:, 1], chin_y + .028, chin_y + .040)))[:, None]; c1 = c1 * (1 - o1) + hair_ * hgain * .85 * o1; c1 = c1 * (1 - o2) + base_ * o2
        # 몸 사진의 목·가슴 살은 얼굴 살색으로 옮긴다
        m = (1 - sm(np.abs(ch(c2) - body_skin / body_skin.sum()).sum(1), .06, .12)) * sm(c2 @ LUM, .30 * (body_skin @ LUM), .50 * (body_skin @ LUM)) * sm(pp[:, 1], chin_y - .26, chin_y - .16) * (1 - sm(np.abs(pp[:, 0] - x0), .10, .13)); c2 = c2 * (1 - m[:, None]) + m[:, None] * np.clip(c2 * ((.55 * ntone + .45 * sk) / (body_skin + 1e-3)), 0, 1)
        m2 = (m * sm(pp[:, 1], chin_y - .115, chin_y - .055))[:, None]; c2 = c2 * (1 - m2) + base_ * m2
        if fid in ('clerk', 'haeun', 'manager'):   # 명찰
            u_, v_ = (pp[:, 0] - (x0 - .078)) / .030, (pp[:, 1] - .742 * H) / .0125; tag = (np.abs(u_) < 1) & (np.abs(v_) < 1) & (nr[~hnd][:, 2] > .35); c2[tag] = [.93, .93, .90]; c2[tag & (v_ > .30)] = [.10, .30, .55]; c2[tag & (np.abs(v_ + .30) < .16) & (np.abs(u_) < .55)] = [.16, .16, .18]
        c[~hnd] = c1 * wh[:, None] + c2 * (1 - wh[:, None])
        if hnd.any():
            pv, nv, hc = p[hnd], nr[hnd], np.zeros((hnd.sum(), 3))
            for i, sd in enumerate((-1, 1)):
                m = (pv[:, 0] < x0) == (i == 0); inner = -sd * nv[m, 0]; cc = np.clip(sk[None] * (.93 + .05 * sm(inner, 0, .8))[:, None] * np.array([1, .965, .95]), 0, 1)
                if short: near = (np.abs((P - S[sd]) @ armT[sd] - (La - .03)) < .02) & (armW[:, i] > .9); bc = np.median(bd.shade(Vb[near], bd.N[near], .02), 0) if near.sum() > 10 else sk; w_ = sm((pv[m] - J["Hand_" + "LR"[i]]) @ armT[sd], -.005, .05)[:, None]; cc = cc * w_ + bc * (1 - w_)
                hc[m] = cc
            c[hnd] = hc
        im = np.zeros((T, T, 3), np.float32); im[ok] = c; idx = distance_transform_edt(~ok, return_distances=False, return_indices=True); return im[idx[0], idx[1]]

    vb, ib, uvb = unwrap(VB, FB); vh, ih_, uvh = unwrap(v[uh], fhm); texb = bake(VB[vb], NB[vb], ib, uvb, isH[vb]); texh = bake(v[uh][vh], N[uh][vh], ih_, uvh, np.zeros(len(vh)))
    Image.fromarray((np.clip(np.concatenate([texb, texh], 1)[::-1], 0, 1) * 255).astype(np.uint8)).save(f"{out_dir}/{fid}_tex.jpg", quality=91)
    VV = np.vstack([VB[vb], v[uh][vh]]); NN = np.vstack([NB[vb], N[uh][vh]]); UV = np.vstack([uvb * [.5, 1], uvh * [.5, 1] + [.5, 0]]); I = np.vstack([ib, ih_ + len(vb)]); WW = np.vstack([WB[vb], W[uh][vh]]); top4 = np.argsort(-WW, 1)[:, :4]; w4 = np.take_along_axis(WW, top4, 1); w4 /= np.maximum(w4.sum(1, keepdims=True), 1e-6)
    spots = {nm: (u3(q3[None]) * k)[0] + shift for nm, p_ in marks(eh).items() if (q3 := hd.at(p_)) is not None}; c0 = np.array([x0, VV[:, 1].min(), zb]); VV = VV - c0
    with open(f"{out_dir}/{fid}.bytes", "wb") as fo:
        fo.write(b"CHR1" + struct.pack("<iiii", len(VV), len(I), 17, len(spots)))
        for arr, ty in ((VV, "<f4"), (NN, "<f4"), (UV, "<f4"), (top4, np.uint8), (w4, "<f4"), (I[:, ::FLIP], "<i4")): fo.write(arr.astype(ty).tobytes())
        for b, p_ in zip(BONES, PAR): fo.write(struct.pack("<B", len(b)) + b.encode() + struct.pack("<i3f", p_, *(J[b] - c0)))
        for nm, q in spots.items(): fo.write(struct.pack("<B", len(nm)) + nm.encode() + struct.pack("<3f", *(q - c0)))
    print(f"{fid} H {VV[:,1].max():.2f}/{H} head {head_top:.3f} chin {'ok' if bchin is not None else 'guess'} neck {nh:.3f} crotch {cr/H:.2f}->{tc/H:.2f} wrist {wr_t[-1]:.2f}/{wr_t[1]:.2f} legfix {fix[-1]:.3f}/{fix[1]:.3f} verts {len(VV)} faces {len(I)} {time.time()-t0:.0f}s", flush=True)


FLIP = 1
if __name__ == "__main__":
    for fid in only or list(picks): build(fid)
