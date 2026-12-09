# 손님 모델을 게임처럼 팔을 내리고(벌어진 각도 6도) 앞뒤로 흔든 자세로 그려 본다 (선형 스키닝, 팔만).
# 사용: python pose_view.py <Characters 폴더> 출력.jpg id ...      열: 선 자세 앞·3/4·뒤, 팔 앞으로 25도(앞·옆), 팔 뒤로 20도(뒤), 상반신 확대
import sys, os, numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import npr
from chr_io import Chr
from PIL import Image


def rot(ax, a):
    c, s = np.cos(a), np.sin(a)
    return np.array([[c, -s, 0], [s, c, 0], [0, 0, 1.]]) if ax == "z" else np.array([[1, 0, 0], [0, c, -s], [0, s, c]])


def pose(c, spread, swing):
    J = {n: p for n, _, p in c.bones}; bi = {n: i for i, (n, _, _) in enumerate(c.bones)}; W = c.W; P = c.P.copy(); N = c.N.copy(); x0 = J["Chest"][0]
    for s in "LR":
        S = J["UpperArm_" + s]; d = J["Hand_" + s] - S; sd = np.sign(S[0] - x0); op = np.arctan2(abs(d[0]), -d[1])
        R = rot("x", -np.radians(swing) * (1 if s == "R" else -1)) @ rot("z", -(op - np.radians(spread)) * sd)
        aw = sum(W[:, i] for n, i in bi.items() if n.endswith("_" + s) and ("Arm" in n or "Hand" in n))[:, None]
        P = P + aw * ((P - S) @ R.T + S - P); N = N + aw * (N @ R.T - N)
    return P, N / (np.linalg.norm(N, axis=1, keepdims=True) + 1e-9)


if __name__ == "__main__":
    D, dst, ids = sys.argv[1], sys.argv[2], sys.argv[3:]
    rows = []
    for f in ids:
        c = Chr(f"{D}/{f}.bytes"); tex = np.array(Image.open(f"{D}/{f}_tex.jpg").convert("RGB")) / 255.; H = c.P[:, 1].max(); J = {n: p for n, _, p in c.bones}
        cen = (0, H * .74, 0); r = []
        P, N = pose(c, 6, 0)
        r += [npr.view(P, c.F, None, y, cen, H * .62, 330, 400, N, c.UV, tex) for y in (0, 40, 180)]
        P, N = pose(c, 6, 25)
        r += [npr.view(P, c.F, None, y, cen, H * .62, 330, 400, N, c.UV, tex) for y in (0, 90)]
        P, N = pose(c, 6, -20)
        r += [npr.view(P, c.F, None, 180, cen, H * .62, 330, 400, N, c.UV, tex)]
        rows.append(np.concatenate(r, 1))
    Image.fromarray(np.concatenate(rows, 0)).save(dst, quality=90)
