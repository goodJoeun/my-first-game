# 고정 글꼴(instance.py 결과)이 가변 글꼴을 그 굵기로 그린 것과 같은지 본다: 글자 폭과 그림(48px) 차이. 쓰기: python compare.py <가변> <고정> out.png [굵기=400]
import sys, random
from PIL import Image, ImageDraw, ImageFont, ImageChops
var, st, out = sys.argv[1], sys.argv[2], sys.argv[3]
fv = ImageFont.truetype(var, 48); fv.set_variation_by_axes([int(sys.argv[4]) if len(sys.argv) > 4 else 400])
fs = ImageFont.truetype(st, 48)
random.seed(1)
chars = [chr(c) for c in range(0x20, 0x7F)] + [chr(random.randint(0xAC00, 0xD7A3)) for _ in range(600)] + list('…·—“”‘’「」『』①②③○●□■△▲※→←↑↓～！？，。、%&')
worst = 0; bad = []; advd = 0
for ch in chars:
    if fv.getlength(ch) != fs.getlength(ch): advd += 1
    a = Image.new('L', (80, 80)); ImageDraw.Draw(a).text((10, 62), ch, font=fv, fill=255, anchor='ls')
    b = Image.new('L', (80, 80)); ImageDraw.Draw(b).text((10, 62), ch, font=fs, fill=255, anchor='ls')
    d = ImageChops.difference(a, b); h = d.histogram(); s = sum(i * n for i, n in enumerate(h)) / 255
    if s > worst: worst = s
    if s > 20: bad.append((ch, round(s, 1)))
print('chars', len(chars), 'advance diffs', advd, 'worst pixel-sum diff', round(worst, 1), 'bad', bad[:20])
line = '새벽 3시 편의점 — 수칙을 지켜 주세요. Rules 1~3 ①②'
W = 1400; img = Image.new('RGB', (W, 200), (20, 20, 24)); dr = ImageDraw.Draw(img)
dr.text((10, 10), line, font=fv, fill=(255, 255, 255)); dr.text((10, 100), line, font=fs, fill=(255, 220, 160))
img.save(out)
