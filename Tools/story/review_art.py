# 글씨 없는 판에 입힐 그림 (PLAN_REVIEW O2·O3·O6·C9, 2026-12-10).
#   Assets/Art/Textures/Outside/  Sign_Staff, Sign_Exit, Screen_Atm, Screen_Coffee, News_0~4, Mag_0~4, Steamer_Back, Dispenser_Front, Pole_Band
#   Assets/Resources/Posters/flyer_back.png  유리에 붙인 전단을 안에서 본 뒷면 (StoreWorld.Police.cs)
#   Assets/Resources/Goods/newspaper_face.png  손님이 사 가는 신문의 겉면 (StoreWorld.Shopping.cs)
# 장면에 입히는 것은 StoreExtras.Labels (RenderSetup 이 다시 짓는다).   python review_art.py
from PIL import Image, ImageDraw, ImageFont, ImageFilter
import random

O = "D:/game/Assets/Art/Textures/Outside/"
B = lambda n: ImageFont.truetype("C:/Windows/Fonts/malgunbd.ttf", n)
R = lambda n: ImageFont.truetype("C:/Windows/Fonts/malgun.ttf", n)
S = lambda n: ImageFont.truetype("C:/Windows/Fonts/batang.ttc", n)


def grain(im, amt, seed):
    """고른 색이 플라스틱처럼 보이지 않게 잔 얼룩"""
    random.seed(seed); n = Image.effect_noise(im.size, amt).convert("L").filter(ImageFilter.GaussianBlur(.7))
    return Image.blend(im, Image.merge("RGB", [n] * 3), .06)


def text_c(d, cx, y, s, font, fill):
    w = d.textlength(s, font=font); d.text((cx - w / 2, y), s, font=font, fill=fill)


# 창고 문 표지: 흰 아크릴판에 붉은 글씨
im = Image.new("RGB", (1000, 360), (232, 230, 224)); d = ImageDraw.Draw(im)
d.rectangle((10, 10, 989, 349), outline=(170, 30, 28), width=10)
d.ellipse((46, 100, 206, 260), outline=(190, 30, 28), width=22); d.line((80, 226, 172, 134), fill=(190, 30, 28), width=22)
d.text((250, 62), "관계자 외", font=B(120), fill=(180, 28, 26)); d.text((250, 196), "출입금지", font=B(120), fill=(30, 30, 32))
d.text((742, 270), "STAFF ONLY", font=B(34), fill=(90, 90, 94))
grain(im, 40, 1).save(O + "Sign_Staff.png")

# 비상구 유도등: 초록 바탕에 흰 사람과 문
im = Image.new("RGB", (720, 320), (20, 150, 74)); d = ImageDraw.Draw(im)
d.rectangle((0, 0, 719, 319), outline=(12, 100, 50), width=8)
d.rectangle((44, 50, 200, 272), fill=(240, 250, 242))                                                   # 문
x, y = 118, 86
d.ellipse((x - 22, y - 22, x + 22, y + 22), fill=(20, 150, 74))                                         # 달리는 사람 (문 안에 초록)
d.line((x - 4, y + 22, x - 22, y + 92), fill=(20, 150, 74), width=24); d.line((x - 22, y + 92, x - 62, y + 150), fill=(20, 150, 74), width=20); d.line((x - 22, y + 92, x + 26, y + 124), fill=(20, 150, 74), width=20)
d.line((x + 26, y + 124, x + 30, y + 176), fill=(20, 150, 74), width=18); d.line((x - 10, y + 40, x + 40, y + 58), fill=(20, 150, 74), width=18); d.line((x - 10, y + 40, x - 58, y + 60), fill=(20, 150, 74), width=18)
d.polygon([(300, 160), (252, 112), (252, 142), (222, 142), (222, 178), (252, 178), (252, 208)], fill=(240, 250, 242))   # 화살표 (문 쪽으로)
d.text((330, 60), "비상구", font=B(120), fill=(240, 250, 242)); d.text((338, 200), "EXIT", font=B(72), fill=(240, 250, 242))
im.save(O + "Sign_Exit.png")

# 현금인출기 화면
im = Image.new("RGB", (600, 440), (16, 52, 104)); d = ImageDraw.Draw(im)
d.rectangle((0, 0, 599, 64), fill=(10, 34, 74)); d.text((20, 12), "새벽은행 ATM", font=B(36), fill=(235, 240, 250)); d.text((430, 20), "24시간", font=R(28), fill=(150, 190, 240))
text_c(d, 300, 84, "원하시는 거래를 선택하세요", R(30), (220, 232, 250))
for k, s in enumerate(["예금 출금", "입금", "계좌 이체", "잔액 조회", "통장 정리", "취소"]):
    x0 = 28 + (k % 2) * 284; y0 = 146 + (k // 2) * 92
    d.rounded_rectangle((x0, y0, x0 + 260, y0 + 72), 10, fill=(232, 238, 248) if k < 5 else (200, 70, 60)); text_c(d, x0 + 130, y0 + 16, s, B(32), (16, 44, 92) if k < 5 else (250, 240, 236))
d.text((24, 408), "수수료 1,300원 · 1회 최대 100만원", font=R(20), fill=(150, 180, 225))
im.save(O + "Screen_Atm.png")

# 커피 기계 화면
im = Image.new("RGB", (560, 320), (26, 18, 14)); d = ImageDraw.Draw(im)
d.text((20, 10), "원두커피", font=B(44), fill=(240, 220, 190)); d.text((330, 24), "컵을 놓고 누르세요", font=R(22), fill=(200, 170, 130))
for k, (s, p) in enumerate([("아메리카노", "1,200"), ("카페라떼", "1,800"), ("에스프레소", "1,000"), ("온수", "무료")]):
    x0 = 20 + (k % 2) * 270; y0 = 86 + (k // 2) * 112
    d.rounded_rectangle((x0, y0, x0 + 250, y0 + 96), 12, fill=(86, 52, 30)); d.text((x0 + 16, y0 + 10), s, font=B(34), fill=(250, 236, 214)); d.text((x0 + 16, y0 + 54), p, font=R(28), fill=(240, 190, 100))
im.save(O + "Screen_Coffee.png")


# 신문 1면: 제호, 머리기사, 단, 사진 자리
def news(k, name, tint, head, sub):
    random.seed(40 + k); W, H = 608, 940; im = Image.new("RGB", (W, H), tint); d = ImageDraw.Draw(im); ink = (28, 28, 30)
    d.text((24, 14 if len(name) < 5 else 30), name, font=S(92 if len(name) < 5 else 68), fill=ink if k != 2 else (150, 24, 22)); d.text((W - 190, 30), "2026년 12월", font=R(22), fill=ink); d.text((W - 190, 62), "제 %d 호" % (18000 + k * 733), font=R(22), fill=ink)
    d.line((20, 126, W - 20, 126), fill=ink, width=5); d.line((20, 136, W - 20, 136), fill=ink, width=1)
    hs = 58
    while d.textlength(head, font=B(hs)) > W - 48: hs -= 2
    d.text((24, 150), head, font=B(hs), fill=ink); d.text((26, 224), sub, font=R(28), fill=(60, 60, 64))
    px0, py0, px1, py1 = (24, 280, 360, 520) if k % 2 == 0 else (250, 280, W - 24, 520)
    d.rectangle((px0, py0, px1, py1), fill=(120 + k * 9, 124, 128))
    for _ in range(9): x = random.randint(px0, px1 - 60); d.rectangle((x, random.randint(py0 + 60, py1 - 30), x + random.randint(30, 90), py1), fill=tuple(random.randint(60, 170) for _ in range(3)))
    d.rectangle((px0, py0, px1, py1), outline=ink, width=2)
    cols = 4; cw = (W - 48) / cols
    for c in range(cols):
        x = 24 + c * cw; y = 280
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
for k, a in enumerate(NEWS): news(k, *a).save(O + "News_%d.png" % k)
news(0, *NEWS[0]).save("D:/game/Assets/Resources/Goods/newspaper_face.png")


# 잡지 표지: 큰 제호, 사진 자리, 기사 제목
def mag(k, name, bg, fg, lines):
    random.seed(70 + k); W, H = 608, 940; im = Image.new("RGB", (W, H), bg); d = ImageDraw.Draw(im)
    for _ in range(5):
        x = random.randint(-80, W - 120); y = random.randint(220, H - 260); r = random.randint(110, 260); c = tuple(max(0, min(255, v + random.randint(-46, 46))) for v in bg); d.ellipse((x, y, x + r, y + r), fill=c)
    im = im.filter(ImageFilter.GaussianBlur(14)); d = ImageDraw.Draw(im)
    text_c(d, W / 2, 24, name, B(118 if len(name) < 5 else 92), fg); d.text((30, 170), "12월호", font=B(34), fill=fg); d.text((W - 150, 174), "8,500원", font=R(28), fill=fg)
    for i, s in enumerate(lines): d.text((30, H - 300 + i * 78), s, font=B(46 if i == 0 else 36), fill=fg)
    d.rectangle((W - 170, H - 96, W - 30, H - 30), fill=(245, 245, 245))
    for x in range(W - 162, W - 38, 7): d.line((x, H - 90, x, H - 36), fill=(20, 20, 20), width=random.choice((1, 2, 3)))
    return grain(im, 26, 20 + k)


MAGS = [("월간 낚시", (38, 86, 120), (244, 246, 240), ["겨울 방파제 감성돔", "초보 채비 완전 정복", "새벽 물때표 부록"]), ("주부생활", (196, 92, 104), (255, 248, 240), ["15분 저녁 반찬 30", "겨울 난방비 줄이기", "연말 정리 수납법"]),
        ("자동차", (36, 38, 44), (240, 196, 60), ["신형 전기 SUV 시승", "중고차 살 때 볼 것", "겨울 타이어 비교"]), ("퍼즐왕", (238, 206, 80), (40, 40, 60), ["스도쿠 120문제", "낱말 퍼즐 특대호", "정답 응모 상품권"]),
        ("괴담", (24, 22, 28), (196, 36, 36), ["새벽 3시의 손님", "돌아보면 안 되는 길", "독자 제보 실화"])]
for k, a in enumerate(MAGS): mag(k, *a).save(O + "Mag_%d.png" % k)

# 찜기 뒷면: 크림색 철판에 통풍구, 명판, 경고 딱지, 전선 구멍
im = Image.new("RGB", (560, 800), (196, 188, 170)); d = ImageDraw.Draw(im)
d.rectangle((6, 6, 553, 793), outline=(150, 142, 126), width=6)
for y in range(90, 300, 26): d.rounded_rectangle((70, y, 490, y + 12), 6, fill=(52, 48, 44))
d.rectangle((60, 360, 330, 520), fill=(214, 214, 210), outline=(110, 110, 110), width=3)
d.text((76, 370), "호빵 찜기 SB-240", font=B(26), fill=(30, 30, 30)); d.text((76, 410), "정격 220V 60Hz 650W", font=R(20), fill=(40, 40, 40)); d.text((76, 440), "제조 2019. 03", font=R(20), fill=(40, 40, 40)); d.text((76, 470), "(주)새벽전기", font=R(20), fill=(40, 40, 40))
d.rectangle((360, 360, 500, 520), fill=(236, 200, 40), outline=(30, 30, 30), width=4); d.polygon([(430, 378), (392, 446), (468, 446)], outline=(30, 30, 30), width=6); d.text((422, 396), "!", font=B(44), fill=(30, 30, 30)); d.text((376, 460), "고온 주의", font=B(26), fill=(30, 30, 30))
for x, y in ((34, 34), (526, 34), (34, 766), (526, 766)): d.ellipse((x - 9, y - 9, x + 9, y + 9), fill=(120, 114, 102)); d.line((x - 6, y, x + 6, y), fill=(60, 56, 50), width=2)
d.ellipse((240, 640, 320, 720), fill=(30, 28, 26)); d.line((280, 680, 280, 800), fill=(22, 22, 22), width=22)
grain(im, 46, 5).save(O + "Steamer_Back.png")

# 온수기 앞판: 스테인리스 위쪽에 표시창, 아래는 물 나오는 검은 홈
im = Image.new("RGB", (560, 1000), (168, 172, 176)); d = ImageDraw.Draw(im)
for y in range(0, 1000, 3): c = 160 + random.randint(-7, 7); d.line((0, y, 559, y), fill=(c, c + 3, c + 6))
d.rounded_rectangle((60, 56, 500, 196), 14, fill=(22, 26, 30)); d.text((84, 70), "온수 98°C", font=B(44), fill=(250, 110, 60)); d.text((84, 132), "보온 중", font=B(36), fill=(120, 220, 140)); d.ellipse((430, 104, 468, 142), fill=(250, 80, 50))
d.rounded_rectangle((40, 430, 520, 900), 22, fill=(30, 32, 36))
for x, s, c in ((170, "온수", (220, 60, 44)), (390, "정수", (60, 130, 220))):
    d.rounded_rectangle((x - 70, 452, x + 70, 512), 10, fill=c); text_c(d, x, 458, s, B(40), (250, 250, 250))
d.text((60, 930), "뜨거운 물 화상 주의", font=B(34), fill=(40, 40, 44))
im.save(O + "Dispenser_Front.png")

# 전단 뒷면: 흰 종이에 앞면 글씨가 옅게 비친다
random.seed(9); im = Image.new("RGB", (420, 594), (226, 224, 216)); d = ImageDraw.Draw(im)
d.rectangle((60, 90, 360, 330), fill=(210, 208, 201))
for y in (40, 370, 420, 470, 520): d.rectangle((50, y, random.randint(260, 370), y + 22), fill=(212, 210, 203))
for x, y in ((30, 12), (390, 12), (30, 582), (390, 582)): d.rectangle((x - 26, y - 10, x + 26, y + 10), fill=(204, 196, 160))   # 테이프
grain(im.filter(ImageFilter.GaussianBlur(2)), 30, 9).save("D:/game/Assets/Resources/Posters/flyer_back.png")
# 전봇대 띠: 노랑·검정 빗금 (해져서 탁하다)
random.seed(12); im = Image.new("RGB", (512, 512), (198, 160, 30)); d = ImageDraw.Draw(im)
for x in range(-512, 1024, 128): d.polygon([(x, 0), (x + 64, 0), (x + 64 + 512, 512), (x + 512, 512)], fill=(26, 26, 28))
for _ in range(260): x = random.randint(0, 511); y = random.randint(0, 511); d.line((x, y, x + random.randint(-3, 3), y + random.randint(6, 40)), fill=(120, 112, 96), width=1)
grain(im.filter(ImageFilter.GaussianBlur(.8)), 60, 12).save(O + "Pole_Band.png")
print("ok")
