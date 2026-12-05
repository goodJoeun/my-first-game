# 매장 앞 인도 보도블록 (PLAN_POLISH 4-4): 예전 ambientCG PavingStones128 은 결이 길게 흘러 마루처럼 보였다.
# 시멘트 보도블록(25×12.5cm)을 바구니 짜기(두 장씩 가로·세로 엇갈림)로 깔고, 모서리를 깎고, 줄눈에 모래·때를 넣는다.
# 회색이 대부분이고 짙은 회색·바랜 적갈색이 섞인다. 표면은 시멘트 알갱이, 넓게는 얼룩·물때.
# 출력: Assets/Art/Textures/Sidewalk_Block/Sidewalk_Block_{Color.jpg, Normal.jpg(OpenGL), MetalSmooth.png(A=매끈함)}
# 재질 한 장이 2m (OutsideBuilder: Textured(..., "Sidewalk_Block", 2f, ...)) → 1024px 에 8칸 = 칸 25cm.
# 사용: python paving.py <game>
import os, sys
import numpy as np
from PIL import Image

game = sys.argv[1]
N, CELLS = 1024, 8
C = N // CELLS                         # 칸 128px = 25cm (블록 128×64)
rng = np.random.default_rng(1206)

y, x = np.mgrid[0:N, 0:N]
cx, cy = x // C, y // C
lx, ly = x % C, y % C
horiz = (cx + cy) % 2 == 0             # 가로 두 장 / 세로 두 장
half = C // 2
# 블록 번호와 블록 안 좌표 (u: 긴 쪽, v: 짧은 쪽)
sub = np.where(horiz, ly // half, lx // half)
bu = np.where(horiz, lx, ly).astype(np.float32)          # 0..128
bv = np.where(horiz, ly % half, lx % half).astype(np.float32)   # 0..64
bid = (cy * CELLS + cx) * 2 + sub
nb = CELLS * CELLS * 2

# 블록마다 색
kind = rng.random(nb)
base = np.zeros((nb, 3), np.float32)
grey = rng.uniform(0.54, 0.66, nb)
base[:] = np.stack([grey * 1.0, grey * 0.985, grey * 0.955], 1)
dark = kind < 0.16
base[dark] = np.stack([grey[dark] * 0.72, grey[dark] * 0.71, grey[dark] * 0.70], 1)
red = (kind > 0.92)
base[red] = np.stack([0.50 + grey[red] * 0.1, 0.40 + grey[red] * 0.05, 0.37 + grey[red] * 0.04], 1)   # 바랜 적갈색
col = base[bid]

# 모서리 거리 (줄눈 2px, 깎인 모서리 6px)
d = np.minimum(np.minimum(bu, C - 1 - bu), np.minimum(bv, half - 1 - bv))
joint = d < 1.6
bevel = np.clip((d - 1.6) / 5.0, 0, 1)

def blur(a, k):
    # 상자 흐림 k 번 (이음매 없이: 감아 돌린다)
    for _ in range(k):
        a = (a + np.roll(a, 1, 0) + np.roll(a, -1, 0) + np.roll(a, 1, 1) + np.roll(a, -1, 1)) / 5
    return a

def tile_noise(scale, k):
    # 작은 무작위 판을 3×3 으로 이어 부드럽게 키운 뒤 가운데를 자른다 (이음매 없이, 네모 자국 없이)
    m = N // scale
    n = rng.random((m, m)).astype(np.float32)
    big = Image.fromarray(np.tile(n, (3, 3))).resize((3 * N, 3 * N), Image.BICUBIC)
    return blur(np.asarray(big, np.float32)[N:2 * N, N:2 * N], k)

grain = rng.random((N, N)).astype(np.float32)                 # 시멘트 알갱이
grain = 0.65 * grain + 0.35 * blur(grain, 1)
speck = (rng.random((N, N)) < 0.012).astype(np.float32)        # 박힌 잔돌 (밝게/어둡게)
speckc = np.where(rng.random((N, N)) < 0.5, 1.18, 0.7)
grime = tile_noise(64, 4)                                      # 넓은 얼룩·물때
grime = (grime - grime.min()) / (grime.max() - grime.min())
blotch = tile_noise(16, 2)
blotch = (blotch - blotch.min()) / (blotch.max() - blotch.min())

shade = 0.90 + 0.14 * (grain - 0.5) * 2 * 0.5
shade = shade * np.where(speck > 0, speckc, 1.0)
shade = shade * (0.88 + 0.12 * blotch)
shade = shade * (1.0 - 0.18 * grime)
edge = 0.80 + 0.20 * bevel                                     # 깎인 모서리는 어둡다 (때가 낀다)
rgb = col * (shade * edge)[..., None]
sand = np.array([0.30, 0.285, 0.26], np.float32)
rgb = np.where(joint[..., None], sand * (0.8 + 0.4 * grain[..., None]), rgb)
rgb = np.clip(rgb, 0, 1)
Image.fromarray((rgb * 255).astype(np.uint8)).save(os.path.join(game, "Assets/Art/Textures/Sidewalk_Block/Sidewalk_Block_Color.jpg"), quality=92)

# 높이 → 법선 (OpenGL: 초록이 위)
h = np.where(joint, 0.0, 0.35 + 0.65 * np.sqrt(bevel)) + 0.06 * (grain - 0.5) + 0.04 * speck * (speckc - 1)
h = blur(h.astype(np.float32), 1)
dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * 2.2
dy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * 2.2
nz = np.ones_like(h)
nrm = np.stack([-dx, dy, nz], -1)
nrm /= np.linalg.norm(nrm, axis=-1, keepdims=True)
Image.fromarray(((nrm * 0.5 + 0.5) * 255).astype(np.uint8)).save(os.path.join(game, "Assets/Art/Textures/Sidewalk_Block/Sidewalk_Block_Normal.jpg"), quality=95)

# 매끈함: 블록은 거칠고(0.3 안팎), 물때 진 곳은 조금 매끈, 줄눈은 아주 거칠다
sm = 0.28 + 0.12 * grime + 0.05 * (grain - 0.5)
sm = np.where(joint, 0.08, sm)
ms = np.zeros((N, N, 4), np.uint8)
ms[..., 3] = (np.clip(sm, 0, 1) * 255).astype(np.uint8)
Image.fromarray(ms, "RGBA").save(os.path.join(game, "Assets/Art/Textures/Sidewalk_Block/Sidewalk_Block_MetalSmooth.png"))
print("paving ->", N, "px,", CELLS, "cells")
