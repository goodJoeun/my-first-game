# 두상(머리통 모양) 바로잡기 (12-11, REVIEW_HEADS_1211). 사진에서 만든 머리통은 모서리를 둥글린 상자 같다: 이마가 곧게 서고
# 이마 위에서 꺾여 평평한 위가 뒤로 조금씩 낮아지다 정수리 뒤에서 다시 꺾여 뒤가 곧게 내려온다. 그래서 가장 높은 곳이 귀보다
# 1~4cm 앞(이마 위 모서리)이고, 뒤통수가 가장 나온 곳이 눈 위 1~5cm(정수리 뒤 모서리)다. 사람 머리는 위·뒤가 한 둥근 곡선이다.
# 옆·뒤·위 면은 평평한 조각과 접힌 선으로 울퉁불퉁하다. 귀 높이는 사람과 같다(눈 아래 15mm 안팎).
#   dome    머리통(눈 높이 위, 얼굴 앞면·귀 빼고)에 타원체를 맞추고(가운데 높이 = 눈 높이), 타원체와의 차이를 면을 따라 부드럽게 한 큰 꼴만
#           ALPHA 만큼 따라간다: 모서리는 안으로, 평평한 위·곧은 뒤는 밖으로. 눈 높이 아래·얼굴 앞으로 차츰 줄인다.
#   smooth  얼굴 앞면·귀를 빼고 머리통 옆·뒤·위를 부피가 줄지 않게 다듬는다 (Taubin). 평면 조각·접힌 선을 없앤다.
#   dome·smooth 는 정점을 면의 노멀 쪽으로만 옮긴다 (면을 따라 미끄러지면 흰머리 줄무늬·머리선 텍스처가 물결처럼 휜다).
#   narrow  위에서 보아 너비가 길이에 가까운 머리(머리카락 포함 너비/길이 > .95): 귀 위 옆을 .92 까지 안으로 (배율 .88 아래로는 안 함)
#   all     narrow → dome → smooth
# 모드마다 한 번만 (다시 돌리면 또 움직인다. smooth·narrow 는 거의 그대로). round 다음, maps 앞. 머리카락 덮개·머리 가닥(LOCK)·
# 얼굴 자리(spots)는 같이 옮긴다. 고친 뒤 maps.py (얼굴 앞면은 그대로라 lidtex·lids.json 은 그대로 둔다).
#   python skull.py <Characters 폴더> <모드> [id ...]     id 가 없으면 모두. 긴 머리·두건(LONG)은 귀·뒤통수가 머리카락에 덮여 smooth 만
#   python skull.py <Characters 폴더> -s [id ...]        고치지 않고 잰 값: 귀 높이·정수리·뒤통수 높이·뒷목 위로 나온 뒤통수·울퉁불퉁·너비/길이
import os, sys
import numpy as np
from scipy.spatial import cKDTree
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import npr
from reshape import Model, sm, smooth
from relief import spot

SHORT = ["clerk", "f_02", "f_09", "f_11", "f_12", "f_14", "f_16", "f_17", "f_18", "f_20", "f_22", "f_23", "f_24", "f_25", "f_26", "f_28",
         "f_29", "f_30", "f_32", "f_33", "f_34", "f_35", "f_37", "f_38", "f_40", "f_41", "f_42", "f_45", "f_46", "haeun", "manager", "police"]
LONG = ["f_05", "f_07", "f_27", "f_31", "f_36", "f_39", "f_43", "f_44"]
ALPHA = .85         # 타원체와의 차이를 이만큼 따라간다 (1 이면 매끈한 달걀이 된다)
CAP = .025          # 한 정점이 움직이는 가장 큰 거리 (m, 키 1.74 기준)
TILT = np.radians(4.)   # 기준 인체 머리통의 기울기 (세로축 위가 뒤로 4°). 손님들은 -5 ~ -25° (위가 앞으로)
SMOOTH = 4          # 타원체와의 차이를 면을 따라 부드럽게 하는 횟수 (크게 하면 모서리가 덜 둥글어진다)


class Marks:
    """눈·코끝·턱·정수리·귀 (모두 손님 모델 좌표, k = 키/1.74)"""
    def __init__(s, M):
        P = M.P; s.k = k = P[:, 1].max() / 1.74; sp = M.c.spots
        s.ey = (np.array(sp["eye_left"]) + np.array(sp["eye_right"])) / 2; s.chin = sp["mole_chin"][1] - .012 * k
        top = P[:, 1] > P[:, 1].max() - .25 * k; s.nt = P[np.argmax(np.where(top, P[:, 2], -9))]
        s.top = P[:, 1].max(); s.vz = P[P[:, 1] > s.top - .004 * k, 2].mean()
        s.ears(M)

    def ears(s, M):
        """머리 옆면(150번 부드럽게)에서 튀어나온 귀: w (0~1, 정점마다), 쪽마다 가운데 (y, z)"""
        P = M.P; k = s.k; ey = s.ey; x = P[:, 0] - ey[0]; y = P[:, 1]; z = P[:, 2]
        head = M.weight(lambda n: n in ("Head", "Neck"))
        side = sm(head, .3, .7) * sm(np.abs(x), .055 * k, .07 * k) * (1 - sm(z, ey[2] - .075 * k, ey[2] - .05 * k)) * sm(z, ey[2] - .16 * k, ey[2] - .13 * k) \
            * sm(y, s.chin, s.chin + .02) * (1 - sm(y, ey[1] + .02 * k, ey[1] + .045 * k))
        b = smooth(M.F, P, 150, np.clip(side * 1.5, 0, 1)); ex = np.clip((P[:, 0] - b[:, 0]) * np.sign(x), 0, None)
        s.ear_w = side * sm(ex, .0015 * k, .005 * k); s.ear = {}
        for sg in (-1, 1):
            m = (np.sign(x) == sg) & (side > .5) & (ex > .003 * k)
            if m.sum() < 30: continue
            wt = ex[m] ** 2; s.ear[sg] = ((y[m] * wt).sum() / wt.sum(), (z[m] * wt).sum() / wt.sum(), m)
        s.ey_ear = np.mean([v[0] for v in s.ear.values()]) if s.ear else np.nan
        s.ez_ear = np.mean([v[1] for v in s.ear.values()]) if s.ear else np.nan


def along_normal(M, P, D):
    """움직임을 면의 노멀 쪽만 남긴다: 면을 따라 미끄러지면 텍스처(흰머리 줄무늬·머리선·귀)가 물결처럼 휜다"""
    N = npr.normals(P, M.F); return (D * N).sum(1, keepdims=True) * N


def carry(P, Q, X, n=4):
    """정점이 P→Q 로 움직였을 때 근처 점 X(머리 가닥·얼굴 자리)를 가까운 정점들의 평균만큼"""
    d, i = cKDTree(P).query(X, n); return X + (Q[i] - P[i]).mean(1)


def save(M, Q, P0=None):
    P0 = M.P if P0 is None else P0
    lk = M.lock_points(); M.save(Q, carry(P0, Q, lk) if lk is not None else None)
    for nm, p in M.c.spots.items():
        p = np.array(p); q = carry(P0, Q, p[None])[0]
        if np.linalg.norm(q - p) > 1e-5: spot(M.path, nm, q)


def dome_weight(M, mk):
    P = M.P; k = mk.k
    return sm(M.weight(lambda n: n == "Head"), .4, .8) * sm(P[:, 1] - mk.ey[1], 0, .035 * k) * sm(-(P[:, 2] - mk.nt[2]), .05 * k, .09 * k) * (1 - sm(mk.ear_w, .05, .3))


def to_local(X, C, ph):
    d = X - C; u = d[:, 2] * np.cos(ph) + d[:, 1] * np.sin(ph); v = -d[:, 2] * np.sin(ph) + d[:, 1] * np.cos(ph)
    return np.stack([d[:, 0], v, u], 1)


def fit_ellipsoid(M, mk, tilt=None):
    """머리통 위쪽(눈 위 1.5cm 위, 이마 포함) 정점에 x 축으로 기운 타원체. 가운데 높이는 눈 높이로 고정.
    tilt 를 주면 그 기울기(라디안, + = 세로축 위가 뒤로)로 고정. (가운데, 반지름 (x, 세로, 앞뒤), 기울기, 어긋남 RMS m)"""
    from scipy.optimize import least_squares
    P = M.P; k = mk.k
    m = (M.weight(lambda n: n == "Head") > .5) & (P[:, 1] > mk.ey[1] + .015 * k) & (mk.ear_w < .05)
    X = P[m]; cy = mk.ey[1]
    def res(p):
        cx, cz, a, b, c = p[:5]; ph = p[5] if tilt is None else tilt
        L = to_local(X, np.array([cx, cy, cz]), ph); r = np.sqrt((L[:, 0] / a) ** 2 + (L[:, 1] / b) ** 2 + (L[:, 2] / c) ** 2); return (r - 1) * (a + b + c) / 3
    p0 = [mk.ey[0], X[:, 2].mean(), np.ptp(X[:, 0]) / 2, mk.top - cy, np.ptp(X[:, 2]) / 2] + ([0.] if tilt is None else [])
    r = least_squares(res, p0); cx, cz, a, b, c = r.x[:5]
    return np.array([cx, cy, cz]), np.array([a, b, c]), (r.x[5] if tilt is None else tilt), np.sqrt((r.fun ** 2).mean())


def dome(M, mk, alpha=ALPHA):
    P = M.P; k = mk.k
    _, _, ph0, _ = fit_ellipsoid(M, mk); C, R, ph, before = fit_ellipsoid(M, mk, TILT)
    L = to_local(P, C, ph); s_ = np.linalg.norm(L / R, axis=1); D = (P - C) / s_[:, None] + C - P       # 같은 방향의 타원체 위 점까지
    w = dome_weight(M, mk); D = D * (w > .01)[:, None]
    D = along_normal(M, P, D); n = np.linalg.norm(D, axis=1, keepdims=True); D = D * np.minimum(1, CAP * k / (n + 1e-9))
    D = smooth(M.F, D, SMOOTH)
    Q = P + alpha * D * w[:, None]; save(M, Q)
    M2 = Model(M.path); _, _, ph1, _ = fit_ellipsoid(M2, Marks(M2))
    return "dome lean %.0f -> %.0f deg (off %.1f mm), moved max %.1f mm" % (np.degrees(ph0), np.degrees(ph1), before * 1000 / k, np.linalg.norm(Q - P, axis=1).max() * 1000 / k)


def cranium(M, mk):
    """얼굴 앞면·귀·목을 뺀 머리통 (0~1)"""
    P = M.P; k = mk.k; ey = mk.ey
    head = M.weight(lambda n: n == "Head")
    back = sm(-(P[:, 2] - mk.nt[2]), .065 * k, .105 * k)
    behind = sm(-(P[:, 2] - mk.ez_ear), -.01 * k, .03 * k) if mk.ear else 1.
    low = sm(P[:, 1] - ey[1], (-.04 + (-.10 + .04) * behind) * k, (-.01 + (-.06 + .01) * behind) * k)
    return sm(head, .4, .8) * back * low * (1 - sm(mk.ear_w, .05, .3))


def taubin(F, P, m, n=25, lam=.5, mu=-.53):
    e = np.vstack([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]); N = len(P); cnt = np.bincount(e[:, 0], minlength=N) + np.bincount(e[:, 1], minlength=N)
    def avg(v):                     # 면이 없는 정점(합친 정점에서 떨어져 나온 것)은 제자리
        s = np.zeros_like(v); np.add.at(s, e[:, 0], v[e[:, 1]]); np.add.at(s, e[:, 1], v[e[:, 0]]); return np.where(cnt[:, None] > 0, s / np.maximum(cnt, 1)[:, None], v)
    v = P.copy()
    for _ in range(n):
        v = v + lam * m[:, None] * (avg(v) - v); v = v + mu * m[:, None] * (avg(v) - v)
    return v


def lumpy(M, mk):
    """머리통 면이 부드럽게 한 면에서 노멀 쪽으로 떨어진 거리 RMS (mm). 면을 따라 고르게 놓이는 움직임은 빼고 잰다"""
    m = cranium(M, mk) > .5; d = along_normal(M, M.P, taubin(M.F, M.P, np.ones(len(M.P)), 30) - M.P)
    return np.sqrt((np.linalg.norm(d, axis=1)[m] ** 2).mean()) * 1000 / mk.k


def smooth_skull(M, mk, n=25):
    m = cranium(M, mk); m = smooth(M.F, m, 6)
    before = lumpy(M, mk); Q = M.P + along_normal(M, M.P, taubin(M.F, M.P, m, n) - M.P); save(M, Q)
    M2 = Model(M.path); after = lumpy(M2, Marks(M2))
    return "smooth lumpy %.1f -> %.1f mm, moved max %.1f mm" % (before, after, np.linalg.norm(Q - M.P, axis=1).max() * 1000 / mk.k)


def sil(U, V, F, u0, v0, n):
    XY = np.stack([(U - u0) * 1000, (v0 - V) * 1000], 1)
    return ~np.isnan(npr.raster(XY, np.zeros(len(U)), F, np.ones((len(U), 1)), n, n)[..., 0])


def lengths(M, mk):
    """머리 길이(미간 높이 이마 앞 ~ 뒤통수 가장 뒤)·너비(눈 위 2~10cm 앞 실루엣 최대 폭), 뒤통수 가장 나온 곳 높이,
    뒤통수가 뒷목(턱 끝 1cm 아래 높이)보다 뒤로 나온 거리 (m)"""
    P = M.P; F = M.F[(M.P[M.F][:, :, 1] > mk.ey[1] - .2).all(1)]; ey = mk.ey[1]; Y0 = mk.top + .005
    S = sil(P[:, 2], P[:, 1], F, mk.nt[2] - .30, Y0, 340); Sf = sil(P[:, 0], P[:, 1], F, mk.nt[0] - .17, Y0, 340)
    r = lambda y: int(round((Y0 - y) * 1000))
    ys = np.arange(ey - .04, mk.top - .01, .001); zb = np.array([np.nonzero(S[r(y)])[0].min() if S[r(y)].any() else 999 for y in ys])
    i = int(np.argmin(zb)); front = np.nonzero(S[r(ey + .012)])[0].max()
    B = max(np.ptp(np.nonzero(Sf[r(y)])[0]) if Sf[r(y)].any() else 0 for y in np.arange(ey + .02, ey + .10, .002))
    nb = np.nonzero(S[r(mk.chin - .01)])[0].min()
    return (front - zb[i]) / 1000, B / 1000, ys[i] - ey, (nb - zb[i]) / 1000


def narrow(M, mk, goal=.92, lo=.88):
    L, B, _, _ = lengths(M, mk)
    if B / L <= .95: return "narrow - (B/L %.2f)" % (B / L)
    s = max(goal / (B / L), lo); P = M.P; k = mk.k
    w = sm(P[:, 1] - mk.ey[1], -.06 * k, -.01 * k) * sm(-(P[:, 2] - mk.nt[2]), .05 * k, .09 * k) * sm(M.weight(lambda n: n == "Head"), .3, .7)
    Q = P.copy(); Q[:, 0] = mk.ey[0] + (P[:, 0] - mk.ey[0]) * (1 - (1 - s) * w); save(M, Q)
    M2 = Model(M.path); L2, B2, _, _ = lengths(M2, Marks(M2))
    return "narrow B/L %.2f -> %.2f (x%.2f)" % (B / L, B2 / L2, s)


def survey(D, ids):
    print("%-8s %8s %8s %8s %8s %7s %7s %6s %6s" % ("id", "ear-eye", "crown", "occ", "overhang", "lumpy", "lean", "B/L", "L"))
    for f in ids:
        M = Model(f"{D}/{f}.bytes"); mk = Marks(M); L, B, occ, ovh = lengths(M, mk); k = mk.k
        print("%-8s %8.0f %8.0f %8.0f %8.0f %7.1f %7.0f %6.2f %6.0f" % (f, (mk.ey_ear - mk.ey[1]) * 1000 / k, (mk.ez_ear - mk.vz) * 1000 / k, occ * 1000 / k, ovh * 1000 / k, lumpy(M, mk), np.degrees(fit_ellipsoid(M, mk)[2]), B / L, L * 1000 / k), flush=True)


if __name__ == "__main__":
    D = sys.argv[1]; mode = sys.argv[2]; ids = sys.argv[3:]
    if mode == "-s": survey(D, ids or SHORT + LONG); sys.exit()
    steps = ["narrow", "dome", "smooth"] if mode == "all" else [mode]
    for f in ids or SHORT + LONG:
        out = []
        for st in steps:
            if st != "smooth" and f in LONG: continue
            M = Model(f"{D}/{f}.bytes"); mk = Marks(M)
            out.append({"dome": dome, "smooth": smooth_skull, "narrow": narrow}[st](M, mk))
        print("%-8s %s" % (f, " | ".join(out)), flush=True)
