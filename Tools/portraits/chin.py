# 턱끝을 앞으로 채운다 (옆얼굴의 '주둥이').
#   사진에서 만든 손님은 아랫입술 바로 밑에서 얼굴이 45° 로 목까지 비스듬히 빠진다: 턱끝(pogonion)이 없어 옆·뒤쪽 옆에서 입이
#   주둥이처럼 튀어나와 보였다 (12-16 사용자: "옆태가 너무 이상, 입이 너무 나와 있다"). 아랫입술·턱 높이의 가로 단면도 앞이 좁은
#   V 자였다 (기준 인체는 넓은 U 자). 기준 인체(Reference_Human_Relaxed.obj)의 아래 얼굴 모양을 입 높이에 맞춰 옮겨 와,
#   아랫입술 아래에서 모델이 기준보다 뒤에 있는 만큼(GAIN)만 앞으로 민다. 앞으로만 민다 (뒤로 당기지 않는다).
#   입술·입꼬리·입 위는 그대로, 턱 밑은 목 쪽으로 차츰 덜. 앞면에서 깊이 들어간 정점(목 뒤·귀 뒤)은 그대로.
#   높이는 입 가운데(mouths.json)에 맞춘다: 기준 인체는 입술 홈이 없는 마네킹이라 입 높이를 옆선이 꺾이는 곳(코끝 아래 40.5mm)으로 둔다.
#   python chin.py [id ...] [-n] [-s]   -n: 고치지 않고 chin_prev/<id>.jpg 에 전·후.  -s: 손님마다 미는 양만
#   고친 뒤: jaw.py (턱 가중치), maps.py (노멀·AO), mouthtex.py (입 자리 z). maps.py 는 lids.json 의 eyes 를 지우니 되살린다.
import os, sys, json
import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter, map_coordinates
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import npr
from reshape import Model, sm
from relief import spot
from round import REF, nose_tip, hold

D = os.path.normpath(os.path.join(HERE, "../../Assets/Resources/Characters"))
GAIN = .7          # 기준보다 모자란 만큼의 이 비율만 (기준은 마네킹: 그대로 맞추지 않는다)
CAP = 20.          # 가장 많이 미는 양 (mm, 키 1.74 기준)
REF_STO = 40.5     # 기준 인체의 입 높이: 코끝 아래 (mm)
REF_ME = 46.       # 기준 인체의 턱 밑(턱끝 앞면이 턱 밑으로 가파르게 꺾이기 시작하는 곳): 입 아래 (mm)
LONGER = 1.2       # 턱이 짧은 손님은 기준 쪽으로 이만큼까지만 늘인다 (더 늘이면 목에 그려진 그늘이 턱 앞으로 나온다)
GX = np.arange(-90, 91)        # 가운데 기준 가로 (mm)
GB = np.arange(-10, 121)       # 입 아래 (mm, +아래)
V0, V1 = 5., 13.               # 입 아래 V0~V1 에서 차츰 밀기 시작
V2, V3 = -3., 9.               # 새 턱 밑에서 V2~V3 에서 차츰 그친다 (목은 그대로: 턱 밑에 혹이 지지 않게)
X0, X1 = 36., 58.              # 가운데에서 X0~X1 사이에서 차츰 그친다 (귀 쪽)
BEHIND0, BEHIND1 = 10., 45.    # 앞면에서 이만큼(mm) 뒤부터 덜 민다 → 다 안 민다


def depth(P, F, x0, ysto, k):
    """입 높이 기준 1mm 칸마다 앞에서 처음 닿는 면의 z (m). 줄 = GB(입 아래), 칸 = GX"""
    XY = np.stack([(P[:, 0] - x0) / k * 1000 - GX[0], (ysto - P[:, 1]) / k * 1000 - GB[0]], 1)
    return npr.raster(XY, P[:, 2], F, P[:, 2:3], len(GX), len(GB))[..., 0]


def ref_shape():
    """기준 인체: 입 아래 칸마다 앞면 z (mm), 입 높이 가운데 기준"""
    V, F = [], []
    for ln in open(REF):
        if ln.startswith("v "): V.append([float(a) for a in ln.split()[1:4]])
        elif ln.startswith("f "):
            ids = [int(a.split("/")[0]) - 1 for a in ln.split()[1:]]
            for t in range(1, len(ids) - 1): F.append([ids[0], ids[t], ids[t + 1]])
    V = np.array(V); F = np.array(F); k = V[:, 1].max() / 1.74; nt = nose_tip(V, k)
    Z = depth(V, F, 0.0, nt[1] - REF_STO / 1000 * k, k)
    return Z / k * 1000


def menton(prof):
    """가운데 옆선(입 아래 칸마다 z mm)에서 턱 밑: 턱끝 앞면이 턱 밑으로 가파르게(1mm 내려갈 때 1mm 넘게 뒤로) 꺾이기 시작하는 곳
    (입 아래 mm). 아랫입술 밑 오목한 곳(입 아래 ~24mm 까지)은 건너뛴다. 꺾이는 곳이 없으면(턱이 목까지 완만한 손님) REF_ME."""
    z = hold(prof[None])[0]; b = GB.astype(float)
    sl = np.gradient(gaussian_filter(z, 1.5))       # mm/mm (아래로 갈수록 뒤로 가면 음수)
    steep = np.nonzero((b > 24) & (b < 70) & (sl < -1.0))[0]
    return float(b[steep[0]]) if len(steep) else REF_ME


def field(M, mouth, Zref):
    P = M.P; k = P[:, 1].max() / 1.74; sp = M.c.spots
    x0 = (np.array(sp["eye_left"])[0] + np.array(sp["eye_right"])[0]) / 2; ysto = mouth[1]
    Fc = M.F if M.hair is None else M.F[(M.hair[M.F] < .3).all(1)]
    Z = depth(P, Fc, x0, ysto, k) / k * 1000
    c = len(GX) // 2
    me0 = menton(Z[:, c])
    # 기준을 세로로 줄이거나 늘여 기준의 턱 밑을 모델의 턱 밑 가까이에: 턱이 짧은 손님은 LONGER 배까지만 기준 쪽으로 늘인다
    sc = np.clip(REF_ME / me0, 1 / LONGER, LONGER); me = REF_ME / sc
    rows = np.interp((GB * sc - GB[0]), np.arange(len(GB)), np.arange(len(GB)))
    Zr = map_coordinates(np.nan_to_num(Zref, nan=-999.), [np.repeat(rows[:, None], len(GX), 1), np.tile(np.arange(len(GX), dtype=float), (len(GB), 1))], order=1, mode="nearest")
    Zr[Zr < -500] = np.nan
    # 아랫입술 앞 (입 아래 3~14mm 가운데 ±3mm 에서 가장 앞) 에 기준을 맞춘다
    li = (GB >= 3) & (GB <= 14); ref_li = np.nanmax(Zr[li][:, c - 3:c + 4]); mod_li = np.nanmax(Z[li][:, c - 3:c + 4])
    T = Zr - ref_li + mod_li
    Dm = np.clip(np.nan_to_num(T - Z, nan=0.0), 0, None)
    Dm = Dm * GAIN
    gb = GB[:, None].astype(float); ax = np.abs(GX)[None].astype(float)
    Dm *= sm(gb, V0, V1) * (1 - sm(gb, me + V2, me + V3)) * (1 - sm(ax, X0, X1))
    Dm = gaussian_filter(Dm, 3.5)
    Dm = np.minimum(Dm, CAP)
    Zh = hold(Z)                                    # 얼굴 밖은 이웃 값으로 (깊이 비교용)

    def move(Q):
        gx = (Q[:, 0] - x0) / k * 1000 - GX[0]; gy = (ysto - Q[:, 1]) / k * 1000 - GB[0]
        d = map_coordinates(Dm, [gy, gx], order=1, mode="constant", cval=0)
        zf = map_coordinates(Zh, [gy, gx], order=1, mode="nearest")
        behind = zf - Q[:, 2] / k * 1000
        t = 1 - sm(behind, BEHIND0, BEHIND1)
        out = Q.copy(); out[:, 2] += d * t / 1000 * k; return out
    move.me, move.sc = me0, sc
    return move, Dm, Z, T


def chin(fid, mouth, Zref, mode=None):
    M = Model(f"{D}/{fid}.bytes"); move, Dm, Z, T = field(M, mouth, Zref)
    Q = move(M.P)
    if M.hair is not None: Q = np.where((M.hair > .5)[:, None], M.P, Q)
    k = M.P[:, 1].max() / 1.74; mv = np.linalg.norm(Q - M.P, axis=1) / k * 1000
    c = len(GX) // 2
    prof = "  ".join("%d:%+.0f" % (b, Dm[GB.tolist().index(b), c]) for b in (15, 25, 35, 45, 55))
    print("%-8s 턱 밑 %4.1f (기준 x%.2f) 가장 많이 %4.1f mm  가운데(입 아래 mm:민 양) %s" % (fid, move.me, move.sc, mv.max(), prof))
    if mode == "s": return mv.max()
    if mode == "n":
        sp = M.c.spots; ey = (np.array(sp["eye_left"]) + np.array(sp["eye_right"])) / 2; cen = (ey[0], ey[1] - .05 * k, ey[2] - .06 * k)
        rows = [np.hstack([npr.view(A, M.F, yaw=a, center=cen, span=.30 * k, W=240, H=240) for a in (0, 45, 90, 135, -90)]) for A in (M.P, Q)]
        os.makedirs("chin_prev", exist_ok=True); Image.fromarray(np.vstack(rows)).save(f"chin_prev/{fid}.jpg", quality=90)
        return mv.max()
    lk = M.lock_points(); M.save(Q, move(lk) if lk is not None else None)
    P = M.P
    for nm, p in M.c.spots.items():                                         # 턱의 점·흉터도 같이
        p = np.array(p); i = np.argsort(np.linalg.norm(P - p, axis=1))[:4]; q = p + (Q[i] - P[i]).mean(0)
        if np.linalg.norm(q - p) > 1e-5: spot(M.path, nm, q)
    return mv.max()


if __name__ == "__main__":
    mouths = {r["id"]: r for r in json.load(open(f"{D}/mouths.json"))["mouths"]}
    a = [x for x in sys.argv[1:] if not x.startswith("-")]
    ids = a or sorted(f[:-6] for f in os.listdir(D) if f.endswith(".bytes"))
    mode = "n" if "-n" in sys.argv else "s" if "-s" in sys.argv else None
    Zref = ref_shape()
    for f in ids:
        if f not in mouths: print(f, "입 자리 없음 (mouthtex.py)"); continue
        chin(f, mouths[f]["mouth"], Zref, mode)
