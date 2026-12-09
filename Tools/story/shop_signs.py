# 옆 가게의 낡은 간판 (불 꺼진 밤, StoreExtras.cs). 출력: Assets/Art/Textures/Outside/ShopSign_*.png
# 사용: python shop_signs.py <game>
import os, sys, random
from PIL import Image, ImageDraw, ImageFont, ImageFilter

out = os.path.join(sys.argv[1], "Assets", "Art", "Textures", "Outside")
F = lambda size: ImageFont.truetype("C:/Windows/Fonts/malgunbd.ttf", size)
random.seed(9)

def sign(name, text, sub, bg, fg):
    w, h = 1024, 192; im = Image.new("RGB", (w, h), bg); d = ImageDraw.Draw(im)
    d.rectangle((0, 0, w - 1, h - 1), outline=tuple(int(v * .6) for v in bg), width=8)
    d.text((40, 30), text, font=F(104), fill=fg); tw = d.textlength(text, font=F(104)); d.text((60 + tw, 96), sub, font=F(44), fill=fg)
    for _ in range(260):                      # 빗물 자국과 바랜 얼룩
        x = random.randrange(w); y = random.randrange(h); l = random.randrange(10, 70); d.line((x, y, x, y + l), fill=tuple(int(v * random.uniform(.72, .9)) for v in bg), width=random.choice((1, 1, 2)))
    im = im.filter(ImageFilter.GaussianBlur(.6)); im.save(os.path.join(out, "ShopSign_" + name + ".png")); print("->", name)

sign("Laundry", "행복세탁", "수선 · 드라이", (214, 222, 228), (30, 70, 150))
sign("Snack", "새마을분식", "김밥 · 라면", (226, 196, 60), (150, 30, 24))
