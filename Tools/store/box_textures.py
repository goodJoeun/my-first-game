# 골판지 상자 그림 (물류 입고 상자·택배 더미 공용, StoreWorld.Cardboard.cs 가 면마다 한 칸씩 쓴다)
#   python box_textures.py            → Assets/Resources/Props/box_atlas.jpg (2048×1024, 4×3 칸, 칸 512×340)
# 칸: 0 테이프 끝+운송장 옆면 / 1 테이프 끝 옆면 / 2 취급 표시 옆면 / 3 민무늬
#     4 윗면(이음매+테이프) / 5 윗면+운송장 / 6 윗면 검은 테이프 / 7 검은 테이프 끝 옆면
#     8 취급 표시 옆면(다른 배치) / 9 윗면+운송장(다른 자리) / 10 테이프 끝+운송장(다른 운송장) / 11 민무늬(구김)
# 글은 숫자·영문 기호뿐이라 언어별 그림이 따로 없다.
import os, numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter

OUT = "D:/game/Assets/Resources/Props/box_atlas.jpg"
CW, CH, S = 512, 340, 2          # 칸 크기, 그릴 때 배율
W, H = CW * S, CH * S
BOLD = "D:/game/Assets/Resources/Fonts/NotoSansKR-Bold.ttf"
F = lambda n: ImageFont.truetype(BOLD, n * S)
KRAFT = np.array([168, 128, 84], np.float32)
INK = (78, 52, 30)


def kraft(rng, ribs=True, crease=False):
    """골판지 바탕: 잔 섬유, 세로 골, 얼룩, 닳아 밝아진 모서리"""
    n = rng.normal(0, 1, (H, W)).astype(np.float32)
    fine = np.asarray(Image.fromarray((n * 40 + 128).clip(0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(.8)), np.float32) - 128
    fib = np.asarray(Image.fromarray((rng.normal(0, 1, (H, W // 12)) * 50 + 128).clip(0, 255).astype(np.uint8)).resize((W, H), Image.BILINEAR), np.float32) - 128   # 가로로 긴 섬유
    blot = np.asarray(Image.fromarray((rng.normal(0, 1, (H // 90, W // 90)) * 60 + 128).clip(0, 255).astype(np.uint8)).resize((W, H), Image.BICUBIC), np.float32) - 128
    v = 1 + fine * .0016 + fib * .0010 + blot * .0005
    if ribs:
        x = np.arange(W, dtype=np.float32)
        v = v * (1 + .014 * np.sin(x / (3.4 * S) * np.pi))[None, :]
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    edge = np.minimum(np.minimum(xx, W - 1 - xx), np.minimum(yy, H - 1 - yy)) / S
    v = v * (1 + .10 * np.exp(-edge / 3.5) - .035 * np.exp(-edge / 22))      # 모서리는 닳아 밝고, 그 안쪽은 손때
    img = (KRAFT[None, None] * v[..., None])
    img[..., 2] *= (1 - blot * .0006)
    im = Image.fromarray(img.clip(0, 255).astype(np.uint8))
    d = ImageDraw.Draw(im, "RGBA")
    for _ in range(5):                                                       # 긁힌 자국
        x0, y0 = rng.uniform(.1, .9) * W, rng.uniform(.1, .9) * H; L = rng.uniform(20, 70) * S; a = rng.uniform(-.5, .5)
        d.line([x0, y0, x0 + L * np.cos(a), y0 + L * np.sin(a)], fill=(215, 180, 135, 46), width=S)
    if crease:
        for _ in range(3):
            y0 = rng.uniform(.2, .8) * H
            d.line([0, y0, W, y0 + rng.uniform(-30, 30) * S], fill=(110, 80, 50, 40), width=2 * S)
            d.line([0, y0 + 2 * S, W, y0 + rng.uniform(-30, 30) * S + 2 * S], fill=(220, 185, 140, 30), width=S)
    return im


def tape_v(im, rng, x0, x1, y0, y1, black=False):
    """세로 테이프: 반투명 누런 띠(밑의 골판지가 비친다), 가장자리 그늘, 세로 윤, 잔주름"""
    lay = Image.new("RGBA", im.size, (0, 0, 0, 0)); d = ImageDraw.Draw(lay)
    col = (26, 26, 30, 250) if black else (214, 182, 122, 205)
    d.rectangle([x0, y0, x1, y1], fill=col)
    w = x1 - x0
    d.rectangle([x0 + w * .16, y0, x0 + w * .30, y1], fill=(255, 250, 235, 26 if black else 44))     # 윤
    d.rectangle([x0 + w * .72, y0, x0 + w * .78, y1], fill=(255, 250, 235, 10 if black else 20))
    for _ in range(int((y1 - y0) / (60 * S)) + 1):                                                   # 주름
        y = rng.uniform(y0, y1)
        d.line([x0, y, x1, y + rng.uniform(-4, 4) * S], fill=(255, 250, 235, 22) if rng.random() < .5 else (60, 40, 20, 22), width=S)
    d.line([x0, y0, x0, y1], fill=(0, 0, 0, 60), width=S); d.line([x1, y0, x1, y1], fill=(0, 0, 0, 70), width=S)
    if y1 < H - 4:                                                                                    # 잘린 끝 (톱니)
        for x in range(int(x0), int(x1), 4 * S):
            d.polygon([x, y1, x + 2 * S, y1 + 3 * S, x + 4 * S, y1], fill=col)
    sh = Image.new("RGBA", im.size, (0, 0, 0, 0)); ImageDraw.Draw(sh).rectangle([x0 - S, y0, x1 + 2 * S, y1 + 2 * S], fill=(40, 25, 10, 60))
    im.alpha_composite(sh.filter(ImageFilter.GaussianBlur(2 * S))); im.alpha_composite(lay)


def barcode(d, rng, x, y, w, h):
    cx = x
    while cx < x + w:
        b = rng.choice([1, 1, 2, 3]) * S; g = rng.choice([1, 1, 2]) * S
        d.rectangle([cx, y, max(cx, min(cx + b, x + w) - 1), y + h], fill=(18, 18, 20)); cx += b + g


def waybill(rng, w, h, kind):
    """운송장 한 장 (w×h 칸 픽셀). 숫자와 막대, 읽히지 않는 잔글씨 줄."""
    w *= S; h *= S
    im = Image.new("RGBA", (w, h), (238, 237, 230, 255)); d = ImageDraw.Draw(im)
    u = h / 100.
    if kind == 0:      # 물류 상자 딱지: 굵은 분류 번호, 막대, 칸
        d.rectangle([0, 0, w, 17 * u], fill=(34, 74, 62)); d.text((5 * u, 1.5 * u), "NU24", font=ImageFont.truetype(BOLD, int(11 * u)), fill=(240, 240, 232))
        d.text((w - 5 * u, 2.5 * u), "LOGIS", font=ImageFont.truetype(BOLD, int(8 * u)), fill=(170, 200, 185), anchor="ra")
        d.text((5 * u, 19 * u), "%s%d-%02d" % (rng.choice(list("ABCDK")), rng.integers(1, 9), rng.integers(1, 99)), font=ImageFont.truetype(BOLD, int(26 * u)), fill=(16, 16, 18))
        d.line([0, 55 * u, w, 55 * u], fill=(60, 60, 60), width=S)
        barcode(d, rng, 5 * u, 60 * u, w - 10 * u, 22 * u)
        d.text((5 * u, 85 * u), "%04d %04d %04d" % tuple(rng.integers(0, 9999, 3)), font=ImageFont.truetype(BOLD, int(8 * u)), fill=(40, 40, 44))
    else:              # 택배 운송장: 보내는 이·받는 이 칸, 막대 둘
        d.rectangle([0, 0, w, 12 * u], fill=(206, 58, 44) if kind == 1 else (38, 70, 130))
        d.text((4 * u, .5 * u), "EXPRESS", font=ImageFont.truetype(BOLD, int(8.5 * u)), fill=(250, 246, 240))
        d.text((w - 4 * u, 1.5 * u), "%03d-%04d-%04d" % (rng.integers(100, 999), rng.integers(0, 9999), rng.integers(0, 9999)), font=ImageFont.truetype(BOLD, int(7 * u)), fill=(250, 246, 240), anchor="ra")
        mid = w * .54
        d.line([mid, 12 * u, mid, h], fill=(90, 90, 90), width=S); d.line([0, 44 * u, mid, 44 * u], fill=(90, 90, 90), width=S); d.line([0, 74 * u, mid, 74 * u], fill=(90, 90, 90), width=S)
        for (y0, n) in ((17, 3), (49, 3), (79, 2)):
            for k in range(n):
                d.rectangle([4 * u, (y0 + k * 7.5) * u, 4 * u + rng.uniform(.25, .5) * w, (y0 + k * 7.5 + 2.4) * u], fill=(70, 70, 76))
        d.text((mid + 4 * u, 14 * u), "%s%02d" % (rng.choice(list("ABCDEF")), rng.integers(1, 99)), font=ImageFont.truetype(BOLD, int(21 * u)), fill=(16, 16, 18))
        barcode(d, rng, mid + 4 * u, 50 * u, w - mid - 8 * u, 26 * u)
        d.text((mid + 4 * u, 80 * u), "%05d-%05d" % tuple(rng.integers(0, 99999, 2)), font=ImageFont.truetype(BOLD, int(7 * u)), fill=(40, 40, 44))
    ImageDraw.Draw(im).rectangle([0, 0, w - 1, h - 1], outline=(150, 150, 146), width=S)
    return im


def stick(im, lab, cx, cy, ang):
    lab = lab.rotate(ang, expand=True, resample=Image.BICUBIC)
    x, y = int(cx * W - lab.width / 2), int(cy * H - lab.height / 2)
    sh = Image.new("RGBA", im.size, (0, 0, 0, 0)); sh.paste((30, 20, 10, 90), (x + 2 * S, y + 3 * S), lab.split()[3])
    im.alpha_composite(sh.filter(ImageFilter.GaussianBlur(2 * S))); im.alpha_composite(lab, (x, y))


def marks(im, rng, x, y, s, which="ufd"):
    """취급 표시 (갈색 한 도 인쇄, 조금 덜 찍힌 듯): u 위로, f 깨짐 주의, d 젖지 않게"""
    lay = Image.new("RGBA", im.size, (0, 0, 0, 0)); d = ImageDraw.Draw(lay); c = INK + (215,); s *= S; x *= W; y *= H
    for ch in which:
        d.rectangle([x, y, x + s, y + s * 1.25], outline=c, width=max(2, int(s * .05)))
        cx = x + s / 2
        if ch == "u":
            for dx in (-.2, .2):
                ax = cx + dx * s
                d.polygon([ax - s * .13, y + s * .45, ax, y + s * .18, ax + s * .13, y + s * .45], fill=c); d.rectangle([ax - s * .04, y + s * .45, ax + s * .04, y + s * .92], fill=c)
            d.rectangle([x + s * .18, y + s * .98, x + s * .82, y + s * 1.05], fill=c)
        elif ch == "f":
            d.polygon([cx - s * .22, y + s * .18, cx + s * .22, y + s * .18, cx + s * .14, y + s * .58, cx - s * .14, y + s * .58], fill=c)
            d.rectangle([cx - s * .03, y + s * .58, cx + s * .03, y + s * .95], fill=c); d.rectangle([cx - s * .18, y + s * .95, cx + s * .18, y + s * 1.03], fill=c)
            d.line([cx + s * .02, y + s * .2, cx - s * .05, y + s * .36, cx + s * .05, y + s * .42, cx - s * .02, y + s * .56], fill=(0, 0, 0, 0), width=max(2, int(s * .035)))
        else:
            d.pieslice([cx - s * .34, y + s * .2, cx + s * .34, y + s * .88], 180, 360, fill=c)
            d.rectangle([cx - s * .025, y + s * .5, cx + s * .025, y + s * .98], fill=c); d.arc([cx - s * .15, y + s * .9, cx, y + s * 1.08], 0, 180, fill=c, width=max(2, int(s * .05)))
        x += s * 1.22
    worn(im, lay, rng)


def code(im, rng, x, y, size, text):
    lay = Image.new("RGBA", im.size, (0, 0, 0, 0)); ImageDraw.Draw(lay).text((x * W, y * H), text, font=F(size), fill=INK + (210,)); worn(im, lay, rng)


def worn(im, lay, rng):
    """인쇄가 군데군데 덜 묻었다"""
    n = Image.fromarray((rng.random((H // 3, W // 3)) * 255).astype(np.uint8)).resize(im.size, Image.BILINEAR).filter(ImageFilter.GaussianBlur(S))
    a = np.asarray(lay.split()[3], np.float32) * (.62 + .38 * (np.asarray(n, np.float32) / 255 > .28))
    lay.putalpha(Image.fromarray(a.clip(0, 255).astype(np.uint8))); im.alpha_composite(lay)


def seam(im):
    d = ImageDraw.Draw(im, "RGBA"); x = W / 2
    d.line([x, 0, x, H], fill=(60, 40, 22, 200), width=2 * S); d.line([x + 2 * S, 0, x + 2 * S, H], fill=(225, 190, 145, 70), width=S)


def cell(k):
    rng = np.random.default_rng(1219 + k * 7)
    im = kraft(rng, ribs=k not in (4, 5, 6, 9), crease=k == 11).convert("RGBA")
    tx0, tx1 = W * .5 - W * .095, W * .5 + W * .095
    if k in (0, 10):
        tape_v(im, rng, tx0, tx1, 0, H * .34)
        stick(im, waybill(rng, 168, 138, 0), .775 if k == 0 else .23, .56, rng.uniform(-2.5, 2.5))
        marks(im, rng, .06 if k == 0 else .62, .58, 34, "uf" if k == 0 else "ud")
    elif k == 1:
        tape_v(im, rng, tx0, tx1, 0, H * .30); marks(im, rng, .70, .52, 38, "uf"); code(im, rng, .06, .70, 22, "NU24  %d EA" % rng.choice([12, 20, 24, 30]))
    elif k == 2:
        marks(im, rng, .09, .16, 46, "ufd"); code(im, rng, .56, .20, 34, "NU24"); code(im, rng, .56, .40, 15, "LOT %05d" % rng.integers(0, 99999)); code(im, rng, .56, .50, 15, "%d x %d x %d" % (rng.integers(20, 50), rng.integers(20, 40), rng.integers(15, 35)))
    elif k == 8:
        marks(im, rng, .60, .40, 40, "uf"); code(im, rng, .08, .14, 30, "NU24"); code(im, rng, .08, .34, 15, "No. %04d" % rng.integers(0, 9999))
    elif k in (4, 5, 9):
        seam(im); tape_v(im, rng, tx0, tx1, 0, H)
        if k == 5: stick(im, waybill(rng, 170, 156, 1), .22, .50, rng.uniform(-4, 4))
        if k == 9: stick(im, waybill(rng, 170, 156, 2), .79, .46, rng.uniform(-4, 4))
    elif k == 6:
        seam(im); tape_v(im, rng, tx0 - W * .01, tx1 + W * .01, 0, H, True); tape_v(im, rng, tx0 + W * .05, tx1 + W * .07, 0, H, True)
    elif k == 7:
        tape_v(im, rng, tx0 - W * .01, tx1 + W * .01, 0, H * .42, True); tape_v(im, rng, tx0 + W * .05, tx1 + W * .07, 0, H * .36, True)
    return im.convert("RGB").resize((CW, CH), Image.LANCZOS)


def main():
    at = Image.new("RGB", (2048, 1024), tuple(int(v) for v in KRAFT))
    for k in range(12): at.paste(cell(k), ((k % 4) * CW, (k // 4) * CH))
    os.makedirs(os.path.dirname(OUT), exist_ok=True); at.save(OUT, quality=93); print("saved", OUT)


if __name__ == "__main__":
    main()
