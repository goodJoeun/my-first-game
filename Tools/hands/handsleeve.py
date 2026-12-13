# 흰 반팔 셔츠의 소매: 어깨에서 17.5cm 까지 (CCTV 속 점원과 같은 길이). 팔보다 조금 넓고, 단은 접어 박았고, 겨드랑이에서 주름이 번진다.
import numpy as np, handshape as hs, handview as hv
from handskin import fbm, vn, cells, tangents
import numba as nb
HEM, TOPY = -272.0 - 152.0, -604.0
W, H = 1024, 512
A = hs.A_PROF[np.argsort(hs.A_PROF[:, 0])]
TH0 = np.radians(-60)                                # 안쪽 솔기 (손바닥 쪽·새끼 쪽)

@nb.njit(parallel=True)
def folds(th, y):
    """성긴 주름 (mm): 천이 크게 접힌 것"""
    o = np.zeros(th.shape)
    for q in nb.prange(len(o)):
        t, u = th[q], (y[q] + 424.0) / 60.0; c, s = np.cos(t), np.sin(t); w = .5 * vn(c * 1.3 + 7, s * 1.3, u * .7, 3)
        # 겨드랑이(안쪽)에서 비스듬히 번지는 주름
        ar = np.exp(-((np.arctan2(np.sin(t + 1.6), np.cos(t + 1.6))) / 1.5) ** 2); ph = u * 1.15 + 1.9 * np.abs(np.sin((t + 1.6) / 2)) + w; r = np.sin(ph * 6.2832 * .62)
        o[q] = (2.6 * ar + 1.0) * (r * abs(r) ** .4) * min(1.0, -u * .55 + .15 if u < 0 else .0) * .9 + 1.6 * np.sin(2 * t + 1.1 + u) * .8 + 1.1 * vn(c * 1.8, s * 1.8, u * .9, 9)
    return o

@nb.njit(parallel=True)
def fine(a, y):
    """잔주름·박음질·올 (mm). a: 둘레를 따라간 길이"""
    o = np.zeros((len(a), 2))
    for q in nb.prange(len(a)):
        d = -(y[q] + 424.0); x = a[q]; h = .55 * fbm(x * .035, d * .05, 1.0, 21, 4); h += .40 * (1 - abs(vn(x * .05 + d * .03, d * .02, 4.0, 33))) ** 4
        h += .022 * np.cos(x * 6.2832 / .62) * np.cos(d * 6.2832 / .62)
        st = 0.0
        # 단: 18mm 접어 박음. 접힌 자리는 도톰하다
        h += .55 * (1.0 if d < 18.0 else np.exp(-(d - 18.0) / .5)) + .30 * np.exp(-(d / 1.0) ** 2)
        for at in (16.2,):
            k = np.exp(-((d - at) / .55) ** 2); on = .5 + .5 * np.cos(x * 6.2832 / 2.6); st = max(st, k * on); h -= .28 * k * (1 - on * .55)
        h -= .16 * np.exp(-((d - 16.2) / 1.6) ** 2) * (.5 + .5 * np.sin(x * .55 + 2 * vn(x * .08, 0.0, 0.0, 5)))
        o[q, 0] = h; o[q, 1] = st
    return o

def radius(th, y):
    i = lambda j: np.interp(y, A[:, 0], A[:, j]); s = np.sin(th); rz = np.where(s > 0, i(2), i(3)); e = (np.abs(np.cos(th) / i(1)) ** 2 + np.abs(s / rz) ** 2) ** -.5
    g = np.interp(y, [-604, -540, -480, HEM], [5, 5, 6.5, 8.5]); return e + g, i(4)

def surf(th, y, dr=0.0):
    r, cz = radius(th, y); r = r + folds(th, y) + dr; tilt = 5.0 * np.sin(th - .6) * np.clip((y + 500) / 76, 0, 1); return np.stack([r * np.cos(th), y + tilt, r * np.sin(th) + cz], 1)

def build(nt=112, ny=40):
    us = np.concatenate([np.linspace(0, 1, ny) ** 1.15]); ys = HEM + (TOPY - HEM) * us; rows = []
    # 안쪽(단 속) 35mm → 단 끝 → 바깥 → 어깨에서 오므려 닫는다
    for k in (34, 22, 10, 2.0): rows.append((HEM - k, -2.4, k))
    rows.append((HEM - .0, -1.2, 0))
    for y in ys[0:]: rows.append((y - .4, 0.0, None))
    th = np.linspace(0, 2 * np.pi, nt + 1) + TH0; V, U = [], []
    for j, (y, dr, ins) in enumerate(rows):
        p = surf(th, np.full(nt + 1, y), dr); V.append(p); v_ = (-(y - HEM)) / (HEM - TOPY); U.append(np.stack([(th - TH0) / (2 * np.pi), np.full(nt + 1, np.clip(.03 + v_ * .94, 0, 1) if ins is None else .015)], 1))
    for s in (.8, .45, 0.02): q = V[-1].copy(); c = q.mean(0); q = c + (q - c) * s; q[:, 1] -= 4; V.append(q); U.append(U[-1].copy())
    V, U = np.concatenate(V), np.concatenate(U); n = nt + 1; f = []
    for j in range(len(V) // n - 1):
        for i in range(nt): a, b, c, d = j * n + i, j * n + i + 1, (j + 1) * n + i, (j + 1) * n + i + 1; f += [(a, c, b), (b, c, d)]
    f = np.array(f); fn = np.cross(V[f[:, 1]] - V[f[:, 0]], V[f[:, 2]] - V[f[:, 0]]); N = np.zeros_like(V)
    for k in range(3): np.add.at(N, f[:, k], fn)
    g = np.arange(len(V)).reshape(-1, n); s = N[g[:, 0]] + N[g[:, -1]]; N[g[:, 0]] = N[g[:, -1]] = s; N = hv.unit(N); m = len(rows) // 2 + 10; r = V[g[m]] - V[g[m]].mean(0)
    if (N[g[m]] * r).sum() < 0: f = f[:, ::-1]; N = -N
    return V, f, N, U, tangents(V, N, U, f)

def maps():
    u, v = np.meshgrid((np.arange(W) + .5) / W, 1 - (np.arange(H) + .5) / H); y = HEM - (v - .03) / .94 * (HEM - TOPY); L = 2 * np.pi * 51.0
    def h(du=0., dy=0.): return fine((u * L + du).ravel(), (y + dy).ravel())
    e = .12; q = h(); hx = (h(e)[:, 0] - h(-e)[:, 0]) / (2 * e); hv_ = -(h(0, e)[:, 0] - h(0, -e)[:, 0]) / (2 * e)      # v 는 어깨 쪽으로 커진다
    n = hv.unit(np.stack([-hx * .9, -hv_ * .9, np.ones(len(hx))], 1)).reshape(H, W, 3); d = (HEM - y)
    base = np.ones((H, W, 3)) * np.array([.865, .872, .875]); st = q[:, 1].reshape(H, W); base *= (1 - .05 * st)[..., None]; base *= (1 + .020 * (q[:, 0].reshape(H, W) - .4))[..., None]
    # 땀과 손때로 아주 조금 누런 단
    base *= 1 - np.array([.0, .012, .035]) * np.exp(-(d / 10) ** 2)[..., None]; inside = v < .022; base[inside] *= .55
    seam = np.exp(-((u * L - 1.2) / .8) ** 2) + np.exp(-(((1 - u) * L - 1.2) / .8) ** 2); base *= (1 - .10 * seam)[..., None]
    m = np.stack([np.zeros((H, W)), np.where(inside, .45, 1 - .25 * seam), np.full((H, W), .10)], 2); return np.clip(base, 0, 1), n * .5 + .5, m

if __name__ == "__main__":
    from PIL import Image
    V, f, N, U, T = build(); b, n, m = maps(); print(len(V), len(f))
    M = dict(np.load("D:/sdgen/hand/mix_mesh.npz")); L = lambda t: np.asarray(Image.open(f"D:/sdgen/hand/mix_{t}.png").convert("RGB"), float) / 255
    o = Image.new("RGB", (1500, 1000))
    for i, e in enumerate(((0, -400, 900), (900, -400, 0), (-500, -100, 700), (0, -400, -900), (-900, -400, 0), (350, 120, 500))):
        k = dict(fov=26 if i != 5 else 40, W=500, H=500); at = (0, -430, 0)
        a = hv.render(V, f, N, np.array(e, float), at, (0, 1, 0), uv=U, tan=T, base=b, nrm=n, msk=m, **k); z = hv.render(M["v"], M["f"], M["n"], np.array(e, float), at, (0, 1, 0), uv=M["uv"], tan=M["t"], base=L("tex"), nrm=L("nrm"), msk=L("msk"), **k); o.paste(a if i % 2 == 0 else z, (i % 3 * 500, i // 3 * 500))
    o.save("D:/sdgen/hand/sleeve.jpg", quality=92)
