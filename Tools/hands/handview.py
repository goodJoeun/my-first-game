# 손 미리보기: 작은 소프트웨어 렌더러 (numba). 모양·그림·요철을 여러 쪽에서 본다.
import numpy as np, numba as nb
from PIL import Image

@nb.njit(fastmath=True)
def raster(S, F, W, H):
    Z = np.full((H, W), 1e9); I = np.full((H, W), -1, np.int64); B = np.zeros((H, W, 3))
    for t in range(F.shape[0]):
        a, b, c = S[F[t, 0]], S[F[t, 1]], S[F[t, 2]]
        x0 = max(int(min(a[0], b[0], c[0])), 0); x1 = min(int(max(a[0], b[0], c[0])) + 1, W - 1); y0 = max(int(min(a[1], b[1], c[1])), 0); y1 = min(int(max(a[1], b[1], c[1])) + 1, H - 1)
        ar = (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0])
        if abs(ar) < 1e-12: continue
        for y in range(y0, y1 + 1):
            for x in range(x0, x1 + 1):
                px, py = x + .5, y + .5
                w1 = ((px - a[0]) * (c[1] - a[1]) - (py - a[1]) * (c[0] - a[0])) / ar; w2 = ((b[0] - a[0]) * (py - a[1]) - (b[1] - a[1]) * (px - a[0])) / ar; w0 = 1 - w1 - w2
                if w0 < -1e-6 or w1 < -1e-6 or w2 < -1e-6: continue
                z = w0 * a[2] + w1 * b[2] + w2 * c[2]
                if z < Z[y, x]: Z[y, x] = z; I[y, x] = t; B[y, x, 0] = w0; B[y, x, 1] = w1; B[y, x, 2] = w2
    return Z, I, B

def unit(v): return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-9)

def look(eye, at, up=(0, 0, 1)):
    z = unit(np.array(at, float) - eye); x = unit(np.cross(z, np.array(up, float))); y = np.cross(x, z); return np.stack([x, y, z])

def bil(T, uv):
    h, w = T.shape[:2]; x = np.clip(uv[:, 0] * w - .5, 0, w - 1.001); y = np.clip((1 - uv[:, 1]) * h - .5, 0, h - 1.001); i, j = x.astype(int), y.astype(int); a, b = (x - i)[:, None], (y - j)[:, None]
    i1, j1 = np.minimum(i + 1, w - 1), np.minimum(j + 1, h - 1)
    return T[j, i] * (1 - a) * (1 - b) + T[j, i1] * a * (1 - b) + T[j1, i] * (1 - a) * b + T[j1, i1] * a * b

def render(v, f, n, eye, at, up=(0, 0, 1), fov=30, W=700, H=700, ss=2, uv=None, tan=None, base=None, nrm=None, msk=None, lights=None, bg=(.16, .17, .19), color=(.80, .62, .52), key=1.0):
    R = look(np.array(eye, float), at, up); C = (v - eye) @ R.T; fl = .5 * H * ss / np.tan(np.radians(fov / 2))
    S = np.stack([W * ss / 2 + C[:, 0] / C[:, 2] * fl, H * ss / 2 - C[:, 1] / C[:, 2] * fl, C[:, 2]], 1)
    Z, I, B = raster(S, f, W * ss, H * ss); m = I >= 0; t = I[m]; b = B[m]; z = S[:, 2][f[t]]
    w = b / z; w /= w.sum(1, keepdims=True); mix = lambda a: np.einsum("ij,ijk->ik", w, a[f[t]])
    P, Nn = mix(v), unit(mix(n)); V = unit(np.array(eye) - P); alb = np.array(color)[None] ** 2.2 * np.ones((len(P), 1)); ao = np.ones((len(P), 1)); gl = np.full((len(P), 1), .42)
    if uv is not None:
        T = mix(uv)
        if base is not None: alb = bil(base, T) ** 2.2
        if msk is not None: k = bil(msk, T); ao = k[:, 1:2]; gl = .3 + .5 * k[:, 2:3]
        if nrm is not None and tan is not None:
            tn = mix(tan[:, :3]); sg = mix(tan[:, 3:]); tn = unit(tn - Nn * (tn * Nn).sum(1, keepdims=True)); bt = np.cross(Nn, tn) * np.sign(sg); q = bil(nrm, T) * 2 - 1; Nn = unit(tn * q[:, :1] + bt * q[:, 1:2] + Nn * np.maximum(q[:, 2:3], .2))
    L = lights or [((.35, .35, .9), (1.0, .98, .94), 2.3 * key), ((-.8, -.1, .35), (.75, .85, 1.0), .7 * key)]
    R0 = np.array(R); c = alb * ao * np.array([.20, .21, .23])
    for d, lc, inten in L:
        d = unit(d[0] * R[0] + d[1] * R[1] - d[2] * R[2]); nl = Nn @ d; wr = np.array([.34, .2, .14]); diff = np.clip((nl[:, None] + wr) / (1 + wr) ** 2, 0, 9)
        hv = unit(V + d); nh = np.clip((Nn * hv).sum(1), 0, 1)[:, None]; sp = gl; p = 2 ** (10 * sp + 1); fr = .028 + .97 * (1 - np.clip((V * hv).sum(1), 0, 1))[:, None] ** 5
        c = c + np.array(lc) * inten * (alb * diff / 3.1416 * 1.0 + fr * (p + 8) / 25 * nh ** p * np.clip(nl, 0, 1)[:, None] / 3) * (.4 + .6 * ao)
    c = c / (1 + c * .25)
    im = np.ones((H * ss, W * ss, 3)) * np.array(bg) ** 2.2; im[m] = c; im = im.reshape(H, ss, W, ss, 3).mean((1, 3)); return Image.fromarray((np.clip(im, 0, 1) ** (1 / 2.2) * 255).astype(np.uint8))

VIEWS = {"등": ((10, 70, 520), (10, 70, 0), (0, 1, 0)), "바닥": ((10, 70, -520), (10, 70, 0), (0, 1, 0)), "엄지 쪽": ((520, 70, 60), (0, 70, 0), (0, 1, 0)), "1인칭": ((-40, -330, 330), (5, 70, 0), (0, 1, 0)), "새끼 쪽": ((-480, 70, 140), (0, 70, 0), (0, 1, 0)), "손끝": ((120, 420, 260), (10, 90, 0), (0, 0, 1))}
def sheet(v, f, n, path, names=None, size=560, cols=3, **k):
    ims = [render(v, f, n, np.array(VIEWS[a][0], float), VIEWS[a][1], VIEWS[a][2], W=size, H=size, **k) for a in (names or VIEWS)]
    r = (len(ims) + cols - 1) // cols; o = Image.new("RGB", (size * cols, size * r))
    for i, im in enumerate(ims): o.paste(im, (i % cols * size, i // cols * size))
    o.save(path, quality=92)
if __name__ == "__main__":
    d = np.load("D:/sdgen/hand/shape.npz"); sheet(d["v"], d["f"], d["n"], "D:/sdgen/hand/shape.jpg")
