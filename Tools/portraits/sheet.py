# 생성한 사진을 한 장에 모아 본다: python sheet.py 폴더 출력.jpg [열]
import sys, os, glob
from PIL import Image, ImageDraw
src, dst = sys.argv[1], sys.argv[2]
cols = int(sys.argv[3]) if len(sys.argv) > 3 else 8
fs = sorted(glob.glob(os.path.join(src, "*.png")))
w, h = 224, 280
s = Image.new("RGB", (w * cols, h * ((len(fs) + cols - 1) // cols)), "white")
for i, f in enumerate(fs):
    im = Image.open(f).convert("RGB").resize((w, h))
    ImageDraw.Draw(im).text((6, 6), os.path.basename(f)[:-4], fill=(255, 0, 0))
    s.paste(im, ((i % cols) * w, (i // cols) * h))
s.save(dst, quality=85)
