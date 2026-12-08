# 상점 캡슐·라이브러리 그림 (PLAN_RELEASE 5단계, 12-09). 게임 화면(봇 -botclean)에 로고만 얹는다 (AI 그림 없음).
# 바탕: 바깥 순찰의 '매장 불 켜진 유리 안에 누가 서 있다' 장면 (봇 fear 모드의 fear_store_someone_1, -botcleansize 3840x2160).
#
# 쓰기: python Tools/store/make_capsules.py <바탕 4K jpg> [사람의 가로 자리 0~1, 기본 0.435]
#   12-09 바탕: D:/sdgen/shots/st_fear4k/013_fear_store_someone_1_clean.jpg (봇이 서는 자리는 회차마다 조금 달라 사람 자리를 따로 준다)
# 결과: Docs/store/capsule/  (_en: 기본(영어) 상점, _ko: 한국어 상점)
import os, sys
from PIL import Image, ImageEnhance, ImageFilter, ImageDraw

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from logo import logo

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(ROOT, 'Docs', 'store', 'capsule')


def grade(im):
    """대비를 조금 올리고 가장자리를 어둡게 (게임 화면의 질감은 그대로)"""
    im = ImageEnhance.Contrast(im).enhance(1.18)
    im = ImageEnhance.Brightness(im).enhance(0.92)
    return im


def vignette(im, strength=0.55, cx=0.5, cy=0.5):
    w, h = im.size
    m = Image.new('L', (256, 256), 0)
    d = ImageDraw.Draw(m)
    for i in range(128, 0, -1):
        v = int(255 * (1 - (i / 128) ** 2.2) * strength)
        d.ellipse((128 - i * 1.45, 128 - i * 1.45, 128 + i * 1.45, 128 + i * 1.45), fill=255 - v if False else v)
    m = m.filter(ImageFilter.GaussianBlur(20)).resize((w, h))
    # m: 가운데 0 → 가장자리 strength
    inv = Image.eval(m, lambda v: v)
    black = Image.new('RGB', (w, h), (4, 5, 7))
    edge = Image.eval(inv, lambda v: 255 - v)
    return Image.composite(im, black, edge.point(lambda v: v))


def shade_bottom(im, start=0.55, amount=0.85):
    """아래쪽을 어둡게 (로고 자리)"""
    w, h = im.size
    g = Image.new('L', (1, h))
    for y in range(h):
        t = max(0.0, (y / h - start) / (1 - start))
        g.putpixel((0, y), int(255 * min(1.0, t) * amount))
    g = g.resize((w, h))
    return Image.composite(Image.new('RGB', (w, h), (4, 5, 7)), im, g)


def crop_ratio(im, cx, cy, ratio, hfrac=1.0):
    """(cx, cy) 를 가운데로 ratio(가로/세로) 인 가장 큰 칸, 높이는 hfrac 배"""
    W, H = im.size
    h = H * hfrac
    w = h * ratio
    if w > W:
        w = W; h = w / ratio
    x0 = min(max(0, cx * W - w / 2), W - w)
    y0 = min(max(0, cy * H - h / 2), H - h)
    return im.crop((int(x0), int(y0), int(x0 + w), int(y0 + h)))


def put_logo(bg, lang, cx, cy, wfrac, hfrac):
    """로고를 (cx, cy) 가운데, 너비 wfrac·높이 hfrac 칸 안에 들어가게"""
    lg = logo(lang, int(bg.width * wfrac * 1.2))
    k = min(bg.width * wfrac / lg.width, bg.height * hfrac / lg.height)
    lg = lg.resize((max(1, int(lg.width * k)), max(1, int(lg.height * k))), Image.LANCZOS)
    x = int(bg.width * cx - lg.width / 2)
    y = int(bg.height * cy - lg.height / 2)
    out = bg.convert('RGBA')
    out.alpha_composite(lg, (max(0, x), max(0, y)))
    return out.convert('RGB')


def portrait(base, fx, ratio, top=0.285):
    """간판 밑에서 바닥까지, 사람을 가운데로 (세로 캡슐)"""
    W, H = base.size
    h = H * (1 - top)
    w = h * ratio
    x0 = min(max(0, fx * W - w / 2), W - w)
    return base.crop((int(x0), int(H * top), int(x0 + w), H))


def save(im, name, size, fmt='JPEG'):
    im = im.resize(size, Image.LANCZOS)
    path = os.path.join(OUT, name)
    if fmt == 'PNG':
        im.save(path)
    else:
        im.convert('RGB').save(path, quality=92)
    print(name, im.size)


def main(base_path, fx=0.435):
    os.makedirs(OUT, exist_ok=True)
    base = grade(Image.open(base_path).convert('RGB'))
    W, H = base.size
    # 사람이 서 있는 가로 자리 (화면 비율). 가로 캡슐은 사람과 화면 가운데 사이를 가운데로
    FX = fx
    CX = (fx + 0.5) / 2
    for lang in ('en', 'ko'):
        # Header 920x430 / Library Header 같은 그림: 유리창 위, 로고 아래
        im = crop_ratio(base, CX, 0.60, 920 / 430, 0.66)
        im = shade_bottom(vignette(im, 0.6), 0.50, 0.92)
        hd = put_logo(im, lang, 0.5, 0.775, 0.56, 0.40)
        save(hd, 'header_capsule_%s.jpg' % lang, (920, 430))
        save(hd, 'library_header_%s.jpg' % lang, (920, 430))
        # Main 1232x706: 간판까지
        im = crop_ratio(base, CX, 0.56, 1232 / 706, 0.86)
        im = shade_bottom(vignette(im, 0.6), 0.55, 0.92)
        save(put_logo(im, lang, 0.5, 0.81, 0.54, 0.34), 'main_capsule_%s.jpg' % lang, (1232, 706))
        # Vertical 748x896 / Library Capsule 600x900: 간판 밑에서 바닥까지, 사람을 가운데로, 로고는 아래 인도 위
        for name, size in (('vertical_capsule', (748, 896)), ('library_capsule', (600, 900))):
            im = shade_bottom(vignette(portrait(base, FX, size[0] / size[1]), 0.65), 0.50, 0.9)
            save(put_logo(im, lang, 0.5, 0.79, 0.86, 0.30), '%s_%s.jpg' % (name, lang), size)
        # Small 462x174: 로고가 거의 가득, 바탕은 유리창을 흐리게
        im = crop_ratio(base, CX, 0.52, 462 / 174, 0.40).filter(ImageFilter.GaussianBlur(base.width / 400))
        im = ImageEnhance.Brightness(im).enhance(0.35)
        save(put_logo(im, lang, 0.5, 0.5, 0.92, 0.88), 'small_capsule_%s.jpg' % lang, (462, 174))
        # Library Logo: 투명, 1280x720 칸에 맞춰 너비 1280 또는 높이 720
        lg = logo(lang, 1600)
        k = min(1280 / lg.width, 720 / lg.height)
        lg = lg.resize((round(lg.width * k), round(lg.height * k)), Image.LANCZOS)
        lg.save(os.path.join(OUT, 'library_logo_%s.png' % lang))
        print('library_logo_%s.png' % lang, lg.size)
    # Library Hero 3840x1240: 글 없음. 가운데 860x380(1920x620 기준) 안에 사람
    im = crop_ratio(base, FX, 0.55, 3840 / 1240, 0.57)
    im = vignette(im, 0.5)
    save(im, 'library_hero.png', (3840, 1240), 'PNG')
    # Page Background 1438x810: 어둡고 흐리게
    im = ImageEnhance.Brightness(base.filter(ImageFilter.GaussianBlur(base.width / 300))).enhance(0.45)
    save(vignette(crop_ratio(im, 0.5, 0.55, 1438 / 810, 0.9), 0.8), 'page_background.jpg', (1438, 810))


if __name__ == '__main__':
    main(sys.argv[1], float(sys.argv[2]) if len(sys.argv) > 2 else 0.435)
