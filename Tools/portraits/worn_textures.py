# 사물의 사용감에 쓰는 이어지는 무늬 (Assets/Art/Textures/Worn). NightWorn.shader 가 세 방향에서 입힌다.
#   worn_mask.png    R 큰 얼룩(때·햇빛 바램)  G 긁힌 자국(가는 선)  B 손때·닦은 자국(매끈함)  A 잔점(칠 벗겨짐·먼지)
#   worn_normal.png  완만한 굽음 + 긁힌 자국 + 잔결 (RGB, 선형)
# 사용: python worn_textures.py <출력 폴더>
import sys, os
import numpy as np
from PIL import Image, ImageDraw
from scipy.ndimage import gaussian_filter, zoom

N = 1024; rng = np.random.default_rng(21); out = sys.argv[1]; os.makedirs(out, exist_ok=True)


def blur(a, s): return gaussian_filter(a, s, mode="wrap")
def norm(a, lo=1, hi=99): p, q = np.percentile(a, [lo, hi]); return np.clip((a - p) / (q - p), 0, 1)


def fbm(s0, octaves, gain=.55):
    o = np.zeros((N, N)); amp = 1; s = s0
    for _ in range(octaves): b = blur(rng.normal(size=(N, N)), s); o += amp * b / b.std(); amp *= gain; s /= 2
    return o


big = norm(fbm(90, 6)); fine = norm(fbm(6, 4, .7)); cloud = norm(fbm(36, 5))
# 긁힌 자국: 여러 방향의 가늘고 긴 선 (가장자리를 넘으면 반대편에서 이어진다)
S = 2; im = Image.new("L", (N * S, N * S), 0); d = ImageDraw.Draw(im)
for k in range(240):
    x, y = rng.uniform(0, N * S, 2); a = rng.normal(0, .55) + (np.pi / 2 if rng.random() < .25 else 0); L = rng.exponential(130) * S * .5 + 14; w = 1 if rng.random() < .8 else 2; v = int(rng.uniform(40, 255)); bend = rng.normal(0, .12)
    pts = [(x + np.cos(a + bend * t) * L * t, y + np.sin(a + bend * t) * L * t) for t in np.linspace(0, 1, 8)]
    for ox in (-N * S, 0, N * S):
        for oy in (-N * S, 0, N * S): d.line([(px + ox, py + oy) for px, py in pts], fill=v, width=w)
scr = np.asarray(im.resize((N, N), Image.BOX)).astype(float) / 255 * (.35 + .65 * cloud)
# 손때: 손가락이 스친 둥근 자국과 닦은 결
sm = np.zeros((N, N)); yy, xx = np.mgrid[0:N, 0:N]
for k in range(46):
    cx, cy = rng.uniform(0, N, 2); rx, ry = rng.uniform(16, 46), rng.uniform(10, 26); a = rng.uniform(0, np.pi); dx = (xx - cx + N / 2) % N - N / 2; dy = (yy - cy + N / 2) % N - N / 2; u = (dx * np.cos(a) + dy * np.sin(a)) / rx; v = (-dx * np.sin(a) + dy * np.cos(a)) / ry; m = np.clip(1.15 - u * u - v * v, 0, 1); sm = np.maximum(sm, m * rng.uniform(.4, 1) * (.75 + .25 * np.sin(v * ry * 1.1)))
wipe = blur(rng.normal(size=(N, N)), (1.2, 60)); wipe = norm(wipe); smudge = np.clip(.50 * cloud + .30 * wipe + .45 * sm, 0, 1)
speck = np.clip(norm(fine, 55, 99.6) ** 2 * 1.1, 0, 1); Image.fromarray((np.stack([big, np.clip(scr * 1.4, 0, 1), norm(smudge, .5, 99.5), norm(.55 * fine + .45 * speck)], -1) * 255 + .5).astype(np.uint8), "RGBA").save(f"{out}/worn_mask.png")
# 노멀: 높이 = 완만한 굽음(판이 완전히 평평하지 않다) + 긁힘(패임) + 잔결
h = blur(rng.normal(size=(N, N)), 70); h = h / h.std() * 3.4; h2 = blur(rng.normal(size=(N, N)), 16); h += h2 / h2.std() * .42; g = blur(rng.normal(size=(N, N)), 1.1); h += g / g.std() * .055; h -= blur(scr, .7) * .9
gx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) / 2; gy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) / 2; n = np.stack([-gx, gy, np.ones_like(h) * 1.0], -1); n /= np.linalg.norm(n, axis=-1, keepdims=True); Image.fromarray(((n * .5 + .5) * 255 + .5).astype(np.uint8)).save(f"{out}/worn_normal.png")
print("ok", np.abs(gx).mean())
