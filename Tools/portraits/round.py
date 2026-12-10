# 얼굴 앞면을 둥글게: 사진에서 만든 얼굴은 앞면이 넓고 평평해서 눈꼬리 옆에서 옆얼굴로 갑자기 꺾인다.
#   비스듬히·옆에서 보면 종이를 반으로 접어 세운 것 같다 (12-11 f_20). 기준 인체(Reference_Human_Relaxed.obj)와
#   높이마다 가로 단면을 견주어(코끝 높이 기준, 가운데 앞면보다 옆으로 갈수록 얼마나 뒤로 물러나나) 모자란 만큼
#   바깥쪽 얼굴을 뒤로 민다. 미는 양은 귀 앞(PIVOT)으로 갈수록 차츰 줄여 옆얼굴과 이어지게 한다.
#   코·콧등 둘레(가운데 2cm 안)와 턱 밑·목은 그대로, 머리카락 덮개·머리 가닥(LOCK)·얼굴 자리(spots)는 같이 옮긴다.
#   python round.py <Characters 폴더> [id ...] [-n|-s]  -n: 고치지 않고 round_prev/<id>.jpg 에 전·후 모양만.
#                                                       -s: 고치지 않고 손님마다 미는 양(납작한 정도)만 큰 순서로
#   한 번만 (relief·touch side 다음, maps 앞). 고친 뒤 maps.py 의 노멀·AO 와 lidtex.py 를 다시.
import os, sys
import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter, map_coordinates
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import npr
from reshape import Model, sm
from relief import spot

REF = "C:/Users/euny_/Downloads/Reference_Human_Relaxed.obj"
GAIN = .8          # 기준과 모자란 만큼의 이 비율만 민다 (기준은 근육 마네킹이라 그대로 맞추지 않는다)
CAP = 16.          # 가장 많이 미는 양 (mm, 키 1.74 기준)
PIVOT = 135.       # 코끝에서 이만큼(mm) 뒤(귀 앞)는 그대로
FULL = 65.         # PIVOT 에서 이만큼 앞부터는 다 민다 (그 사이는 차츰)
GX = np.arange(-100, 101)      # 코끝 기준 가로 (mm)
GY = np.arange(-90, 121)       # 코끝 기준 세로 (mm)


def depth(P, F, x0, y0, k):
    """코끝 기준 1mm 칸마다 앞에서 처음 닿는 면의 z (m). 없으면 nan"""
    W, H = len(GX), len(GY)
    XY = np.stack([(P[:, 0] - x0) / k * 1000 - GX[0], GY[-1] - (P[:, 1] - y0) / k * 1000], 1)
    Z = npr.raster(XY, P[:, 2], F, P[:, 2:3], W, H)[..., 0]
    return Z[::-1]                         # 줄 = GY 오름차순


def recede(Z):
    """가운데(코끝 세로줄)보다 양옆으로 얼마나 물러나나 (mm, 양옆 평균). 줄 = GY, 칸 = |x| 0..100"""
    mid = Z[:, 100]; L = Z[:, 100::-1]; R = Z[:, 100:]
    return (mid[:, None] - np.nanmean(np.stack([L, R]), 0)) * 1000


def nose_tip(P, k):
    m = P[:, 1] > P[:, 1].max() - .25 * k
    return P[np.argmax(np.where(m, P[:, 2], -9))]


def ref_recede():
    V, F = [], []
    for ln in open(REF):
        if ln.startswith("v "): V.append([float(a) for a in ln.split()[1:4]])
        elif ln.startswith("f "):
            ids = [int(a.split("/")[0]) - 1 for a in ln.split()[1:]]
            for t in range(1, len(ids) - 1): F.append([ids[0], ids[t], ids[t + 1]])
    V = np.array(V); F = np.array(F); k = V[:, 1].max() / 1.74; nt = nose_tip(V, k)
    return recede(depth(V, F, nt[0], nt[1], k)) / k


def hold(D):
    """줄마다 얼굴 밖(nan)은 마지막 값으로 잇는다"""
    D = D.copy()
    for r in D:
        ok = np.nonzero(~np.isnan(r))[0]
        if len(ok) == 0: r[:] = 0; continue
        r[:ok[0]] = r[ok[0]]; r[ok[-1]:] = r[ok[-1]]
        bad = np.isnan(r); r[bad] = np.interp(np.nonzero(bad)[0], ok, r[ok])
    return D


def field(M, Rref):
    P = M.P; k = P[:, 1].max() / 1.74; sp = M.c.spots
    x0 = (np.array(sp["eye_left"])[0] + np.array(sp["eye_right"])[0]) / 2; nt = nose_tip(P, k)
    Z = depth(P, M.F, x0, nt[1], k); Rc = recede(Z) / k
    D = np.clip(Rref - Rc, 0, None)
    D = gaussian_filter(hold(D), 4) * GAIN
    ax = np.arange(D.shape[1]); ay = GY
    D *= sm(ax, 18, 34)[None] * sm(ay, -50, -32)[:, None] * (1 - sm(ay, 90, 115))[:, None]
    D = np.minimum(D, CAP)
    # 정점마다: 앞쪽은 D 만큼, PIVOT 으로 갈수록 덜
    def move(Q):
        dx = np.abs(Q[:, 0] - x0) / k * 1000; gy = (Q[:, 1] - nt[1]) / k * 1000 - GY[0]
        d = map_coordinates(D, [gy, np.clip(dx, 0, 100)], order=1, mode="constant", cval=0) / 1000 * k
        zp = nt[2] - PIVOT / 1000 * k; t = sm(Q[:, 2], zp, zp + FULL / 1000 * k)   # 앞면 칸 깊이로 나누면 윤곽 경계에서 끊겨 턱이 진다
        out = Q.copy(); out[:, 2] -= d * t; return out
    return move, D, Rc


def round_face(D, fid, Rref, prev=False):
    M = Model(f"{D}/{fid}.bytes"); move, Dm, Rc = field(M, Rref)
    Q = move(M.P); mv = np.linalg.norm(Q - M.P, axis=1)
    k = M.P[:, 1].max() / 1.74
    if prev:
        sp = M.c.spots; ey = (np.array(sp["eye_left"]) + np.array(sp["eye_right"])) / 2; cen = (ey[0], ey[1] - .04 * k, ey[2] - .06 * k)
        rows = [np.hstack([npr.view(A, M.F, yaw=a, center=cen, span=.34 * k, W=260, H=260) for a in (0, 35, 60, 90, -60)]) for A in (M.P, Q)]
        os.makedirs("round_prev", exist_ok=True); Image.fromarray(np.vstack(rows)).save(f"round_prev/{fid}.jpg", quality=90)
    else:
        lk = M.lock_points(); M.save(Q, move(lk) if lk is not None else None)
        P = M.P
        for nm, p in M.c.spots.items():                                         # 얼굴에 붙는 점·눈 자리도 같이
            p = np.array(p); i = np.argsort(np.linalg.norm(P - p, axis=1))[:4]; q = p + (Q[i] - P[i]).mean(0)
            if np.linalg.norm(q - p) > 1e-5: spot(M.path, nm, q)
    rows = {r: GY.tolist().index(r) for r in (60, 40, 20, 0, -20, -40)}
    print("%-7s moved max %.1f mm" % (fid, mv.max() * 1000 / k))
    for r, i in rows.items():
        print("   dy %+4d  recede at 30/45/60mm: now %s  ref %s  push %s" % (r, " ".join("%3.0f" % Rc[i, x] for x in (30, 45, 60)),
              " ".join("%3.0f" % Rref[i, x] for x in (30, 45, 60)), " ".join("%3.0f" % Dm[i, x] for x in (30, 45, 60))))


def survey(D, ids, Rref):
    """손님마다 미는 양: 눈·광대 높이(코끝 +10~+45mm)에서 옆 40~60mm 의 평균과 가장 큰 값 (mm, 키 1.74 기준)"""
    out = []
    for f in ids:
        M = Model(f"{D}/{f}.bytes"); _, Dm, _ = field(M, Rref)
        r = (GY >= 10) & (GY <= 45); out.append((Dm[r][:, 40:61].mean(), Dm.max(), f))
    for mean, mx, f in sorted(out, reverse=True): print("%-8s mean %4.1f  max %4.1f mm" % (f, mean, mx))


if __name__ == "__main__":
    a = [x for x in sys.argv[1:] if not x.startswith("-")]; D = a[0]
    ids = a[1:] or sorted(f[:-6] for f in os.listdir(D) if f.endswith(".bytes"))
    Rref = ref_recede()
    if "-s" in sys.argv: survey(D, ids, Rref)
    else:
        for f in ids: round_face(D, f, Rref, "-n" in sys.argv)
