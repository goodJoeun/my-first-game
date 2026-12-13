# 가게 바깥 그림 (PLAN_POLISH 4-4). Editor/SceneBuilder.cs·OutsideBuilder.cs 가 쓴다.
#  - 앞 유리에 붙은 포스터 넷: 행사(1+1·2+1), 택배 접수, 야간 아르바이트 모집, 24시간 영업 띠. 매장 이름·색은 Tools/store/brand.py.
#  - 건너편 건물의 불 켜진 창 셋: 커튼 친 방, 블라인드 내린 방, 텔레비전만 켜진 방.
# 출력: Assets/Art/Textures/Outside/*.png
# 사용: python outside_pics.py <game>
import os, sys, random
from PIL import Image, ImageDraw, ImageFont, ImageFilter

game = sys.argv[1]
out = os.path.join(game, "Assets", "Art", "Textures", "Outside")
os.makedirs(out, exist_ok=True)
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "store"))
import brand as B                    # 매장 이름·색·글꼴 (12-13 개편)
F = lambda size, bold=True: B.font(size, bold)
random.seed(1206)

def save(im, name):
    # 햇빛에 바랜 듯 조금 탁하게, 모서리는 테이프
    im.save(os.path.join(out, name))
    print("->", name)

def tape(d, w, h):
    for (x, y) in [(0, 0), (w, 0), (0, h), (w, h)]:
        d.polygon([(x - 34, y), (x, y - 34), (x + 34, y), (x, y + 34)], fill=(236, 232, 214, 200))

def centered(d, y, text, font, fill, w):
    tw = d.textlength(text, font=font)
    d.text(((w - tw) / 2, y), text, font=font, fill=fill)

# 1. 행사 포스터: 업계 공통 빨강·노랑 위에 브랜드 띠 (12-13 개편, Tools/store/brand.py)
w, h = 512, 704
im = Image.new("RGBA", (w, h), B.PROMO_RED + (255,)); d = ImageDraw.Draw(im)
d.rectangle((0, 0, w, 104), fill=B.WHITE + (255,))
d.rectangle((0, 98, w, 110), fill=B.INDIGO + (255,))
B.logo(d, 30, 52, 46)
d.text((w - 30, 52), "이달의 행사", font=F(44), fill=B.INDIGO + (255,), anchor="rm")
centered(d, 130, "1+1", F(200), B.PROMO_YELLOW + (255,), w)
centered(d, 350, "2+1", F(150), (255, 255, 255, 255), w)
d.rounded_rectangle((44, 548, w - 44, 628), 40, fill=(255, 255, 255, 255))
centered(d, 560, "음료 · 과자 · 라면", F(44), B.PROMO_RED + (255,), w)
centered(d, 646, B.FULL, F(30), (255, 228, 180, 255), w)
tape(d, w, h); save(im, "Poster_Promo.png")

# 2. 택배 접수 (남보라)
w, h = 512, 600
im = Image.new("RGBA", (w, h), B.INDIGO + (255,)); d = ImageDraw.Draw(im)
bx, by = 156, 64
d.polygon([(bx, by + 60), (bx + 100, by), (bx + 300, by + 40), (bx + 200, by + 100)], fill=(222, 178, 110, 255))   # 상자 윗면
d.polygon([(bx, by + 60), (bx + 200, by + 100), (bx + 200, by + 260), (bx, by + 220)], fill=(196, 146, 82, 255))
d.polygon([(bx + 200, by + 100), (bx + 300, by + 40), (bx + 300, by + 200), (bx + 200, by + 260)], fill=(170, 122, 64, 255))
d.line([(bx + 50, by + 30), (bx + 250, by + 70)], fill=(245, 235, 200, 255), width=14)
centered(d, 350, "택배 접수", F(96), (255, 255, 255, 255), w)
centered(d, 470, "보내는 택배 · 반품 접수 24시간", F(30, False), (214, 210, 255, 255), w)
d.rectangle((0, h - 70, w, h), fill=B.WHITE + (255,))
B.logo_centered(d, w / 2, h - 35, 34)
tape(d, w, h); save(im, "Poster_Parcel.png")

# 3. 야간 아르바이트 모집 (흰 바탕, 초록)
w, h = 448, 600
im = Image.new("RGBA", (w, h), (246, 247, 244, 255)); d = ImageDraw.Draw(im)
d.rectangle((0, 0, w, 120), fill=B.GREEN + (255,))
centered(d, 20, "아르바이트", F(64), (255, 255, 255, 255), w)
centered(d, 150, "모집", F(90), B.GREEN + (255,), w)
lines = [("근무", "야간 22:00 ~ 08:00"), ("요일", "주 5일 (협의)"), ("우대", "야간 경험자"), ("문의", "매장 계산대")]
y = 290
for k, v in lines:
    d.text((40, y), k, font=F(30), fill=B.INDIGO + (255,))
    d.text((140, y), v, font=F(30, False), fill=(40, 40, 40, 255))
    y += 62
d.line([(40, y + 6), (w - 40, y + 6)], fill=(200, 200, 190, 255), width=2)
B.logo_centered(d, w / 2, y + 44, 30)
tape(d, w, h); save(im, "Poster_Job.png")

# 4. 24시간 영업 띠 (남보라 + 초록)
w, h = 1024, 200
im = Image.new("RGBA", (w, h), B.INDIGO + (255,)); d = ImageDraw.Draw(im)
d.rectangle((0, h - 30, w, h), fill=B.GREEN + (255,))
centered(d, 34, "24시간 영업 · 연중무휴", F(92), (255, 255, 255, 255), w)
save(im, "Poster_Open24.png")

# --- 불 켜진 창 (256×256): 안쪽 빛 + 가림
def room_light(w, h, c0, c1):
    im = Image.new("RGB", (w, h)); px = im.load()
    for yy in range(h):
        for xx in range(w):
            t = ((xx - w * 0.45) ** 2 + (yy - h * 0.3) ** 2) ** 0.5 / (w * 0.8)
            t = min(1.0, t)
            px[xx, yy] = tuple(int(c0[i] * (1 - t) + c1[i] * t) for i in range(3))
    return im

W = 256
# 커튼 친 방: 따뜻한 빛, 양쪽 주름 커튼
im = room_light(W, W, (255, 200, 130), (150, 90, 45)); d = ImageDraw.Draw(im)
for side in (0, 1):
    x0 = 0 if side == 0 else int(W * 0.66)
    x1 = int(W * 0.34) if side == 0 else W
    for k in range(x0, x1, 9):
        shade = 110 + int(40 * ((k // 9) % 2))
        d.rectangle((k, 0, k + 9, W), fill=(shade, int(shade * 0.55), int(shade * 0.4)))
d.rectangle((0, 0, W, 10), fill=(60, 45, 35))
im = im.filter(ImageFilter.GaussianBlur(1.2)); im.save(os.path.join(out, "Window_Curtain.png")); print("-> Window_Curtain.png")

# 블라인드 내린 방: 흰 빛, 가로 살
im = room_light(W, W, (235, 240, 235), (120, 125, 120)); d = ImageDraw.Draw(im)
for yy in range(0, int(W * 0.8), 12):
    d.rectangle((0, yy + 8, W, yy + 11), fill=(70, 72, 70))
d.rectangle((0, int(W * 0.8), W, W), fill=(200, 205, 200))
im = im.filter(ImageFilter.GaussianBlur(0.8)); im.save(os.path.join(out, "Window_Blind.png")); print("-> Window_Blind.png")

# 텔레비전만 켜진 방: 어둡고 아래 한쪽에 푸른 빛
im = Image.new("RGB", (W, W), (14, 16, 24)); px = im.load()
for yy in range(W):
    for xx in range(W):
        t = ((xx - W * 0.3) ** 2 + (yy - W * 0.82) ** 2) ** 0.5 / (W * 0.55)
        a = max(0.0, 1 - t) ** 1.6
        px[xx, yy] = (int(14 + 70 * a), int(16 + 110 * a), int(24 + 170 * a))
im.save(os.path.join(out, "Window_Tv.png")); print("-> Window_Tv.png")
