# 젖은 발자국 무늬 (왼발, 위쪽이 발끝). 밑창 모양을 그려 알파로 쓴다. 사용: python footprints.py 출력폴더
import sys, os
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
W, H, S = 192, 448, 3


def spline(pts, n=24):
    p = np.array(pts, float); out = []
    for i in range(len(p)):
        a, b, c, d = p[i - 1], p[i], p[(i + 1) % len(p)], p[(i + 2) % len(p)]
        for t in np.linspace(0, 1, n, endpoint=False): out.append(tuple(.5 * ((2 * b) + (-a + c) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (-a + 3 * b - 3 * c + d) * t ** 3) * [W * S, H * S]))
    return out


# 왼발 밑창: 안쪽(엄지)이 오른쪽. 가운데 안쪽이 잘록하다.
SOLE = [(.50, .02), (.74, .06), (.90, .18), (.93, .32), (.84, .46), (.72, .56), (.70, .70), (.76, .84), (.70, .95), (.50, .985), (.30, .95), (.24, .84), (.25, .70), (.18, .56), (.09, .42), (.08, .26), (.20, .10)]
POINTED = [(.58, .01), (.76, .07), (.91, .20), (.95, .34), (.88, .48), (.74, .60), (.36, .60), (.16, .48), (.08, .34), (.14, .20), (.38, .05)]


def mask(poly, shrink=0):
    m = Image.new("L", (W * S, H * S), 0); ImageDraw.Draw(m).polygon(spline(poly), fill=255)
    return np.array(m.filter(ImageFilter.MinFilter(2 * shrink + 1)) if shrink else m).astype(float) / 255


def make(kind):
    y, x = np.mgrid[0:H * S, 0:W * S]; u, v = x / (W * S), y / (H * S); r = np.random.default_rng(abs(hash(kind)) % 999 if False else sum(map(ord, kind)))
    if kind == "shoe":          # 구두: 매끈한 앞창과 뒷굽, 사이가 비어 있다
        m = mask(SOLE) * np.where((v > .60) & (v < .735), .45, 1)
        m *= 1 - .25 * (mask(SOLE) - mask(SOLE, 9))
    elif kind == "sneaker":     # 운동화: 물결무늬 홈 + 테두리
        a, b = mask(SOLE), mask(SOLE, 12); wave = np.sin((v * 26 + .9 * np.abs(((u * 4) % 2) - 1)) * 2 * np.pi) > -.25
        m = np.maximum(a - b, b * np.where(wave, 1, .78)); c = ((u - .5) ** 2 / .05 + (v - .24) ** 2 / .009) < 1; m = np.where(c & (b > 0), np.maximum(m * .4, ((np.hypot((u - .5) * .43, v - .24) * 60) % 1 < .55) * 1.0), m)
    elif kind == "boot":        # 작업화·등산화: 굵은 돌기
        a = mask(SOLE); gx, gy = (u * 5.0 + .5 * (np.floor(v * 13) % 2)) % 1, (v * 13) % 1; lug = (np.abs(gx - .5) < .36) & (np.abs(gy - .5) < .34)
        m = a * np.where((v > .59) & (v < .69), .72, np.where(lug, 1, .80))
    elif kind == "heel":        # 하이힐: 앞창과 점 같은 굽
        m = mask(POINTED); m = np.maximum(m, (np.hypot((u - .52) * W / H, v - .90) < .056) * 1.0)
    elif kind == "slipper":     # 슬리퍼: 넓고 밋밋한 바닥에 잔무늬
        p = [((q[0] - .5) * 1.08 + .5, q[1]) for q in SOLE]; p = [(q[0] if not (.45 < q[1] < .8) else (q[0] * .6 + (.86 if q[0] > .5 else .14) * .4), q[1]) for q in p]; a = mask(p)
        m = a * np.where((np.sin(v * 2 * np.pi * 34) > .1) & (np.abs(u - .5) < .33), .78, 1)
    else:                       # 맨발: 발가락 다섯, 앞꿈치, 바깥 날, 뒤꿈치
        im = Image.new("L", (W * S, H * S), 0); d = ImageDraw.Draw(im); E = lambda cx, cy, rx, ry: d.ellipse(((cx - rx) * W * S, (cy - ry) * H * S, (cx + rx) * W * S, (cy + ry) * H * S), fill=255)
        for t in ((.72, .075, .130, .062), (.50, .062, .080, .044), (.355, .088, .070, .038), (.23, .125, .062, .034), (.125, .170, .055, .031)): E(*t)
        d.polygon(spline([(.72, .165), (.88, .22), (.86, .32), (.66, .40), (.44, .46), (.40, .58), (.46, .70), (.62, .76), (.68, .86), (.60, .955), (.42, .965), (.28, .90), (.22, .78), (.15, .60), (.08, .42), (.08, .30), (.20, .22), (.45, .185)]), fill=255); m = np.array(im).astype(float) / 255
    # 물기: 가장자리는 부드럽고 군데군데 덜 찍힌다
    n = r.normal(size=(H // 8, W // 8)); n = np.array(Image.fromarray(((n - n.min()) / np.ptp(n) * 255).astype(np.uint8)).resize((W * S, H * S), Image.BICUBIC)).astype(float) / 255
    m = m * np.clip(.80 + .45 * n, 0, 1)
    if kind == "bare": m = np.where(n > .86, m * .7, m)
    k = .80; sm_ = Image.fromarray((np.clip(m, 0, 1) * 255).astype(np.uint8)).resize((int(W * k), int(H * k)), Image.LANCZOS); big = Image.new("L", (W, H), 0); big.paste(sm_, ((W - sm_.width) // 2, (H - sm_.height) // 2))
    halo = np.array(big.filter(ImageFilter.MaxFilter(23)).filter(ImageFilter.GaussianBlur(7))).astype(float) / 255; nn = np.array(Image.fromarray((n * 255).astype(np.uint8)).resize((W, H))).astype(float) / 255
    a = np.maximum(np.array(big.filter(ImageFilter.GaussianBlur(2.2))).astype(float) / 255, halo * .46 * np.clip(.6 + .8 * nn, 0, 1)); a = Image.fromarray((np.clip(a, 0, 1) * 255).astype(np.uint8))
    return Image.merge("RGBA", (Image.new("L", a.size, 255),) * 3 + (a,))


out = sys.argv[1]; os.makedirs(out, exist_ok=True); sh = Image.new("RGB", (6 * 200, 460), (190, 188, 182))
for i, k in enumerate(("shoe", "sneaker", "boot", "heel", "slipper", "bare")):
    im = make(k); im.save(os.path.join(out, k + ".png")); sh.paste((34, 38, 42), (i * 200 + 4, 6), im.split()[3])
sh.save("D:/sdgen/shots/footprints.jpg", quality=92)
