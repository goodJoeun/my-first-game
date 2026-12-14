# signs.png (Assets/Art/Products) 의 매장 표지들을 브랜드(brand.py)대로 다시 그린다 (12-13 개편, Docs/PLAN_STORE_REBRAND.md).
# products.py 가 처음 만들고 signs_extra.py 가 담배 띠를 덧그린 그림 위에 덮어 그린다. 담배 갑·광고판(1536~1791)과
# 전자레인지 얼굴(256~511 x 1792~2047)은 건드리지 않는다.
#   0~1279    구역 간판 16칸 (칸마다 80px): 무지개색 → 브랜드 초록(진열대)·남보라(냉장고) 한 가지 꼴, 흰 글씨, 작은 영어
#   1280~1535 가격 띠 4줄: 흰 가격표 위에 초록 선, 행사표는 빨강(1+1)·파랑(2+1)
#   0~255 x 1792~2047   포스기 화면 (밝은 화면, 위 초록 띠, 매장 이름)
#   512~1023 x 1792~1919 매달린 행사 안내판 / 1920~2047 온수 주의
# 간판 면마다 가로세로 비율이 달라서(StoreGoods 의 Sign 크기) 면 비율로 그린 뒤 80px 높이로 줄여 넣는다: 글자가 늘어나 보이지 않는다.
# 사용: python Tools/store/brand_signs.py [Assets/Art/Products]
import os, sys
import numpy as np
from PIL import Image, ImageDraw
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import brand as B

ROW = 80
# (한국어, 영어, 색, 면 가로:세로, u 범위) — StoreGoods.cs 의 Sign 호출과 맞춘다
SHELF = (1.6 / 0.125, 0.0, 1.0)            # Shelf_Sign
FRIDGE = (1.04 / 0.20, 0.1, 0.9)           # Fridge_Sign
FRESH = (0.90 / 0.12, 0.1, 0.9)            # Fresh_Sign
FREEZER = (1.0 / 0.16, 0.0, 1.0)           # Freezer_Sign
HOTWATER = (1.4 / 0.17, 0.0, 1.0)          # Hotwater_Sign
SECTIONS = [
    ("라면", "RAMYEON", B.GREEN, SHELF),
    ("컵라면 · 즉석식품", "CUP NOODLE · INSTANT", B.GREEN, SHELF),
    ("과자", "SNACK", B.GREEN, SHELF),
    ("초콜릿 · 사탕", "SWEETS", B.GREEN, SHELF),
    ("간편식 · 생활용품", "DAILY GOODS", B.GREEN, SHELF),
    ("생수 · 이온음료", "WATER", B.INDIGO, FRIDGE),
    ("탄산 · 주스", "SODA · JUICE", B.INDIGO, FRIDGE),
    ("커피", "COFFEE", B.INDIGO, FRIDGE),
    ("우유 · 유제품", "DAIRY", B.INDIGO, FRIDGE),
    ("맥주", "BEER", B.INDIGO, FRIDGE),
    ("소주 · 막걸리", "SOJU", B.INDIGO, FRIDGE),
    ("도시락 · 김밥", "FRESH FOOD", B.GREEN, FRESH),
    ("아이스크림", "ICE CREAM", B.INDIGO, FREEZER),
    ("셀프 조리 · 온수 · 전자레인지", "HOT WATER · MICROWAVE", B.GREEN, HOTWATER),
    ("담배", "TOBACCO", B.INK, SHELF),
    (None, None, B.WHITE, SHELF),          # 15: 로고판
]


def section(i, ko, en, color, spec):
    aspect, u0, u1 = spec
    pw = int(round(1024 * (u1 - u0)))
    ph = int(round(pw / aspect))
    S = 3                                                   # 크게 그려 줄인다 (글자 가장자리)
    im = Image.new("RGB", (pw * S, ph * S), color)
    d = ImageDraw.Draw(im)
    W, H = pw * S, ph * S
    if ko is None:
        im.paste(B.PAPER, (0, 0, W, H))
        d.rectangle((0, H - H * 0.16, W, H), fill=B.GREEN)
        B.logo_centered(d, W / 2, H * 0.44, H * 0.46)
    else:
        line = B.MINT if color == B.GREEN else (186, 182, 236) if color == B.INDIGO else (200, 200, 200)
        d.rectangle((0, H - H * 0.11, W, H), fill=tuple(int(v * 0.72) for v in color))   # 아래 짙은 띠 (판의 두께)
        d.rectangle((0, 0, W, H * 0.05), fill=line)
        # 왼쪽 끝 작은 로고 칸
        tag = H * 0.62
        d.rounded_rectangle((H * 0.22, (H - tag) / 2 - H * 0.03, H * 0.22 + tag, (H + tag) / 2 - H * 0.03), radius=tag * 0.22, fill=B.WHITE)
        d.text((H * 0.22 + tag / 2, H / 2 - H * 0.03), B.LETTERS, font=B.font(tag * 0.46), fill=color, anchor="mm")
        cx = W / 2 + H * 0.2
        f = B.fit(d, ko, W - H * 2.4, int(H * 0.50))
        d.text((cx, H * 0.40), ko, font=f, fill=B.WHITE, anchor="mm")
        d.text((cx, H * 0.75), en, font=B.font(H * 0.16), fill=line, anchor="mm")
    im = im.resize((pw, ROW), Image.LANCZOS)
    return im, int(round(1024 * u0))


def rails(sg, d):
    r = np.random.default_rng(3)          # products.py 와 같은 씨앗: 가격이 그대로다
    for row in range(4):
        y = 1280 + row * 64
        d.rectangle((0, y, 1024, y + 63), fill=(214, 218, 220))
        d.rectangle((0, y + 60, 1024, y + 63), fill=(150, 156, 160))
        for k in range(8):
            x = k * 128 + 10
            pr = int(r.integers(8, 38)) * 100
            promo = r.random() < .3
            if promo:
                c = B.PROMO_RED if k % 2 == 0 else B.PROMO_BLUE
                d.rectangle((x, y + 5, x + 108, y + 58), fill=B.WHITE)
                d.rectangle((x, y + 5, x + 108, y + 25), fill=c)
                d.text((x + 54, y + 15), ["1+1", "2+1"][k % 2], font=B.font(17), fill=B.WHITE, anchor="mm")
                d.text((x + 54, y + 42), f"{pr:,}", font=B.font(28), fill=c, anchor="mm")
            else:
                d.rectangle((x, y + 5, x + 108, y + 58), fill=B.WHITE)
                d.rectangle((x, y + 5, x + 108, y + 9), fill=B.GREEN)
                d.text((x + 54, y + 19), "상품", font=B.font(14, False), fill=B.GREY, anchor="mm")
                d.text((x + 54, y + 41), f"{pr:,}", font=B.font(28), fill=B.INK, anchor="mm")


def pos_screen(sg):
    # 포스기 화면 (Register_Display: 0.332 x 0.226 m, 256x256 칸을 쓴다)
    S = 3
    W, H = 256 * S, 256 * S
    im = Image.new("RGB", (W, H), (244, 246, 247))
    d = ImageDraw.Draw(im)
    d.rectangle((0, 0, W, 44 * S), fill=B.GREEN)
    d.text((12 * S, 22 * S), B.FULL, font=B.fit(d, B.FULL, 170 * S, 19 * S), fill=B.WHITE, anchor="lm")
    d.text((W - 10 * S, 22 * S), "03:00", font=B.font(16 * S), fill=B.WHITE, anchor="rm")
    d.rectangle((10 * S, 54 * S, W - 10 * S, 182 * S), fill=B.WHITE, outline=(214, 218, 222), width=S)
    for k in range(5):
        y = 70 * S + k * 22 * S
        d.line((20 * S, y, (20 + 70 + (k * 37) % 60) * S, y), fill=(70, 78, 88), width=4 * S)
        d.line((190 * S, y, 236 * S, y), fill=(70, 78, 88), width=4 * S)
        if k < 4: d.line((18 * S, y + 11 * S, W - 18 * S, y + 11 * S), fill=(232, 235, 238), width=S)
    d.rounded_rectangle((10 * S, 192 * S, 150 * S, 244 * S), radius=8 * S, fill=B.INDIGO)
    d.text((22 * S, 218 * S), "합계", font=B.font(18 * S), fill=B.WHITE, anchor="lm")
    d.text((140 * S, 218 * S), "0", font=B.font(24 * S), fill=B.WHITE, anchor="rm")
    for k, (t, c) in enumerate([("현금", (90, 98, 108)), ("카드", B.GREEN)]):
        x0 = (158 + k * 46) * S
        d.rounded_rectangle((x0, 192 * S, x0 + 42 * S, 244 * S), radius=8 * S, fill=c)
        d.text((x0 + 21 * S, 218 * S), t, font=B.font(14 * S), fill=B.WHITE, anchor="mm")
    sg.paste(im.resize((256, 256), Image.LANCZOS), (0, 1792))


def promo(sg):
    # 매달린 행사 안내판 (0.90 x 0.225 m = 512x128 칸) 과 온수 주의 표지 (512x128)
    S = 3
    W, H = 512 * S, 128 * S
    im = Image.new("RGB", (W, H), B.PROMO_YELLOW)
    d = ImageDraw.Draw(im)
    d.rectangle((0, 0, W, 30 * S), fill=B.INDIGO)
    d.text((W / 2, 15 * S), "이달의 행사  ·  " + B.NAME, font=B.font(18 * S), fill=B.WHITE, anchor="mm")
    d.text((W / 2 - 8 * S, 80 * S), "1+1", font=B.font(64 * S), fill=B.PROMO_RED, anchor="rm", stroke_width=S, stroke_fill=B.PROMO_RED)
    d.text((W / 2 + 8 * S, 80 * S), "2+1", font=B.font(64 * S), fill=B.PROMO_BLUE, anchor="lm", stroke_width=S, stroke_fill=B.PROMO_BLUE)
    sg.paste(im.resize((512, 128), Image.LANCZOS), (512, 1792))
    im = Image.new("RGB", (W, H), B.GREEN)
    d = ImageDraw.Draw(im)
    d.rectangle((0, H - 14 * S, W, H), fill=B.GREEN_DARK)
    d.text((W / 2, 60 * S), "온수 주의 · 뜨거워요", font=B.font(46 * S), fill=B.WHITE, anchor="mm")
    sg.paste(im.resize((512, 128), Image.LANCZOS), (512, 1920))


if __name__ == "__main__":
    folder = sys.argv[1] if len(sys.argv) > 1 else os.path.join(B.GAME, "Assets", "Art", "Products")
    p = os.path.join(folder, "signs.png")
    sg = Image.open(p).convert("RGB")
    d = ImageDraw.Draw(sg)
    for i, (ko, en, c, spec) in enumerate(SECTIONS):
        d.rectangle((0, i * ROW, 1023, i * ROW + ROW - 1), fill=c if ko else B.PAPER)   # u 범위 밖도 같은 색 (밉맵 가장자리)
        im, x = section(i, ko, en, c, spec)
        sg.paste(im, (x, i * ROW))
    rails(sg, d)
    pos_screen(sg)
    promo(sg)
    sg.save(p)
    print("brand signs ->", p, sg.size)
