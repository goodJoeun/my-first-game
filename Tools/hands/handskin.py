# 손의 살갗: 펼친 그림(UV)을 만들고 칸마다 3D 자리를 되짚어 요철(주름·손톱·핏줄·살결)과 색을 계산해 굽는다.
import numpy as np, numba as nb, time, sys, xatlas
from PIL import Image
from scipy.ndimage import gaussian_filter, distance_transform_edt
from scipy.spatial import cKDTree
import handshape as hs, handview as hv

SIZE = 2048
OUT = "D:/sdgen/hand/"

# ------------------------------------------------------------ 잡음
@nb.njit(inline="always")
def h3(i, j, k, s):
    n = (i * 374761393 + j * 668265263 + k * 2147483647 + s * 1274126177) & 0xFFFFFFFF
    n = ((n ^ (n >> 13)) * 1274126177) & 0xFFFFFFFF; n = (n ^ (n >> 16)) & 0xFFFFFFFF; return n / 4294967295.0

@nb.njit(inline="always")
def vn(x, y, z, s):
    i, j, k = int(np.floor(x)), int(np.floor(y)), int(np.floor(z)); u, v, w = x - i, y - j, z - k; u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v); w = w * w * (3 - 2 * w); r = 0.0
    for a in range(2):
        for b in range(2):
            for c in range(2): r += h3(i + a, j + b, k + c, s) * (u if a else 1 - u) * (v if b else 1 - v) * (w if c else 1 - w)
    return r * 2 - 1

@nb.njit(inline="always")
def fbm(x, y, z, s, o):
    a, r = .5, 0.0
    for q in range(o): r += a * vn(x, y, z, s + q); x *= 2.03; y *= 2.03; z *= 2.03; a *= .5
    return r

@nb.njit(inline="always")
def cells(x, y, z, s):
    """살결의 다각형 무늬: 가장 가까운 두 점의 거리 차 (0 이면 골)"""
    i, j, k = int(np.floor(x)), int(np.floor(y)), int(np.floor(z)); a = b = 9.0
    for p in range(-1, 2):
        for q in range(-1, 2):
            for r in range(-1, 2):
                u, v, w = i + p, j + q, k + r; dx = u + h3(u, v, w, s) - x; dy = v + h3(u, v, w, s + 1) - y; dz = w + h3(u, v, w, s + 2) - z; d = dx * dx + dy * dy + dz * dz
                if d < a: b = a; a = d
                elif d < b: b = d
    return np.sqrt(b) - np.sqrt(a)

# ------------------------------------------------------------ 선 (핏줄, 손금)
def spline(pts, n=40):
    p = np.array(pts, float); q = np.vstack([2 * p[0] - p[1], p, 2 * p[-1] - p[-2]]); out = []
    for i in range(1, len(q) - 2):
        for t in np.linspace(0, 1, max(2, n // (len(p) - 1)), endpoint=False):
            a, b, c, d = q[i - 1:i + 3]; out.append(.5 * ((2 * b) + (-a + c) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (-a + 3 * b - 3 * c + d) * t ** 3))
    return np.array(out + [p[-1]])

# 손등·아래팔의 핏줄 (x, y, 굵기)
VEINS = [
    [(-27, 60, 1.0), (-22, 42, 1.3), (-15, 22, 1.6), (-13, -4, 1.7), (-8, -50, 1.9), (2, -110, 2.0), (10, -180, 2.0)],
    [(-6, 66, .9), (-8, 48, 1.1), (-15, 24, 1.2)],
    [(14, 64, 1.0), (13, 47, 1.3), (5, 28, 1.5), (3, 8, 1.6), (9, -24, 1.7), (17, -76, 2.0), (20, -140, 2.2), (14, -210, 2.0)],
    [(13, 47, .8), (3, 44, .8), (-8, 48, .7)],
    [(33, 56, .9), (29, 40, 1.2), (20, 18, 1.3), (19, -10, 1.5), (9, -24, 1.4)],
    [(-8, -50, 1.2), (6, -66, 1.2), (17, -76, 1.2)],
]
# 손바닥 줄 (x, y, 깊이)
LINES = [
    [(37, 60, .7), (28, 62, .9), (17, 54, 1.0), (9, 40, 1.0), (5, 22, .9), (7, 7, .5)],             # 생명선
    [(37, 62, .7), (24, 60, .9), (6, 55, .9), (-14, 46, .8), (-28, 36, .4)],                         # 두뇌선
    [(14, 84, .4), (9, 76, .8), (-6, 68, 1.0), (-24, 63, 1.0), (-40, 62, .8)],                       # 감정선
    [(-2, 60, .3), (-1, 40, .5), (2, 20, .4), (3, 8, .2)],                                           # 운명선
    [(26, 1, .5), (10, 4, .8), (-8, 4, .8), (-26, 1, .5)], [(26, -6, .4), (9, -3, .7), (-8, -3, .7), (-25, -6, .4)], [(22, -15, .2), (4, -12, .4), (-18, -15, .2)],  # 손목
    [(18, 44, .3), (27, 36, .4), (33, 25, .3)], [(13, 32, .3), (23, 25, .4), (31, 14, .2)], [(-12, 40, .3), (-24, 30, .3)], [(6, 70, .3), (2, 58, .3)],
]
def segs(L):
    s = []
    for l in L:
        p = spline(l); s += [np.concatenate([p[i], p[i + 1]]) for i in range(len(p) - 1)]
    return np.array(s)
VS, LS = segs(VEINS), segs(LINES)

@nb.njit(inline="always")
def near(x, y, S):
    """가장 가까운 선까지의 거리와 그 자리의 굵기"""
    bd, bw = 1e9, 0.0
    for i in range(S.shape[0]):
        ax, ay, aw, bx, by, bw_ = S[i]; dx, dy = bx - ax, by - ay; t = ((x - ax) * dx + (y - ay) * dy) / (dx * dx + dy * dy + 1e-9); t = min(max(t, 0.0), 1.0); ex, ey = x - ax - dx * t, y - ay - dy * t; d = ex * ex + ey * ey
        if d < bd: bd = d; bw = aw + (bw_ - aw) * t
    return np.sqrt(bd), bw

FR = hs.frames()
FB = np.array([f[1] for f in FR], float); FD = np.array([f[2] for f in FR]); FN = np.array([f[3] for f in FR]); FS = np.array([f[4] for f in FR]); FL = np.array([f[5] for f in FR], float); FK = np.array([f[6] for f in FR], float)
NAILW = np.array([5.6, 6.1, 5.8, 4.6, 7.7]); NAILL = np.array([10.4, 11.3, 10.9, 8.9, 13.2])

@nb.njit(inline="always")
def ss(x, a, b):
    t = min(max((x - a) / (b - a), 0.0), 1.0); return t * t * (3 - 2 * t)

@nb.njit(parallel=True, fastmath=True)
def detail(P, N, VS, LS, DR):
    """칸마다: 0 높이(mm) 1 주름 2 손톱 3 손톱 반달 4 손톱 끝 5 핏줄 6 마디(붉고 거뭇한 곳) 7 손끝 8 손바닥 쪽 9 손톱 둘레"""
    n = P.shape[0]; O = np.zeros((n, 10), np.float32)
    for q in nb.prange(n):
        x, y, z = P[q]; nx, ny, nz = N[q]; H = 0.0; cr = 0.0
        # 어느 손가락인가
        best, bi = 1e9, -1
        for i in range(5):
            dx, dy, dz = x - FB[i, 0], y - FB[i, 1], z - FB[i, 2]; s = dx * FD[i, 0] + dy * FD[i, 1] + dz * FD[i, 2]; L = FL[i, 0] + FL[i, 1] + FL[i, 2]; c = min(max(s, 0.0), L); ex, ey, ez = dx - c * FD[i, 0], dy - c * FD[i, 1], dz - c * FD[i, 2]; d = np.sqrt(ex * ex + ey * ey + ez * ez)
            if d < best: best = d; bi = i
        i = bi; dx, dy, dz = x - FB[i, 0], y - FB[i, 1], z - FB[i, 2]
        s = dx * FD[i, 0] + dy * FD[i, 1] + dz * FD[i, 2]; a = dx * FS[i, 0] + dy * FS[i, 1] + dz * FS[i, 2]; h = dx * FN[i, 0] + dy * FN[i, 1] + dz * FN[i, 2]; up = nx * FN[i, 0] + ny * FN[i, 1] + nz * FN[i, 2]
        c1 = FL[i, 0]; c2 = c1 + FL[i, 1]; L = c2 + FL[i, 2]; k = FK[i]; thumb = i == 4
        onf = ss(s, 12.0, 22.0) if not thumb else ss(s, 30.0, 42.0)
        wob = fbm(x * .22, y * .22, z * .22, 5, 3)
        pal = ss(-nz, -0.25, 0.45) * (1 - onf) + ss(-up, -0.15, 0.4) * onf
        dor = ss(up, 0.05, 0.6)
        # 마디 등 쪽 주름: 가운데에서 휘어 나가는 가는 줄 여러 개
        kn = 0.0
        for j in range(2):
            cc = c1 if j == 0 else c2; u = s - cc; wid = (7.5 if j == 0 else 5.0) * k
            if thumb: wid = 8.0 if j == 1 else 6.5
            if abs(u) < wid * 1.6 and onf > 0:
                env = np.exp(-(u / wid) ** 2 * 1.6) * dor * onf * np.exp(-(a / (7.5 * k)) ** 2 * .8)
                bend = u * (1 + .10 * (a / 6) ** 2) + .5 * wob * 2 + .4 * vn(a * .5, u * .8, 3.0, 11)
                per = 2.15 if j == 0 else 1.9
                w = np.cos(bend / per * 6.2832); w = max(w, -0.35); g = (w - .1) * .5; am = .30 if j == 0 else .19
                fine = np.cos(bend / per * 2.6 * 6.2832 + 2.5 * vn(x, y, z, 31)) * .28
                H += DR * env * am * (g + fine * .5); cr = max(cr, env * ss(-w, -.1, .35) * .55)
                kn = max(kn, np.exp(-(u / (wid * 1.1)) ** 2) * dor * onf * np.exp(-(a / (8.5 * k)) ** 2))
        # 주먹 뼈 위의 성긴 주름
        if not thumb:
            e = np.exp(-((s - 1) / 9.0) ** 2 - (a / 9.0) ** 2) * ss(nz, .4, .9)
            if e > .01:
                H += DR * e * (.10 * np.cos((s + 1.4 * wob + .012 * a * a) / 2.6 * 6.2832) + .05 * np.cos((a + wob) / 2.2 * 6.2832)); kn = max(kn, e * .75)
        # 손바닥 쪽 마디 줄
        if onf > 0 or not thumb:
            for j in range(3):
                if thumb and j == 0: cc = c1 - 1.0
                else: cc = (20.5 - (2.0 if i == 3 else 0.0)) if j == 0 else (c1 if j == 1 else c2)
                if thumb and j == 2: cc = c2
                if thumb and j == 1: continue
                u = s - cc + .6 * wob + .010 * a * a * (1 if j != 2 else -.6); pl = ss(-up, -.35, .25) * (onf if j > 0 or thumb else ss(s, 8.0, 16.0))
                m = np.exp(-(u / .46) ** 2); amp = .52 if j < 2 else .46
                m2 = np.exp(-((u - 2.9) / .5) ** 2) * (.6 if j == 1 else .25 if j == 0 else 0.0)
                H -= max(DR, .5) * pl * (amp * m + .35 * m2); cr = max(cr, pl * min(1.0, m + m2 * .7))
                H += pl * .18 * np.exp(-(abs(u) - 3.0) ** 2 / 3.0)
        # 손톱
        nl, nw = NAILL[i], NAILW[i]; e1 = L - .65; e0 = e1 - nl; nu = (s - e0) / nl; na = a / nw; nail = 0.0; fold = 0.0
        if up > -.2 and s > e0 - 5 and h > -1.5:
            # 뿌리 쪽은 둥글고 옆은 곧다
            back = (s - e0 - nl * .20 * na * na)            # 뿌리 선에서 얼마나 손끝 쪽인가 (mm)
            side = (1 - abs(na)) * nw; tip = e1 - s - .35 * na * na; ins = min(back, min(side, tip + 3)); nail = ss(ins, -.12, .22)
            rim = min(back, side)
            fold = np.exp(-((rim + .75) / .75) ** 2) * ss(tip, -2.5, 0.0)
            H = H * (1 - nail) + nail * (-.10 + .16 * (1 - na * na) + .010 * np.cos(a * 9 + wob))
            H -= .55 * np.exp(-(rim / .30) ** 2) * ss(tip, -2, 0); H += .30 * fold
            lun = nail * ss(1.0 - ((s - e0) / (nl * .26)) - (na * 1.5) ** 2, -.05, .25) * (1.0 if thumb else .75 if i < 2 else .4 if i == 2 else 0.0)
            edge = nail * ss(s, e1 - 1.0 + .3 * na * na, e1 - .7)
            O[q, 2] = nail; O[q, 3] = lun; O[q, 4] = edge; O[q, 9] = fold * (1 - nail)
        # 손금
        if nz < .35 and y < 92 and y > -22 and (not thumb or s < 48):
            d, w = near(x, y, LS); pw = ss(-nz, -.15, .5) * (1 - ss(s, 14.0, 20.0) if not thumb else 1 - ss(s, 34.0, 48.0))
            m = np.exp(-(d / .42) ** 2) * w; H -= DR * .42 * m * pw; cr = max(cr, m * pw * .85)
        # 핏줄
        if nz > -.2 and y > -235 and y < 76:
            d, w = near(x + 1.5 * vn(y * .06, x * .06, 1.0, 71), y, VS); m = np.exp(-(d / (1.25 * w)) ** 2) * ss(nz, .0, .55) * (1 - ss(y, 56, 72)) * ss(y, -232, -190); H += m * (.22 + .40 * DR) * min(w, 1.5); O[q, 5] = m
        # 살결: 잔 다각형 골, 손바닥은 지문 결
        st = 1 - .999 * nail; dorsal = 1 - pal
        c = cells(x * 1.05 + .3 * wob, y * .78, z * 1.05, 101); c2_ = cells(x * 2.3, y * 1.9, z * 2.3, 131)
        H += st * dorsal * (.052 * ss(c, 0.0, .34) + .020 * ss(c2_, .0, .3)) * (1.0 if y > -30 else .8)
        if pal > .02:
            ph = (y * .9 + 5 * vn(x * .05, y * .05, z * .05, 141) + .05 * x * x * .12) if onf < .5 else (s - .045 * a * a * (1 if s < c2 + 8 else -1.4))
            H += st * pal * (.016 * ss(y, -8.0, 4.0) * np.cos(ph / .52 * 6.2832) + .035 * ss(cells(x * .62, y * .62, z * .62, 151), 0.0, .25))
        H += st * .10 * fbm(x * .16, y * .16, z * .16, 161, 3)
        O[q, 0] = H; O[q, 1] = cr * st * DR; O[q, 6] = kn * st
        O[q, 7] = ss(s, c2 + 4, L - 2) * onf * (1 - nail); O[q, 8] = pal
    return O

@nb.njit(parallel=True, fastmath=True)
def tone(P, O, N):
    """색 (sRGB 0~1)"""
    n = P.shape[0]; C = np.zeros((n, 3), np.float32)
    for q in nb.prange(n):
        x, y, z = P[q]; cr, nail, lun, edge, vein, kn, tip, pal, fold = O[q, 1], O[q, 2], O[q, 3], O[q, 4], O[q, 5], O[q, 6], O[q, 7], O[q, 8], O[q, 9]
        lo = fbm(x * .035, y * .035, z * .035, 201, 3); mid = fbm(x * .16, y * .16, z * .16, 211, 3); hi = fbm(x * 1.1, y * 1.1, z * 1.1, 221, 2)
        r, g, b = .775, .598, .500                                         # 손등
        pr, pg, pb = .845, .640, .570                                      # 손바닥
        r += (pr - r) * pal; g += (pg - g) * pal; b += (pb - b) * pal
        # 햇볕에 덜 탄 팔 안쪽과 위팔
        arm = ss(-y, 10.0, 60.0); inner = ss(-N[q, 2], -.1, .7) * arm; up = ss(-y, 250.0, 420.0)
        r += .030 * inner + .022 * up; g += .040 * inner + .028 * up; b += .042 * inner + .030 * up
        # 얼룩덜룩함: 피가 비치는 곳은 붉고 덜한 곳은 누렇다
        m = lo * .9 + mid * .8; r += .030 * m; g -= .022 * m; b -= .012 * m
        l = 1 + .05 * lo + .035 * mid + .030 * hi; r *= l; g *= l; b *= l
        pm = pal * (1 - arm) * max(0.0, mid * 1.5 + .2); g -= .045 * pm; b -= .030 * pm; r += .012 * pm      # 손바닥의 붉은 점무늬
        # 마디는 붉고 조금 어둡다, 손끝은 붉다
        r *= 1 - .050 * kn; g *= 1 - .135 * kn; b *= 1 - .125 * kn
        r *= 1 + .020 * tip; g *= 1 - .100 * tip; b *= 1 - .070 * tip
        # 핏줄: 푸르스름하게 비친다
        r *= 1 - .075 * vein; g *= 1 - .022 * vein; b *= 1 + .008 * vein
        # 주름 속
        r *= 1 - .085 * cr; g *= 1 - .165 * cr; b *= 1 - .160 * cr
        g *= 1 - .09 * fold; b *= 1 - .07 * fold
        # 점
        c = cells(x * .085, y * .085, z * .085, 301); 
        # 손톱
        nr, ng, nb_ = .855 + .02 * mid, .655 + .02 * mid, .600
        nr += (.890 - nr) * lun * .8; ng += (.765 - ng) * lun * .8; nb_ += (.715 - nb_) * lun * .8
        nr += (.880 - nr) * edge * .7; ng += (.780 - ng) * edge * .7; nb_ += (.700 - nb_) * edge * .7
        r += (nr - r) * nail; g += (ng - g) * nail; b += (nb_ - b) * nail
        C[q, 0] = r; C[q, 1] = g; C[q, 2] = b
    return C

def unwrap(v, f):
    u = v.copy(); y = v[:, 1]; u2 = np.where(y < -20, -20 + (y + 20) * .52, y); a = 1 - .48 * np.clip((-y - 20) / 60, 0, 1); u = np.stack([v[:, 0] * a, u2, v[:, 2] * a], 1)
    at = xatlas.Atlas(); at.add_mesh(u.astype(np.float32), f.astype(np.uint32)); co = xatlas.ChartOptions(); co.max_cost = 6.0; co.normal_seam_weight = 1.0; co.roundness_weight = .05; co.max_iterations = 3; po = xatlas.PackOptions(); po.resolution = SIZE; po.padding = 6; po.bilinear = True; po.rotate_charts = True; po.bruteForce = False
    at.generate(co, po); vm, idx, uv = at[0]; print("charts", at.chart_count, "use", round(at.utilization, 3), "verts", len(vm)); return vm.astype(int), idx.astype(int), uv.astype(float)

def tangents(v, n, uv, f):
    a, b, c = v[f[:, 0]], v[f[:, 1]], v[f[:, 2]]; t = uv[f]; d1, d2 = t[:, 1] - t[:, 0], t[:, 2] - t[:, 0]; r = d1[:, 0] * d2[:, 1] - d2[:, 0] * d1[:, 1]; r = np.where(np.abs(r) < 1e-14, 1e-14, r)[:, None]
    T = ((b - a) * d2[:, 1:2] - (c - a) * d1[:, 1:2]) / r; B = ((c - a) * d1[:, :1] - (b - a) * d2[:, :1]) / r; tt, bb = np.zeros_like(v), np.zeros_like(v)
    for k in range(3): np.add.at(tt, f[:, k], T); np.add.at(bb, f[:, k], B)
    tt -= n * (tt * n).sum(1, keepdims=True); tt = hv.unit(tt); w = np.where((np.cross(n, tt) * bb).sum(1) < 0, -1.0, 1.0); return np.concatenate([tt, w[:, None]], 1)

def fill(im, m, r=14):
    """조각 밖으로 색을 번지게 (이음매가 안 보이게)"""
    _, (i, j) = distance_transform_edt(~m, return_indices=True); return im[i, j]

def texels(v, n, T, uv, f, size):
    S = np.stack([uv[:, 0] * size, (1 - uv[:, 1]) * size, np.zeros(len(uv))], 1); Z, I, B = hv.raster(S, f, size, size); m = I >= 0; t, b = I[m], B[m]; mix = lambda a: np.einsum("ij,ijk->ik", b, a[f[t]])
    return m, mix(v), hv.unit(mix(n)), mix(T[:, :3]), mix(T[:, 3:])[:, 0]

def height(P, N): return detail(P, N, VS, LS, 1.0)[:, 0].astype(float)

def bake(v, f, n, hairs=True):
    t0 = time.time(); vm, fi, uv = unwrap(v, f); v, n = v[vm], n[vm]; T = tangents(v, n, uv, fi); m, P, N, TT, sg = texels(v, n, T, uv, fi, SIZE); P = hs.project(P, 2); Ns = hs.grad(P); print("texels", len(P), round(time.time() - t0, 1))
    O = detail(P, Ns, VS, LS, 1.0); C = tone(P, O, Ns).astype(float)
    # 요철의 기울기 → 법선 (표면의 두 방향으로 조금 옮겨 가며 높이를 잰다)
    TT = hv.unit(TT - N * (TT * N).sum(1, keepdims=True)); BB = np.cross(N, TT) * sg[:, None]; e = .11
    hx = (height(P + TT * e, Ns) - height(P - TT * e, Ns)) / (2 * e); hy = (height(P + BB * e, Ns) - height(P - BB * e, Ns)) / (2 * e)
    # 성긴 메시의 법선과 거리장의 법선 차이도 요철에 담는다
    G = np.stack([(Ns * TT).sum(1), (Ns * BB).sum(1), np.maximum((Ns * N).sum(1), .3)], 1); G /= G[:, 2:]; nt = hv.unit(np.stack([np.clip(G[:, 0], -.6, .6) - hx, np.clip(G[:, 1], -.6, .6) - hy, np.ones(len(P))], 1))
    # 옴폭한 곳: 표면에서 조금 떨어진 자리의 거리장이 얼마나 낮은가
    ao = np.ones(len(P))
    for d_, w in ((2.5, .30), (6.0, .30), (12.0, .25)): ao -= w * np.clip(1 - hs.sdf(P + Ns * d_) / d_, 0, 1)
    ao = np.clip(ao, 0, 1) * (1 - .45 * O[:, 1])
    gloss = np.clip(.36 + .10 * O[:, 7] + .05 * O[:, 6] - .06 * O[:, 8], 0, 1) * (1 - O[:, 2]) + .78 * O[:, 2] * (1 - .25 * O[:, 4])
    if hairs: hair(P, Ns, C)
    img = lambda a, bg: (lambda q: (q.__setitem__(m, a), fill(q, m))[1])(np.zeros((SIZE, SIZE, a.shape[1])) + np.array(bg))
    col, nrm, msk = img(C, (.77, .6, .5)), img(nt * .5 + .5, (.5, .5, 1)), img(np.stack([np.ones(len(P)), ao, gloss], 1), (1, 1, .36))
    print("baked", round(time.time() - t0, 1)); return dict(v=v, f=fi, n=n, uv=uv, t=T, vm=vm), col, nrm, msk, (m, P, Ns, O)

def hair(P, N, C):
    """아래팔의 가는 털: 손등 쪽·새끼 쪽에 성기게, 손목 쪽으로 눕는다"""
    rng = np.random.default_rng(4); ok = np.nonzero((P[:, 1] < -22) & (P[:, 1] > -262) & (N[:, 2] > -.35))[0]; pick = rng.choice(ok, 3400); tr = cKDTree(P); 
    for i in pick:
        p, nn = P[i].copy(), N[i]; den = np.clip(.35 + .65 * nn[2], 0, 1) * np.clip(1.15 - abs(P[i, 1] + 130) / 170, .1, 1)
        if rng.random() > den: continue
        d = np.array([-.62 + .22 * rng.normal(), .72 + .18 * rng.normal(), 0]); d = hv.unit(d - nn * (d @ nn)); ln = rng.uniform(7, 15); bend = rng.normal() * .05; q = []
        sd = np.cross(nn, d)
        for s in np.arange(0, ln, .14): q.append(p + d * s + sd * bend * s * s * .5)
        q = np.array(q); dist, j = tr.query(q); a = (dist < .8) * np.linspace(.20, .0, len(q)) * rng.uniform(.25, 1)
        C[j] = C[j] * (1 - a[:, None]) + np.array([.16, .12, .10]) * a[:, None]

def save(M, col, nrm, msk, tag=""):
    for a, b in ((col, "tex"), (nrm, "nrm"), (msk, "msk")): Image.fromarray((np.clip(a, 0, 1) * 255 + .5).astype(np.uint8)).save(OUT + f"{tag}{b}.png")
    np.savez(OUT + f"{tag}mesh.npz", **M)

if __name__ == "__main__":
    d = np.load(OUT + "shape.npz"); M, col, nrm, msk, X = bake(d["v"], d["f"], d["n"], hairs=False); save(M, col, nrm, msk)
    hv.sheet(M["v"], M["f"], M["n"], OUT + "skin.jpg", uv=M["uv"], tan=M["t"], base=col, nrm=nrm, msk=msk, size=640)
