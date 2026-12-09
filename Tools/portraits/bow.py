# 게임 자세(팔 6도)에서 팔 바깥선이 얼마나 휘었나: 어깨 아래~손목 위의 바깥 윤곽이 곧은 줄에서 벗어난 최대 (cm, + 불룩 / - 잘록). 사용: python bow.py <폴더> id ...
import sys, os, numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import pose_view as pv
from chr_io import Chr


def bow(c):
    J = {n: p for n, _, p in c.bones}; P, _ = pv.pose(c, 6, 0); x0 = J["Chest"][0]; out = []
    for s in "LR":
        S, Hd = J["UpperArm_" + s], J["Hand_" + s]; sd = np.sign(S[0] - x0); L = np.linalg.norm(Hd - S); y0, y1 = S[1] - .07, S[1] - L * .88
        ys = np.arange(y1, y0, .01); xs = np.array([(sd * (P[np.abs(P[:, 1] - y) < .006, 0] - x0)).max() for y in ys])
        d = xs - np.interp(ys, [ys[0], ys[-1]], [xs[0], xs[-1]]); out.append((d.max() * 100, d.min() * 100))
    return max(o[0] for o in out), min(o[1] for o in out)


if __name__ == "__main__":
    for f in sys.argv[2:]: print(f, "bulge %+.1f dip %+.1f" % bow(Chr(f"{sys.argv[1]}/{f}.bytes")))
