# 신문 1면 그림 (12-19, review_art.py 에서 떼어 냄). 한국어와 영어를 같이 만든다.
#   Assets/Art/Textures/Outside/News_0~4.png       잡지대 맨 위 단 신문 표지 (SceneBuilder → StoreExtras.Pic, 재질 Pic_News_k)
#   Assets/Resources/Goods/newspaper_face.png      손님이 사 가는 신문의 겉면 = News_0 (StoreWorld.Props NewsDress)
#   Assets/Resources/Goods/newspaper_face_en.png   영어판 News_0 (Lang.Res, 잡지대 News_0 에도 쓴다: StoreWorld.NewsEnglish)
#   Assets/Resources/Goods/news_rack_4_en.png      영어판 News_4 (잡지대, StoreWorld.NewsEnglish)
# 이야기에 닿는 머리기사(0: 실종 신고, 4: 병원 야간 근무자 연락 두절)만 영어판이 있다. 나머지 셋(경제·스포츠·동네)은
# 간판·전단처럼 한국어로 둔다 (PLAN_RELEASE 4-4).
# 날짜: 근무는 10월 마지막 주(10월 26일 ~ 11월 1일, GameController.WasteLabel)라 '2026년 10월'. 12-10 판은 12월이었다.
#   D:/sdgen/.venv/Scripts/python.exe Tools/story/news_art.py
from PIL import Image, ImageDraw, ImageFont, ImageFilter
import random

O = "D:/game/Assets/Art/Textures/Outside/"
G = "D:/game/Assets/Resources/Goods/"
F = "C:/Windows/Fonts/"
KO = {"head": F + "malgunbd.ttf", "body": F + "malgun.ttf", "mast": F + "batang.ttc"}
EN = {"head": F + "georgiab.ttf", "body": F + "georgia.ttf", "mast": F + "georgiab.ttf"}


def grain(im, amt, seed):
    """고른 색이 플라스틱처럼 보이지 않게 잔 얼룩 (review_art.py 와 같다)"""
    random.seed(seed); n = Image.effect_noise(im.size, amt).convert("L").filter(ImageFilter.GaussianBlur(.7))
    return Image.blend(im, Image.merge("RGB", [n] * 3), .06)


def fit(d, s, path, size, width, low):
    while size > low and d.textlength(s, font=ImageFont.truetype(path, size)) > width: size -= 2
    return ImageFont.truetype(path, size), size


def wrap(d, s, font, width):
    """낱말 단위로 줄을 나눈다 (영어 머리기사)"""
    lines, cur = [], ""
    for w in s.split(" "):
        t = (cur + " " + w).strip()
        if cur and d.textlength(t, font=font) > width: lines.append(cur); cur = w
        else: cur = t
    return lines + [cur]


# 신문 1면: 제호, 머리기사, 단, 사진 자리
def news(k, name, tint, head, sub, date, issue, fonts):
    random.seed(40 + k); W, H = 608, 940; im = Image.new("RGB", (W, H), tint); d = ImageDraw.Draw(im); ink = (28, 28, 30)
    en = fonts is EN
    body = lambda n: ImageFont.truetype(fonts["body"], n)
    if en:
        mf, _ = fit(d, name, fonts["mast"], 72, W - 250, 40)
        d.text((24, 30), name, font=mf, fill=ink if k != 2 else (150, 24, 22))
    else:
        d.text((24, 14 if len(name) < 5 else 30), name, font=ImageFont.truetype(fonts["mast"], 92 if len(name) < 5 else 68), fill=ink if k != 2 else (150, 24, 22))
    d.text((W - 190, 30), date, font=body(22), fill=ink); d.text((W - 190, 62), issue % (18000 + k * 733), font=body(22), fill=ink)
    d.line((20, 126, W - 20, 126), fill=ink, width=5); d.line((20, 136, W - 20, 136), fill=ink, width=1)
    hf, hs = fit(d, head, fonts["head"], 58, W - 48, 46 if en else 10)   # 한국어는 예전처럼 한 줄에 맞게 줄인다
    if d.textlength(head, font=hf) <= W - 48:
        d.text((24, 150), head, font=hf, fill=ink); sy = 224
    else:   # 한 줄에 안 들어가면 두 줄 (영어)
        hf = ImageFont.truetype(fonts["head"], 44); lines = wrap(d, head, hf, W - 48)
        for i, s in enumerate(lines[:2]): d.text((24, 144 + i * 50), s, font=hf, fill=ink)
        sy = 246
    sf, _ = fit(d, sub, fonts["body"], 28 if sy == 224 else 24, W - 52, 18)
    d.text((26, sy), sub, font=sf, fill=(60, 60, 64))
    top = 280 if sy == 224 else 290
    px0, py0, px1, py1 = (24, top, 360, 520) if k % 2 == 0 else (250, top, W - 24, 520)
    d.rectangle((px0, py0, px1, py1), fill=(120 + k * 9, 124, 128))
    for _ in range(9): x = random.randint(px0, px1 - 60); d.rectangle((x, random.randint(py0 + 60, py1 - 30), x + random.randint(30, 90), py1), fill=tuple(random.randint(60, 170) for _ in range(3)))
    d.rectangle((px0, py0, px1, py1), outline=ink, width=2)
    cols = 4; cw = (W - 48) / cols
    for c in range(cols):
        x = 24 + c * cw; y = top
        while y < H - 30:
            in_pic = x + cw - 12 > px0 and x < px1 and y < py1 + 8
            if not in_pic:
                if random.random() < .04: d.rectangle((x, y, x + cw - 14, y + 9), fill=ink); y += 8
                else: d.line((x, y, x + (cw - 14) * (1 if random.random() > .12 else random.uniform(.3, .8)), y), fill=(70, 70, 74), width=3)
            y += 11
    d.line((20, H - 22, W - 20, H - 22), fill=ink, width=2)
    return grain(im, 30, k)


NEWS = [("새벽일보", (226, 222, 210), "심야 실종 신고 잇따라", "경찰 \"새벽 외출 자제 당부\""), ("한빛경제", (236, 220, 196), "편의점 야간 매출 3년 새 최저", "골목 상권 불 꺼진다"),
        ("스포츠투데이", (228, 228, 224), "9회말 역전 끝내기!", "가을 야구 마지막 승부"), ("동네소식", (222, 226, 214), "버스 막차 시간 앞당겨져", "새벽 3시 이후 운행 없어"),
        ("새벽일보", (226, 222, 210), "병원 야간 근무자 또 연락 두절", "가족 \"퇴근했다는 말뿐\"")]
NEWS_EN = {0: ("The Dawn Daily", "Late-Night Missing Reports Pile Up", "Police urge residents to stay in after dark"),
           4: ("The Dawn Daily", "Another Hospital Night Worker Goes Missing", "Family: \"All we heard was that she'd clocked out\"")}

if __name__ == "__main__":
    for k, (name, tint, head, sub) in enumerate(NEWS):
        news(k, name, tint, head, sub, "2026년 10월", "제 %d 호", KO).save(O + "News_%d.png" % k)
    news(0, *NEWS[0], "2026년 10월", "제 %d 호", KO).save(G + "newspaper_face.png")
    for k, (name, head, sub) in NEWS_EN.items():
        im = news(k, name, NEWS[k][1], head, sub, "October 2026", "No. %d", EN)
        im.save(G + ("newspaper_face_en.png" if k == 0 else "news_rack_%d_en.png" % k))
    print("ok")
