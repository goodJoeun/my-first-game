# 손님 전신 사진 → 걷는 3D 모델 재료 (게임이 실행 중에 메시·뼈를 만든다, CharacterModels.cs).
# 1) 전신 사진의 얼굴 자리에 신분증 사진(Resources/Faces)의 얼굴을 합성한다 (신분증과 같은 얼굴이 되게)
# 2) TripoSR 로 메시를 만들고 줄인 뒤, 앞면은 사진을 투영하고 나머지는 TripoSR 색으로 텍스처를 굽는다
# 3) 메시 모양에서 관절 자리를 잡고 정점마다 뼈 가중치를 매긴다
# 4) 눈 위치에서 점·흉터 자리(신분증 사진의 IdPhoto.DrawMark 와 같은 비율)를 얼굴 표면에 잡는다
# 출력: <game>/Assets/Resources/Characters/{얼굴ID}.bytes (메시·뼈·자리), {얼굴ID}_tex.jpg
# 사용: python make3d.py D:/game [얼굴ID ...] [--debug 폴더]
import argparse, json, os, re, struct, sys, time
import numpy as np, cv2, torch, rembg, trimesh, xatlas, fast_simplification
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "TripoSR"))
from tsr.system import TSR
from tsr.utils import resize_foreground

ap = argparse.ArgumentParser()
ap.add_argument("game")
ap.add_argument("ids", nargs="*")
ap.add_argument("--src", default=os.path.join(HERE, "body"))
ap.add_argument("--debug")
ap.add_argument("--faces", type=int, default=14000, help="줄인 메시의 삼각형 수")
ap.add_argument("--tex", type=int, default=1024)
a = ap.parse_args()

picks = json.load(open(os.path.join(HERE, "picks_body.json"), encoding="utf-8"))
desc = json.load(open(os.path.join(HERE, "faces.json"), encoding="utf-8"))
faces_dir = os.path.join(a.game, "Assets", "Resources", "Faces")
spots_json = {f["id"]: f for f in json.load(open(os.path.join(faces_dir, "faces.json"), encoding="utf-8"))["faces"]}
out_dir = os.path.join(a.game, "Assets", "Resources", "Characters")
os.makedirs(out_dir, exist_ok=True)
if a.debug: os.makedirs(a.debug, exist_ok=True)
ids = a.ids or list(picks)

CAM_D = 1.9          # TripoSR 입력 시점의 카메라 거리 (실루엣 맞춤으로 확인)
RATIO = 0.85         # 입력 사진에서 사람이 차지하는 비율


def height_of(text):
    """설명에서 키(m)를 어림한다."""
    age = int(re.match(r"(\d+)", text).group(1))
    female = any(w in text for w in ("woman", "grandmother", "female", " girl"))
    if female: h = 1.61 if age < 60 else 1.55
    else: h = 1.73 if age < 60 else (1.68 if age < 75 else 1.64)
    return h


# ------------------------------------------------------------ 얼굴 합성

cdir = cv2.data.haarcascades
face_c = cv2.CascadeClassifier(cdir + "haarcascade_frontalface_default.xml")
eye_cs = [cv2.CascadeClassifier(cdir + n) for n in ("haarcascade_eye.xml", "haarcascade_eye_tree_eyeglasses.xml")]


def body_eyes(img, alpha):
    """전신 사진에서 두 눈 (사진 왼쪽 눈, 사진 오른쪽 눈) 픽셀 좌표."""
    ys, xs = np.nonzero(alpha > 128)
    top, H = ys.min(), ys.max() - ys.min()
    band = alpha[top:top + int(0.17 * H)]
    cols = np.nonzero(band.max(0) > 128)[0]
    x0, x1 = max(cols.min() - 20, 0), min(cols.max() + 20, img.shape[1])
    y0, y1 = max(top - 10, 0), top + int(0.17 * H)
    K = 4
    crop = cv2.resize(img[y0:y1, x0:x1], None, fx=K, fy=K, interpolation=cv2.INTER_CUBIC)
    g = cv2.equalizeHist(cv2.cvtColor(crop, cv2.COLOR_RGB2GRAY))
    fs = face_c.detectMultiScale(g, 1.05, 4, minSize=(int(0.25 * (x1 - x0) * K), int(0.25 * (x1 - x0) * K)))
    if len(fs) == 0: return None
    fx, fy, fw, fh = max(fs, key=lambda f: f[2] * f[3])
    top_half = g[fy:fy + int(fh * 0.6), fx:fx + fw]
    eyes = None
    for ec in eye_cs:
        es = sorted(ec.detectMultiScale(top_half, 1.05, 5, minSize=(fw // 10, fw // 10)), key=lambda e: -e[2] * e[3])[:4]
        l = [e for e in es if e[0] + e[2] / 2 < fw / 2]; r = [e for e in es if e[0] + e[2] / 2 >= fw / 2]
        if l and r:
            c = lambda e: (fx + e[0] + e[2] / 2, fy + e[1] + e[3] / 2)
            eyes = (c(l[0]), c(r[0])); break
    if eyes is None: eyes = ((fx + fw * 0.31, fy + fh * 0.40), (fx + fw * 0.69, fy + fh * 0.40))
    # 두 눈 사이가 얼굴 폭의 30~50% 가 아니면 잘못 찾은 것 → 얼굴 상자에서 어림
    d = np.hypot(eyes[1][0] - eyes[0][0], eyes[1][1] - eyes[0][1])
    if not (0.28 * fw < d < 0.52 * fw) or abs(eyes[1][1] - eyes[0][1]) > 0.15 * fw:
        eyes = ((fx + fw * 0.31, fy + fh * 0.40), (fx + fw * 0.69, fy + fh * 0.40))
    return tuple((x0 + ex / K, y0 + ey / K) for ex, ey in eyes)


def composite_face(body, alpha, fid):
    """신분증 사진의 얼굴(눈썹~턱)을 전신 사진 얼굴 자리에 맞춰 붙인다.
    돌려주는 것: 합성 사진, 두 눈, 얼굴 정보(색을 맞춘 신분증 사진, 사진→전신 변환 M, 사진 기준 얼굴 가림막) 또는 None."""
    eyes = body_eyes(body, alpha)
    port_path = os.path.join(faces_dir, fid + ".png")
    if eyes is None or not os.path.exists(port_path) or fid not in spots_json:
        print("  얼굴 합성 생략", fid, "eyes" if eyes is None else "no portrait")
        return body, eyes, None
    port = np.array(Image.open(port_path).convert("RGB")).astype(np.float32)
    PH, PW = port.shape[:2]
    s = spots_json[fid]
    pe = np.array([[s["right_eye"][0] * PW, s["right_eye"][1] * PH], [s["left_eye"][0] * PW, s["left_eye"][1] * PH]])
    be = np.array(eyes)
    # 닮음 변환 (눈 두 점 → 두 점)
    pv, bv = pe[1] - pe[0], be[1] - be[0]
    sc = np.linalg.norm(bv) / np.linalg.norm(pv)
    ang = np.arctan2(bv[1], bv[0]) - np.arctan2(pv[1], pv[0])
    c, sn = np.cos(ang) * sc, np.sin(ang) * sc
    R = np.array([[c, -sn], [sn, c]])
    t = be[0] - R @ pe[0]
    M = np.hstack([R, t[:, None]])
    Hh, Ww = body.shape[:2]
    warped = cv2.warpAffine(port, M, (Ww, Hh), flags=cv2.INTER_AREA, borderMode=cv2.BORDER_REPLICATE)
    # 얼굴 타원 (사진 기준: 눈 사이 d, 중심은 눈 가운데에서 0.45d 아래)
    d = np.linalg.norm(pv)
    mid = pe.mean(0)
    m = np.zeros((PH, PW), np.float32)
    cv2.ellipse(m, (int(mid[0]), int(mid[1] + 0.42 * d)), (int(1.0 * d), int(1.42 * d)), 0, 0, 360, 1.0, -1)
    m = cv2.GaussianBlur(m, (0, 0), 0.18 * d)
    wm = cv2.warpAffine(m, M, (Ww, Hh), flags=cv2.INTER_LINEAR, borderValue=0)[..., None]
    # 피부 톤을 몸 사진에 맞춘다 (경계가 보이지 않게). 얼굴 안쪽만 잰다.
    inner = wm[..., 0] > 0.8
    bm, bs = body[inner].mean(0), body[inner].std(0) + 1e-3
    wmn, wsd = warped[inner].mean(0), warped[inner].std(0) + 1e-3
    adj = (warped - wmn) * np.clip(bs / wsd, 0.8, 1.25) * 0.5 + (warped - wmn) * 0.5 + (bm * 0.6 + wmn * 0.4)
    out = body.astype(np.float32) * (1 - wm) + np.clip(adj, 0, 255) * wm
    # 3D 얼굴은 줄어든 합성 사진 대신 원래 해상도의 신분증 사진에서 바로 칠한다 (같은 색 보정)
    port_adj = (port - wmn) * np.clip(bs / wsd, 0.8, 1.25) * 0.5 + (port - wmn) * 0.5 + (bm * 0.6 + wmn * 0.4)
    return out.astype(np.uint8), eyes, (np.clip(port_adj, 0, 255) / 255.0, M, m)


# ------------------------------------------------------------ 래스터화

def raster(P2, F, W, H, attrs, zkey=None):
    """화면 좌표 P2(N,2) 삼각형들을 W×H 에 그린다. attrs(N,k) 를 보간해 돌려주고, zkey 가 있으면 가장 큰 값(가까운 면)만 남긴다."""
    k = attrs.shape[1]
    buf = np.full((H, W, k), np.nan, np.float32)
    zb = np.full((H, W), -np.inf, np.float32)
    tri = P2[F]
    mn = np.floor(tri.min(1)).astype(int); mx = np.ceil(tri.max(1)).astype(int)
    for i in range(len(F)):
        x0, y0 = max(mn[i, 0], 0), max(mn[i, 1], 0)
        x1, y1 = min(mx[i, 0], W - 1), min(mx[i, 1], H - 1)
        if x1 < x0 or y1 < y0: continue
        (ax, ay), (bx, by), (cx, cy) = tri[i]
        den = (by - cy) * (ax - cx) + (cx - bx) * (ay - cy)
        if abs(den) < 1e-12: continue
        xs, ys = np.meshgrid(np.arange(x0, x1 + 1) + 0.5, np.arange(y0, y1 + 1) + 0.5)
        l0 = ((by - cy) * (xs - cx) + (cx - bx) * (ys - cy)) / den
        l1 = ((cy - ay) * (xs - cx) + (ax - cx) * (ys - cy)) / den
        l2 = 1 - l0 - l1
        inside = (l0 >= -1e-4) & (l1 >= -1e-4) & (l2 >= -1e-4)
        if not inside.any(): continue
        va = attrs[F[i]]
        val = l0[..., None] * va[0] + l1[..., None] * va[1] + l2[..., None] * va[2]
        sub = buf[y0:y1 + 1, x0:x1 + 1]
        if zkey is not None:
            z = l0 * zkey[F[i, 0]] + l1 * zkey[F[i, 1]] + l2 * zkey[F[i, 2]]
            zs = zb[y0:y1 + 1, x0:x1 + 1]
            inside &= z > zs
            zs[inside] = z[inside]
        sub[inside] = val[inside]
    return buf


def bilinear(img, x, y):
    x0 = np.floor(x - 0.5).astype(int); y0 = np.floor(y - 0.5).astype(int)
    fx = (x - 0.5 - x0)[:, None]; fy = (y - 0.5 - y0)[:, None]
    H, W = img.shape[:2]
    g = lambda yy, xx: img[np.clip(yy, 0, H - 1), np.clip(xx, 0, W - 1)]
    return (g(y0, x0) * (1 - fx) * (1 - fy) + g(y0, x0 + 1) * fx * (1 - fy)
            + g(y0 + 1, x0) * (1 - fx) * fy + g(y0 + 1, x0 + 1) * fx * fy)


def dilate(img, valid, n=8):
    img = img.copy(); valid = valid.copy()
    for _ in range(n):
        acc = np.zeros_like(img); cnt = np.zeros(valid.shape, np.float32)
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            sv = np.roll(valid, (dy, dx), (0, 1)); si = np.roll(img, (dy, dx), (0, 1))
            acc[sv] += si[sv]; cnt += sv
        grow = (~valid) & (cnt > 0)
        img[grow] = acc[grow] / cnt[grow][:, None]
        valid |= grow
    return img


# ------------------------------------------------------------ 뼈

BONES = ["Hips", "Spine", "Chest", "Neck", "Head",
         "UpperLeg_L", "LowerLeg_L", "UpperLeg_R", "LowerLeg_R",
         "UpperArm_L", "LowerArm_L", "UpperArm_R", "LowerArm_R"]
PARENT = {"Hips": -1, "Spine": 0, "Chest": 1, "Neck": 2, "Head": 3,
          "UpperLeg_L": 0, "LowerLeg_L": 5, "UpperLeg_R": 0, "LowerLeg_R": 7,
          "UpperArm_L": 2, "LowerArm_L": 9, "UpperArm_R": 2, "LowerArm_R": 11}


def rig(V, H):
    """Unity 좌표(발 y=0, 앞 +z, 손님 오른쪽 +x)의 정점에서 관절 자리와 가중치를 잡는다."""
    x, y, z = V[:, 0], V[:, 1], V[:, 2]
    leg = (y > 0.15 * H) & (y < 0.38 * H)
    x0 = np.median(x[leg])
    zc = np.median(z[(y > 0.45 * H) & (y < 0.6 * H)])
    # 사타구니: 가운데 세로줄(x0 근처)에 정점이 처음 나타나는 높이
    near = np.abs(x - x0) < 0.012 * H
    crotch = np.percentile(y[near & (y > 0.3 * H) & (y < 0.6 * H)], 3) if (near & (y > 0.3 * H)).any() else 0.47 * H
    crotch = float(np.clip(crotch, 0.40 * H, 0.52 * H))
    lx = np.median(x[leg & (x < x0)]) if (leg & (x < x0)).any() else x0 - 0.06 * H
    rx = np.median(x[leg & (x > x0)]) if (leg & (x > x0)).any() else x0 + 0.06 * H
    # 팔: 허리 높이 단면에서 몸통과 떨어진 바깥 덩어리
    band = (y > 0.50 * H) & (y < 0.62 * H)
    hist, edges = np.histogram(x[band] - x0, bins=80, range=(-0.25 * H, 0.25 * H))
    centers = (edges[:-1] + edges[1:]) / 2
    def gap(side):
        idx = np.nonzero((np.sign(centers) == side) & (np.abs(centers) > 0.04 * H))[0]
        idx = idx[np.argsort(np.abs(centers[idx]))]
        seen_torso = False
        for i in idx:
            if hist[i] > 0: seen_torso = True
            elif seen_torso:
                outer = [j for j in idx if abs(centers[j]) > abs(centers[i]) and hist[j] > 0]
                if outer: return abs(centers[i])
        return None
    gl, gr = gap(-1), gap(1)
    shoulder_y = 0.815 * H
    tw = np.percentile(np.abs(x[(y > 0.74 * H) & (y < 0.78 * H)] - x0), 95)
    def arm_x(side, g):
        if g is None: return x0 + side * (tw + 0.02 * H)
        sel = band & (np.sign(x - x0) == side) & (np.abs(x - x0) > g)
        return float(np.median(x[sel])) if sel.any() else x0 + side * (tw + 0.02 * H)
    alx, arx = arm_x(-1, gl), arm_x(1, gr)
    J = {
        "Hips": (x0, crotch + 0.05 * H, zc), "Spine": (x0, 0.62 * H, zc), "Chest": (x0, 0.72 * H, zc),
        "Neck": (x0, 0.835 * H, zc), "Head": (x0, 0.875 * H, zc),
        "UpperLeg_L": (lx, crotch + 0.01 * H, zc), "LowerLeg_L": (lx, 0.285 * H, zc),
        "UpperLeg_R": (rx, crotch + 0.01 * H, zc), "LowerLeg_R": (rx, 0.285 * H, zc),
        "UpperArm_L": (x0 - tw * 0.85, shoulder_y, zc), "LowerArm_L": (alx, 0.63 * H, zc),
        "UpperArm_R": (x0 + tw * 0.85, shoulder_y, zc), "LowerArm_R": (arx, 0.63 * H, zc),
    }
    ends = {"Head": (x0, H, zc), "LowerLeg_L": (lx, 0.0, zc), "LowerLeg_R": (rx, 0.0, zc),
            "LowerArm_L": (alx, 0.45 * H, zc), "LowerArm_R": (arx, 0.45 * H, zc)}
    child = {"Hips": "Spine", "Spine": "Chest", "Chest": "Neck", "Neck": "Head",
             "UpperLeg_L": "LowerLeg_L", "UpperLeg_R": "LowerLeg_R", "UpperArm_L": "LowerArm_L", "UpperArm_R": "LowerArm_R"}
    seg = {b: (np.array(J[b]), np.array(J[child[b]] if b in child else ends[b])) for b in BONES}

    def dist(b):
        p0, p1 = seg[b]; d = p1 - p0
        t = np.clip(((V - p0) @ d) / max(d @ d, 1e-9), 0, 1)
        return np.linalg.norm(V - (p0 + t[:, None] * d), axis=1)

    D = np.stack([dist(b) for b in BONES], 1)
    # 몸통 뼈는 높이 차이로만 잰다 (옆으로 넓은 몸에서도 매끄럽게 굽게)
    for b in ("Hips", "Spine", "Chest", "Neck", "Head"):
        p0, p1 = seg[b]
        D[:, BONES.index(b)] = np.where(y < p0[1], p0[1] - y, np.where(y > p1[1], y - p1[1], 0)) + 0.01 * H
    allow = np.zeros_like(D, bool)
    B = {b: i for i, b in enumerate(BONES)}
    legs = y < crotch + 0.015 * H
    left = x < x0
    def arm_mask(side, g):
        out = (np.sign(x - x0) == side) & (y < shoulder_y + 0.02 * H) & (y > 0.38 * H)
        lim = g if g is not None else tw + 0.01 * H
        return out & (np.abs(x - x0) > lim)
    armL, armR = arm_mask(-1, gl), arm_mask(1, gr)
    torso = ~(legs | armL | armR)
    for b in ("Hips", "Spine", "Chest", "Neck", "Head"): allow[torso, B[b]] = True
    allow[legs & left, B["UpperLeg_L"]] = allow[legs & left, B["LowerLeg_L"]] = True
    allow[legs & ~left, B["UpperLeg_R"]] = allow[legs & ~left, B["LowerLeg_R"]] = True
    allow[legs & (y > crotch - 0.04 * H), B["Hips"]] = True
    for m, s in ((armL, "L"), (armR, "R")):
        allow[m, B["UpperArm_" + s]] = allow[m, B["LowerArm_" + s]] = True
        allow[m & (y > 0.7 * H), B["Chest"]] = True
    # 어깨: 팔과 이어진 몸통 위쪽도 팔을 조금 따른다
    for s, sign in (("L", -1), ("R", 1)):
        sh = torso & (np.sign(x - x0) == sign) & (y > 0.7 * H) & (y < shoulder_y + 0.03 * H) & (np.abs(x - x0) > tw * 0.7)
        allow[sh, B["UpperArm_" + s]] = True
    sig = 0.035 * H
    Wt = np.where(allow, np.exp(-(D / sig) ** 2), 0)
    Wt[Wt.sum(1) == 0, B["Spine"]] = 1
    top = np.argsort(-Wt, 1)[:, :4]
    tw4 = np.take_along_axis(Wt, top, 1)
    tw4 /= tw4.sum(1, keepdims=True)
    tw4[tw4 < 0.02] = 0; tw4 /= tw4.sum(1, keepdims=True)
    return J, top.astype(np.uint8), tw4.astype(np.float32), dict(armL=int(armL.sum()), armR=int(armR.sum()), gaps=(gl, gr))


# ------------------------------------------------------------ 점·흉터 자리 (IdPhoto.DrawMark 와 같은 비율, 사진 좌표)

def mark_pixels(eyes):
    (rx, ry), (lx, ly) = eyes        # 사진 왼쪽 눈 = 손님 오른쪽 눈
    R, L = np.array([rx, ry]), np.array([lx, ly])
    d = np.linalg.norm(L - R)
    down = np.array([0.0, 1.0])
    out = {}
    for side, eye, outward in (("left", L, np.array([1.0, 0])), ("right", R, np.array([-1.0, 0]))):
        out[f"mole_{side}_cheek"] = eye + outward * 0.12 * d + down * 0.72 * d
        out[f"mole_{side}_brow"] = eye + outward * 0.05 * d - down * 0.55 * d
        out[f"scar_{side}_brow"] = eye - down * 0.3 * d + outward * 0.05 * d
    out["mole_chin"] = (L + R) / 2 + down * 1.5 * d
    out["eye_left"], out["eye_right"] = L, R
    return out


# ------------------------------------------------------------ 본 작업

sess = rembg.new_session("u2net")
model = TSR.from_pretrained(os.path.join(HERE, "TripoSR-weights"), config_name="config.yaml", weight_name="model.ckpt")
model.renderer.set_chunk_size(8192); model.to("cuda")


def tsr_color(codes, pts):
    out = []
    with torch.no_grad():
        for i in range(0, len(pts), 65536):
            p = torch.from_numpy(pts[i:i + 65536]).float().cuda()
            out.append(model.renderer.query_triplane(model.decoder, p, codes[0])["color"].cpu().numpy())
    return np.concatenate(out)


for fid in ids:
    t0 = time.time()
    seed = picks[fid]
    body = np.array(Image.open(os.path.join(a.src, f"{fid}_{seed}.png")).convert("RGB"))
    alpha = np.array(rembg.remove(Image.fromarray(body), session=sess))[..., 3]
    comp, eyes, face = composite_face(body, alpha, fid)
    rgba = np.dstack([comp, alpha])
    # TripoSR 입력: 사람을 가운데 정사각형에 RATIO 크기로 (사진 → 입력 좌표 변환을 기억한다)
    ys, xs = np.nonzero(alpha > 0)
    y1, x1 = ys.min(), xs.min()
    hh, ww = ys.max() - y1, xs.max() - x1
    size = max(hh, ww); ph0, pw0 = (size - hh) // 2, (size - ww) // 2
    S = int(size / RATIO); pp = (S - size) // 2
    off = np.array([pw0 + pp - x1, ph0 + pp - y1], np.float32)     # 입력 = 사진 + off
    inp = np.array(resize_foreground(Image.fromarray(rgba), RATIO)).astype(np.float32) / 255
    assert inp.shape[0] == S, (inp.shape, S)
    front = inp[..., :3]
    fa = inp[..., 3]
    grey = front * fa[..., None] + (1 - fa[..., None]) * 0.5
    with torch.no_grad():
        codes = model([Image.fromarray((grey * 255).astype(np.uint8))], device="cuda")
    mesh = model.extract_mesh(codes, False, resolution=256)[0]
    mesh = trimesh.Trimesh(mesh.vertices, np.asarray(mesh.faces)[:, ::-1], process=True)   # PyMCubes 는 면이 안쪽을 본다
    mesh = max(mesh.split(only_watertight=False), key=lambda m: len(m.faces))      # 떠다니는 조각 버림
    Vt, Ft = fast_simplification.simplify(np.asarray(mesh.vertices, np.float32), np.asarray(mesh.faces, np.int32),
                                          target_reduction=max(0.0, 1 - a.faces / len(mesh.faces)))
    mesh = trimesh.Trimesh(Vt, Ft, process=True)
    # TripoSR 표면은 우둘투둘하고 코·입가가 접혀 안쪽이 비친다. 부피를 지키는 Taubin 으로 다듬는다.
    trimesh.smoothing.filter_taubin(mesh, lamb=0.5, nu=-0.53, iterations=12)
    Vt, Ft = np.asarray(mesh.vertices, np.float32), np.asarray(mesh.faces, np.int64)
    Nt = np.asarray(mesh.vertex_normals, np.float32)

    # 입력 시점 투영 (TripoSR: 위 +x, 사진 오른쪽 +y, 카메라 쪽 +z). 키가 맞도록 초점 거리를 맞춘다.
    def proj(P):
        d = CAM_D - P[:, 2]
        return np.stack([P[:, 1] / d, -P[:, 0] / d], 1)
    q = proj(Vt)
    ays = np.nonzero(fa > 0.5)[0]
    f = (ays.max() - ays.min()) / (q[:, 1].max() - q[:, 1].min())
    cx = S / 2; cy = ays.min() - f * q[:, 1].min()
    to_img = lambda P: proj(P) * f + np.array([cx, cy])

    # 앞에서 본 깊이·위치 지도 (가려진 곳에는 사진을 입히지 않는다, 점 자리는 이 표면에서 찾는다)
    Rs = 2  # 입력의 절반 해상도로 그린다
    P2 = to_img(Vt) / Rs
    posmap = raster(P2, Ft, S // Rs, S // Rs, Vt, zkey=Vt[:, 2])

    # 텍스처: xatlas 로 펴고, 텍셀마다 3D 위치·법선을 구한다
    top_x, low_x = Vt[:, 0].max(), Vt[:, 0].min(); hgt = top_x - low_x
    hcen = np.array([top_x - 0.07 * hgt, np.median(Vt[Vt[:, 0] > top_x - 0.12 * hgt, 1]), np.median(Vt[Vt[:, 0] > top_x - 0.12 * hgt, 2])])
    hgrow = 1 + 2.0 * np.clip((Vt[:, 0] - (top_x - 0.16 * hgt)) / (0.03 * hgt), 0, 1)[:, None]   # 머리는 3배
    vmap, ind, uvs = xatlas.parametrize((hcen + (Vt - hcen) * hgrow).astype(np.float32), Ft)
    T = a.tex
    attrs = np.hstack([Vt[vmap], Nt[vmap]])
    tb = raster(uvs * T, ind, T, T, attrs)
    valid = ~np.isnan(tb[..., 0])
    P = tb[valid][:, :3]; N = tb[valid][:, 3:]
    N /= np.linalg.norm(N, axis=1, keepdims=True) + 1e-9
    col_tsr = tsr_color(codes, P)
    uv = to_img(P)
    ui = np.clip((uv[:, 0] / Rs).astype(int), 0, S // Rs - 1); vi = np.clip((uv[:, 1] / Rs).astype(int), 0, S // Rs - 1)
    seen = posmap[vi, ui, 2]
    # 얼굴은 코·턱이 볼을 살짝 가려도 사진을 입힌다 (가림 판정이 얼굴에 검은 얼룩을 만든다). 몸은 팔이 몸통을 가리므로 엄격하게.
    in_head = np.clip((P[:, 0] - (top_x - 0.17 * hgt)) / (0.02 * hgt), 0, 1)
    vis = ~np.isnan(seen) & (P[:, 2] > seen - (0.012 + 0.06 * in_head))
    cam = np.array([0, 0, CAM_D]) - P
    facing = (N * cam).sum(1) / np.linalg.norm(cam, axis=1)
    lo_f = 0.15 - 0.1 * in_head
    w = vis * np.clip((facing - lo_f) / 0.35, 0, 1)
    uix = np.clip(uv[:, 0], 0, S - 1.001); vix = np.clip(uv[:, 1], 0, S - 1.001)
    col_front = bilinear(front, uix, vix)
    if face is not None:
        port_adj, M, pm = face
        bp = np.stack([uix, vix], 1) - off                         # 입력 → 전신 사진 좌표
        A, t = M[:, :2], M[:, 2]
        pp = (bp - t) @ np.linalg.inv(A).T                         # 전신 → 신분증 사진 좌표
        fw_ = bilinear(pm[..., None], pp[:, 0] + 0.5, pp[:, 1] + 0.5)[:, 0]
        inside_p = (pp[:, 0] > 0) & (pp[:, 1] > 0) & (pp[:, 0] < pm.shape[1] - 1) & (pp[:, 1] < pm.shape[0] - 1)
        fw_ = np.where(inside_p, fw_, 0)[:, None]
        col_front = col_front * (1 - fw_) + bilinear(port_adj, pp[:, 0] + 0.5, pp[:, 1] + 0.5) * fw_
    a_front = bilinear(fa[..., None], uix, vix)[:, 0]
    w *= np.clip((a_front - 0.5) * 4, 0, 1)
    # TripoSR 색을 사진 색에 맞춘다 (앞면이 잘 보이는 곳 기준으로 채널별 비율)
    good = w > 0.8
    if good.sum() > 100:
        gain = np.clip(col_front[good].mean(0) / (col_tsr[good].mean(0) + 1e-4), 0.6, 1.6)
        col_tsr = np.clip(col_tsr * gain, 0, 1)
    # 뒤·옆: TripoSR 색은 흐리고 탁하다. 앞 사진을 같은 자리로 꿰뚫어 비춘 색(흐리게)을 주로 쓴다 (옷은 앞뒤 색이 같다).
    # 머리 뒤는 얼굴이 비치면 안 되므로 머리카락 색 (사진에서 정수리 쪽 머리 색).
    # 옆면은 실루엣 바깥으로 비치므로 사진 색을 실루엣 밖으로 넓혀 둔다 (1/4 해상도에서 가장자리 색을 밀어낸다)
    q4 = S // 4
    small = cv2.resize(front.astype(np.float32), (q4, q4), interpolation=cv2.INTER_AREA)
    sm_a = cv2.resize(fa.astype(np.float32), (q4, q4), interpolation=cv2.INTER_AREA)
    inside = sm_a > 0.9
    small = dilate(small * inside[..., None], inside, q4 // 6)
    small = cv2.GaussianBlur(small, (0, 0), 0.006 * q4)
    ext = cv2.resize(small, (S, S), interpolation=cv2.INTER_LINEAR)
    col_thru = bilinear(ext, uix, vix)
    back = 0.85 * col_thru + 0.15 * col_tsr
    if eyes is not None:
        ey = int(np.mean([e[1] for e in eyes]) + off[1]); ex = int(np.mean([e[0] for e in eyes]) + off[0])
        rows = np.nonzero(fa[:, ex] > 0.5)[0]; ht = rows.min()
        band = slice(ht, ht + max(int((ey - ht) * 0.55), 2))
        hpx = front[band][fa[band] > 0.5]
        hair = np.median(hpx, 0) if len(hpx) > 20 else np.median(col_tsr[P[:, 0] > top_x - 0.03 * hgt], 0)
    else:
        hair = np.median(col_tsr[P[:, 0] > top_x - 0.03 * hgt], 0)
    neck_x = top_x - 0.15 * hgt   # 턱 높이 어림
    hw = np.clip((P[:, 0] - neck_x) / (0.03 * hgt), 0, 1)[:, None]
    back = hw * (0.75 * hair + 0.25 * col_tsr) + (1 - hw) * back
    col = w[:, None] * col_front + (1 - w[:, None]) * back
    tex = np.zeros((T, T, 3), np.float32); tex[valid] = col
    tex = dilate(tex, valid, 6)

    # Unity 좌표: x = 손님 오른쪽 (= -사진 오른쪽), y = 위, z = 앞. 발을 0 에, 키를 H 에.
    H = height_of(desc[fid])
    to_u = lambda P: np.stack([-P[:, 1], P[:, 0], P[:, 2]], 1)
    Vu = to_u(Vt)
    lo = Vu[:, 1].min(); s = H / (Vu[:, 1].max() - lo)
    feet = Vu[Vu[:, 1] < lo + 0.08 / s]
    base = np.array([np.median(Vu[:, 0]), lo, np.median(feet[:, 2])])
    U = lambda P: (to_u(P) - base) * s
    Vu = U(Vt); Nu = to_u(Nt)

    # 뼈
    J, bi, bw, info = rig(Vu, H)

    # 점·흉터 자리: 사진 좌표 → 입력 좌표 → 앞 표면 → Unity
    spots = {}
    if eyes is not None:
        for name, p in mark_pixels(eyes).items():
            ip = (p + off) / Rs
            xi, yi = int(round(ip[0])), int(round(ip[1]))
            win = posmap[max(yi - 1, 0):yi + 2, max(xi - 1, 0):xi + 2].reshape(-1, 3)
            win = win[~np.isnan(win[:, 0])]
            if len(win): spots[name] = U(win.mean(0, keepdims=True))[0]

    # 메시 (xatlas 가 솔기에서 정점을 나눴다)
    Vo, No, UVo = Vu[vmap], Nu[vmap], uvs
    BI, BW = bi[vmap], bw[vmap]
    out_path = os.path.join(out_dir, fid + ".bytes")
    with open(out_path, "wb") as fo:
        fo.write(b"CHR1")
        fo.write(struct.pack("<iiii", len(Vo), len(ind), len(BONES), len(spots)))
        fo.write(Vo.astype("<f4").tobytes()); fo.write(No.astype("<f4").tobytes()); fo.write(UVo.astype("<f4").tobytes())
        fo.write(BI.astype(np.uint8).tobytes()); fo.write(BW.astype("<f4").tobytes())
        fo.write(ind.astype("<i4").tobytes())
        for b in BONES:
            nb = b.encode(); fo.write(struct.pack("<B", len(nb)) + nb + struct.pack("<i3f", PARENT[b], *J[b]))
        for k, p in spots.items():
            nb = k.encode(); fo.write(struct.pack("<B", len(nb)) + nb + struct.pack("<3f", *p))
    Image.fromarray((np.clip(tex, 0, 1) * 255).astype(np.uint8)).transpose(Image.FLIP_TOP_BOTTOM).save(
        os.path.join(out_dir, fid + "_tex.jpg"), quality=90)
    if a.debug:
        Image.fromarray(comp).save(os.path.join(a.debug, fid + "_comp.jpg"), quality=90)
        trimesh.Trimesh(Vo * [-1, 1, 1], ind[:, ::-1], process=False).export(os.path.join(a.debug, fid + ".obj"))
    print(f"{fid}: verts {len(Vo)} tris {len(ind)} H {H} eyes {'ok' if eyes else 'none'} spots {len(spots)} "
          f"arms {info} {time.time() - t0:.1f}s", flush=True)
