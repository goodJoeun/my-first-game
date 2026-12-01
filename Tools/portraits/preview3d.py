# Characters/{id}.bytes + _tex.jpg 를 앞·옆·뒤에서 그려 본다 (간단한 소프트웨어 렌더). 사용: python preview3d.py D:/game 출력.jpg id ...
import sys, os, struct, numpy as np
from PIL import Image, ImageDraw
sys.argv += []
game, dst, ids = sys.argv[1], sys.argv[2], sys.argv[3:]
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))


def load(fid):
    d = open(os.path.join(game, "Assets/Resources/Characters", fid + ".bytes"), "rb").read()
    nv, ni, nb, ns = struct.unpack_from("<iiii", d, 4); o = 20
    V = np.frombuffer(d, "<f4", nv * 3, o).reshape(-1, 3); o += nv * 12
    N = np.frombuffer(d, "<f4", nv * 3, o).reshape(-1, 3); o += nv * 12
    UV = np.frombuffer(d, "<f4", nv * 2, o).reshape(-1, 2); o += nv * 8
    BI = np.frombuffer(d, np.uint8, nv * 4, o).reshape(-1, 4); o += nv * 4
    BW = np.frombuffer(d, "<f4", nv * 4, o).reshape(-1, 4); o += nv * 16
    I = np.frombuffer(d, "<i4", ni * 3, o).reshape(-1, 3); o += ni * 12
    bones = []
    for _ in range(nb):
        L = d[o]; name = d[o + 1:o + 1 + L].decode(); o += 1 + L
        p, x, y, z = struct.unpack_from("<i3f", d, o); o += 16; bones.append((name, p, (x, y, z)))
    spots = {}
    for _ in range(ns):
        L = d[o]; name = d[o + 1:o + 1 + L].decode(); o += 1 + L
        spots[name] = struct.unpack_from("<3f", d, o); o += 12
    tex = np.array(Image.open(os.path.join(game, "Assets/Resources/Characters", fid + "_tex.jpg")).convert("RGB")).astype(np.float32) / 255
    return V, N, UV, BI, BW, I, bones, spots, tex


def render(V, N, UV, I, tex, yaw, W=300, Hh=420, weights=None):
    c, s = np.cos(np.radians(yaw)), np.sin(np.radians(yaw))
    R = np.array([[c, 0, s], [0, 1, 0], [-s, 0, c]])
    P = V @ R.T; Nn = N @ R.T
    sc = Hh / 1.9
    X = W / 2 - P[:, 0] * sc   # 카메라가 +z 에서 -z 를 본다 → 화면 오른쪽 = -x
    Y = Hh - 10 - P[:, 1] * sc
    img = np.full((Hh, W, 3), 0.85, np.float32); zb = np.full((Hh, W), -1e9)
    TH, TW = tex.shape[:2]
    light = np.clip(Nn @ np.array([-0.3, 0.4, 0.85]) / 1.0, 0.15, 1)
    for t in I:
        xs, ys = X[t], Y[t]
        if (xs[1] - xs[0]) * (ys[2] - ys[0]) - (xs[2] - xs[0]) * (ys[1] - ys[0]) > 0: pass
        x0, x1 = int(max(xs.min(), 0)), int(min(xs.max() + 1, W - 1)); y0, y1 = int(max(ys.min(), 0)), int(min(ys.max() + 1, Hh - 1))
        if x1 < x0 or y1 < y0: continue
        gx, gy = np.meshgrid(np.arange(x0, x1 + 1) + 0.5, np.arange(y0, y1 + 1) + 0.5)
        den = (ys[1] - ys[2]) * (xs[0] - xs[2]) + (xs[2] - xs[1]) * (ys[0] - ys[2])
        if abs(den) < 1e-9: continue
        l0 = ((ys[1] - ys[2]) * (gx - xs[2]) + (xs[2] - xs[1]) * (gy - ys[2])) / den
        l1 = ((ys[2] - ys[0]) * (gx - xs[2]) + (xs[0] - xs[2]) * (gy - ys[2])) / den
        l2 = 1 - l0 - l1
        m = (l0 >= 0) & (l1 >= 0) & (l2 >= 0)
        z = l0 * P[t[0], 2] + l1 * P[t[1], 2] + l2 * P[t[2], 2]
        zs = zb[y0:y1 + 1, x0:x1 + 1]; m &= z > zs
        if not m.any(): continue
        zs[m] = z[m]
        if weights is not None: col = (l0[..., None] * weights[t[0]] + l1[..., None] * weights[t[1]] + l2[..., None] * weights[t[2]])
        else:
            u = l0 * UV[t[0], 0] + l1 * UV[t[1], 0] + l2 * UV[t[2], 0]; v = l0 * UV[t[0], 1] + l1 * UV[t[1], 1] + l2 * UV[t[2], 1]
            col = tex[np.clip(((1 - v) * TH).astype(int), 0, TH - 1), np.clip((u * TW).astype(int), 0, TW - 1)]
        sh = l0 * light[t[0]] + l1 * light[t[1]] + l2 * light[t[2]]
        img[y0:y1 + 1, x0:x1 + 1][m] = (col * (0.35 + 0.65 * sh[..., None]))[m]
    return img


PAL = np.array([[1, 0, 0], [0, 1, 0], [0, 0, 1], [1, 1, 0], [1, 0, 1], [0, 1, 1], [1, .5, 0], [.5, 0, 1], [0, .5, .3], [.6, .3, .1], [.2, .2, .2], [1, .6, .8], [.5, .8, 1]], np.float32)
rows = []
for fid in ids:
    V, N, UV, BI, BW, I, bones, spots, tex = load(fid)
    wcol = (PAL[BI] * BW[..., None]).sum(1)
    views = [render(V, N, UV, I, tex, y) for y in (0, 40, 90, 180)] + [render(V, N, UV, I, tex, 0, weights=wcol)]
    row = np.concatenate(views, 1)
    rows.append(row)
    print(fid, 'bones', [(b[0], tuple(round(c, 2) for c in b[2])) for b in bones][:13])
im = Image.fromarray((np.concatenate(rows, 0) * 255).astype(np.uint8))
im.save(dst, quality=88)
