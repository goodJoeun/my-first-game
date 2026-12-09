# 그림: 커피 표지, 자판기 앞면
from PIL import Image, ImageDraw, ImageFont
import random
F=lambda n: ImageFont.truetype("C:/Windows/Fonts/malgunbd.ttf", n); O="D:/game/Assets/Art/Textures/Outside/"
im=Image.new("RGB",(384,256),(60,36,22)); d=ImageDraw.Draw(im); d.text((24,20),"원두커피",font=F(72),fill=(240,225,200)); d.text((26,120),"HOT 1,200원",font=F(44),fill=(240,190,90)); d.text((26,184),"ICE 1,500원",font=F(44),fill=(150,200,235)); im.save(O+"Poster_S_Coffee.png")
random.seed(4); im=Image.new("RGB",(512,864),(24,26,30)); d=ImageDraw.Draw(im)
d.rectangle((24,24,488,560),fill=(225,232,236))
cols=[(200,40,40),(30,90,170),(240,180,40),(40,140,80),(90,50,30),(230,120,40),(120,60,140),(235,235,235)]
for r in range(4):
    y=44+r*128; d.rectangle((24,y+96,488,y+122),fill=(190,196,200))
    for k in range(7):
        x=44+k*63; c=random.choice(cols); d.rounded_rectangle((x,y+10,x+40,y+94),8,fill=c); d.rectangle((x,y+40,x+40,y+60),fill=tuple(min(255,v+60) for v in c)); d.ellipse((x+12,y+102,x+28,y+118),fill=(200,50,40) if random.random()<.85 else (90,90,90))
d.rectangle((24,590,330,700),fill=(170,30,28)); d.text((40,608),"시원한 음료",font=F(52),fill=(250,245,235))
d.rectangle((360,590,488,700),fill=(50,54,60)); d.rectangle((384,612,464,630),fill=(10,10,12)); d.ellipse((408,650,440,682),fill=(120,124,130))
d.rectangle((60,740,452,830),fill=(8,8,10)); im.save(O+"Vend_Front.png"); print("ok")
