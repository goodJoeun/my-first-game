# 상점 로고 (PLAN_RELEASE 5단계, 12-09): 형광등처럼 빛나는 흰 글씨 + 간판의 초록·보라 줄.
# 간판 색은 Tools/icon/make_icon.py·Tools/story/store_sign.py 와 같다. 글꼴은 게임에 넣은 Noto Sans KR 굵게(SIL OFL).
# 'A' 하나만 조금 어둡다 (아이콘의 꺼진 천장 등처럼, 하나만 어긋난 것).
#
# logo(lang, width) -> RGBA 투명 바탕 로고. lang: 'en' | 'ko'
import os
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
BOLD = os.path.join(ROOT, 'Assets', 'Resources', 'Fonts', 'NotoSansKR-Bold.ttf')
REG = os.path.join(ROOT, 'Assets', 'Resources', 'Fonts', 'NotoSansKR.ttf')
GREEN, PURPLE = (20, 150, 110), (135, 70, 190)
WHITE = (238, 244, 240)
DIM = (168, 178, 175)


def _text(d, xy, s, font, fill, spacing=0):
    """글자 사이를 spacing 만큼 벌려 그린다. 그린 너비를 돌려준다."""
    x, y = xy
    for i, ch in enumerate(s):
        f = fill(i, ch) if callable(fill) else fill
        d.text((x, y), ch, font=font, fill=f, anchor='ls')
        x += font.getlength(ch) + (spacing if i < len(s) - 1 else 0)
    return x - xy[0]


def _width(s, font, spacing=0):
    return sum(font.getlength(ch) for ch in s) + spacing * (len(s) - 1)


def _glow(layer, radius, strength):
    g = layer.filter(ImageFilter.GaussianBlur(radius))
    a = g.getchannel('A').point(lambda v: min(255, int(v * strength)))
    g.putalpha(a)
    return g


def logo(lang='en', width=2400):
    S = 2                                   # 2배로 그려 줄인다
    W = width * S
    if lang == 'ko':
        lines = [('새벽 3시', 0.62, 0.02), ('편의점', 1.0, 0.06)]
        sub = '3 AM CONVENIENCE STORE'
    else:
        lines = [('3 AM', 1.0, 0.10)]
        sub = 'CONVENIENCE STORE'
    # 큰 줄 글자 크기: 가장 넓은 줄이 너비의 ~74%
    base = 100
    f0 = ImageFont.truetype(BOLD, base)
    widest = max(_width(t, ImageFont.truetype(BOLD, int(base * sc)), base * sc * sp) for t, sc, sp in lines)
    big = base * (W * 0.74) / widest
    fonts = [(t, ImageFont.truetype(BOLD, int(big * sc)), big * sc * sp, big * sc) for t, sc, sp in lines]
    subf = ImageFont.truetype(BOLD, int(big * (0.155 if lang == 'en' else 0.11)))
    sub_sp = subf.size * 0.42
    # 줄 높이
    gap = big * 0.10
    heights = [sz * 0.80 for _, _, _, sz in fonts]
    stripe = max(2, int(big * 0.035))
    H = int(big * 0.25 + sum(heights) + gap * (len(fonts) - 1) + big * 0.16 + stripe * 2 + big * 0.09 + subf.size * 0.85 + big * 0.25)
    txt = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(txt)
    y = big * 0.25
    for (t, f, sp, sz), h in zip(fonts, heights):
        y += h
        w = _width(t, f, sp)
        dimmed = t.find('A') if lang == 'en' else -1
        _text(d, ((W - w) / 2, y), t, f, lambda i, ch, k=dimmed: DIM + (255,) if i == k else WHITE + (255,), sp)
        y += gap
    y += big * 0.16 - gap
    # 간판 줄: 초록 위, 보라 아래. 너비는 부제와 같게
    sw = _width(sub, subf, sub_sp)
    lw = max(sw, W * 0.5)
    x0 = (W - lw) / 2
    d.rectangle((x0, y, x0 + lw, y + stripe), fill=GREEN + (255,))
    d.rectangle((x0, y + stripe * 1.6, x0 + lw, y + stripe * 2.6), fill=PURPLE + (255,))
    y += stripe * 2.6 + big * 0.09 + subf.size * 0.78
    _text(d, ((W - sw) / 2, y), sub, subf, WHITE + (235,), sub_sp)
    # 형광등 빛: 넓고 약한 초록빛 + 좁은 흰 빛
    wide = Image.new('RGBA', txt.size, GREEN + (0,))
    wide.putalpha(txt.getchannel('A'))
    out = Image.new('RGBA', txt.size, (0, 0, 0, 0))
    out = Image.alpha_composite(out, _glow(wide, big * 0.14, 0.7))
    out = Image.alpha_composite(out, _glow(txt, big * 0.035, 0.8))
    out = Image.alpha_composite(out, txt)
    out = out.resize((width, H // S), Image.LANCZOS)
    return out.crop(out.getbbox())


if __name__ == '__main__':
    import sys
    lang = sys.argv[1] if len(sys.argv) > 1 else 'en'
    path = sys.argv[2] if len(sys.argv) > 2 else 'logo_%s.png' % lang
    logo(lang, 1600).save(path)
    print(path)
