# 매장 간판 그림 (Editor/OutsideBuilder.cs 가 쓴다): 위 초록 띠, 흰 판, 아래 보라 띠. 매장 이름은 "새벽편의점 24" (PLAN_POLISH 4-5).
# 영수증·인수인계 메모·송장·포스기 화면·통장 입금 내역과 같은 이름이다.
# 사용: python store_sign.py <game>
import os, sys
from PIL import Image, ImageDraw, ImageFont

game = sys.argv[1]
W, H = 2048, 160
BOLD = "C:/Windows/Fonts/malgunbd.ttf"
F = lambda size: ImageFont.truetype(BOLD, size)
GREEN, PURPLE, BODY = (20, 120, 90), (120, 60, 170), (245, 247, 244)

im = Image.new("RGBA", (W, H), BODY + (255,))
d = ImageDraw.Draw(im)
d.rectangle((0, 0, W, 25), fill=GREEN + (255,))
d.rectangle((0, H - 18, W, H), fill=PURPLE + (255,))

# 가운데보다 조금 왼쪽에 이름, 그 뒤에 보라 동그라미 속 "24"
name, f = "새벽편의점", F(86)
nw = d.textlength(name, font=f)
r = 40                                     # "24" 동그라미 반지름
gap = 22
x0 = 470
mid = (25 + H - 18) / 2
d.text((x0, mid), name, font=f, fill=GREEN + (255,), anchor="lm")
cx = x0 + nw + gap + r
d.ellipse((cx - r, mid - r, cx + r, mid + r), fill=PURPLE + (255,))
d.text((cx, mid + 2), "24", font=F(44), fill=(255, 255, 255, 255), anchor="mm")

# 오른쪽: 작은 글씨
d.text((1440, mid), "24시간 영업", font=F(40), fill=PURPLE + (255,), anchor="lm")

path = os.path.join(game, "Assets", "Art", "Textures", "Sign", "Store_Sign.png")
im.save(path)
print("sign ->", path)
