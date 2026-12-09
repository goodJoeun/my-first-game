# 뒷머리 윤곽 (짧은 머리): 뒤통수가 뒤로 부풀고 그 밑 뒷목이 꺼져 머리카락이 선반·헬멧처럼 보이는 것.
# 눈 높이 기준 뒤통수 기준선보다 많이 나온 만큼 당기고, 뒷목이 얇으면 채운다. sideskin 다음, maps 앞. 한 번만.
#   python hairshape.py <Characters 폴더> [id ...]
import sys, os, numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
from reshape import Model, sm, smooth

# 눈에서 위로 (m) → 뒤통수가 눈보다 뒤에 있는 거리 (m, 키 1.74 기준). 윤곽이 괜찮은 f_02·f_42 의 가운데.
REF_Y = np.array([-.10, -.08, -.06, -.04, -.02, 0, .02, .04, .06, .08, .10, .12])
REF_Z = np.array([.153, .156, .166, .178, .193, .202, .205, .206, .204, .196, .185, .168])
OUT, IN = .010, .012          # 기준선보다 이만큼 넘게 나오면 당기고, 이만큼 넘게 모자라면 채운다
SKIP = {"f_36", "f_44", "f_22", "f_05", "f_07", "f_24", "f_27", "f_31", "f_33", "f_39", "f_43", "haeun"}   # 모자, 이미 손본 사람, 긴 머리·묶은 머리·파마


def shape(D, fid):
    M = Model(f"{D}/{fid}.bytes"); P = M.P; sp = M.c.spots; k = P[:, 1].max() / 1.74
    ey = (np.array(sp["eye_left"]) + np.array(sp["eye_right"])) / 2; ch = np.array(sp["mole_chin"]); x = (P[:, 0] - ey[0]) / k; y = (P[:, 1] - ey[1]) / k; z = (P[:, 2] - ey[2]) / k
    if ((M.hair > .5) & (y < (ch[1] - ey[1]) / k - .03)).sum() > 40: print("%-7s long hair, skipped" % fid); return
    head = M.weight(lambda n: n in ("Head", "Neck")); arm = M.weight(lambda n: "Arm" in n or "Shoulder" in n)
    zb = np.array([-np.percentile(z[(np.abs(y - v) < .012) & (np.abs(x) < .06)], 2) for v in REF_Y]); d = zb - REF_Z
    tgt = np.where(d > OUT, REF_Z + OUT, np.where((d < -IN) & (REF_Y < -.03), REF_Z - IN, zb)); tgt = np.convolve(np.pad(tgt, 1, "edge"), [.25, .5, .25], "valid")
    zc = .11; s = np.interp(y, REF_Y, (tgt - zc) / np.maximum(zb - zc, 1e-3))
    w = sm(-z, zc, zc + .03) * sm(head, .2, .6) * (1 - sm(arm, .1, .4)) * sm(y, -.115, -.09) * (1 - sm(np.abs(x), .07, .11) * (y < -.03))
    Q = P.copy(); Q[:, 2] += ((-zc + (z + zc) * s) - z) * w * k
    dq = smooth(M.F, Q - P, 3, np.full(len(P), .5)); mv = dq[:, 2] / k * 1000
    print("%-7s back pulled in %4.1f mm, nape filled %4.1f mm" % (fid, max(mv.max(), 0), max(-mv.min(), 0)))
    if np.abs(mv).max() > 2: M.save(P + dq)


if __name__ == "__main__":
    D = sys.argv[1]; ids = sys.argv[2:] or sorted(f[:-6] for f in os.listdir(D) if f.endswith(".bytes"))
    for f in ids:
        if f not in SKIP: shape(D, f)
