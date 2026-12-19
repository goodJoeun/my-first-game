# 출근길 시내버스(StoreWorld.Bus.cs)의 그림을 만든다. 사진·외부 텍스처 없이 모두 여기서 그린다.
# 실행: D:/sdgen/.venv/Scripts/python.exe Tools/vehicles/bus_textures.py  → Assets/Resources/Vehicles/bus_*.jpg|png
#
# 치수는 StoreWorld.Bus.cs 의 상수와 같아야 한다 (버스 좌표: 앞이 -x, 오른쪽(문 쪽)이 +z, 바닥 y=0).
#  길이 10.9 (x -5.45 ~ 5.45), 폭 2.49, 몸통 y 0.30 ~ 3.05. 앞바퀴 x -2.95, 뒷바퀴 x 2.55, 바퀴 아치 반지름 0.60 (가운데 y 0.50).
#  옆면 그림: 오른쪽은 왼쪽이 뒤(x=5.45)·오른쪽이 앞, 왼쪽 옆면은 왼쪽이 앞 (바깥에서 보아 글자가 바로 읽히게).
# 한국 시내버스 느낌: 초록 몸통, 연두 띠, 검은 창 띠, 흰 지붕 테, 승차·하차 표시, 저상버스 스티커, 노선 번호, 노란 영업용 번호판.
# 실제 버스 회사·지자체 로고와 상표는 넣지 않는다. 노선 번호·행선지·번호판은 지어낸 것.
import math
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT = os.path.join(ROOT, "Assets", "Resources", "Vehicles")
FONT = "C:/Windows/Fonts/malgunbd.ttf"
FONT_R = "C:/Windows/Fonts/malgun.ttf"

L, W = 10.9, 2.49
X0, X1 = -5.45, 5.45
Y0, Y1 = 0.30, 3.05
H = Y1 - Y0
AXLES = (-2.95, 2.55)
ARCH_R, ARCH_Y = 0.60, 0.50
BAND0, BAND1 = 1.50, 2.66          # 검은 창 띠
ROUTE = "7740"
DEST = "차고지행"
PLATE = "70바 4415"

SIDE_W, SIDE_H = 4096, int(4096 * H / L)
END_W, END_H = 1024, int(1024 * H / W)

rng = np.random.default_rng(1207)


def font(size, bold=True):
    return ImageFont.truetype(FONT if bold else FONT_R, size)


def noise(w, h, scale, octaves=4, seed=0):
    """값 잡음 (부드러운 얼룩): 0~1"""
    r = np.random.default_rng(seed)
    acc = np.zeros((h, w), np.float32)
    amp, tot = 1.0, 0.0
    for o in range(octaves):
        s = max(1, int(scale / (2 ** o)))
        gw, gh = w // s + 2, h // s + 2
        g = r.random((gh, gw)).astype(np.float32)
        img = Image.fromarray((g * 255).astype(np.uint8)).resize((gw * s, gh * s), Image.BICUBIC)
        acc += np.asarray(img, np.float32)[:h, :w] / 255.0 * amp
        tot += amp
        amp *= 0.5
    return acc / tot


def side_px(x, y, right):
    """버스 좌표 (x, y) → 옆면 그림의 화소"""
    u = (X1 - x) / L if right else (x - X0) / L
    v = (Y1 - y) / H
    return u * SIDE_W, v * SIDE_H


def mix(a, b, t):
    t = np.clip(t, 0, 1)[..., None]
    return a * (1 - t) + b * t


# ------------------------------------------------------------ 옆면

def side(right):
    w, h = SIDE_W, SIDE_H
    ys = Y1 - (np.arange(h) + 0.5) / h * H                 # 화소 줄 → 높이 (m)
    xs = np.arange(w) + 0.5
    bx = (X1 - xs / w * L) if right else (X0 + xs / w * L)  # 화소 칸 → 버스 x
    Yg, Xg = np.meshgrid(ys, bx, indexing="ij")

    green = np.array([0.20, 0.55, 0.29])
    dark = np.array([0.12, 0.36, 0.19])
    lime = np.array([0.60, 0.78, 0.22])
    white = np.array([0.86, 0.88, 0.85])
    black = np.array([0.035, 0.04, 0.045])
    img = np.zeros((h, w, 3), np.float32) + green
    # 아래쪽 치마: 조금 짙은 초록
    img = mix(img, dark, (0.62 - Yg) / 0.05)
    # 연두 띠: 앞에서 낮고 뒤로 갈수록 올라가는 비스듬한 띠, 위에 흰 가는 줄
    t = (Xg - X0) / L
    lo = 1.02 + 0.30 * t ** 1.4
    band = (Yg > lo) & (Yg < lo + 0.17)
    img[band] = lime
    pin = (Yg > lo + 0.20) & (Yg < lo + 0.225)
    img[pin] = white
    # 창 띠 위 지붕 테: 흰색
    img = mix(img, white, (Yg - (BAND1 + 0.015)) / 0.01)
    # 지붕 모서리로 갈수록 조금 회색 (먼지)
    img = mix(img, white * 0.78, (Yg - 2.95) / 0.12)
    # 검은 창 띠 (유리판은 따로 붙는다. 사이 기둥·고무가 이 색)
    inband = (Yg > BAND0) & (Yg < BAND1)
    img[inband] = black
    # 창 띠 아래 가는 고무 줄
    img[(Yg > BAND0 - 0.035) & (Yg < BAND0)] = np.array([0.06, 0.07, 0.07])

    # 빛바램: 큰 얼룩 (위쪽이 더 바랬다)
    fade = noise(w, h, 700, 4, seed=3 + right)
    img *= (0.9 + 0.16 * fade[..., None]) * (1.0 + 0.05 * np.clip((Yg - 1.0) / 1.5, 0, 1))[..., None]

    # 패널 이음매 (세로 줄과 리벳)
    pil = Image.fromarray((np.clip(img, 0, 1) * 255).astype(np.uint8))
    d = ImageDraw.Draw(pil)
    for x in (-4.1, -2.0, 0.35, 1.75, 3.85):
        px, _ = side_px(x, 0, right)
        _, top = side_px(0, BAND0 - 0.04, right)
        _, bot = side_px(0, Y0 + 0.02, right)
        d.line([(px, top), (px, bot)], fill=(20, 45, 28), width=3)
        d.line([(px + 3, top), (px + 3, bot)], fill=(120, 175, 130), width=1)
        for k in range(int((bot - top) / 70)):
            yy = top + 30 + k * 70
            d.ellipse([px - 9, yy - 3, px - 3, yy + 3], fill=(150, 190, 155))
    # 바퀴 아치 둘레의 검은 고무 테
    for ax in AXLES:
        cx, cy = side_px(ax, ARCH_Y, right)
        rpx = (ARCH_R + 0.045) / L * w
        rpy = (ARCH_R + 0.045) / H * h
        d.ellipse([cx - rpx, cy - rpy, cx + rpx, cy + rpy], outline=(15, 16, 17), width=int(0.05 / L * w))
    # 옆 표시등 자리 (주황, 낮은 곳)
    for x in (-4.6, -1.5, 1.2, 4.9):
        px, py = side_px(x, 0.80, right)
        d.rounded_rectangle([px - 22, py - 9, px + 22, py + 9], 6, fill=(140, 70, 12), outline=(30, 30, 30), width=2)
    # 글자·스티커 (오른쪽 = 문 쪽만)
    if right:
        # 노선 번호: 뒤쪽 몸통에 크게
        px, py = side_px(4.55, 1.05, right)
        d.text((px, py), ROUTE, font=font(150), fill=(240, 244, 238), anchor="mm")
        # 승차·하차 (문 위 흰 테)
        for x, word, col in ((-4.70, "승차", (25, 120, 60)), (1.02, "하차", (200, 40, 40))):
            px, py = side_px(x, 2.86, right)
            d.rounded_rectangle([px - 70, py - 34, px + 70, py + 34], 10, fill=col)
            d.text((px, py), word, font=font(48), fill=(255, 255, 255), anchor="mm")
        # 저상버스 스티커 (휠체어 표시) : 가운데 문 뒤
        px, py = side_px(2.0, 1.30, right)
        d.rounded_rectangle([px - 95, py - 60, px + 95, py + 60], 14, fill=(28, 70, 150), outline=(240, 240, 240), width=4)
        d.ellipse([px - 70, py - 48, px - 52, py - 30], fill=(255, 255, 255))
        d.line([(px - 62, py - 28), (px - 62, py + 6), (px - 36, py + 6), (px - 26, py + 30)], fill=(255, 255, 255), width=9)
        d.arc([px - 92, py - 10, px - 40, py + 42], 60, 330, fill=(255, 255, 255), width=8)
        d.text((px + 30, py - 18), "저상", font=font(40), fill=(255, 255, 255), anchor="mm")
        d.text((px + 30, py + 26), "버스", font=font(40), fill=(255, 255, 255), anchor="mm")
        # CCTV 녹화중 (앞문 뒤 창 띠 아래)
        px, py = side_px(-3.55, 1.30, right)
        d.rounded_rectangle([px - 110, py - 30, px + 110, py + 30], 8, fill=(245, 205, 40), outline=(30, 30, 30), width=3)
        d.text((px, py), "CCTV 녹화중", font=font(34), fill=(20, 20, 20), anchor="mm")
        # 차량 번호 (작게, 앞문 옆 아래)
        px, py = side_px(-3.9, 0.55, right)
        d.text((px, py), "4415", font=font(46, False), fill=(225, 232, 225), anchor="mm")
    else:
        px, py = side_px(4.4, 1.05, right)
        d.text((px, py), ROUTE, font=font(150), fill=(240, 244, 238), anchor="mm")
        # 왼쪽은 운전석 창 아래 '비상구' 안내
        px, py = side_px(3.2, 2.86, right)
        d.rounded_rectangle([px - 80, py - 28, px + 80, py + 28], 8, fill=(200, 40, 40))
        d.text((px, py), "비상 탈출", font=font(36), fill=(255, 255, 255), anchor="mm")
    img = np.asarray(pil, np.float32) / 255.0

    # 때: 아래쪽 길 먼지 (바퀴 뒤로 튄 자국이 짙다), 창 아래로 흘러내린 빗물 자국, 긁힘
    grime = np.array([0.20, 0.18, 0.14])
    road = np.clip((0.95 - Yg) / 0.65, 0, 1) ** 1.3
    n1 = noise(w, h, 90, 5, seed=11 + right)
    n2 = noise(w, h, 22, 3, seed=21 + right)
    splash = np.zeros_like(Yg)
    for ax in AXLES:
        dx = (Xg - ax) * (1 if True else 1)
        behind = np.clip(1 - np.abs(dx - 0.95) / 1.1, 0, 1) * (dx > 0.3)
        splash = np.maximum(splash, behind * np.clip((1.35 - Yg) / 0.9, 0, 1))
    dirt = np.clip(road * (0.55 + 0.6 * n1) + splash * 0.55 * n2, 0, 0.92)
    img = mix(img, grime, dirt * 0.85)
    # 빗물 자국: 창 띠 아래에서 세로로
    streak = np.zeros((h, w), np.float32)
    cols = rng.integers(0, w, 160)
    for c in cols:
        ln = rng.uniform(0.15, 0.7)
        a = rng.uniform(0.08, 0.22)
        y0p = int(side_px(0, BAND0 - 0.04, right)[1])
        y1p = min(h - 1, y0p + int(ln / H * h))
        wpx = int(rng.integers(2, 6))
        fall = np.linspace(1, 0, y1p - y0p)[:, None]
        streak[y0p:y1p, c:c + wpx] = np.maximum(streak[y0p:y1p, c:c + wpx], fall * a)
    streak = np.asarray(Image.fromarray((streak * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(2)), np.float32) / 255
    img = mix(img, grime * 0.8, streak)
    # 지붕 테의 검은 줄눈 자국 (모서리에서 흘러내림)
    roofs = noise(w, h, 40, 3, seed=31 + right)
    img = mix(img, grime, np.clip((Yg - 2.80) / 0.25, 0, 1) * np.clip((roofs - 0.45) * 2.0, 0, 1) * 0.22)
    # 긁힘: 가는 밝은 선
    pil = Image.fromarray((np.clip(img, 0, 1) * 255).astype(np.uint8))
    d = ImageDraw.Draw(pil)
    for _ in range(45):
        x = rng.uniform(X0 + 0.3, X1 - 0.3)
        y = rng.uniform(0.55, 1.45)
        px, py = side_px(x, y, right)
        ln = rng.uniform(20, 140)
        ang = rng.normal(0, 0.12)
        d.line([(px, py), (px + ln * math.cos(ang), py + ln * math.sin(ang))], fill=(118, 150, 122), width=1)
    pil = pil.filter(ImageFilter.GaussianBlur(0.6))
    return pil


# ------------------------------------------------------------ 앞·뒤

def end_px(z, y, front):
    u = (W / 2 - z) / W if front else (z + W / 2) / W
    v = (Y1 - y) / H
    return u * END_W, v * END_H


def end(front):
    w, h = END_W, END_H
    ys = Y1 - (np.arange(h) + 0.5) / h * H
    Yg = np.repeat(ys[:, None], w, 1)
    green = np.array([0.20, 0.55, 0.29])
    white = np.array([0.86, 0.88, 0.85])
    img = np.zeros((h, w, 3), np.float32) + green
    img = mix(img, white, (Yg - 2.70) / 0.02)
    fade = noise(w, h, 260, 4, seed=41 + front)
    img *= (0.9 + 0.16 * fade[..., None])
    pil = Image.fromarray((np.clip(img, 0, 1) * 255).astype(np.uint8))
    d = ImageDraw.Draw(pil)

    def rect(z0, y0, z1, y1, r, fill, outline=None, width=0):
        a = end_px(z0, y1, front)
        b = end_px(z1, y0, front)
        box = [min(a[0], b[0]), min(a[1], b[1]), max(a[0], b[0]), max(a[1], b[1])]
        d.rounded_rectangle(box, r, fill=fill, outline=outline, width=width)

    if front:
        # 앞유리 자리 (유리판이 따로 붙는다), 행선지 판 자리
        rect(-1.09, 1.00, 1.09, 2.74, 40, (10, 11, 12))
        rect(-1.0, 2.76, 1.0, 3.00, 10, (8, 8, 8))
        # 전조등 둘레 (등은 따로 빛난다): 둥근 검은 틀
        for s in (-1, 1):
            rect(s * 0.62 - 0.29, 0.66, s * 0.62 + 0.29, 0.92, 26, (25, 27, 28), (90, 95, 95), 3)
            rect(s * 0.99 - 0.07, 0.68, s * 0.99 + 0.07, 0.90, 10, (150, 80, 15))   # 방향지시등
        # 앞 그릴 (가로 줄)
        for k in range(5):
            y = 0.98 - k * 0.0
        for k in range(4):
            rect(-0.42, 0.70 + k * 0.05, 0.42, 0.72 + k * 0.05, 4, (30, 32, 33))
        # 앞 노선 번호 (아래, 흰 바탕)
        rect(-0.30, 0.94, 0.30, 0.99, 4, (230, 230, 225))
        ft = font(40)
        cx, cy = end_px(0, 0.965, front)
        d.text((cx, cy), ROUTE, font=ft, fill=(25, 90, 45), anchor="mm")
    else:
        # 뒷유리·노선 번호판 자리
        rect(-0.86, 2.05, 0.86, 2.72, 30, (10, 11, 12))
        rect(-0.55, 2.76, 0.55, 2.98, 8, (8, 8, 8))
        # 뒷등 자리 (세로로 셋, 등은 따로 빛난다)
        for s in (-1, 1):
            rect(s * 0.96 - 0.13, 0.66, s * 0.96 + 0.13, 1.58, 18, (40, 12, 10), (20, 20, 20), 3)
        # 엔진 그릴 (가로 줄)
        for k in range(11):
            rect(-0.70, 0.70 + k * 0.07, 0.70, 0.735 + k * 0.07, 3, (22, 24, 24))
        # 안내 스티커
        rect(-0.55, 1.62, 0.55, 1.86, 12, (245, 205, 40), (30, 30, 30), 3)
        cx, cy = end_px(0, 1.74, front)
        d.text((cx, cy), "저상버스 · 안전거리 유지", font=font(30), fill=(20, 20, 20), anchor="mm")
    img = np.asarray(pil, np.float32) / 255.0

    grime = np.array([0.20, 0.18, 0.14])
    n1 = noise(w, h, 60, 5, seed=51 + front)
    road = np.clip((1.05 - Yg) / 0.75, 0, 1) ** 1.2
    k = 0.75 if front else 1.0                      # 뒤는 엔진 매연·먼지가 더 앉았다
    img = mix(img, grime, np.clip(road * (0.5 + 0.7 * n1) * k, 0, 0.9))
    if not front:
        soot = noise(w, h, 30, 3, seed=61)
        img = mix(img, np.array([0.05, 0.05, 0.05]), np.clip((1.5 - Yg) / 0.9, 0, 1) * soot * 0.35)
    pil = Image.fromarray((np.clip(img, 0, 1) * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(0.6))
    return pil


# ------------------------------------------------------------ LED 행선지 판 (점 하나하나)

def led(text, cols, rows, pitch=10, color=(255, 170, 40), out_w=None):
    """글자를 cols×rows 점으로 찍는다. 켜진 점은 주황, 꺼진 점도 희미하게 보인다."""
    big = Image.new("L", (cols * 8, rows * 8), 0)
    d = ImageDraw.Draw(big)
    size = rows * 8 - 10
    ft = font(size)
    d.text((cols * 4, rows * 4 + 2), text, font=ft, fill=255, anchor="mm")
    small = np.asarray(big.resize((cols, rows), Image.BOX), np.float32) / 255
    on = small > 0.33
    img = Image.new("RGB", (cols * pitch, rows * pitch), (4, 3, 2))
    d = ImageDraw.Draw(img)
    r = pitch * 0.36
    for y in range(rows):
        for x in range(cols):
            cx, cy = x * pitch + pitch / 2, y * pitch + pitch / 2
            col = color if on[y, x] else (34, 22, 8)
            d.ellipse([cx - r, cy - r, cx + r, cy + r], fill=col)
    img = img.filter(ImageFilter.GaussianBlur(pitch * 0.12))
    return img


# ------------------------------------------------------------ 문 (유리 두 짝, 고무, 손잡이 봉, 불 켜진 안)

def door(w=420, h=930):
    img = Image.new("RGB", (w, h), (8, 9, 10))
    d = ImageDraw.Draw(img)
    # 안쪽: 계단 없는 낮은 바닥, 손잡이 봉, 천장 등 (유리 너머라 어둡고 누렇다)
    for half in (0, 1):
        x0 = 14 + half * (w // 2)
        x1 = x0 + w // 2 - 28
        d.rounded_rectangle([x0, 14, x1, h - 14], 18, fill=(52, 48, 38), outline=(15, 15, 15), width=10)
        # 유리 안쪽 밝기: 위가 밝다 (천장 등)
        for y in range(24, h - 24):
            t = y / h
            c = int(70 - 40 * t)
            d.line([(x0 + 10, y), (x1 - 10, y)], fill=(c + 8, c + 4, c - 8))
        d.rounded_rectangle([x0, 14, x1, h - 14], 18, outline=(12, 12, 12), width=12)
        # 유리 너머: 건너편 좌석 등받이 둘, 천장 등 한 줄, 바닥 (12-19: 누런 판 한 장이라 속이 비어 보였다)
        d.rectangle([x0 + 12, 30, x1 - 12, 46], fill=(150, 140, 105))
        for k in range(2):
            sx = x0 + 22 + k * ((x1 - x0 - 44) // 2 + 4)
            d.rounded_rectangle([sx, int(h * 0.60), sx + (x1 - x0 - 52) // 2, int(h * 0.86)], 12, fill=(22, 28, 46))
            d.line([(sx + 6, int(h * 0.60) + 3), (sx + (x1 - x0 - 52) // 2 - 6, int(h * 0.60) + 3)], fill=(120, 100, 40), width=4)
        d.rectangle([x0 + 12, int(h * 0.86), x1 - 12, h - 26], fill=(26, 25, 22))
        # 가운데 가로 틀 (유리 두 장)
        d.rectangle([x0 + 6, int(h * 0.55), x1 - 6, int(h * 0.55) + 12], fill=(14, 14, 14))
        # 손잡이 봉 (노랑)
        bx = x1 - 34 if half == 0 else x0 + 34
        d.line([(bx, int(h * 0.18)), (bx, int(h * 0.8))], fill=(190, 150, 40), width=9)
    # 두 짝 사이 고무
    d.rectangle([w // 2 - 6, 0, w // 2 + 6, h], fill=(6, 6, 6))
    d.rectangle([0, h - 70, w, h], fill=(25, 25, 22))   # 발판 (노란 끝선)
    d.rectangle([0, h - 70, w, h - 58], fill=(200, 160, 30))
    return img.filter(ImageFilter.GaussianBlur(0.8))


# ------------------------------------------------------------ 앞유리 (계기판·운전석 그림자·와이퍼 자국)

def windshield(w=1024, h=760):
    # 12-19: 검은 판에 등 한 줄뿐이라 속이 빈 상자 같았다 → 유리 너머로 보이는 안: 천장 등 두 줄, 손잡이 봉, 좌석 줄, 뒷창,
    # 계기판·운전대·운전석과 기사(그림자), 요금함, 햇빛 가리개. 앞에서 보아 오른쪽이 운전석 (버스 왼쪽).
    S = 2
    W, H = w * S, h * S
    img = Image.new("RGB", (W, H), (0, 0, 0))
    a = np.zeros((H, W, 3), np.float32)
    ys = np.linspace(1, 0, H)[:, None]
    a[..., 0] = 0.10 + 0.10 * ys
    a[..., 1] = 0.10 + 0.09 * ys
    a[..., 2] = 0.09 + 0.06 * ys
    img = Image.fromarray((np.clip(a, 0, 1) * 255).astype(np.uint8))
    d = ImageDraw.Draw(img)
    vx, vy = W * 0.47, H * 0.40

    def col(r, g, b, k=1.0):
        return (int(255 * r * k), int(255 * g * k), int(255 * b * k))

    def at(sx, sy, depth):
        s = 1.0 / (1.0 + depth * 0.55)
        return (vx + sx * W * s, vy + sy * H * s)

    # 바닥(통로)과 천장
    d.polygon([at(-0.5, 0.62, 0), at(0.5, 0.62, 0), at(0.5, 0.62, 9), at(-0.5, 0.62, 9)], fill=col(0.07, 0.07, 0.065))
    d.polygon([at(-0.5, -0.42, 0), at(0.5, -0.42, 0), at(0.5, -0.42, 9), at(-0.5, -0.42, 9)], fill=col(0.20, 0.19, 0.16))
    # 옆 창 (밤이라 검푸르다)
    for sx in (-1, 1):
        d.polygon([at(sx * 0.5, -0.30, 0.6), at(sx * 0.5, 0.10, 0.6), at(sx * 0.5, 0.10, 9), at(sx * 0.5, -0.30, 9)], fill=col(0.03, 0.04, 0.06))
    # 뒷창
    p0, p1 = at(-0.36, -0.26, 9), at(0.36, 0.02, 9)
    d.rectangle([p0[0], p0[1], p1[0], p1[1]], fill=col(0.02, 0.025, 0.04))
    # 천장 등 두 줄 (멀수록 가늘다)
    for sx in (-0.2, 0.2):
        for k in range(8):
            q0, q1 = at(sx - 0.035, -0.415, k + 0.15), at(sx + 0.035, -0.415, k + 0.85)
            f = 1.0 / (1.0 + k * 0.12)
            d.polygon([at(sx - 0.035, -0.415, k + 0.15), at(sx + 0.035, -0.415, k + 0.15), at(sx + 0.035, -0.415, k + 0.85), at(sx - 0.035, -0.415, k + 0.85)],
                      fill=col(0.85, 0.80, 0.62, f))
    # 좌석 줄 (등받이: 짙은 남색, 위 모서리에 손잡이)
    for k in range(7, 0, -1):
        f = 1.0 / (1.0 + k * 0.22)
        for sx in (-1, 1):
            x0, y0 = at(sx * 0.46, 0.05, k)
            x1, y1 = at(sx * 0.19, 0.50, k)
            d.rounded_rectangle([min(x0, x1), y0, max(x0, x1), y1], int(10 * S * f) + 2, fill=col(0.05, 0.075, 0.15, 0.55 + 0.6 * f))
            d.line([(min(x0, x1) + 4, y0 + 2), (max(x0, x1) - 4, y0 + 2)], fill=col(0.5, 0.42, 0.14, f), width=max(2, int(5 * f * S)))
            # 손잡이 봉 (노랑, 좌석 모서리에서 천장까지)
            xp = at(sx * 0.19, 0, k)[0]
            d.line([(xp, at(0, -0.41, k)[1]), (xp, y0)], fill=col(0.62, 0.50, 0.14, 0.5 + 0.5 * f), width=max(2, int(7 * f * S)))
    # 햇빛 가리개, 실내 거울
    d.rectangle([0, 0, W, H * 0.045], fill=col(0.03, 0.03, 0.03))
    d.rounded_rectangle([W * 0.60, H * 0.045, W * 0.92, H * 0.15], 8 * S, fill=col(0.035, 0.035, 0.04))
    d.rounded_rectangle([W * 0.40, H * 0.055, W * 0.52, H * 0.105], 5 * S, fill=col(0.05, 0.055, 0.06), outline=col(0.02, 0.02, 0.02), width=3 * S)
    # 운전석 칸막이와 등받이, 기사 (그림자: 어깨·머리·모자챙)
    d.rounded_rectangle([W * 0.615, H * 0.40, W * 0.835, H * 0.86], 16 * S, fill=col(0.03, 0.032, 0.04))
    d.polygon([(W * 0.60, H * 0.82), (W * 0.635, H * 0.545), (W * 0.675, H * 0.50), (W * 0.775, H * 0.50), (W * 0.815, H * 0.545), (W * 0.85, H * 0.82)], fill=col(0.085, 0.09, 0.11))
    d.ellipse([W * 0.685, H * 0.365, W * 0.765, H * 0.505], fill=col(0.15, 0.13, 0.11))
    d.chord([W * 0.678, H * 0.345, W * 0.772, H * 0.455], 180, 360, fill=col(0.03, 0.03, 0.035))
    d.rectangle([W * 0.672, H * 0.395, W * 0.778, H * 0.408], fill=col(0.025, 0.025, 0.03))
    # 요금함·카드 단말기 (문 쪽), 작은 초록 불
    d.rounded_rectangle([W * 0.27, H * 0.56, W * 0.345, H * 0.86], 6 * S, fill=col(0.05, 0.05, 0.052))
    d.rounded_rectangle([W * 0.275, H * 0.50, W * 0.34, H * 0.57], 5 * S, fill=col(0.07, 0.07, 0.075))
    d.ellipse([W * 0.30, H * 0.525, W * 0.312, H * 0.541], fill=col(0.2, 0.75, 0.3))
    # 계기판 (아래 검은 덩어리, 윗선이 살짝 굽었다), 운전대
    d.polygon([(0, H), (0, H * 0.80), (W * 0.3, H * 0.785), (W * 0.58, H * 0.77), (W * 0.9, H * 0.765), (W, H * 0.775), (W, H)], fill=col(0.022, 0.022, 0.024))
    d.line([(0, H * 0.80), (W * 0.3, H * 0.785), (W * 0.58, H * 0.77), (W * 0.9, H * 0.765), (W, H * 0.775)], fill=col(0.07, 0.07, 0.07), width=3 * S)
    d.ellipse([W * 0.635, H * 0.665, W * 0.815, H * 0.835], outline=col(0.075, 0.075, 0.08), width=9 * S)
    d.line([(W * 0.725, H * 0.75), (W * 0.725, H * 0.90)], fill=col(0.06, 0.06, 0.065), width=12 * S)
    d.line([(W * 0.645, H * 0.75), (W * 0.805, H * 0.75)], fill=col(0.065, 0.065, 0.07), width=7 * S)
    for k, c in enumerate([(0.25, 0.6, 0.3), (0.7, 0.45, 0.1), (0.6, 0.12, 0.08)]):   # 계기판 작은 불
        d.ellipse([W * (0.60 + k * 0.014), H * 0.80, W * (0.606 + k * 0.014), H * 0.809], fill=col(*c))
    a = np.asarray(img.resize((w, h), Image.LANCZOS)).astype(np.float32) / 255.0
    # 와이퍼가 닦은 부채꼴 두 개 밖은 먼지로 뿌옇다. 유리에 비친 길 불빛 한 줄
    yy, xx = np.mgrid[0:h, 0:w]
    clean = np.zeros((h, w), bool)
    for cx in (w * 0.28, w * 0.72):
        rr = np.hypot(xx - cx, yy - h * 1.02)
        clean |= rr < h * 0.78
    dust = noise(w, h, 80, 4, seed=71)
    a = np.where(clean[..., None], a, a * 0.75 + 0.07 * dust[..., None])
    streak = np.exp(-((xx * 0.55 + yy - h * 0.62) / 26.0) ** 2) * 0.035
    a += streak[..., None]
    return Image.fromarray((np.clip(a, 0, 1) * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.0))


# ------------------------------------------------------------ 번호판 (영업용: 노란 바탕, 검은 글자)

def plate(w=520, h=110):
    img = Image.new("RGB", (w, h), (238, 190, 30))
    d = ImageDraw.Draw(img)
    d.rounded_rectangle([3, 3, w - 4, h - 4], 10, outline=(20, 20, 20), width=5)
    d.text((w / 2, h / 2 + 2), PLATE, font=font(76), fill=(15, 15, 15), anchor="mm")
    for x in (26, w - 26):
        d.ellipse([x - 7, h / 2 - 7, x + 7, h / 2 + 7], fill=(150, 150, 140))
    img = np.asarray(img, np.float32) / 255
    img = img * (0.85 + 0.15 * noise(w, h, 30, 3, seed=81)[..., None])
    return Image.fromarray((np.clip(img, 0, 1) * 255).astype(np.uint8))


def main():
    os.makedirs(OUT, exist_ok=True)
    side(True).save(os.path.join(OUT, "bus_side_r.jpg"), quality=90)
    side(False).save(os.path.join(OUT, "bus_side_l.jpg"), quality=90)
    end(True).save(os.path.join(OUT, "bus_front.jpg"), quality=90)
    end(False).save(os.path.join(OUT, "bus_rear.jpg"), quality=90)
    led(ROUTE + " " + DEST, 112, 16).save(os.path.join(OUT, "bus_led_front.png"))
    led(ROUTE + " " + DEST, 80, 14).save(os.path.join(OUT, "bus_led_side.png"))
    led(ROUTE, 40, 14).save(os.path.join(OUT, "bus_led_rear.png"))
    door().save(os.path.join(OUT, "bus_door.png"))
    windshield().save(os.path.join(OUT, "bus_windshield.png"))
    plate().save(os.path.join(OUT, "bus_plate.png"))
    print("bus textures →", OUT, SIDE_W, SIDE_H, END_W, END_H)


if __name__ == "__main__":
    main()
