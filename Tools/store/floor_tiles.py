# 매장 바닥 질감 (12-13 개편, Docs/PLAN_STORE_REBRAND.md): 요즘 체인 편의점의 60cm 연회색 포세린 타일.
# 예전 40cm 테라조(ambientCG Tiles043)는 알갱이가 보이는 옛 동네 가게 바닥이었다.
# 한 장 = 3.6m (6x6 타일). 무늬가 거의 없어 손님 그림자 단서(계산대 앞 바닥)가 더 또렷하다.
# 출력: Assets/Art/Textures/Floor_Porcelain/Floor_Porcelain_{Color.jpg, Normal.jpg, MetalSmooth.png}
#   Color: 연회색, 타일마다 아주 조금 다른 톤, 옅은 얼룩 / Normal(OpenGL): 줄눈만 들어갔다 / MetalSmooth: 금속 0, 매끈함 A (광택 타일, 줄눈은 거칠다)
# 사용: python Tools/store/floor_tiles.py
import os
import numpy as np
from PIL import Image, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "..", "..", "Assets", "Art", "Textures", "Floor_Porcelain")
N, TILES, SS = 1024, 6, 3                 # 결과 크기, 한 장의 타일 수, 크게 그려 줄이는 배율
M = N * SS
rng = np.random.default_rng(1213)


def smooth_noise(size, cells, rng):
    # 이어 붙여도 이음매가 없는 부드러운 잡음 (작은 격자를 둥글게 감아 키운다)
    g = rng.normal(size=(cells, cells)).astype(np.float32)
    g = np.tile(g, (3, 3))
    im = Image.fromarray(((g - g.min()) / (np.ptp(g) + 1e-9) * 255).astype(np.uint8)).resize((size * 3, size * 3), Image.BICUBIC)
    a = np.asarray(im, np.float32)[size:size * 2, size:size * 2] / 255.0
    return a - a.mean()


yy, xx = np.mgrid[0:M, 0:M]
t = M / TILES
fx, fy = (xx % t) / t, (yy % t) / t
gw = 2.6 * SS / t                          # 줄눈 반 너비 (타일 비율, 약 1.5mm)
edge = np.minimum(np.minimum(fx, 1 - fx), np.minimum(fy, 1 - fy))
grout = np.clip(1 - (edge - gw) / (0.6 * SS / t), 0, 1)          # 1 = 줄눈
tone = rng.normal(0, 1.3, (TILES, TILES))[(yy // t).astype(int) % TILES, (xx // t).astype(int) % TILES]

base = np.array([212, 213, 210], np.float32)
low = smooth_noise(M, 6, rng) * 7 + smooth_noise(M, 24, rng) * 4  # 옅은 구름 무늬
speck = rng.normal(0, 1.6, (M, M))
col = base[None, None, :] + (tone + low + speck)[..., None]
col = col * (1 - grout[..., None]) + np.array([168, 168, 165], np.float32) * grout[..., None]
color = Image.fromarray(np.clip(col, 0, 255).astype(np.uint8)).resize((N, N), Image.LANCZOS)

# 줄눈 높이 → 법선 (OpenGL, +y 위)
h = (1 - grout) * 1.0
hi = Image.fromarray((h * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.2 * SS))
h = np.asarray(hi, np.float32) / 255.0
dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * 0.5 * 6.0
dy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * 0.5 * 6.0
nz = np.ones_like(h)
n = np.stack([-dx, dy, nz], -1)
n /= np.linalg.norm(n, axis=-1, keepdims=True)
normal = Image.fromarray(((n * 0.5 + 0.5) * 255).astype(np.uint8)).resize((N, N), Image.LANCZOS)

# 매끈함: 타일은 광택(.82~.9), 줄눈은 거칠다(.3). 사람 다니는 결 같은 옅은 흐림
sm = 0.86 + smooth_noise(M, 10, rng) * 0.10
sm = sm * (1 - grout) + 0.30 * grout
ms = np.zeros((M, M, 4), np.uint8)
ms[..., 3] = np.clip(sm * 255, 0, 255).astype(np.uint8)
metal = Image.fromarray(ms, "RGBA").resize((N, N), Image.LANCZOS)

os.makedirs(OUT, exist_ok=True)
color.save(os.path.join(OUT, "Floor_Porcelain_Color.jpg"), quality=92)
normal.save(os.path.join(OUT, "Floor_Porcelain_Normal.jpg"), quality=95)
metal.save(os.path.join(OUT, "Floor_Porcelain_MetalSmooth.png"))
print("floor ->", os.path.normpath(OUT), "smooth avg %.2f" % (np.asarray(metal)[..., 3].mean() / 255))
