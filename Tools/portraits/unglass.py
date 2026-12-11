# 사진에 그려진 안경테를 텍스처에서 지운다 (그 자리는 RealVisXL 로 맨 살을 다시 그린다). 게임이 3D 안경테를 씌우게 하려고.
#   그려진 테는 얼굴 면에 붙어 있어 옆에서 보면 뺨에 인쇄한 것처럼 납작하다 (12-11 f_20 "종이를 접은 것 같다").
#   지운 얼굴은 CharacterModels.GlassesErased 에 넣어야 3D 테가 씌워진다. 지운 뒤에는 maps.py(사진 주름 노멀), lidtex.py(감은 눈) 를 다시.
#   python unglass.py <Characters 폴더> <id> [-n|-m]   -n: 텍스처는 그대로, unglass_prev/<id>.jpg 에 정면 전·후만. -m: 지울 곳만
#   한 번만 (두 번 돌리면 지운 자리를 또 다시 그린다).
#   얇은 금속테(f_20): 렌즈 둘레를 각도마다 따라가 찾는다. 두꺼운 검은 뿔테(f_34): 테가 둘레보다 훨씬 어두운 한 덩어리라
#   어두운 곳을 그대로 쓰고, 렌즈를 통해 찍혀 밝기가 다른 렌즈 안은 바깥에 이어지게 맞춘다 (lens_tone). 다리는 검은 머리에 묻혀 옆 그림은 건너뛴다.
#   위만 검은 반테(점장): 아래는 가는 금속테라 가는 테 길로 찾고, 렌즈 안 밝기를 맞추고(LENS_TONE), 머리카락 덮개 위 다리는 살결 없이
#   둘레 색으로만 메우고, 옆 그림은 경첩에서 시작하고 그래도 남는 관자놀이 띠는 아래 살결을 비춰, 옆머리 속 경첩 빛 점은 머리색으로 메운다(HINGE_SIDE). 시드는 SEED. 앞에서 비스듬히 보인 관자놀이는 텍스처 칸 사이를 메운다.
import os, sys
import numpy as np, cv2
from PIL import Image
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import npr
from chr_io import Chr

PXM = 8.0                 # 정면 그림: 1mm 당 화소
DARK, BRIGHT = .10, .09   # 테로 보는 밝기 차 (둘레보다 어두운 검은 테, 밝은 은빛 테)
BAND = 1.5                # 찾은 렌즈 테 둘레에서 이만큼(mm) 안팎을 지운다
DK = .16                  # 두꺼운 검은 테: 이보다 어두운 곳
THICK = 300.              # 1mm 보다 굵은 어두운 테 넓이(mm2)가 이보다 크면 두꺼운 테로 본다 (f_20 183, f_34 654)
SD = "D:/sdgen/RealVisXL"
PROMPT = "close-up photo of the bare face of an older Korean man, eyes, eyebrows, cheeks and nose bridge, natural skin texture, sun-tanned wrinkled skin"
PROMPT2 = "photorealistic skin, pores, soft studio light, sharp focus"
NEG = "glasses, eyeglasses, spectacles, frame, rim, lines, metal, reflection, sunglasses"
NEG2 = "blurry, smooth plastic skin, painting, cartoon, makeup, tattoo, scar"
SIDE = "close-up photo of the side of an older Korean man's head, temple, short grey hair, ear, sun-tanned skin"
HINGE_SIDE = {"manager"}  # 다리가 경첩 뒤로 바로 검은 옆머리에 묻힌다: 옆 그림은 경첩에서 (눈 쪽 10mm 까지) 시작하고 세기 .7 로 (다리 끝은 머리카락 속)
SEED = {"manager": 11}    # RealVisXL 시드 (점장: 7 은 경첩 자리에 검은·파란 점을 그렸다. 3·5·13·17·21 도 경첩이나 눈 밑 줄)
LENS_TONE = {"manager"}   # 가는 테지만 렌즈 안이 렌즈 빛으로 뿌옇게 밝다: 렌즈 안 밝기를 바깥에 맞춘다 (안 하면 지운 테 자리에 밝은 테 자국)
PROMPTS = {"manager": ("close-up photo of the bare face of a Korean man in his fifties, eyes, eyebrows, cheeks and nose bridge, natural skin texture",
                       # 옆: "black hair" 를 넣으면 다리 자리를 검은 머리 띠로 다시 그린다
                       "close-up photo of the bare temple skin between the eye and the ear of a Korean man in his fifties, smooth natural skin texture, hairline above"),
           "f_34": ("close-up photo of the bare face of a Korean man in his forties, eyes, eyebrows, cheeks and nose bridge, natural skin texture",
                    "close-up photo of the side of a Korean man's head, temple, short black hair, ear, natural skin texture")}
ell = lambda r: cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (int(r * PXM) * 2 + 1,) * 2)


def hair_cover(path, nv):
    """정점마다 머리카락인 정도 (heads.py 의 HAIR 덮개, 없으면 0)"""
    import struct
    raw = open(path, "rb").read(); _, _, nb, ns = struct.unpack_from("<iiii", raw, 4)
    o = 20 + nv * (12 + 12 + 8 + 4 + 16) + struct.unpack_from("<i", raw, 8)[0] * 12
    for _ in range(nb): o += 1 + raw[o] + 16
    for _ in range(ns): o += 1 + raw[o] + 12
    if raw[o:o + 4] != b"HAIR": return np.zeros(nv)
    return np.frombuffer(raw[o + 16:o + 16 + nv], np.uint8) / 255.


def view(c, tex, cen, W, H, side=0):
    """텍스처 그대로(빛 없이) 찍은 그림, 화소마다 UV·3D 자리·머리카락 정도, 메시가 덮인 곳.
    side 0: 앞에서 (화면 오른쪽 = 손님 왼쪽). side ±1: 손님의 ±x 옆에서 (얼굴 앞이 화면 왼쪽, 뒤통수가 오른쪽)"""
    P = c.P - np.array(cen)
    if side == 0: u, d = -P[:, 0], P[:, 2]
    else: u, d = -P[:, 2], P[:, 0] * side
    XY = np.stack([W / 2 + u * 1000 * PXM, H / 2 - P[:, 1] * 1000 * PXM], 1)
    o = npr.raster(XY, d, c.F, np.hstack([c.UV, c.P, c.hair[:, None]]), W, H)
    m = ~np.isnan(o[..., 0]); th, tw = tex.shape[:2]
    im = np.full((H, W, 3), .8, np.float32)
    im[m] = tex[np.clip(((1 - o[m][:, 1]) * th).astype(int), 0, th - 1), np.clip((o[m][:, 0] * tw).astype(int), 0, tw - 1)]
    return im, o, m, XY


def lines(im, m):
    """테처럼 가는 선: 둘레보다 어둡거나(검은 테) 밝은(은빛 반사) 곳의 세기"""
    lum = im @ np.array([.3, .59, .11], np.float32); k = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (31, 31))
    bh = cv2.morphologyEx(lum, cv2.MORPH_BLACKHAT, k); tp = cv2.morphologyEx(lum, cv2.MORPH_TOPHAT, k)
    return cv2.GaussianBlur((bh + tp) * m, (0, 0), 2), bh * m, tp * m


def trace_ring(S, c0, r0=14., r1=36., NB=144, NR=89, lam=.004):
    """렌즈 가운데 c0 에서 각도마다 테까지 거리를 고른다: 선 세기가 큰 곳, 옆 각도와 거리가 갑자기 바뀌지 않게 (닫힌 고리 DP)"""
    from scipy.ndimage import map_coordinates
    ang = (np.arange(NB) + .5) / NB * 2 * np.pi - np.pi; rr = np.linspace(r0, r1, NR) * PXM
    xs = c0[0] + np.cos(ang)[:, None] * rr[None]; ys = c0[1] + np.sin(ang)[:, None] * rr[None]
    V = map_coordinates(S, [ys.ravel(), xs.ravel()], order=1, mode="constant").reshape(NB, NR)
    V = V / (np.percentile(V, 99) + 1e-6)
    jump = lam * np.abs(np.arange(NR)[:, None] - np.arange(NR)[None]) ** 1.5
    best = None
    for start in range(0, NR, 4):                                   # 고리가 닫히게: 처음 거리를 정하고 마지막이 그 거리로 돌아오게
        cost = np.full(NR, 1e9); cost[start] = -V[0, start]; back = []
        for i in range(1, NB):
            t = cost[None, :] + jump; j = t.argmin(1); cost = t[np.arange(NR), j] - V[i]; back.append(j)
        total = cost + jump[:, start]; e = int(total.argmin())
        if best is None or total[e] < best[0]:
            path = [e]
            for j in reversed(back): path.append(int(j[path[-1]]))
            best = (total[e], path[::-1])
    R = rr[np.array(best[1])]
    c1 = np.array([(c0[0] + np.cos(ang) * R).mean(), (c0[1] + np.sin(ang) * R).mean()])
    return c1, R


def ring_dist(c0, R, xx, yy):
    NB = len(R); a = np.arctan2(yy - c0[1], xx - c0[0]); r = np.hypot(xx - c0[0], yy - c0[1])
    f = (a + np.pi) / (2 * np.pi) * NB - .5; i0 = np.floor(f).astype(int) % NB; t = f - np.floor(f)
    return r - (R[i0] * (1 - t) + R[(i0 + 1) % NB] * t)


def straight(S, m, start, side, reach=36., spread=35.):
    """경첩에서 옆으로 뻗은 곧은 다리: 각도·시작 높이를 바꿔 가며 선 세기 평균이 가장 큰 직선 (얼굴 밖에서 멈춘다)"""
    best = (-1, None)
    for a in np.radians(np.arange(-spread, spread + .1, 1.5)):
        for dy in np.arange(-3, 3.1, .5) * PXM:
            pts = []
            for t in np.arange(0, reach * PXM, 2):
                x = int(start[0] + side * np.cos(a) * t); y = int(start[1] + dy - np.sin(a) * t)
                if not (0 <= x < S.shape[1] and 0 <= y < S.shape[0]) or not m[y, x]: break
                pts.append((x, y))
            if len(pts) < 8 * PXM / 2: continue
            v = np.mean([S[y, x] for x, y in pts[:int(18 * PXM / 2)]])
            if v > best[0]: best = (v, pts)
    return best[1] or []


def bridge(S, a, b, up=5.):
    """두 렌즈 안쪽 끝 사이 코걸이: 열마다 위아래로 조금씩만 옮기며 선 세기가 큰 길"""
    x0, x1 = sorted([int(a[0]), int(b[0])]); y0 = int((a[1] + b[1]) / 2); ys = np.arange(int(y0 - up * PXM), int(y0 + up * PXM))
    V = np.stack([S[ys, x] / (S[ys, x].max() + 1e-6) for x in range(x0, x1)]); cost = -V[0]; back = []
    for i in range(1, len(V)):
        t = np.stack([np.roll(cost, 1), cost, np.roll(cost, -1)]) + np.array([[.15], [0], [.15]]); t[0, 0] = t[2, -1] = 1e9; j = t.argmin(0)
        cost = t[j, np.arange(len(ys))] - V[i]; back.append(j)
    k = int(cost.argmin()); path = [k]
    for j in reversed(back): k = k + (j[k] - 1); path.append(k)
    return [(x0 + i, ys[k]) for i, k in enumerate(path[::-1])]


def thick_frame(im, m, hair, rings, tp, W, H):
    """두꺼운 검은 테: 렌즈 고리 둘레 3mm 안에 대부분 들어오는 어두운 덩어리들 (눈·눈썹·머리카락은 떨어진 덩어리라 빠진다).
    테 안의 은빛 리벳은 작은 구멍이라 메우고, 테에 붙은 은빛 경첩 끝·테 안쪽에 비친 렌즈 가장자리도 지운다.
    (지울 곳, 다리 시작, 렌즈 안) 을 돌려준다. 얇은 테면 None"""
    from scipy.ndimage import map_coordinates
    lum = im @ np.array([.3, .59, .11], np.float32); yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    dark = ((lum < DK) & m & (hair < .3)).astype(np.uint8)
    n, lab, st, _ = cv2.connectedComponentsWithStats(dark, 8)
    near = np.zeros((H, W), bool)
    for c0, R in rings: near |= np.abs(ring_dist(c0, R, xx, yy)) < 3 * PXM
    frac = np.bincount(lab[near], minlength=n) / np.maximum(st[:, cv2.CC_STAT_AREA], 1)
    frame = np.isin(lab, [i for i in range(1, n) if frac[i] > .3 and st[i, cv2.CC_STAT_AREA] > 4 * PXM * PXM])
    # 고리 위 4mm·아래 3mm 안, 고리 바깥 끝에서 옆으로 12mm 안만. 점장(위만 검은 반테)은 테 끝이 머리카락 덮개 밖의 검은 옆머리에
    # 닿아 덩어리가 관자놀이 위로 뻗어 두꺼운 테로 잘못 보았다. 자르면 가는 테 길로 간다
    top = min(c0[1] - R.max() for c0, R in rings); bot = max(c0[1] + R.max() for c0, R in rings)
    ring_x = [c0[0] + np.cos(np.linspace(-np.pi, np.pi, len(R), endpoint=False) + np.pi / len(R)) * R for c0, R in rings]
    xl, xr = min(r.min() for r in ring_x), max(r.max() for r in ring_x)
    frame &= (yy > top - 4 * PXM) & (yy < bot + 3 * PXM) & (xx > xl - 12 * PXM) & (xx < xr + 12 * PXM)
    if cv2.morphologyEx(frame.astype(np.uint8), cv2.MORPH_OPEN, ell(1.)).sum() / PXM ** 2 < THICK: return None
    n2, lab2, st2, _ = cv2.connectedComponentsWithStats((~frame).astype(np.uint8), 4)
    frame |= np.isin(lab2, [i for i in range(1, n2) if st2[i, cv2.CC_STAT_AREA] < 30 * PXM * PXM])
    mask = cv2.dilate(frame.astype(np.uint8), ell(.7)).astype(bool)
    mask |= cv2.dilate((cv2.dilate(frame.astype(np.uint8), ell(2.)).astype(bool) & (tp > BRIGHT) & (hair < .3)).astype(np.uint8), ell(.4)).astype(bool)
    # 테 안쪽 4mm 까지 렌즈 가장자리에 비친 선 (밝거나 어두운): 각도마다 테 안쪽 끝에서 안으로
    _, bh, _ = lines(im, m); bhs = cv2.GaussianBlur(bh, (0, 0), 1.5); tps = cv2.GaussianBlur(tp, (0, 0), 1.5)
    for c0, R in rings:
        NB = len(R); ang = (np.arange(NB) + .5) / NB * 2 * np.pi - np.pi; rr = np.arange(8, 40, .25) * PXM
        F = map_coordinates(frame.astype(np.float32), [c0[1] + np.sin(ang)[:, None] * rr, c0[0] + np.cos(ang)[:, None] * rr], order=0) > .5
        Rin = np.where(F.any(1), rr[F.argmax(1)], R); dr = np.arange(-4, -.49, .25) * PXM; q = Rin[:, None] + dr[None]
        pts = [c0[1] + np.sin(ang)[:, None] * q, c0[0] + np.cos(ang)[:, None] * q]
        for img, th in ((tps, BRIGHT), (bhs, DARK)):
            V = map_coordinates(img, pts, order=1); k = V.argmax(1); R2 = np.where(V.max(1) > th, Rin + dr[k], np.nan)
            mask |= np.abs(np.nan_to_num(ring_dist(c0, R2, xx, yy), nan=1e9)) < .9 * PXM   # 없는 각도는 NaN (보간하면 렌즈 안으로 방사선이 생긴다)
    ends = []
    for side in (1, -1):                                               # 다리 시작: 테에서 가장 바깥 끝
        ys, xs = np.nonzero(frame & (side * (xx - W / 2) > 0)); i = np.argmax(side * xs); ends.append((side, (xs[i], ys[i])))
    # 테 끝에 붙은 은빛 경첩 조각: 둘레 피부보다 빛깔이 옅은 회색 (테 끝 7mm 안, 테에 닿은 덩어리만)
    ch = (im.max(-1) - im.min(-1)) / (im.max(-1) + 1e-3)
    zone = np.zeros((H, W), np.uint8)
    for _, (x, y) in ends: cv2.circle(zone, (int(x), int(y)), int(7 * PXM), 1, -1)
    grey = (zone > 0) & (ch < .24) & (lum > DK) & (hair < .3) & m
    n3, lab3, _, _ = cv2.connectedComponentsWithStats(grey.astype(np.uint8), 8)
    touch = np.unique(lab3[cv2.dilate(frame.astype(np.uint8), ell(1.)).astype(bool) & grey])
    mask |= cv2.dilate(np.isin(lab3, touch[touch > 0]).astype(np.uint8), ell(.5)).astype(bool)
    mask &= m
    n4, lab4, st4, _ = cv2.connectedComponentsWithStats((~mask & m).astype(np.uint8), 4)
    lens = np.isin(lab4, [i for i in range(1, n4) if 300 * PXM ** 2 < st4[i, cv2.CC_STAT_AREA] < 4000 * PXM ** 2])
    # 굵은 테가 아래 뺨에 드리운 그늘: 테 밑 2mm (렌즈 안은 빼고)
    k = int(2 * PXM); mask |= cv2.dilate(mask.astype(np.uint8), np.ones((k, 1), np.uint8), anchor=(0, k - 1)).astype(bool) & ~lens & m
    return mask, ends, lens


def lens_tone(im, mask, lens, m, hair, f=4):
    """렌즈를 통해 찍힌 피부는 반사·굴절로 바깥과 밝기·빛깔이 다르다 (f_34: 아래쪽은 바깥이 20~30% 어둡다). 테를 지우면 렌즈 자리가
    네모난 판으로 남으므로, 렌즈 안의 결(기울기)은 그대로 두고 테 바깥 둘레 값에 이어지게 낮은 해상도(1/f)에서 포아송으로 풀어
    렌즈 안에 더할 부드러운 판을 구한다. 테 자리는 기울기 0 (매끈하게 잇는다), 바깥 둘레의 눈썹·머리카락처럼 어두운 곳은 빼고 번진 값"""
    from scipy.sparse import coo_matrix
    from scipy.sparse.linalg import spsolve
    H, W = mask.shape; h, w = H // f, W // f
    sm_ = cv2.resize(im, (w, h), interpolation=cv2.INTER_AREA); ls = cv2.resize(lens.astype(np.uint8), (w, h), interpolation=cv2.INTER_NEAREST) > 0
    R = cv2.dilate((ls | (cv2.resize(mask.astype(np.uint8), (w, h), interpolation=cv2.INTER_NEAREST) > 0)).astype(np.uint8), np.ones((3, 3), np.uint8)) > 0
    R &= cv2.erode(cv2.resize(m.astype(np.uint8), (w, h), interpolation=cv2.INTER_NEAREST), np.ones((3, 3), np.uint8)) > 0
    lum = sm_ @ np.array([.3, .59, .11], np.float32)
    ok = (~R & (lum > .3) & (cv2.resize(hair, (w, h)) < .3)).astype(np.float32)
    k = (0, 0); sg = 1.5 * PXM / f
    bnd = cv2.GaussianBlur(sm_ * ok[..., None], k, sg) / (cv2.GaussianBlur(ok, k, sg)[..., None] + 1e-6)
    ids = -np.ones((h, w), int); ys, xs = np.nonzero(R); ids[ys, xs] = np.arange(len(ys)); N = len(ys)
    rows, cols, vals = [], [], []; b = np.zeros((N, 3))
    for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0)):
        qy, qx = np.clip(ys + dy, 0, h - 1), np.clip(xs + dx, 0, w - 1); inR = R[qy, qx]
        g = np.where((ls[ys, xs] & ls[qy, qx])[:, None], sm_[ys, xs] - sm_[qy, qx], 0)
        rows += [np.arange(N), np.arange(N)[inR]]; cols += [np.arange(N), ids[qy, qx][inR]]; vals += [np.ones(N), -np.ones(inR.sum())]
        b += g + np.where(inR[:, None], 0, bnd[qy, qx])
    A = coo_matrix((np.concatenate(vals), (np.concatenate(rows), np.concatenate(cols))), shape=(N, N)).tocsr()
    d = np.zeros((h, w, 3), np.float32)
    for ch in range(3): d[ys, xs, ch] = spsolve(A, b[:, ch]) - sm_[ys, xs, ch]
    d *= ls[..., None]                                                       # 렌즈 안의 판만 (테 자리는 어차피 다시 그린다)
    d = cv2.resize(d, (W, H), interpolation=cv2.INTER_LINEAR)
    return np.clip(im + d * lens[..., None], 0, 1)


def find_frame(im, m, hair, eyes, W, H, X, Y, tone=False, fid_hinge=False):
    """(지울 곳, 옆 그림을 시작할 곳, 렌즈 안, 둘레 색으로만 메울 곳, 두꺼운 테인가). tone: 가는 테도 렌즈 안 밝기를 바깥에 맞춘다.
    fid_hinge: 옆 그림을 다리 끝 대신 경첩에서 시작한다 (다리가 바로 검은 옆머리에 묻히면 다리 끝은 머리카락 속이다)"""
    S, bh, tp = lines(im, m)
    dark = (bh > DARK) & m; arm = np.zeros((H, W), np.uint8)
    n, lab, st, _ = cv2.connectedComponentsWithStats(dark.astype(np.uint8), 8)
    frame = lab == (np.argmax(st[1:, cv2.CC_STAT_AREA]) + 1)          # 두 렌즈가 코걸이로 이어진 가장 큰 덩어리 (코걸이·코받침)
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32); band = np.zeros((H, W), np.uint8); rings = []; inner = []; ends = []
    for e in eyes:
        c0 = np.array([X(e[0]), Y(e[1]) + 5 * PXM])                     # 렌즈 가운데는 눈보다 조금 아래
        for _ in range(2): c0, R = trace_ring(S, c0)
        rings.append((c0, R))
    thick = thick_frame(im, m, hair, rings, tp, W, H)
    if thick is not None: return thick + (None, True)
    for c0, R in rings:
        band |= (np.abs(ring_dist(c0, R, xx, yy)) < BAND * PXM).astype(np.uint8)
        # 다리: 테의 바깥 위 끝(경첩)에서 옆으로
        side = int(np.sign(c0[0] - W / 2)); NB = len(R); ang = (np.arange(NB) + .5) / NB * 2 * np.pi - np.pi
        px = c0[0] + np.cos(ang) * R; py = c0[1] + np.sin(ang) * R; up = py < c0[1] - R.min() * .2
        i = np.argmax(px * side * up - 1e9 * (~up)); hinge = (px[i], py[i])
        path = straight(S, m, hinge, side)
        for p in path: cv2.circle(arm, (int(p[0]), int(p[1])), int(1.4 * PXM), 1, -1)
        ends.append((side, hinge if fid_hinge else path[-1] if path else hinge))
        j = np.argmax(-px * side * up - 1e9 * (~up)); inner.append((px[j], py[j]))
    for p in bridge(S, *inner): cv2.circle(band, (int(p[0]), int(p[1])), int(1.4 * PXM), 1, -1)
    near = cv2.dilate(band | arm, ell(3)).astype(bool)
    mask = band.astype(bool) | arm.astype(bool) | (cv2.dilate(frame.astype(np.uint8), ell(.4)).astype(bool) & near)
    # 테 바로 안쪽에 비껴 남은 은빛 반사: 각도마다 테 안쪽 4mm 까지에서 가장 밝은 선이 뚜렷하면 그 둘레도 지운다
    from scipy.ndimage import map_coordinates
    tps = cv2.GaussianBlur(tp, (0, 0), 1.5)
    for c0, R in rings:
        NB = len(R); ang = (np.arange(NB) + .5) / NB * 2 * np.pi - np.pi; dr = np.arange(-4, 1.01, .25) * PXM
        rr = R[:, None] + dr[None]; V = map_coordinates(tps, [c0[1] + np.sin(ang)[:, None] * rr, c0[0] + np.cos(ang)[:, None] * rr], order=1)
        k = V.argmax(1); R2 = np.where(V.max(1) > BRIGHT, R + dr[k], np.nan)
        d = np.nan_to_num(ring_dist(c0, R2, xx, yy), nan=1e9)          # 없는 각도는 NaN (보간하면 렌즈 안으로 방사선이 생긴다)
        mask |= np.abs(d) < .9 * PXM
    # 다리 둘레의 굵은 경첩 덩어리 (black-hat 창보다 커서 어두운 정도로 본다)
    lum = im @ np.array([.3, .59, .11], np.float32)
    mask |= cv2.dilate(((lum < .22) & cv2.dilate(arm, ell(3)).astype(bool)).astype(np.uint8), ell(.6)).astype(bool)
    # 둘레 색으로만 메울 곳: 렌즈 고리에서 10mm 넘게 떨어진 다리 가운데 머리카락 덮개(2mm 둘레까지) 위 (점장: 다리가 경첩 뒤로 바로 옆머리에 묻힌다)
    rd = np.min([ring_dist(c0, R, xx, yy) for c0, R in rings], axis=0); mask &= m
    hb = cv2.dilate((hair > .3).astype(np.uint8), ell(2.)).astype(bool)
    lens = (rd < 0) & ~mask & m if tone else None                          # 렌즈 안 (렌즈 빛이 낀 피부의 밝기를 바깥에 맞춘다)
    return mask, ends, lens, mask & (rd > 10 * PXM) & hb, False


def paint(im, mask, seed=7, strength=.55, prompt=PROMPT, keep=None, m=None):
    """mask 자리를 다시 그린다 (밖은 그대로). 먼저 둘레 색으로 메워 테 모양을 없앤 뒤(Telea), 그 위에 RealVisXL 로 살결을 입힌다.
    처음부터 RealVisXL 에 맡기면 둘레의 렌즈 빛·자국을 보고 투명한 테를 다시 그린다."""
    import torch
    from diffusers import StableDiffusionXLInpaintPipeline, DPMSolverMultistepScheduler
    hole = mask.copy()
    if m is not None: hole |= ~m & cv2.dilate(mask.astype(np.uint8), ell(5.)).astype(bool)   # 머리 윤곽 밖 배경 회색이 메운 색에 섞이지 않게 (관자놀이 흰 얼룩)
    fill = cv2.inpaint((im * 255).astype(np.uint8), hole.astype(np.uint8) * 255, 7, cv2.INPAINT_TELEA).astype(np.float32) / 255
    wide = cv2.dilate(mask.astype(np.uint8), cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (int(2 * PXM) | 1,) * 2))
    ys, xs = np.nonzero(wide); H, W = mask.shape; pad = int(10 * PXM)
    x0, x1, y0, y1 = max(xs.min() - pad, 0), min(xs.max() + pad, W), max(ys.min() - pad, 0), min(ys.max() + pad, H)
    crop = fill[y0:y1, x0:x1]; cm = wide[y0:y1, x0:x1]
    s = 1344 / max(crop.shape[:2]); w8 = int(round(crop.shape[1] * s / 64)) * 64; h8 = int(round(crop.shape[0] * s / 64)) * 64
    img = Image.fromarray((crop * 255).astype(np.uint8)).resize((w8, h8), Image.LANCZOS)
    mk = Image.fromarray(cm * 255).resize((w8, h8), Image.BILINEAR)
    pipe = StableDiffusionXLInpaintPipeline.from_pretrained(SD, dtype=torch.float16, variant="fp16", use_safetensors=True)
    pipe.scheduler = DPMSolverMultistepScheduler.from_config(pipe.scheduler.config, use_karras_sigmas=True)
    pipe.enable_model_cpu_offload()
    out = pipe(prompt=prompt, prompt_2=PROMPT2, negative_prompt=NEG, negative_prompt_2=NEG2, image=img, mask_image=mk,
               width=w8, height=h8, strength=strength, num_inference_steps=40, guidance_scale=5.0,
               generator=torch.Generator("cuda").manual_seed(seed)).images[0]
    out = np.asarray(out.resize((x1 - x0, y1 - y0), Image.LANCZOS)).astype(np.float32) / 255
    soft = cv2.GaussianBlur(cm.astype(np.float32), (0, 0), 1.5 * PXM / 2)[..., None]
    res = fill.copy(); res[y0:y1, x0:x1] = crop * (1 - soft) + out * soft
    if keep is not None:                                                    # 검은 머리카락 위: 살결을 그리지 않고 둘레 색으로만 메운다
        k = cv2.GaussianBlur(keep.astype(np.float32), (0, 0), .5 * PXM)[..., None]; res = res * (1 - k) + fill * k
    return res, cv2.GaussianBlur(wide.astype(np.float32), (0, 0), 1.5 * PXM / 2) > .01


def write_back(c, tex, o, m, res, mask):
    """정면 그림에서 다시 그린 자리를 텍스처 칸에 옮긴다 (그 칸에 떨어진 화소들의 평균)"""
    th, tw = tex.shape[:2]; soft = cv2.GaussianBlur(cv2.dilate(mask.astype(np.float32), np.ones((9, 9), np.uint8)), (0, 0), 2)
    sel = m & (soft > .01); uv = o[sel][:, :2]
    ti = np.clip(((1 - uv[:, 1]) * th).astype(int), 0, th - 1); tj = np.clip((uv[:, 0] * tw).astype(int), 0, tw - 1)
    acc = np.zeros((th, tw, 3)); cnt = np.zeros((th, tw)); wa = np.zeros((th, tw))
    np.add.at(acc, (ti, tj), res[sel]); np.add.at(cnt, (ti, tj), 1); np.add.at(wa, (ti, tj), soft[sel])
    hit = cnt > 0; out = tex.copy(); a = (wa[hit] / cnt[hit])[:, None]
    out[hit] = tex[hit] * (1 - a) + (acc[hit] / cnt[hit][:, None]) * a
    cov = np.isnan(npr.raster(np.stack([c.UV[:, 0] * tw, (1 - c.UV[:, 1]) * th], 1), np.zeros(len(c.P)), c.F, np.ones((len(c.P), 1)), tw, th)[..., 0])
    # 비스듬히 보인 면(관자놀이)은 화소 하나가 텍스처 칸 여럿에 걸쳐 칠한 칸 사이가 비어 원래 테가 줄무늬로 남는다:
    # 조각 안에서 다 칠한 칸(그림 쪽 비중 .5 넘게) 3칸 안의 빈 칸은 둘레 칠한 칸의 평균으로
    full = np.zeros((th, tw), np.float32); full[hit] = (a[:, 0] > .5)
    gap = ~cov & ~hit & cv2.dilate(full, np.ones((7, 7), np.uint8)).astype(bool)
    if gap.any():
        num = cv2.GaussianBlur(out * full[..., None], (0, 0), 1.5); den = cv2.GaussianBlur(full, (0, 0), 1.5)[..., None]
        ok = gap & (den[..., 0] > .05); out[ok] = (num / np.maximum(den, 1e-6))[ok]
    # 조각 밖 여백(겹쳐 읽히는 테두리)에도 옆 칸 색을 번지게 한다: 남은 테가 조각 경계에 점선으로 보이지 않게
    near = cv2.dilate(hit.astype(np.uint8), np.ones((9, 9), np.uint8)).astype(bool) & cov
    if near.any():
        from scipy.ndimage import distance_transform_edt
        _, (iy, ix) = distance_transform_edt(~hit, return_indices=True)
        out[near] = out[iy[near], ix[near]]
    return out


def side_arm(S, m, im, start, back=0.):
    """옆에서 본 그림: 관자놀이에서 귀 쪽(화면 오른쪽)으로 머리카락 가장자리를 따라가는 다리. 시작은 앞 그림에서 찾은 다리 끝.
    back: 시작에서 눈 쪽으로도 이만큼(mm) (경첩에서 시작할 때 눈꼬리 쪽에 남은 경첩 조각)"""
    arm = np.zeros(S.shape, np.uint8); path = straight(S, m, start, 1, reach=60., spread=14.)
    if back: path = path + straight(S, m, start, -1, reach=back, spread=14.)
    for p in path: cv2.circle(arm, (int(p[0]), int(p[1])), int(1.6 * PXM), 1, -1)
    lum = im @ np.array([.3, .59, .11], np.float32); near = cv2.dilate(arm, ell(2.5)).astype(bool)
    _, bh, tp = lines(im, m)
    mask = arm.astype(bool) | cv2.dilate((((bh > DARK) | (tp > BRIGHT) | (lum < .22)) & near).astype(np.uint8), ell(.4)).astype(bool)
    return mask & m, path


def temple_band(im, o, m, eye, sc, W, H):
    """옆 그림에서 관자놀이에 남은 다리 띠 (HINGE_SIDE): 눈꼬리 9mm 뒤, 눈 위 22mm~아래 2mm 안의 어두운 곳(머리카락 덮개 밖) 가운데
    세로로 7mm 안 되게 얇은 것(옆머리는 두꺼워 남긴다), 가로 8mm 넘게 이어진 덩어리만. 띠 바로 아래 살결을 위로 거울처럼 비춰 메운다
    (점장: 다리가 덮개 밖 검은 옆머리에 붙어 있어 SD 는 둘레가 어두워 다시 어둡게 그렸다).
    같은 자리 어두운 머리 속에 갇힌 밝은 점(1~30mm², 경첩 금속 빛)은 둘레 머리색으로 메운다"""
    lum = im @ np.array([.3, .59, .11], np.float32); hair = np.nan_to_num(o[..., 5])
    ex = W / 2 - (eye[2] - sc[2]) * 1000 * PXM; ey = H / 2 - (eye[1] - sc[1]) * 1000 * PXM; yy, xx = np.mgrid[0:H, 0:W]
    dark = ((lum < .25) & (hair < .3) & m).astype(np.uint8)
    tall = cv2.morphologyEx(dark, cv2.MORPH_OPEN, np.ones((int(7 * PXM), 1), np.uint8)) > 0
    band = dark.astype(bool) & ~tall & (xx > ex + 9 * PXM) & (yy > ey - 22 * PXM) & (yy < ey + 2 * PXM)
    band = cv2.dilate(band.astype(np.uint8), ell(.5)) > 0
    n, lab, st, _ = cv2.connectedComponentsWithStats(band.astype(np.uint8), 8)
    band = np.isin(lab, [i for i in range(1, n) if st[i, cv2.CC_STAT_WIDTH] > 8 * PXM])
    res = im.copy()
    for x in np.nonzero(band.any(0))[0]:
        ys = np.nonzero(band[:, x])[0]; yb = ys.max() + int(.8 * PXM)
        for y in ys:
            yr = min(2 * yb - y, H - 1)
            if m[yr, x] and not band[yr, x]: res[y, x] = im[yr, x]
    from scipy.ndimage import binary_fill_holes, label
    dk = (lum < .25) & m; lab, n = label(binary_fill_holes(dk | ~m) & ~dk & m); area = np.bincount(lab.ravel()) / PXM ** 2
    zone = (xx > ex + 9 * PXM) & (yy > ey - 22 * PXM) & (yy < ey + 2 * PXM); inz = np.bincount(lab[zone].ravel(), minlength=n + 1)
    hole = np.isin(lab, [i for i in range(1, n + 1) if 1 < area[i] < 30 and inz[i]])
    if hole.any():
        hole = cv2.dilate(hole.astype(np.uint8), ell(.5)) > 0
        res[hole] = cv2.inpaint((np.clip(res, 0, 1) * 255).astype(np.uint8), hole.astype(np.uint8) * 255, 5, cv2.INPAINT_TELEA)[hole].astype(np.float32) / 255
    band = band | hole
    k = cv2.GaussianBlur(band.astype(np.float32), (0, 0), .4 * PXM)[..., None]
    return band, im * (1 - k) + res * k


def main(D, fid, prev):
    c = Chr(f"{D}/{fid}.bytes"); c.hair = hair_cover(f"{D}/{fid}.bytes", len(c.P)); sp = c.spots; eyes = [np.array(sp["eye_left"]), np.array(sp["eye_right"])]; ey = (eyes[0] + eyes[1]) / 2
    path = f"{D}/{fid}_tex.jpg"; tex = np.asarray(Image.open(path).convert("RGB")).astype(np.float32) / 255
    W, H = int(200 * PXM), int(120 * PXM); cen = (ey[0], ey[1] - .005, ey[2])
    X = lambda x: W / 2 - (x - cen[0]) * 1000 * PXM; Y = lambda y: H / 2 - (y - cen[1]) * 1000 * PXM
    im, o, m, _ = view(c, tex, cen, W, H)
    hair = np.nan_to_num(o[..., 5]); pfront, pside = PROMPTS.get(fid, (PROMPT, SIDE))
    mask, ends, lens, keep, thick = find_frame(im, m, hair, eyes, W, H, X, Y, fid in LENS_TONE, fid in HINGE_SIDE)
    vis = (im * 255).astype(np.uint8).copy(); vis[mask] = (vis[mask] * .4 + np.array([255, 0, 0]) * .6).astype(np.uint8)
    os.makedirs("unglass_prev", exist_ok=True)
    if prev == "mask":
        rows = [vis]; out = tex
    else:
        res, changed = paint(lens_tone(im, mask, lens, m, hair) if lens is not None else im, mask, seed=SEED.get(fid, 7), prompt=pfront, keep=keep, m=m)
        if lens is not None: changed |= lens
        rows = [np.vstack([vis, (res * 255).astype(np.uint8)])]
        out = write_back(c, tex, o, m, res, changed)
    # 옆머리로 넘어간 다리: 앞에서 찾은 다리 끝에서 옆 그림으로 이어 찾는다
    for side, (px, py) in ([] if thick else ends):         # 두꺼운 검은 테의 다리는 경첩 바로 뒤로 머리카락에 묻혀 옆 그림은 건너뛴다
        p3 = o[int(py), int(px), 2:5]; cam = -int(np.sign(px - W / 2)); sc = (cen[0], cen[1], cen[2] - .06)
        im2, o2, m2, _ = view(c, out, sc, W, H, cam)
        u = W / 2 - (p3[2] - sc[2]) * 1000 * PXM; v = H / 2 - (p3[1] - sc[1]) * 1000 * PXM
        S2, _, _ = lines(im2, m2); mk2, _ = side_arm(S2, m2, im2, (u, v), 10. if fid in HINGE_SIDE else 0.)
        v2 = (im2 * 255).astype(np.uint8).copy(); v2[mk2] = (v2[mk2] * .4 + np.array([255, 0, 0]) * .6).astype(np.uint8)
        cv2.circle(v2, (int(u), int(v)), 10, (0, 255, 0), 3)
        if prev == "mask": rows.append(v2); continue
        if not mk2.any(): continue
        res2, ch2 = paint(im2, mk2, prompt=pside, strength=.7 if fid in HINGE_SIDE else .55, m=m2 if fid in HINGE_SIDE else None)
        out = write_back(c, out, o2, m2, res2, ch2)
        rows.append(np.vstack([v2, (res2 * 255).astype(np.uint8)]))
    for cam in ((1, -1) if fid in HINGE_SIDE and not thick else ()):    # 옆 그림을 다시 그려도 남는 관자놀이 띠·경첩 빛 점
        sc = (cen[0], cen[1], cen[2] - .06); im2, o2, m2, _ = view(c, out, sc, W, H, cam)
        eye = eyes[0] if np.sign(eyes[0][0] - ey[0]) == cam else eyes[1]; bd, res2 = temple_band(im2, o2, m2, eye, sc, W, H)
        if not bd.any(): continue
        v2 = (im2 * 255).astype(np.uint8).copy(); v2[bd] = (v2[bd] * .4 + np.array([255, 0, 0]) * .6).astype(np.uint8)
        if prev == "mask": rows.append(v2); continue
        out = write_back(c, out, o2, m2, res2, bd); rows.append(np.vstack([v2, (np.clip(res2, 0, 1) * 255).astype(np.uint8)]))
    if prev == "mask":
        Image.fromarray(np.vstack(rows)).resize((W // 2, H * len(rows) // 2)).save(f"unglass_prev/{fid}_mask.jpg", quality=90); return
    if prev:
        Image.fromarray(np.hstack(rows)).resize((W * len(rows) // 2, H)).save(f"unglass_prev/{fid}.jpg", quality=90); return
    Image.fromarray((np.clip(out, 0, 1) * 255 + .5).astype(np.uint8)).save(path, quality=95, subsampling=0)
    print(fid, "thick" if thick else "thin", "frame, erased", int(mask.sum() / PXM / PXM), "mm2 in front")


if __name__ == "__main__":
    a = [x for x in sys.argv[1:] if not x.startswith("-")]
    main(a[0], a[1], "mask" if "-m" in sys.argv else "-n" in sys.argv)
