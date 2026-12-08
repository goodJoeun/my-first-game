# 게임 아이콘 (PLAN_RELEASE 4-2, 12-08): 어두운 밤, 불 켜진 편의점 유리창, 그 안에 그림자 없이 서 있는 사람 하나.
# 간판 색은 Tools/story/store_sign.py 와 같다 (초록 줄·흰 바탕·보라 줄). AI 생성 없이 도형으로 그린다.
# 작은 크기(16·24·32)는 따로 단순하게 그린다: 밝은 창 + 검은 사람 + 간판 한 줄.
#
# 쓰기: python Tools/icon/make_icon.py            (게임 폴더에서)
# 결과: Assets/Art/Icon/icon_<크기>.png (1024·512·256·128·64·48·32·16, Unity 플레이어 아이콘)
#       Docs/store/icon/ : Steam 에 올릴 것 (client_icon.ico 16·32, shortcut_icon.ico 16~256, community_icon_184.jpg, icon_1024.png)
import os
from PIL import Image, ImageDraw, ImageFilter, ImageFont

FONT = os.path.join('Assets', 'Resources', 'Fonts', 'NotoSansKR-Bold.ttf')   # 간판 글씨 (큰 크기만)

GREEN, PURPLE, BODY = (20, 120, 90), (120, 60, 170), (245, 247, 244)
NIGHT_TOP, NIGHT_BOTTOM = (11, 13, 19), (6, 7, 10)
FIGURE = (10, 10, 13)
VEST = (16, 44, 35)


def lerp(a, b, t):
    return tuple(int(round(a[i] + (b[i] - a[i]) * t)) for i in range(len(a)))


def vgrad(w, h, top, bottom):
    g = Image.new('RGB', (1, h))
    for y in range(h):
        g.putpixel((0, y), lerp(top, bottom, y / max(1, h - 1)))
    return g.resize((w, h))


def draw(size):
    small = size <= 32
    S = size * 4                      # 4배로 그려 줄인다
    def P(v): return int(round(v * S))
    img = vgrad(S, S, NIGHT_TOP, NIGHT_BOTTOM).convert('RGBA')
    d = ImageDraw.Draw(img)

    # 창 자리 (작은 크기는 창을 크게)
    if small:
        wx0, wx1, wy0, wy1 = 0.10, 0.90, 0.36, 0.80
        sy0, sy1 = 0.20, 0.30
    else:
        wx0, wx1, wy0, wy1 = 0.14, 0.86, 0.38, 0.75
        sy0, sy1 = 0.23, 0.32

    # 건물 벽 (아주 어둡게)
    if not small:
        d.rectangle((P(0.06), P(0.12), P(0.94), P(0.80)), fill=(17, 18, 23))

    # 창의 빛 번짐
    glow = Image.new('RGBA', (S, S), (0, 0, 0, 0))
    gd = ImageDraw.Draw(glow)
    gd.rectangle((P(wx0), P(wy0), P(wx1), P(wy1)), fill=(190, 225, 210, 150 if not small else 90))
    glow = glow.filter(ImageFilter.GaussianBlur(S * (0.05 if not small else 0.03)))
    img = Image.alpha_composite(img, glow)
    d = ImageDraw.Draw(img)

    # 바닥에 비친 창 빛 (사다리꼴)
    if not small:
        spill = Image.new('RGBA', (S, S), (0, 0, 0, 0))
        sd = ImageDraw.Draw(spill)
        sd.polygon([(P(wx0), P(0.80)), (P(wx1), P(0.80)), (P(0.98), P(1.0)), (P(0.02), P(1.0))], fill=(150, 175, 165, 46))
        spill = spill.filter(ImageFilter.GaussianBlur(S * 0.02))
        img = Image.alpha_composite(img, spill)
        d = ImageDraw.Draw(img)
        d.rectangle((P(0.06), P(0.795), P(0.94), P(0.81)), fill=(30, 31, 36))   # 보도 턱

    # 창 안 (형광등 빛: 위가 밝고 아래가 조금 푸르다)
    win = vgrad(P(wx1) - P(wx0), P(wy1) - P(wy0), (236, 243, 239), (188, 208, 200))
    img.paste(win, (P(wx0), P(wy0)))
    d = ImageDraw.Draw(img)

    if not small:
        # 천장 등
        # 천장 등: 오른쪽 하나는 꺼져 있다
        for fx, on in ((0.20, True), (0.43, True), (0.66, False)):
            d.rectangle((P(fx), P(wy0 + 0.02), P(fx + 0.14), P(wy0 + 0.027)), fill=(255, 255, 255) if on else (120, 128, 126))
        if not small:
            # 오른쪽이 조금 어둡다 (꺼진 등 밑)
            sh = Image.new('RGBA', (S, S), (0, 0, 0, 0))
            ImageDraw.Draw(sh).rectangle((P(0.60), P(wy0), P(wx1), P(wy1)), fill=(20, 30, 28, 70))
            sh = sh.filter(ImageFilter.GaussianBlur(S * 0.05))
            img = Image.alpha_composite(img, sh)
            d = ImageDraw.Draw(img)
        if size >= 128:
            # 진열대 (양옆, 흐리고 빛바랜 색)
            shelf = Image.new('RGBA', (S, S), (0, 0, 0, 0))
            sd = ImageDraw.Draw(shelf)
            for (x0, x1) in ((wx0 + 0.02, 0.33), (0.67, wx1 - 0.02)):
                for k in range(4):
                    y = wy0 + 0.10 + k * 0.05
                    sd.rectangle((P(x0), P(y + 0.024), P(x1), P(y + 0.03)), fill=(120, 128, 130, 255))
                    for j in range(7):
                        bx = x0 + (x1 - x0) * (j + 0.5) / 7
                        col = [(150, 92, 84), (84, 112, 140), (170, 150, 96), (96, 130, 104), (130, 100, 126)][(j * 3 + k) % 5]
                        sd.rectangle((P(bx - 0.009), P(y + 0.006 + (j % 2) * 0.003), P(bx + 0.009), P(y + 0.024)), fill=col + (200,))
            shelf = shelf.filter(ImageFilter.GaussianBlur(S * 0.0025))
            img = Image.alpha_composite(img, shelf)
            d = ImageDraw.Draw(img)
        # 창살
        for mx in (0.36, 0.64):
            d.rectangle((P(mx - 0.007), P(wy0), P(mx + 0.007), P(wy1)), fill=(28, 30, 34))

    # 사람: 창 한가운데, 바닥에 그림자가 없다
    cx = 0.5
    if small:
        hr, hy, sw, by0 = 0.085, wy0 + 0.15, 0.30, wy0 + 0.24
    else:
        hr, hy, sw, by0 = 0.048, wy0 + 0.105, 0.19, wy0 + 0.165
    if small:
        d.ellipse((P(cx - hr), P(hy - hr), P(cx + hr), P(hy + hr)), fill=FIGURE)
        d.rectangle((P(cx - hr * 0.45), P(hy + hr * 0.6), P(cx + hr * 0.45), P(by0 + 0.01)), fill=FIGURE)
        d.rounded_rectangle((P(cx - sw / 2), P(by0), P(cx + sw / 2), P(wy1 + 0.02)), radius=P(sw * 0.28), fill=FIGURE)
    else:
        # 사람 모양: 처진 어깨, 몸에 붙인 두 팔. 머리는 조금 길다
        d.ellipse((P(cx - hr * 0.9), P(hy - hr * 1.1), P(cx + hr * 0.9), P(hy + hr * 1.1)), fill=FIGURE)
        d.rectangle((P(cx - hr * 0.42), P(hy + hr * 0.7), P(cx + hr * 0.42), P(by0 + 0.01)), fill=FIGURE)
        body = [(cx - hr * 0.5, by0 - 0.004), (cx - sw * 0.40, by0 + 0.010), (cx - sw * 0.49, by0 + 0.035),
                (cx - sw * 0.52, by0 + 0.08), (cx - sw * 0.53, wy1 + 0.02), (cx + sw * 0.53, wy1 + 0.02),
                (cx + sw * 0.52, by0 + 0.08), (cx + sw * 0.49, by0 + 0.035), (cx + sw * 0.40, by0 + 0.010), (cx + hr * 0.5, by0 - 0.004)]
        d.polygon([(P(x), P(y)) for x, y in body], fill=FIGURE)
        if size >= 128:
            # 팔과 몸 사이 틈 (창 빛이 아주 조금 샌다)
            for sgn in (-1, 1):
                x0 = cx + sgn * sw * 0.335
                d.line([(P(x0), P(by0 + 0.075)), (P(x0 + sgn * 0.006), P(wy1))], fill=(70, 80, 78), width=max(1, P(0.004)))
        if size >= 256:
            # 초록 조끼 (계산대 안의 나와 같은 옷): 가슴 쪽에 아주 어둡게
            vest = [(cx - sw * 0.30, by0 + 0.03), (cx - sw * 0.06, by0 + 0.06), (cx - sw * 0.06, wy1), (cx - sw * 0.30, wy1)]
            d.polygon([(P(x), P(y)) for x, y in vest], fill=VEST)
            d.polygon([(P(2 * cx - x), P(y)) for x, y in vest], fill=VEST)
    # 창틀 아래
    d.rectangle((P(wx0 - 0.01), P(wy1), P(wx1 + 0.01), P(wy1 + (0.05 if small else 0.035))), fill=(24, 25, 30))

    # 간판
    if small:
        d.rectangle((P(0.10), P(sy0), P(0.90), P(sy1)), fill=BODY)
        d.rectangle((P(0.10), P(sy0), P(0.90), P(sy0 + 0.04)), fill=GREEN)
    else:
        d.rectangle((P(0.10), P(sy0), P(0.90), P(sy1)), fill=BODY)
        d.rectangle((P(0.10), P(sy0), P(0.90), P(sy0 + 0.022)), fill=GREEN)
        d.rectangle((P(0.10), P(sy1 - 0.018), P(0.90), P(sy1)), fill=PURPLE)
        mid = (sy0 + 0.022 + sy1 - 0.018) / 2
        r = (sy1 - sy0) * 0.25
        if size >= 256 and os.path.exists(FONT):
            # 간판 글씨 (게임 간판과 같은 이름)
            f = ImageFont.truetype(FONT, P(0.052))
            d.text((P(0.44), P(mid)), '새벽편의점', font=f, fill=GREEN, anchor='mm')
            d.ellipse((P(0.70 - r), P(mid - r), P(0.70 + r), P(mid + r)), fill=PURPLE)
            d.text((P(0.70), P(mid)), '24', font=ImageFont.truetype(FONT, P(0.03)), fill=(255, 255, 255), anchor='mm')
        elif size >= 64:
            # 글씨가 읽히지 않는 크기: 초록 막대 + 보라 동그라미
            d.rectangle((P(0.24), P(mid - 0.012), P(0.62), P(mid + 0.012)), fill=GREEN)
            d.ellipse((P(0.70 - r), P(mid - r), P(0.70 + r), P(mid + r)), fill=PURPLE)

    # 테두리 어둡게
    if not small:
        vig = Image.new('L', (S, S), 0)
        vd = ImageDraw.Draw(vig)
        vd.ellipse((P(-0.25), P(-0.25), P(1.25), P(1.25)), fill=255)
        vig = vig.filter(ImageFilter.GaussianBlur(S * 0.12))
        dark = Image.new('RGBA', (S, S), (0, 0, 0, 255))
        dark.putalpha(vig.point(lambda v: int((255 - v) * 0.55)))
        img = Image.alpha_composite(img, dark)

    # 낡은 화면 같은 결 (큰 크기만)
    if size >= 128:
        noise = Image.effect_noise((S, S), 24).convert('L')
        grain = Image.merge('RGBA', (noise, noise, noise, Image.new('L', (S, S), 18)))
        img = Image.alpha_composite(img, grain)

    # 둥근 네모 (모서리는 투명)
    mask = Image.new('L', (S, S), 0)
    ImageDraw.Draw(mask).rounded_rectangle((0, 0, S - 1, S - 1), radius=P(0.16 if not small else 0.12), fill=255)
    img.putalpha(mask)
    return img.resize((size, size), Image.LANCZOS)


def main():
    root = os.getcwd()
    unity_dir = os.path.join(root, 'Assets', 'Art', 'Icon')
    store_dir = os.path.join(root, 'Docs', 'store', 'icon')
    os.makedirs(unity_dir, exist_ok=True)
    os.makedirs(store_dir, exist_ok=True)
    imgs = {}
    for s in (1024, 512, 256, 128, 64, 48, 32, 24, 16):
        imgs[s] = draw(s)
    for s in (1024, 512, 256, 128, 64, 48, 32, 16):
        imgs[s].save(os.path.join(unity_dir, 'icon_%d.png' % s))
    imgs[1024].save(os.path.join(store_dir, 'icon_1024.png'))
    # Steam 클라이언트 아이콘 (.ico, 32), 바로 가기 아이콘 (.ico, 256 까지), 커뮤니티 아이콘 (184 JPG)
    imgs[32].save(os.path.join(store_dir, 'client_icon.ico'), sizes=[(16, 16), (32, 32)], append_images=[imgs[16]])
    imgs[256].save(os.path.join(store_dir, 'shortcut_icon.ico'), sizes=[(16, 16), (24, 24), (32, 32), (48, 48), (64, 64), (128, 128), (256, 256)],
                   append_images=[imgs[16], imgs[24], imgs[32], imgs[48], imgs[64], imgs[128]])
    comm = Image.new('RGB', (184, 184), NIGHT_BOTTOM)
    c = draw(184)
    comm.paste(c, (0, 0), c)
    comm.save(os.path.join(store_dir, 'community_icon_184.jpg'), quality=95)
    # 한눈에 보는 판 (크기별)
    sheet = Image.new('RGB', (1024 + 512 + 256 + 40 * 4, 1064), (40, 42, 48))
    x = 20
    sheet.paste(imgs[1024], (x, 20), imgs[1024]); x += 1044
    y = 20
    for s in (512, 256, 128, 64, 48, 32, 16):
        sheet.paste(imgs[s], (x, y), imgs[s]); y += s + 12
        if y > 1000: break
    sheet.save(os.path.join(store_dir, 'icon_sheet.png'))
    print('icons ->', unity_dir, store_dir)


if __name__ == '__main__':
    main()
