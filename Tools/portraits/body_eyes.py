import sys; sys.path.insert(0,'D:/sdgen')
import cv2,json,numpy as np
p=json.load(open('npc/picks.json')); FACE=cv2.CascadeClassifier(cv2.data.haarcascades+"haarcascade_frontalface_default.xml"); A2=cv2.CascadeClassifier(cv2.data.haarcascades+"haarcascade_frontalface_alt2.xml")
o={}
for f in p:
    im=cv2.imread(f'npc/{f}_{p[f]}.png'); h,w=im.shape[:2]; c=im[:int(h*.26),w//2-150:w//2+150]; g=cv2.cvtColor(cv2.resize(c,None,fx=4,fy=4,interpolation=3),cv2.COLOR_BGR2GRAY)
    for C in (A2,FACE):
        r=C.detectMultiScale(g,1.05,4,minSize=(180,180))
        if len(r): break
    if len(r)==0: o[f]=None; print(f,'none'); continue
    x,y,ww,hh=max(r,key=lambda q:q[2]); k=(1.02 if C is A2 else .98); o[f]=[(x+ww/2)/4+w//2-150,(y+hh*k)/4,ww/4]
json.dump(o,open('npc/body_chin.json','w')); print({k:v and [round(q) for q in v] for k,v in o.items()})
from PIL import Image,ImageDraw
I=Image.new('RGB',(13*150,3*190))
for i,f in enumerate(p):
    im=Image.open(f'npc/{f}_{p[f]}.png').convert('RGB'); w,h=im.size
    if o[f]: ImageDraw.Draw(im).line((o[f][0]-60,o[f][1],o[f][0]+60,o[f][1]),fill=(255,0,0),width=2)
    I.paste(im.crop((w//2-110,20,w//2+110,300)).resize((150,190)),((i%13)*150,(i//13)*190))
I.save('shots/chin.png')
