# 포장 그림이 없던 상품 16종 (소금·고무장갑·진통제 …)의 포장 그림. 예전에는 크기와 색만 있는 민무늬 상자였다 (12-12).
# 실제로 편의점에서 파는 물건의 생김새를 따르고(투명 봉지 속 굵은 소금, 분홍 고무장갑, 노란 슬라이스 치즈 …) 상표는 모두 지어냈다.
# 속이 비치는 부분의 사진은 RealVisXL, 디자인·글자는 PIL.
# 사용: python plain_goods.py art            (그림 생성, GPU. D:/sdgen/plain_art)
#       python plain_goods.py atlas          (Assets/Resources/Goods/plain_goods.jpg + plain_goods_map.json)
# 모양(상자·봉지·통·봉)은 Assets/Scripts/World/StoreWorld.PlainGoods.cs 가 만들고, 그림 자리는 map 에서 읽는다.
import json, os, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont, ImageEnhance

HERE = os.path.dirname(os.path.abspath(__file__))
SD = os.environ.get("SDGEN", "D:/sdgen")
ART = os.path.join(SD, "plain_art")
OUT = os.path.join(HERE, "..", "..", "Assets", "Resources", "Goods")

A = {
 "salt": "extreme close-up macro photo of coarse white sea salt crystals, heap of rough grains filling the whole frame, translucent grains, soft light",
 "gloves": "a pair of pink rubber dish washing gloves lying flat side by side, full gloves visible, top view, product photo, plain white background",
 "kimchi": "napa cabbage kimchi close-up, red chili pepper seasoning, glossy cabbage leaves, top view, filling the whole frame, food photography",
 "tofu": "a block of fresh white tofu with cut cubes on a dark wooden board, food photography, soft light",
 "cheese": "stack of square yellow processed cheddar cheese slices, one slice folded at the corner, product photo, plain light background",
 "cat": "close-up photo of a cute orange tabby cat licking its lips, looking at the camera, plain pastel background",
 "bandage": "three beige adhesive bandage strips lying on a plain white background, top view, product photo",
 "pills": "a few white oblong tablets pills on a plain pale blue background, macro product photo, soft shadow",
 "mint": "fresh green mint leaves with ice cubes and cold mist, close-up, filling the frame",
 "cherry": "two fresh red cherries with a stem, glossy, plain soft pink background, product photo",
 "lighthouse": "vintage screen print illustration of a white lighthouse on a cliff with waves and light beam at night, flat colors, navy blue, red and cream, retro matchbox art",
 "vineyard": "vineyard hills at dusk, engraving style etching illustration, sepia ink on cream paper",
 "kimchi2": "close-up of sliced ripe red kimchi pieces piled on a white plate, spicy red chili sauce, Korean banchan, top view, filling the frame, food photography",
 "lungs": "medical chest x-ray film of lungs, dark blue gray",
}
NEG = "text, letters, logo, brand, label, watermark, hands, people, package, box, blurry, deformed, low quality"


def art():
    import torch
    from diffusers import StableDiffusionXLPipeline, DPMSolverMultistepScheduler
    os.makedirs(ART, exist_ok=True)
    pipe = StableDiffusionXLPipeline.from_pretrained(os.path.join(SD, "RealVisXL"), dtype=torch.float16, variant="fp16", use_safetensors=True)
    pipe.scheduler = DPMSolverMultistepScheduler.from_config(pipe.scheduler.config, use_karras_sigmas=True)
    pipe.enable_model_cpu_offload(); pipe.vae.enable_tiling()
    for k, v in A.items():
        for s in range(2):
            f = os.path.join(ART, "%s_%d.png" % (k, s))
            if os.path.exists(f): continue
            pipe(prompt=v, negative_prompt=NEG, width=896, height=896, num_inference_steps=28, guidance_scale=5.5,
                 generator=torch.Generator("cpu").manual_seed(1212 + s * 7 + sum(map(ord, k)))).images[0].save(f)
            print(f, flush=True)


# ------------------------------------------------------------ 글자·무늬

F = {"b": "malgunbd.ttf", "r": "malgun.ttf", "h": "H2HDRM.TTF", "x": "HMKMRHD.TTF", "g": "H2GTRE.TTF", "o": "H2PORM.TTF", "m": "H2MJRE.TTF"}
def font(sz, k="b"):
    p = os.path.join("C:/Windows/Fonts", F[k])
    return ImageFont.truetype(p if os.path.exists(p) else "C:/Windows/Fonts/malgunbd.ttf", max(8, int(sz)))


class Panel:
    """한 면 (w×h 칸). 두 배로 그려 줄인다. 좌표는 0~1"""
    def __init__(s, w, h, c1, c2=None):
        s.w, s.h = w * 2, h * 2; t = np.linspace(0, 1, s.h)[:, None, None]; c2 = c2 or c1
        s.im = Image.fromarray((np.array(c1) * (1 - t) + np.array(c2) * t).repeat(s.w, 1).astype(np.uint8)); s.d = ImageDraw.Draw(s.im); s.out = (w, h)
    def box(s, x0, y0, x1, y1, fill, r=0., line=None, lw=0):
        b = (x0 * s.w, y0 * s.h, x1 * s.w, y1 * s.h)
        s.d.rounded_rectangle(b, r * s.h, fill=fill, outline=line, width=int(lw * s.h))
    def oval(s, x0, y0, x1, y1, fill, line=None, lw=0): s.d.ellipse((x0 * s.w, y0 * s.h, x1 * s.w, y1 * s.h), fill=fill, outline=line, width=int(lw * s.h))
    def poly(s, pts, fill): s.d.polygon([(x * s.w, y * s.h) for x, y in pts], fill=fill)
    def text(s, x, y, t, size, fill, k="b", fit=None, stroke=None, sw=0., anchor="mm", rot=0):
        z = size * s.h; f = font(z, k)
        if fit: f = font(min(z, z * fit * s.w / max(1, f.getlength(max(t.split("\n"), key=lambda q: f.getlength(q))))), k)
        if rot:
            l = Image.new("L", (s.w * 2, s.w * 2), 0); ImageDraw.Draw(l).text((s.w, s.w), t, font=f, fill=255, anchor="mm"); l = l.rotate(rot, Image.BICUBIC)
            s.im.paste(Image.new("RGB", l.size, fill), (int(x * s.w - s.w), int(y * s.h - s.w)), l); return
        s.d.text((x * s.w, y * s.h), t, font=f, fill=fill, anchor=anchor, stroke_width=int(sw * z), stroke_fill=stroke, align="center")
    def photo(s, name, x0, y0, x1, y1, shape="rect", crop=(0, 0, 1, 1), sat=1., bright=1., a=1., soft=.004):
        im = Image.open(os.path.join(ART, name + ".png")).convert("RGB"); W, H = im.size; im = im.crop((int(crop[0] * W), int(crop[1] * H), int(crop[2] * W), int(crop[3] * H)))
        bw, bh = int((x1 - x0) * s.w), int((y1 - y0) * s.h); k = max(bw / im.width, bh / im.height); im = im.resize((int(im.width * k) + 1, int(im.height * k) + 1), Image.LANCZOS)
        ox, oy = (im.width - bw) // 2, (im.height - bh) // 2; im = im.crop((ox, oy, ox + bw, oy + bh)); im = ImageEnhance.Brightness(ImageEnhance.Color(im).enhance(sat)).enhance(bright)
        m = Image.new("L", (bw, bh), 0); md = ImageDraw.Draw(m)
        if shape == "oval": md.ellipse((2, 2, bw - 2, bh - 2), fill=int(255 * a))
        elif shape == "round": md.rounded_rectangle((2, 2, bw - 2, bh - 2), bh * .12, fill=int(255 * a))
        else: md.rectangle((0, 0, bw, bh), fill=int(255 * a))
        if soft: m = m.filter(ImageFilter.GaussianBlur(soft * s.h))
        s.im.paste(im, (int(x0 * s.w), int(y0 * s.h)), m); s.d = ImageDraw.Draw(s.im)
    def cut(s, name, x0, y0, x1, y1, lo=.10, hi=.22):
        """흰·단색 바탕 사진에서 물건만 오려 얹는다 (바탕색과의 차이로)"""
        im = Image.open(os.path.join(ART, name + ".png")).convert("RGB"); bw, bh = int((x1 - x0) * s.w), int((y1 - y0) * s.h); im = im.resize((bw, bh), Image.LANCZOS); A = np.asarray(im) / 255.
        e = np.concatenate([A[:8].reshape(-1, 3), A[-8:].reshape(-1, 3), A[:, :8].reshape(-1, 3), A[:, -8:].reshape(-1, 3)]); bg = np.median(e, 0); c = A - A.mean(2, keepdims=True); d = np.abs(c - (bg - bg.mean())).sum(2)
        m = Image.fromarray((np.clip((d - lo) / (hi - lo), 0, 1) * 255).astype(np.uint8)).filter(ImageFilter.MaxFilter(5)).filter(ImageFilter.MinFilter(5)).filter(ImageFilter.GaussianBlur(1.2))
        s.im.paste(im, (int(x0 * s.w), int(y0 * s.h)), m); s.d = ImageDraw.Draw(s.im)
    def bars(s, x0, y0, x1, y1, seed=1):
        s.box(x0, y0, x1, y1, (255, 255, 255)); r = np.random.default_rng(seed); x = x0 + (x1 - x0) * .07
        while x < x1 - (x1 - x0) * .08: t = r.integers(1, 4) * (x1 - x0) / 95; s.box(x, y0 + (y1 - y0) * .08, x + t, y1 - (y1 - y0) * .16, (12, 12, 12)); x += t + r.integers(1, 4) * (x1 - x0) / 95
    def lines(s, x0, y0, x1, y1, n, c=(90, 90, 90), seed=2):
        r = np.random.default_rng(seed); h = (y1 - y0) / n
        for i in range(n): s.box(x0, y0 + i * h, x0 + (x1 - x0) * (1 if i % 4 else .55 + .4 * r.random()), y0 + i * h + h * .30, c)
    def shine(s, a=.16, seed=0, vertical=True):
        """비닐의 번들거림: 세로로 흐르는 밝은 결과 위·아래 접합선의 주름"""
        from scipy.ndimage import gaussian_filter
        A = np.asarray(s.im).astype(float); r = np.random.default_rng(seed); n = gaussian_filter(r.normal(size=(s.h, s.w)), (s.h * .16, s.w * .022)); n /= np.abs(n).max()
        A += 255 * a * np.clip(n, 0, 1)[..., None] ** 1.3 - 255 * a * .55 * np.clip(-n, 0, 1)[..., None] ** 1.5
        s.im = Image.fromarray(np.clip(A, 0, 255).astype(np.uint8)); s.d = ImageDraw.Draw(s.im)
    def seal(s, y0, y1, c, n=26):
        s.box(0, y0, 1, y1, c)
        for i in range(n): s.box((i + .0) / n, y0, (i + .35) / n, y1, tuple(int(v * .86) for v in c))
    def done(s): return s.im.resize(s.out, Image.LANCZOS)


WHITE, INK, RED, BLUE, NAVY = (250, 250, 247), (34, 34, 38), (206, 30, 38), (24, 84, 170), (20, 38, 92)


def salt():
    p = Panel(360, 510, (226, 230, 234)); p.photo("salt_1", 0, 0, 1, 1, sat=.30, bright=1.42, soft=0)                                # 투명 봉지 속 굵은 알갱이
    p.seal(0, .055, (205, 212, 220)); p.box(0, .055, 1, .075, (40, 96, 178)); p.box(0, .945, 1, 1, (40, 96, 178))
    p.box(.07, .13, .93, .56, (28, 88, 174), .035); p.box(.10, .15, .90, .54, (28, 88, 174), .03, WHITE, .005)
    p.text(.5, .205, "신안 갯벌 천일염", .046, (196, 222, 250), "b"); p.text(.5, .335, "굵은소금", .175, WHITE, "h", .76); p.text(.5, .465, "김장 · 절임용", .050, (255, 226, 90), "b")
    p.box(.10, .86, .42, .93, WHITE, .02); p.text(.26, .895, "1 kg", .052, (28, 88, 174), "b"); p.shine(.15, 1); return p.done()
def salt_back():
    p = Panel(360, 510, (226, 230, 234)); p.photo("salt_0", 0, 0, 1, 1, sat=.3, bright=1.34, soft=0); p.seal(0, .055, (205, 212, 220)); p.box(0, .055, 1, .075, (40, 96, 178)); p.box(0, .945, 1, 1, (40, 96, 178))
    p.box(.12, .22, .88, .80, WHITE, .02); p.text(.5, .28, "굵은소금 (천일염)", .042, (28, 88, 174)); p.lines(.18, .34, .82, .60, 8); p.bars(.30, .63, .70, .77, 3); p.shine(.15, 2); return p.done()


def gloves():
    p = Panel(360, 566, (236, 238, 240), (222, 226, 230)); p.cut("gloves_0", -.04, .17, 1.04, .865, .10, .24)
    p.box(0, 0, 1, .185, (226, 44, 104)); p.box(0, .185, 1, .197, (255, 214, 60)); p.oval(.46, .018, .54, .052, (60, 62, 66)); p.text(.5, .122, "고무장갑", .095, WHITE, "h", .80)
    p.box(.06, .885, .62, .965, (226, 44, 104), .02); p.text(.34, .925, "질기고 부드러운", .034, WHITE); p.oval(.72, .865, .94, .985, (255, 214, 60)); p.text(.83, .925, "중", .060, (170, 20, 70), "h"); p.shine(.20, 3); return p.done()
def gloves_back():
    p = Panel(360, 566, (236, 238, 240), (222, 226, 230)); p.cut("gloves_1", -.04, .17, 1.04, .865, .10, .24); p.box(0, 0, 1, .185, (226, 44, 104)); p.text(.5, .095, "고무장갑", .07, WHITE, "h")
    p.box(.12, .62, .88, .95, WHITE, .015); p.lines(.17, .65, .83, .80, 6); p.bars(.30, .82, .70, .93, 5); p.shine(.20, 4); return p.done()


def pain(front=True):
    p = Panel(400, 220, (250, 250, 250)); p.box(0, 0, 1, .16, RED); p.poly([(0, .16), (.62, .16), (.50, .30), (0, .30)], NAVY)
    p.photo("pills_1", .60, .30, .985, .965, "oval", (.10, .12, .98, .88), 1.05, 1.06, soft=.02)
    p.text(.035, .23, "해열 · 진통 · 소염제", .085, WHITE, anchor="lm"); p.text(.035, .51, "아프지정", .30, RED, "h", anchor="lm"); p.text(.035, .72, "아세트아미노펜 500mg", .095, INK, anchor="lm"); p.text(.035, .88, "두통 · 치통 · 생리통", .10, NAVY, "b", anchor="lm")
    p.text(.955, .085, "10정", .10, WHITE, anchor="rm"); return p.done()
def pain_back():
    p = Panel(400, 220, (250, 250, 250)); p.box(0, 0, 1, .16, RED); p.text(.5, .085, "아프지정 · 일반의약품", .09, WHITE); p.lines(.05, .24, .62, .92, 11); p.bars(.68, .45, .95, .90, 7); return p.done()
def pain_side():
    p = Panel(120, 220, (250, 250, 250)); p.box(0, 0, 1, .16, RED); p.text(.5, .58, "아프지정", .185, RED, "h", rot=90); return p.done()
def pain_top():
    p = Panel(400, 120, RED); p.text(.5, .5, "아프지정 500mg", .42, WHITE, "h"); return p.done()


def strip(p, cx, cy, L, W, rot):
    """일회용 밴드 하나: 살색 띠, 가운데 흰 거즈 자리, 숨구멍"""
    k = 4; im = Image.new("RGBA", (int(L * p.w), int(W * p.w)), (0, 0, 0, 0)); d = ImageDraw.Draw(im); w, h = im.size
    d.rounded_rectangle((0, 0, w - 1, h - 1), h // 2, fill=(222, 170, 128, 255), outline=(190, 136, 96, 255), width=max(2, h // 26)); d.rounded_rectangle((w * .34, h * .06, w * .66, h * .94), h // 12, fill=(238, 198, 162, 255), outline=(204, 150, 110, 255), width=max(2, h // 30))
    for i in range(5):
        for j in range(3):
            for x in (.09 + i * .045, .73 + i * .045): d.ellipse((w * x - h * .035, h * (.26 + j * .24) - h * .035, w * x + h * .035, h * (.26 + j * .24) + h * .035), fill=(184, 128, 90, 255))
    im = im.rotate(rot, Image.BICUBIC, expand=True); p.im.paste(im, (int(cx * p.w - im.width / 2), int(cy * p.h - im.height / 2)), im); p.d = ImageDraw.Draw(p.im)
def band():
    p = Panel(380, 268, (250, 238, 206), (246, 222, 170)); p.box(0, 0, 1, .40, (20, 128, 92)); p.text(.5, .155, "상처밴드", .24, WHITE, "h", .66); p.text(.5, .325, "바르지 말고 붙이세요", .082, (255, 232, 120))
    strip(p, .36, .68, .56, .165, 16); strip(p, .66, .74, .56, .165, -14); p.oval(.79, .43, .97, .68, RED); p.text(.88, .555, "20매", .085, WHITE); return p.done()
def band_back():
    p = Panel(380, 268, (250, 238, 206)); p.box(0, 0, 1, .18, (20, 128, 92)); p.text(.5, .09, "상처밴드 · 의료용 반창고", .085, WHITE); p.lines(.06, .26, .60, .92, 10, (110, 96, 70)); p.bars(.66, .46, .94, .88, 9); return p.done()
def band_side():
    p = Panel(112, 268, (20, 128, 92)); p.text(.5, .5, "상처밴드", .19, WHITE, "h", rot=90); return p.done()
def band_top():
    p = Panel(380, 112, (20, 128, 92)); p.text(.5, .5, "상처밴드 20매", .48, WHITE, "h"); return p.done()


def pas():
    p = Panel(360, 504, (238, 250, 246), (196, 234, 226)); p.photo("mint_0", 0, .60, 1, 1, sat=1.05, soft=.03); p.box(0, .0, 1, .36, (6, 122, 104)); p.poly([(0, .36), (1, .30), (1, .39), (0, .43)], (170, 220, 60))
    p.text(.5, .10, "붙이는 소염 · 진통제", .040, (206, 240, 228)); p.text(.5, .225, "시원파스", .150, WHITE, "h", .84)
    sk, sh = (232, 190, 158), (206, 156, 124)                                                                                        # 어깨·등 그림에 붉게 아픈 곳, 흰 파스
    p.oval(.40, .42, .60, .57, (60, 44, 38)); p.poly([(.45, .54), (.55, .54), (.57, .61), (.43, .61)], sk); p.box(.21, .595, .79, .80, sk, .07); p.poly([(.28, .72), (.72, .72), (.68, .90), (.32, .90)], sk); p.box(.496, .63, .504, .88, sh)
    for i, c in enumerate([(238, 150, 128), (230, 104, 84), (214, 52, 44)]): p.oval(.60 - .07 + i * .02, .60 + i * .012, .60 + .17 - i * .02, .72 - i * .012, c)
    p.box(.345, .665, .49, .775, (250, 250, 246), .010, (206, 214, 210), .003); p.box(.06, .905, .50, .965, (6, 122, 104), .02); p.text(.28, .935, "어깨 · 허리 · 무릎", .034, WHITE); p.text(.94, .935, "10매", .050, (4, 84, 72), "b", anchor="rm", stroke=WHITE, sw=.12); p.shine(.10, 5); return p.done()
def pas_back():
    p = Panel(360, 504, (214, 240, 234)); p.box(0, 0, 1, .14, (6, 122, 104)); p.text(.5, .07, "시원파스", .07, WHITE, "h"); p.box(.08, .20, .92, .72, WHITE, .01); p.lines(.13, .24, .87, .68, 13); p.bars(.28, .77, .72, .92, 11); p.shine(.10, 6); return p.done()


def match():
    p = Panel(330, 216, (240, 222, 178)); p.photo("lighthouse_0", .03, .045, .97, .955, sat=1.1, soft=0); p.box(.03, .045, .97, .955, None, 0, (196, 38, 30), .030)
    p.box(.10, .68, .90, .90, (196, 38, 30), .03); p.text(.5, .785, "등 대 성 냥", .155, (255, 236, 170), "m", .70, (255, 236, 170), .03); return p.done()
def match_side():
    p = Panel(330, 96, (70, 40, 34)); r = np.random.default_rng(4); A = np.asarray(p.im).astype(int); A = A + r.integers(-16, 17, A.shape[:2])[..., None]; p.im = Image.fromarray(np.clip(A, 0, 255).astype(np.uint8)); p.d = ImageDraw.Draw(p.im)
    for i in range(3): x = .15 + i * .22; p.d.line((x * p.w, p.h * .2, (x + .16) * p.w, p.h * .75), fill=(120, 84, 70), width=3)
    p.box(0, 0, 1, .10, (240, 222, 178)); p.box(0, .90, 1, 1, (240, 222, 178)); return p.done()
def match_end():
    p = Panel(96, 216, (232, 214, 172)); p.box(.10, .06, .90, .94, (246, 236, 208), 0, (170, 140, 96), .012); return p.done()


def balm():
    p = Panel(300, 230, (252, 226, 230), (240, 150, 168)); p.photo("cherry_0", .08, .20, .42, .80, "oval", (.08, .08, .92, .92), 1.15, soft=.05); p.photo("cherry_0", .58, .20, .92, .80, "oval", (.08, .08, .92, .92), 1.15, soft=.05)
    for x in (.25, .75): p.text(x, .12, "촉촉 립밤", .145, (186, 24, 66), "h", .40); p.text(x, .86, "체리", .15, WHITE, "h", stroke=(186, 24, 66), sw=.10)
    return p.done()


def candle():
    p = Panel(250, 350, (250, 246, 230), (244, 232, 196)); p.box(0, 0, 1, .07, (178, 30, 34)); p.box(0, .93, 1, 1, (178, 30, 34)); p.text(.5, .62, "양초", .25, (178, 30, 34), "m", stroke=(178, 30, 34), sw=.02); p.text(.5, .84, "가정용 · 4개입", .062, INK)
    p.oval(.40, .13, .60, .42, (255, 226, 120)); p.poly([(.5, .12), (.57, .30), (.5, .40), (.43, .30)], (250, 150, 40)); p.poly([(.5, .22), (.535, .33), (.5, .38), (.465, .33)], (255, 240, 170)); p.box(.485, .38, .515, .46, (60, 44, 30)); return p.done()


def kimchi():
    p = Panel(416, 352, (150, 20, 18), (96, 10, 12)); p.photo("kimchi2_0" if os.path.exists(os.path.join(ART, "kimchi2_0.png")) else "kimchi_0", .10, .38, .90, .93, "round", (.05, .10, .95, .90), 1.12, 1.04, soft=.004); p.seal(0, .07, (120, 14, 16))
    p.text(.5, .125, "손맛 그대로", .050, (255, 220, 150)); p.text(.5, .270, "포기김치", .20, WHITE, "h", .74, (70, 6, 8), .05); p.oval(.76, .74, .97, .985, (30, 120, 60)); p.text(.865, .862, "국산\n배추", .062, WHITE); p.text(.06, .955, "500 g", .052, (255, 232, 190), anchor="lm"); p.shine(.13, 7); return p.done()
def kimchi_back():
    p = Panel(416, 352, (150, 20, 18), (96, 10, 12)); p.seal(0, .07, (120, 14, 16)); p.text(.5, .15, "포기김치", .09, WHITE, "h"); p.box(.08, .24, .92, .70, WHITE, .01); p.lines(.12, .28, .88, .66, 9); p.bars(.60, .74, .92, .93, 13); p.shine(.13, 8); return p.done()


def tofu():
    p = Panel(416, 288, (246, 244, 234)); p.photo("tofu_1", 0, .34, 1, 1, sat=1.0, bright=1.05, soft=.02); p.box(0, 0, 1, .46, (34, 120, 62)); p.poly([(0, .46), (1, .40), (1, .50), (0, .56)], (240, 206, 70))
    p.text(.5, .105, "아침에 만든", .075, (214, 240, 190)); p.text(.5, .285, "손두부", .25, WHITE, "h", .56); p.box(.04, .83, .34, .95, (34, 120, 62), .02); p.text(.19, .89, "부침 · 찌개용", .060, WHITE); p.text(.96, .895, "300 g", .075, WHITE, anchor="rm", stroke=(40, 40, 30), sw=.10); p.shine(.12, 9); return p.done()
def tofu_side():   # 투명 통 너머 흰 두부와 물
    p = Panel(330, 110, (250, 248, 238), (226, 230, 222)); p.box(0, 0, 1, .10, (236, 240, 240)); r = np.random.default_rng(6)
    for _ in range(26): x, y = r.random(), .2 + .7 * r.random(); p.oval(x, y, x + .012, y + .035, (232, 228, 212))
    p.shine(.08, 10); return p.done()


def cheese():
    p = Panel(320, 320, (252, 206, 74), (246, 188, 46)); p.box(.05, .42, .95, .95, (255, 214, 92), .02, (232, 170, 40), .006); p.poly([(.95, .95), (.68, .95), (.95, .68)], (255, 232, 150)); p.poly([(.68, .95), (.95, .68), (.70, .70)], (238, 180, 50))
    p.box(0, 0, 1, .37, (20, 76, 160)); p.box(0, .37, 1, .395, WHITE); p.text(.5, .085, "고소하고 부드러운", .058, (206, 224, 250)); p.text(.5, .24, "슬라이스치즈", .16, WHITE, "h", .88); p.text(.10, .86, "10매", .085, (176, 60, 20), "h", anchor="lm"); p.shine(.17, 11); return p.done()
def cheese_back():
    p = Panel(320, 320, (252, 206, 74), (246, 188, 46)); p.box(.10, .14, .90, .88, WHITE, .01); p.text(.5, .20, "슬라이스치즈", .06, (20, 76, 160)); p.lines(.15, .27, .85, .62, 9); p.bars(.28, .66, .72, .85, 15); p.shine(.15, 12); return p.done()
def cheese_side():
    p = Panel(320, 80, (250, 204, 80))
    for i in range(9): p.box(0, (i + .88) / 9.5 + .03, 1, (i + 1.02) / 9.5 + .03, (222, 160, 40))
    p.box(.36, 0, .64, 1, (20, 76, 160)); return p.done()


def cat():
    p = Panel(320, 512, (126, 62, 158), (236, 120, 160)); p.photo("cat_1", .04, .36, .96, .92, "round", (.04, .02, .98, .96), 1.08, 1.04); p.seal(0, .045, (110, 54, 140)); p.text(.5, .10, "고양이 간식", .050, (255, 226, 120)); p.text(.5, .225, "냥냥스틱", .155, WHITE, "h", .84, (84, 30, 110), .05)
    p.box(.06, .315, .56, .375, (255, 226, 120), .02); p.text(.31, .345, "참치 · 닭가슴살", .032, (84, 30, 110)); p.text(.94, .955, "4개입", .045, WHITE, anchor="rm"); p.text(.06, .955, "반려묘 전용", .036, (255, 236, 244), anchor="lm"); p.shine(.12, 13); return p.done()
def cat_back():
    p = Panel(320, 512, (126, 62, 158), (236, 120, 160)); p.seal(0, .045, (110, 54, 140)); p.text(.5, .11, "냥냥스틱", .07, WHITE, "h"); p.box(.09, .18, .91, .74, WHITE, .01); p.lines(.14, .21, .86, .70, 14); p.bars(.28, .79, .72, .93, 17); p.shine(.12, 14); return p.done()


def cig():   # 앞면 위쪽 절반은 경고 그림, 아래는 지어낸 상표
    p = Panel(280, 440, (24, 40, 78), (12, 20, 44)); p.box(0, 0, 1, .50, (16, 16, 18)); p.photo("lungs_0", .03, .018, .97, .335, sat=.6, bright=.95, soft=0); p.text(.5, .385, "경고: 흡연은", .062, (255, 220, 60)); p.text(.5, .455, "폐암의 원인", .062, (255, 220, 60))
    p.text(.5, .680, "새벽별", .130, (236, 222, 180), "m", .70); p.text(.5, .775, "DAWN STAR", .045, (200, 188, 150), "b"); p.box(.20, .825, .80, .829, (200, 188, 150)); p.text(.5, .90, "20개비", .046, (200, 188, 150))
    for i in range(10):
        an = np.pi * i / 5; p.d.line((.5 * p.w, .565 * p.h, .5 * p.w + np.cos(an) * .05 * p.h * (1 if i % 2 else .5), .565 * p.h + np.sin(an) * .05 * p.h * (1 if i % 2 else .5)), fill=(236, 222, 180), width=3)
    return p.done()
def cig_side():
    p = Panel(120, 440, (24, 40, 78), (12, 20, 44)); p.text(.5, .60, "새벽별", .13, (236, 222, 180), "m", rot=90); p.box(0, 0, 1, .22, (16, 16, 18)); p.lines(.14, .03, .86, .20, 5, (255, 220, 60)); return p.done()
def cig_top():
    p = Panel(280, 120, (24, 40, 78)); p.box(0, .62, 1, .66, (200, 188, 150)); p.text(.5, .33, "새벽별", .34, (236, 222, 180), "m"); return p.done()


def wine():
    p = Panel(300, 300, (246, 238, 218), (238, 226, 198)); p.photo("vineyard_0", .06, .30, .94, .70, sat=.7, soft=.01); p.box(.03, .03, .97, .97, None, 0, (140, 110, 60), .008); p.text(.5, .17, "달그림자", .135, (110, 16, 36), "m", .78); p.text(.5, .79, "레드 와인", .085, INK, "m"); p.text(.5, .90, "750 ml   12.5%", .050, (90, 76, 60)); return p.done()


def peel():   # 바나나 껍질: 길이를 따라 초록 꼭지 → 노랑 → 갈색 점 → 검은 끝
    from scipy.ndimage import gaussian_filter
    w, h = 384, 96; x = np.linspace(0, 1, w)[None, :, None]; c = np.array([228, 186, 48.]) * np.ones((h, w, 3)); g = np.clip(1 - x / .12, 0, 1); c = c * (1 - g * .6) + np.array([150, 160, 60]) * g * .6
    b = np.clip((x - .95) / .05, 0, 1); c = c * (1 - b) + np.array([52, 38, 24]) * b; st = np.clip(1 - x / .035, 0, 1); c = c * (1 - st) + np.array([96, 84, 44]) * st; r = np.random.default_rng(3)
    n = gaussian_filter(r.normal(size=(h, w)), (3, 7)); n /= n.std(); c = c * (1 - .42 * np.clip(n - 1.7, 0, 1)[..., None]); rid = .5 + .5 * np.cos(np.linspace(0, 10 * np.pi, h))[:, None, None]; c *= .90 + .12 * rid
    return Image.fromarray(np.clip(c, 0, 255).astype(np.uint8))
def sticker():
    p = Panel(96, 96, (24, 60, 140)); p.oval(.05, .05, .95, .95, (255, 214, 50)); p.text(.5, .40, "달콤", .27, (190, 24, 34), "h"); p.text(.5, .68, "바나나", .20, (24, 60, 140), "h"); return p.done()
def lighter():   # 비치는 몸통: 아래쪽에 찰랑이는 가스, 가운데 심지 대롱
    p = Panel(96, 240, (236, 74, 62), (204, 34, 34)); p.box(0, .34, 1, 1, (186, 22, 26)); p.box(0, .33, 1, .345, (255, 160, 140)); p.box(.44, .02, .56, .90, (228, 96, 84)); p.box(.06, 0, .16, 1, (255, 150, 136)); p.box(.22, .42, .78, .80, WHITE, .02); p.text(.5, .535, "새벽\n편의점", .070, RED, "b"); p.text(.5, .70, "24시", .075, NAVY, "h"); return p.done()


PARTS = dict(salt=salt, salt_back=salt_back, gloves=gloves, gloves_back=gloves_back, pain=pain, pain_back=pain_back, pain_side=pain_side, pain_top=pain_top, band=band, band_back=band_back, band_side=band_side, band_top=band_top,
             pas=pas, pas_back=pas_back, match=match, match_side=match_side, match_end=match_end, balm=balm, candle=candle, kimchi=kimchi, kimchi_back=kimchi_back, tofu=tofu, tofu_side=tofu_side, cheese=cheese, cheese_back=cheese_back,
             cheese_side=cheese_side, cat=cat, cat_back=cat_back, cig=cig, cig_side=cig_side, cig_top=cig_top, wine=wine, peel=peel, sticker=sticker, lighter=lighter)
# 민무늬로 쓰는 색 (모양의 나머지 부분)
SWATCH = dict(white=(244, 244, 240), black=(30, 30, 32), metal=(176, 180, 186), red=(204, 30, 34), wax=(240, 234, 216), wick=(70, 56, 40), vinyl=(206, 216, 222), vinyl2=(176, 190, 200), handle=(238, 238, 234), pink=(232, 120, 144), pinkcap=(250, 232, 234), tray=(240, 242, 240),
              glass=(26, 14, 18), foil=(104, 14, 32), kraft=(206, 188, 150), saltside=(206, 212, 220), kimchiside=(124, 16, 16), bananatip=(58, 44, 30))


def atlas():
    size = 2048; sheet = Image.new("RGB", (size, size), (128, 128, 128)); rects = []; ims = {k: f() for k, f in PARTS.items()}
    ims = {k: im.resize((int(im.width * .9), int(im.height * .9)), Image.LANCZOS) for k, im in ims.items()}                    # 한 장에 다 들어가게
    pad = 6; rows = []   # [y, 높이, 채운 x]: 높이가 맞는 줄에 남은 자리가 있으면 거기에
    for k in sorted(ims, key=lambda n: (-ims[n].height, -ims[n].width)):
        im = ims[k]; w, h = im.size; W, H = w + pad * 2, h + pad * 2
        fit = [r for r in rows if r[2] + W <= size and r[1] >= H]
        if fit: r = min(fit, key=lambda q: q[1])
        else: r = [sum(q[1] for q in rows), H, 0]; rows.append(r)
        x, y = r[2], r[0]; r[2] += W
        e = Image.new("RGB", (w + pad * 2, h + pad * 2)); e.paste(im.resize((w + pad * 2, h + pad * 2)), (0, 0)); e.paste(im, (pad, pad)); sheet.paste(e, (x, y))        # 가장자리를 늘려 밉맵에서 옆 그림이 번지지 않게
        rects.append(dict(id=k, x=(x + pad) / size, y=1 - (y + pad + h) / size, w=w / size, h=h / size))
    x, y = 0, sum(q[1] for q in rows)
    for k, c in SWATCH.items(): sheet.paste(c, (x, y, x + 64, y + 64)); rects.append(dict(id=k, x=(x + 24) / size, y=1 - (y + 40) / size, w=16 / size, h=16 / size)); x += 64
    print("높이", y + 64, "/", size); assert y + 64 <= size
    os.makedirs(OUT, exist_ok=True); sheet.save(os.path.join(OUT, "plain_goods.jpg"), quality=92); json.dump({"rects": rects}, open(os.path.join(OUT, "plain_goods_map.json"), "w"), indent=0)


if __name__ == "__main__":
    if sys.argv[1] == "art": art()
    else: atlas()
