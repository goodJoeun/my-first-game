# 매장 앞 유리의 작은 스티커 (StoreFront.cs). 출력: Assets/Art/Textures/Outside/Poster_S_*.png
# 사용: python front_stickers.py <game>
import os, sys
from PIL import Image, ImageDraw, ImageFont

out = os.path.join(sys.argv[1], "Assets", "Art", "Textures", "Outside")
BOLD, REG = "C:/Windows/Fonts/malgunbd.ttf", "C:/Windows/Fonts/malgun.ttf"
F = lambda size, bold=True: ImageFont.truetype(BOLD if bold else REG, size)

def new(w, h, bg): im = Image.new("RGBA", (w, h), bg + (255,)); return im, ImageDraw.Draw(im)
def mid(d, y, t, f, fill, w): d.text(((w - d.textlength(t, font=f)) / 2, y), t, font=f, fill=fill)
def save(im, n): im.save(os.path.join(out, "Poster_S_" + n + ".png")); print("->", n)

im, d = new(256, 144, (250, 204, 30)); d.rectangle((6, 6, 249, 137), outline=(190, 30, 30), width=6); mid(d, 22, "담 배", F(78), (190, 30, 30), 256); save(im, "Tobacco")
im, d = new(256, 256, (252, 252, 248)); d.rectangle((0, 0, 255, 70), fill=(200, 30, 36)); mid(d, 10, "CCTV", F(46), (255, 255, 255), 256)
d.rounded_rectangle((70, 96, 186, 156), 12, fill=(40, 44, 52)); d.ellipse((150, 106, 190, 146), fill=(20, 22, 26)); d.ellipse((162, 118, 178, 134), fill=(90, 130, 170)); d.rectangle((110, 156, 128, 184), fill=(40, 44, 52))
mid(d, 196, "24시간 녹화 중", F(30), (30, 34, 44), 256); save(im, "Cctv")
im, d = new(384, 256, (252, 252, 248)); d.ellipse((20, 40, 150, 170), outline=(210, 30, 36), width=14); d.line((42, 62, 128, 148), fill=(210, 30, 36), width=14); mid(d, 78, "19", F(52), (30, 34, 44), 170)
d.text((166, 48), "청소년에게", font=F(34), fill=(30, 34, 44)); d.text((166, 92), "술·담배를", font=F(34), fill=(210, 30, 36)); d.text((166, 136), "팔지 않습니다", font=F(30), fill=(30, 34, 44)); mid(d, 204, "신분증을 확인합니다", F(26, False), (90, 94, 100), 384); save(im, "NoMinor")
im, d = new(384, 128, (34, 60, 120)); mid(d, 14, "카드 · 교통카드", F(40), (255, 255, 255), 384); mid(d, 72, "간편 결제 됩니다", F(34), (250, 214, 60), 384); save(im, "Card")
im, d = new(256, 256, (24, 120, 90)); mid(d, 26, "ATM", F(92), (255, 255, 255), 256); d.rectangle((30, 150, 225, 156), fill=(255, 255, 255)); mid(d, 172, "현금 인출 · 365일", F(28), (255, 255, 255), 256); save(im, "Atm")
