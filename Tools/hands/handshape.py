# 1인칭 내 손과 팔의 모양 (12-13). 거리장(SDF)으로 손·손목·아래팔·위팔을 한 덩어리로 만들고 삼각형으로 뽑는다.
# 좌표(mm): 손목이 원점, +Y 손끝 쪽, +X 엄지 쪽, +Z 손등 쪽 (오른손). 손가락은 곧게 편 자세로 만들고 게임에서 마디마다 굽힌다.
import numpy as np, numba as nb, time
from skimage.measure import marching_cubes
from scipy.interpolate import PchipInterpolator
import fast_simplification

def unit(v): v = np.asarray(v, float); return v / np.linalg.norm(v)

ELBOW = -272.0          # 팔꿈치 (게임의 아래팔 길이 272mm)
TOP = -530.0            # 위팔이 끝나는 곳 (소매 속)

# 손가락: 뿌리 마디(MCP) 자리, 벌어진 각(도), 마디 길이 셋(끝마디는 손끝까지), 굵기 배율
FINGERS = [
    ("Index",  ( 26.0, 83.0,  0.5),   4.5, (42.0, 24.0, 23.0), 0.965),
    ("Middle", (  5.0, 85.0,  2.0),   0.5, (46.0, 28.0, 24.5), 1.000),
    ("Ring",   (-14.5, 80.0,  0.5),  -4.5, (42.5, 26.5, 24.5), 0.945),
    ("Little", (-31.5, 72.0, -3.5), -11.0, (33.0, 19.0, 22.0), 0.835),
]
THUMB_AT = np.array([19.0, 13.0, -10.0])
THUMB_D = unit([0.66, 0.70, -0.27])
THUMB_L = (45.0, 32.0, 28.0)

# 가운데손가락의 굵기 (뿌리에서 잰 자리: 마디 길이에 맞춰 늘인다). [자리, 반너비, 손등 쪽, 손바닥 쪽]
# 자리는 (마디 번호 + 그 마디 안의 비율)
F_PROF = np.array([
    [-0.30, 10.2, 10.5, 11.5],
    [0.00, 10.4, 10.6, 12.0],
    [0.22, 10.0,  8.8, 11.0],
    [0.45,  9.7,  8.1, 10.2],
    [0.62,  9.35, 7.7,  9.9],
    [0.82,  9.2,  7.9,  8.7],
    [1.00,  9.55, 8.7,  7.9],
    [1.15,  9.1,  8.0,  8.1],
    [1.40,  8.4,  7.1,  8.5],
    [1.70,  8.1,  6.7,  8.0],
    [1.88,  8.2,  6.9,  7.1],
    [2.00,  8.35, 7.0,  6.8],
    [2.14,  8.2,  6.3,  7.3],
    [2.36,  8.15, 5.5,  8.3],
    [2.62,  7.9,  4.9,  8.3],
    [3.00,  7.6,  4.6,  7.6],
])
T_PROF = np.array([
    [-0.30, 11.0, 10.0, 11.0],
    [0.00, 12.0, 11.0, 12.0],
    [0.50, 12.0, 10.5, 13.0],
    [0.85, 11.6, 10.2, 11.5],
    [1.00, 11.8, 10.4, 10.6],
    [1.18, 11.2,  9.2, 10.2],
    [1.55,  9.9,  8.2,  9.8],
    [1.85, 10.4,  8.6,  8.8],
    [2.00, 10.9,  8.8,  8.4],
    [2.15, 10.9,  7.8,  8.8],
    [2.40, 11.0,  6.4,  9.8],
    [2.68, 10.6,  5.6,  9.6],
    [3.00, 10.2,  5.2,  8.8],
])
# 팔 (Y 자리): 반너비(X), 손등 쪽, 손바닥 쪽, 가운데 Z
A_PROF = np.array([
    [  22, 27.0, 14.0, 14.0, -2.0],
    [   4, 27.2, 16.5, 17.0, -1.5],
    [ -12, 27.6, 18.0, 18.5, -1.0],
    [ -35, 28.0, 19.5, 20.0, -1.0],
    [ -70, 29.8, 22.0, 23.0, -1.5],
    [-115, 34.0, 26.0, 27.5, -2.0],
    [-160, 39.0, 30.0, 32.0, -2.0],
    [-205, 42.5, 33.5, 35.0, -1.0],
    [-245, 42.5, 36.0, 35.0,  0.0],
    [-272, 40.5, 38.0, 34.0,  1.0],
    [-300, 40.0, 38.0, 35.0,  1.0],
    [-350, 42.0, 40.0, 38.5,  0.0],
    [-420, 45.5, 43.0, 43.0,  0.0],
    [-540, 49.0, 47.0, 47.0,  0.0],
])
STEP = 0.5

def frames():
    """손가락마다 (이름, 뿌리, 손끝 쪽, 손등 쪽, 옆(엄지 쪽), 마디 길이, 배율)"""
    out = []
    for n, at, sp, ln, k in FINGERS:
        a = np.radians(sp); d = np.array([np.sin(a), np.cos(a), 0.0]); z = np.array([0, 0, 1.0])
        # 손등의 활: 새끼손가락 쪽은 바깥으로 조금 돈다
        tw = np.radians({"Index": 6, "Middle": 0, "Ring": -6, "Little": -13}[n]); side = np.cross(d, z)
        dor = np.cos(tw) * z + np.sin(tw) * side
        out.append((n, np.array(at), d, dor, np.cross(d, dor), ln, k))
    d = THUMB_D; n = np.array([0.62, -0.28, 0.73]); n = unit(n - d * (n @ d))
    out.append(("Thumb", THUMB_AT, d, n, np.cross(d, n), THUMB_L, 1.0))
    return out

def table(prof, ln, k):
    cum = np.array([0, ln[0], ln[0] + ln[1], sum(ln)])
    u = prof[:, 0]; i = np.clip(np.floor(u).astype(int), 0, 2); s = cum[i] + (u - i) * np.array(ln)[i]
    S = np.arange(s[0], s[-1] + STEP, STEP)
    return s[0], np.stack([PchipInterpolator(s, prof[:, j] * k)(np.clip(S, s[0], s[-1])) for j in (1, 2, 3)], 1)

@nb.njit(inline="always")
def smin(a, b, k):
    h = max(k - abs(a - b), 0.0) / k
    return min(a, b) - h * h * h * k / 6.0

@nb.njit(inline="always")
def tube(px, py, pz, B, D, N, S, s0, T, L, rcap):
    x, y, z = px - B[0], py - B[1], pz - B[2]
    s = x * D[0] + y * D[1] + z * D[2]; a = x * S[0] + y * S[1] + z * S[2]; h = x * N[0] + y * N[1] + z * N[2]
    cut = L - rcap
    q = min(max(s, s0), cut) - s0
    i = int(q / STEP); n = T.shape[0] - 1
    if i >= n: i = n - 1
    f = q / STEP - i
    w = T[i, 0] + (T[i + 1, 0] - T[i, 0]) * f; hd = T[i, 1] + (T[i + 1, 1] - T[i, 1]) * f; hp = T[i, 2] + (T[i + 1, 2] - T[i, 2]) * f
    cap = 0.0
    if s > cut: cap = (s - cut) / rcap
    elif s < s0: cap = (s0 - s) / 10.0
    if cap > 0 and s > cut: hd *= 1.0; h += 0.10 * (s - cut) * (s - cut) / rcap   # 손끝은 손톱 쪽에서 둥글게 내려온다
    H = hd if h > 0 else hp
    e = 2.25                                                                       # 조금 네모진 단면
    r = (abs(a / w) ** e + abs(h / H) ** e) ** (1 / e)
    r = np.sqrt(r * r + cap * cap)
    return (r - 1.0) * min(w, H)

@nb.njit(inline="always")
def ell(px, py, pz, c, r):
    x, y, z = (px - c[0]) / r[0], (py - c[1]) / r[1], (pz - c[2]) / r[2]
    return (np.sqrt(x * x + y * y + z * z) - 1.0) * min(r[0], min(r[1], r[2]))

@nb.njit(inline="always")
def cap(px, py, pz, A, B, ra, rb):
    bx, by, bz = B[0] - A[0], B[1] - A[1], B[2] - A[2]; x, y, z = px - A[0], py - A[1], pz - A[2]
    t = (x * bx + y * by + z * bz) / (bx * bx + by * by + bz * bz); t = min(max(t, 0.0), 1.0)
    x -= bx * t; y -= by * t; z -= bz * t
    return np.sqrt(x * x + y * y + z * z) - (ra + (rb - ra) * t)

@nb.njit(parallel=True, fastmath=True)
def field(P, FB, FD, FN, FS, Fs0, FT, Fn, FL, Fcap, AT, MC, KN, WB, EL, ER, TN):
    n = P.shape[0]; out = np.empty(n, np.float32)
    for q in nb.prange(n):
        x, y, z = P[q, 0], P[q, 1], P[q, 2]
        # 팔
        t = min(max((-y + AT[0, 0]) , 0.0), AT[0, 0] - AT[-1, 0]); i = int(t); m = AT.shape[0] - 2
        if i > m: i = m
        f = t - i; w = AT[i, 1] + (AT[i + 1, 1] - AT[i, 1]) * f; hd = AT[i, 2] + (AT[i + 1, 2] - AT[i, 2]) * f; hp = AT[i, 3] + (AT[i + 1, 3] - AT[i, 3]) * f; cz = AT[i, 4] + (AT[i + 1, 4] - AT[i, 4]) * f
        h = z - cz; H = hd if h > 0 else hp; e = 2.3
        r = (abs(x / w) ** e + abs(h / H) ** e) ** (1 / e); c = 0.0
        if y > AT[0, 0]: c = (y - AT[0, 0]) / 14.0
        d = (np.sqrt(r * r + c * c) - 1.0) * min(w, H)
        if y > -120.0:
            # 손바닥뼈 넷
            g = 1e9
            for j in range(4):
                g = smin(g, cap(x, y, z, MC[j, 0], MC[j, 1], MC[j, 2, 0], MC[j, 2, 1]), 9.0)
            d = smin(d, g, 14.0)
            # 살집: 엄지 두덩, 새끼 두덩, 손가락 밑 둔덕
            for j in range(EL.shape[0]): d = smin(d, ell(x, y, z, EL[j], ER[j]), 11.0)
            # 손가락
            fv = 1e9
            for j in range(4):
                v = tube(x, y, z, FB[j], FD[j], FN[j], FS[j], Fs0[j], FT[j, :Fn[j]], FL[j], Fcap[j])
                fv = smin(fv, v, 2.2)
            # 손가락 사이 물갈퀴
            for j in range(3): fv = smin(fv, cap(x, y, z, WB[j, 0], WB[j, 1], WB[j, 2, 0], WB[j, 2, 1]), 7.0)
            d = smin(d, fv, 8.0)
            # 엄지
            v = tube(x, y, z, FB[4], FD[4], FN[4], FS[4], Fs0[4], FT[4, :Fn[4]], FL[4], Fcap[4])
            v = smin(v, cap(x, y, z, WB[3, 0], WB[3, 1], WB[3, 2, 0], WB[3, 2, 1]), 12.0)
            s = (x - FB[4, 0]) * FD[4, 0] + (y - FB[4, 1]) * FD[4, 1] + (z - FB[4, 2]) * FD[4, 2]
            d = smin(d, v, 15.0 if s < 35 else (4.0 + 11.0 * max(0.0, 1.0 - (s - 35) / 25.0)))
            # 손가락 뿌리 관절과 손목뼈
            for j in range(KN.shape[0]): d = smin(d, ell(x, y, z, KN[j, 0], KN[j, 1]), 7.0 if j < 4 else 13.0)
            # 손등 힘줄
            for j in range(TN.shape[0]): d = smin(d, cap(x, y, z, TN[j, 0], TN[j, 1], TN[j, 2, 0], TN[j, 2, 1]), 4.5)
        out[q] = d
    return out

def params():
    fr = frames(); tabs = []; s0 = []; L = []; caps = []
    for (n, at, d, dor, side, ln, k) in fr:
        a, T = table(T_PROF if n == "Thumb" else F_PROF, ln, k); tabs.append(T); s0.append(a); L.append(sum(ln)); caps.append((9.8 if n != "Thumb" else 12.5) * k)
    m = max(len(t) for t in tabs); FT = np.zeros((5, m, 3))
    for i, t in enumerate(tabs): FT[i, :len(t)] = t; FT[i, len(t):] = t[-1]
    Y = np.arange(A_PROF[0, 0], A_PROF[-1, 0] - 1, -1.0)
    o = np.argsort(A_PROF[:, 0]); AT = np.stack([Y] + [PchipInterpolator(A_PROF[o, 0], A_PROF[o, j])(Y) for j in (1, 2, 3, 4)], 1)
    B = [f[1] for f in fr]
    wr = [(14, 8, -2), (4, 8, 0), (-6, 8, -1), (-15, 8, -4)]
    MC = np.array([[wr[j], B[j] + np.array([0, 2, -2.5]), (11.5, [11.3, 11.6, 11.0, 10.2][j], 0)] for j in range(4)], float)
    MC = np.array([[list(map(float, a)), list(map(float, b)), list(map(float, c))] for a, b, c in MC])
    KN = []
    for j in range(4): KN.append([B[j] + np.array([0, 1.5, 5.8 - j * .35]), (8.2 * fr[j][6], 9.5, 6.6)])
    KN.append([np.array([-18.5, -15.0, 6.2]), (9.5, 17.0, 9.0)])            # 새끼 쪽 손목뼈
    KN.append([np.array([20.0, -2.0, -1.0]), (9.0, 20.0, 12.0)])              # 엄지 쪽 손목뼈
    KN = np.array([[list(map(float, a)), list(map(float, b))] for a, b in KN])
    WB = []
    for j in range(3):
        a, b = fr[j], fr[j + 1]; sa = [16.5, 16.5, 15.0][j]; sb = [16.0, 17.0, 19.5][j]
        WB.append([a[1] + a[2] * sa - a[3] * 3.0, b[1] + b[2] * sb - b[3] * 3.0, (5.2, 5.2, 0)])
    th = fr[4]; WB.append([th[1] + th[2] * 40 - th[3] * 1.0, B[0] + np.array([-4, -20, -7.0]), (6.0, 8.0, 0)])
    WB = np.array([[list(map(float, a)), list(map(float, b)), list(map(float, c))] for a, b, c in WB])
    EL = np.array([[23.0, 33.0, -14.0], [-23.5, 30.0, -11.5], [25.0, 79.0, -10.5], [5.0, 80.0, -10.0], [-14.0, 76.0, -10.5], [-29.5, 67.0, -11.5], [-30.0, 52.0, -9.0]], float)
    ER = np.array([[18.0, 38.0, 14.5], [14.0, 41.0, 13.0], [11.5, 13.0, 7.0], [11.5, 13.0, 7.0], [11.0, 13.0, 7.0], [9.5, 13.0, 7.5], [9.0, 24.0, 10.0]], float)
    TN = []
    for j in range(4):
        e = B[j] + np.array([0, -4, 8.6 - [1.2, .6, .9, 1.2][j]]); s = np.array([[9, 14, 10.5], [4, 12, 12.0], [-3, 12, 11.0], [-9, 14, 8.5]][j], float)
        TN.append([s, e, (1.5, 2.3, 0)])
    # 엄지 폄근 힘줄 (해부학 코담배갑)
    TN.append([np.array([22.0, -6.0, 8.5]), th[1] + th[2] * 42 + th[3] * 9.0, (2.0, 2.2, 0)])
    TN = np.array([[list(map(float, a)), list(map(float, b)), list(map(float, c))] for a, b, c in TN])
    return (np.array(B), np.array([f[2] for f in fr]), np.array([f[3] for f in fr]), np.array([f[4] for f in fr]), np.array(s0), FT, np.array([len(t) for t in tabs]), np.array(L), np.array(caps), AT, MC, KN, WB, EL, ER, TN)

PA = params()
def sdf(P): return field(np.ascontiguousarray(P, np.float64), *PA)

def grad(P, e=0.15):
    g = np.stack([sdf(P + np.eye(3)[k] * e) - sdf(P - np.eye(3)[k] * e) for k in range(3)], 1); return g / np.maximum(np.linalg.norm(g, axis=1, keepdims=True), 1e-9)

def extract(lo, hi, h):
    n = [int(np.ceil((hi[k] - lo[k]) / h)) + 1 for k in range(3)]; ax = [lo[k] + np.arange(n[k]) * h for k in range(3)]
    G = np.stack(np.meshgrid(*ax, indexing="ij"), -1).reshape(-1, 3); d = sdf(G).reshape(n)
    v, f, _, _ = marching_cubes(d, 0, spacing=(h,) * 3); return v + np.array(lo), f

def project(v, it=3):
    for _ in range(it):
        d = sdf(v); v = v - grad(v) * d[:, None] * .9
    return v

def build(tri=17000):
    t0 = time.time()
    v, f = extract((-75, TOP, -62), (100, 200, 62), 1.0)
    print("cubes", len(v), len(f), round(time.time() - t0, 1))
    # 팔은 성기게, 손은 촘촘하게: 팔을 손 쪽으로 눌러 줄인 다음 간추리면 남는 삼각형이 손에 몰린다
    def squash(y): return np.where(y < -25, -25 + (y + 25) * .34, y)
    def unsq(y): return np.where(y < -25, -25 + (y + 25) / .34, y)
    u = v.copy(); u[:, 1] = squash(u[:, 1]); far = u[:, 1] < -25
    u2, f2 = fast_simplification.simplify(u.astype(np.float32), f.astype(np.int32), target_count=tri)
    v = u2.astype(float); v[:, 1] = unsq(v[:, 1]); f = f2.astype(np.int64)
    body = v[:, 1] > TOP + 2
    v[body] = project(v[body])
    # 위쪽 뚜껑은 지운다 (소매 속)
    keep = ~(v[f][:, :, 1] < TOP + 2.0).all(1); f = f[keep]
    use = np.unique(f); m = -np.ones(len(v), int); m[use] = np.arange(len(use)); v, f = v[use], m[f]
    N = grad(v)
    fn = np.cross(v[f[:, 1]] - v[f[:, 0]], v[f[:, 2]] - v[f[:, 0]])
    if (np.einsum("ij,ij->i", fn, N[f].sum(1)) < 0).mean() > .5: f = f[:, ::-1]
    print("mesh", len(v), len(f), round(time.time() - t0, 1))
    return v, f, N

if __name__ == "__main__":
    import sys; sys.path.insert(0, __file__.rsplit("\\", 1)[0].rsplit("/", 1)[0])
    v, f, N = build(); np.savez("D:/sdgen/hand/shape.npz", v=v, f=f, n=N)
