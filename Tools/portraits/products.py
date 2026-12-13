# 편의점 상품 48종 (모두 지어낸 상표). 포장 그림은 RealVisXL, 디자인·글자는 PIL 로 그려 한 장의 아틀라스로 만든다.
# 사용: python products.py art   (그림 생성, GPU)      python products.py atlas 출력폴더
import json, os, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont, ImageEnhance
HERE = os.path.dirname(os.path.abspath(__file__)); ART = os.path.join(HERE, "products_art")
CELL, COLS = 512, 8

A = {  # 그림 이름: 프롬프트
 "ramen_red": "bowl of spicy red Korean ramen noodles with egg and green onion, chili peppers", "ramen_seafood": "bowl of seafood noodle soup with shrimp, squid and mussels",
 "ramen_white": "bowl of creamy white broth noodles with sliced beef and green onion", "ramen_black": "plate of black bean sauce noodles with cucumber strips", "ramen_kimchi": "bowl of kimchi noodle soup with red broth",
 "ramen_cheese": "bowl of spicy ramen noodles with melted cheese", "ramen_stir": "plate of spicy stir-fried red noodles with chicken", "ramen_cold": "bowl of cold red spicy noodles with boiled egg and cucumber", "udon": "bowl of udon noodle soup with fish cakes",
 "chips": "pile of golden crispy potato chips flying", "shrimp": "shrimp flavored crunchy cracker sticks with a fresh shrimp", "corn": "crunchy corn puff snacks with sweet corn", "onion": "golden onion ring snacks", "honey": "honey butter potato chips with honey dripping",
 "seaweed": "crispy fried seaweed snacks", "peanut": "peanut butter crunchy ball snacks with peanuts", "sweetpotato": "sweet potato chips with sweet potatoes", "popcorn": "caramel popcorn", "squid": "dried squid snack and peanuts",
 "choco": "chocolate bars broken with hazelnuts", "pie": "chocolate coated marshmallow pies", "cookie": "chocolate chip cookies stack", "wafer": "strawberry cream wafers", "stick": "chocolate coated biscuit sticks with almonds", "candy": "colorful fruit candies", "jelly": "colorful gummy bears", "gum": "fresh mint leaves with ice",
 "rice": "bowl of steamed white rice", "tuna": "tuna chunks in a dish", "curry": "Korean curry with rice, potatoes and carrots", "spam": "sliced luncheon ham on rice", "coffee": "iced coffee with milk splash and coffee beans", "latte": "cafe latte with foam art", "orange": "fresh orange slices with juice splash",
 "grape": "purple grapes with juice splash", "milk": "milk splash", "banana": "bananas with milk splash", "strawmilk": "strawberries with milk splash", "cola": "dark cola splash with ice cubes", "cider": "lemon lime sparkling water splash with ice", "peach": "fresh peaches with water drops", "greentea": "green tea leaves and tea", "barley": "barley tea in a glass with barley grains", "mountain": "snowy blue mountains and clear lake", "beer": "golden beer with white foam close up", "wheat": "wheat field with golden light", "kimbap": "triangle kimbap rice ball with seaweed", "lunchbox": "Korean lunch box with rice, bulgogi, egg and side dishes, top view", "sandwich": "ham egg lettuce sandwich triangle cut", "gimbap": "sliced gimbap rolls in a row", "tissue": "soft white cotton and feathers", "icecream": "chocolate ice cream bar with almonds", "bread": "red bean bread bun", "porkrind": "grilled sausage sticks",
}
# 이름, 구역, 모양, 상품명, 작은 글자, 바탕색1, 바탕색2, 글자색, 그림, (폭, 높이, 깊이 cm)
P = [
 ("rb_fire", "ramen", "bag", "불새벽", "매운 라면", (200, 22, 30), (110, 8, 18), (255, 240, 80), "ramen_red", (19, 14, 5)),
 ("rb_sea", "ramen", "bag", "해무탕면", "얼큰 해물맛", (18, 70, 140), (10, 32, 80), (255, 255, 255), "ramen_seafood", (19, 14, 5)),
 ("rb_gom", "ramen", "bag", "곰솥면", "진한 사골맛", (240, 225, 190), (205, 165, 105), (90, 40, 20), "ramen_white", (19, 14, 5)),
 ("rb_jja", "ramen", "bag", "달빛짜장", "춘장 볶음면", (48, 30, 22), (20, 12, 10), (255, 214, 90), "ramen_black", (19, 14, 5)),
 ("rb_kim", "ramen", "bag", "묵은지면", "김치라면", (225, 80, 30), (150, 30, 20), (255, 255, 255), "ramen_kimchi", (19, 14, 5)),
 ("rb_chz", "ramen", "bag", "치즈노을", "치즈 라면", (250, 190, 40), (225, 110, 20), (120, 20, 20), "ramen_cheese", (19, 14, 5)),
 ("rb_stir", "ramen", "bag", "화끈닭면", "매운 볶음면", (30, 24, 28), (150, 16, 22), (255, 90, 50), "ramen_stir", (19, 14, 5)),
 ("rb_cold", "ramen", "bag", "동치미면", "비빔면", (70, 160, 70), (20, 100, 60), (255, 255, 255), "ramen_cold", (19, 14, 5)),
 ("cup_fire", "cup", "cup", "불새벽", "컵", (205, 26, 32), (120, 10, 18), (255, 240, 80), "ramen_red", (9.6, 11, 9.6)),
 ("cup_sea", "cup", "cup", "해무탕면", "컵", (22, 80, 150), (12, 38, 88), (255, 255, 255), "ramen_seafood", (9.6, 11, 9.6)),
 ("cup_kim", "cup", "cup", "묵은지면", "컵", (228, 90, 36), (160, 34, 22), (255, 255, 255), "ramen_kimchi", (9.6, 11, 9.6)),
 ("cup_udon", "cup", "cup", "포장마차", "어묵우동", (245, 232, 200), (210, 150, 80), (130, 30, 24), "udon", (9.6, 11, 9.6)),
 ("bowl_jja", "cup", "bowl", "달빛짜장", "큰사발", (54, 34, 26), (24, 14, 12), (255, 214, 90), "ramen_black", (14, 8.4, 14)),
 ("bowl_chz", "cup", "bowl", "치즈노을", "큰사발", (250, 195, 50), (228, 120, 24), (120, 20, 20), "ramen_cheese", (14, 8.4, 14)),
 ("bowl_stir", "cup", "bowl", "화끈닭면", "큰사발", (34, 26, 30), (160, 18, 24), (255, 100, 60), "ramen_stir", (14, 8.4, 14)),
 ("sn_chip", "snack", "bag", "바삭감자", "오리지널", (250, 205, 50), (235, 150, 20), (170, 30, 20), "chips", (18, 25, 8)),
 ("sn_shr", "snack", "bag", "새우총총", "국산 새우", (235, 60, 50), (180, 24, 30), (255, 255, 255), "shrimp", (18, 25, 8)),
 ("sn_corn", "snack", "bag", "콘구름", "고소한 옥수수", (255, 225, 70), (110, 180, 60), (30, 90, 40), "corn", (18, 25, 8)),
 ("sn_oni", "snack", "bag", "양파반지", "어니언링", (140, 70, 150), (80, 30, 100), (255, 235, 120), "onion", (18, 25, 8)),
 ("sn_hon", "snack", "bag", "꿀버터칩스", "허니버터맛", (255, 236, 170), (245, 190, 60), (150, 80, 10), "honey", (18, 25, 8)),
 ("sn_sea", "snack", "bag", "김부각", "바삭한 김", (20, 80, 60), (8, 44, 36), (240, 220, 140), "seaweed", (18, 25, 8)),
 ("sn_pea", "snack", "bag", "땅콩별", "땅콩 과자", (200, 120, 40), (130, 64, 20), (255, 245, 200), "peanut", (18, 25, 8)),
 ("sn_swe", "snack", "bag", "고구마결", "자색고구마", (120, 40, 110), (220, 130, 60), (255, 255, 255), "sweetpotato", (18, 25, 8)),
 ("bx_pie", "sweet", "box", "둥근달파이", "12개입", (165, 24, 30), (90, 8, 16), (255, 230, 150), "pie", (20, 13, 6)),
 ("bx_coo", "sweet", "box", "초코조각", "쿠키", (90, 52, 30), (44, 24, 14), (255, 225, 160), "cookie", (20, 13, 6)),
 ("bx_waf", "sweet", "box", "딸기결", "웨하스", (250, 170, 190), (225, 80, 120), (255, 255, 255), "wafer", (20, 13, 6)),
 ("bx_sti", "sweet", "box", "톡톡스틱", "아몬드", (40, 110, 70), (18, 60, 40), (255, 236, 170), "stick", (9, 16, 3)),
 ("bx_cho", "sweet", "box", "까만밤", "초콜릿", (50, 24, 30), (20, 8, 14), (235, 190, 110), "choco", (9, 16, 3)),
 ("bg_can", "sweet", "bag", "알록사탕", "과일맛", (255, 130, 170), (255, 200, 80), (255, 255, 255), "candy", (14, 19, 5)),
 ("bg_jel", "sweet", "bag", "곰구미", "젤리", (90, 190, 230), (250, 220, 90), (200, 40, 90), "jelly", (14, 19, 5)),
 ("cn_tuna", "food", "tin", "먼바다참치", "살코기", (240, 200, 60), (30, 90, 150), (20, 50, 110), "tuna", (8.6, 4.4, 8.6)),
 ("cn_ham", "food", "box", "도톰햄", "통조림햄", (25, 60, 130), (240, 200, 60), (255, 230, 80), "spam", (10, 9, 5.6)),
 ("bw_rice", "food", "bowl", "갓지은밥", "즉석밥", (245, 245, 240), (210, 40, 40), (200, 30, 40), "rice", (13, 5.2, 13)),
 ("bx_cur", "food", "box", "삼분카레", "매운맛", (250, 200, 40), (220, 120, 20), (160, 30, 20), "curry", (13, 17, 2.6)),
 ("bg_squ", "food", "bag", "동해오징어", "맥주안주", (240, 240, 235), (30, 60, 100), (200, 40, 40), "squid", (15, 22, 3)),
 ("bg_sau", "food", "bag", "구운소시지", "안주", (190, 40, 30), (110, 16, 18), (255, 235, 170), "porkrind", (15, 20, 4)),
 ("bx_tis", "food", "box", "포근티슈", "미용티슈", (190, 220, 240), (120, 170, 215), (40, 80, 140), "tissue", (22, 11, 11)),
 ("pt_wat", "drink", "pet", "설악샘물", "먹는샘물", (200, 230, 250), (60, 140, 210), (20, 70, 150), "mountain", (6.6, 22, 6.6)),
 ("pt_col", "drink", "pet", "까만콜라", "탄산음료", (190, 16, 26), (110, 6, 14), (255, 255, 255), "cola", (6.6, 22, 6.6)),
 ("pt_cid", "drink", "pet", "맑은사이다", "탄산음료", (30, 150, 80), (12, 90, 60), (255, 255, 255), "cider", (6.6, 22, 6.6)),
 ("pt_pea", "drink", "pet", "복숭아물", "과즙음료", (255, 190, 170), (250, 130, 120), (190, 40, 70), "peach", (6.6, 22, 6.6)),
 ("pt_bar", "drink", "pet", "하늘보리차", "무카페인", (210, 160, 80), (120, 74, 30), (255, 245, 210), "barley", (6.6, 22, 6.6)),
 ("pt_gre", "drink", "pet", "초록잎차", "녹차", (130, 180, 60), (50, 110, 40), (255, 255, 230), "greentea", (6.6, 22, 6.6)),
 ("cn_cof", "drink", "can", "새벽커피", "블랙", (44, 30, 24), (18, 12, 10), (225, 180, 110), "coffee", (5.3, 10.5, 5.3)),
 ("cn_lat", "drink", "can", "부드라떼", "카페라떼", (225, 200, 165), (170, 120, 80), (80, 40, 20), "latte", (5.3, 10.5, 5.3)),
 ("cn_ora", "drink", "can", "감귤톡", "오렌지", (255, 160, 30), (240, 110, 10), (255, 255, 255), "orange", (6.6, 12.2, 6.6)),
 ("cn_gra", "drink", "can", "포도알", "알갱이", (110, 40, 130), (60, 14, 80), (255, 255, 255), "grape", (6.6, 12.2, 6.6)),
 ("ct_mil", "dairy", "carton", "들녘우유", "1등급", (245, 250, 255), (60, 130, 210), (30, 80, 170), "milk", (7, 19, 7)),
 ("ct_ban", "dairy", "carton", "바나나뜰", "가공우유", (255, 232, 110), (240, 195, 40), (60, 110, 40), "banana", (5.6, 12, 5.6)),
 ("ct_str", "dairy", "carton", "딸기뜰", "가공우유", (255, 190, 205), (240, 120, 150), (190, 30, 70), "strawmilk", (5.6, 12, 5.6)),
 ("cn_be1", "beer", "can", "밤안개", "라거 맥주", (225, 232, 238), (30, 60, 120), (20, 50, 120), "beer", (6.6, 16.8, 6.6)),
 ("cn_be2", "beer", "can", "황금들", "밀맥주", (235, 190, 70), (170, 110, 20), (90, 40, 10), "wheat", (6.6, 16.8, 6.6)),
 ("bt_soj", "beer", "soju", "맑은밤", "희석식 소주", (40, 140, 90), (235, 250, 240), (20, 100, 60), "mountain", (6.4, 21.5, 6.4)),
 ("bt_mak", "beer", "pet", "누룩골", "막걸리", (240, 238, 225), (120, 160, 90), (80, 110, 50), "rice", (7.2, 22, 7.2)),
 ("tr_kim", "fresh", "tri", "참치마요", "삼각김밥", (250, 120, 40), (30, 34, 30), (255, 255, 255), "kimbap", (10, 9, 3.4)),
 ("tr_jeo", "fresh", "tri", "전주비빔", "삼각김밥", (200, 40, 40), (30, 34, 30), (255, 255, 255), "kimbap", (10, 9, 3.4)),
 ("lb_bul", "fresh", "tray", "든든한끼", "불고기 도시락", (60, 60, 60), (24, 24, 24), (255, 225, 120), "lunchbox", (23, 4.5, 17)),
 ("sw_ham", "fresh", "box", "햄에그", "샌드위치", (245, 240, 225), (120, 170, 80), (70, 110, 40), "sandwich", (13, 12, 6)),
 ("gb_rol", "fresh", "tray", "참치김밥", "한줄", (40, 70, 50), (20, 34, 24), (255, 235, 160), "gimbap", (22, 4.2, 6)),
 ("br_red", "fresh", "bag", "단팥보름", "빵", (245, 225, 190), (190, 120, 70), (120, 40, 20), "bread", (15, 12, 6)),
 ("gm_min", "counter", "box", "박하숲", "껌", (110, 200, 190), (30, 130, 130), (255, 255, 255), "gum", (7, 2.6, 2.6)),
 ("ic_bar", "ice", "bag", "한밤바", "아이스크림", (70, 40, 30), (30, 14, 12), (255, 230, 170), "icecream", (9, 18, 2.4)),
]


def font(sz, kind="b"):
    for n in ({"b": ["HMKMRHD.TTF", "malgunbd.ttf"], "r": ["malgun.ttf", "gulim.ttc"], "x": ["H2HDRM.TTF", "HMFMPYUN.TTF", "malgunbd.ttf"]}[kind]):
        p = os.path.join("C:/Windows/Fonts", n)
        if os.path.exists(p): return ImageFont.truetype(p, sz)
    return ImageFont.load_default()


def grad(w, h, a, b, seed):
    y, x = np.mgrid[0:h, 0:w]; t = (y / h * .8 + x / w * .2)[..., None]; im = np.array(a) * (1 - t) + np.array(b) * t
    r = np.random.default_rng(seed); cx, cy = r.uniform(.2, .8) * w, r.uniform(.3, .7) * h; ang = np.arctan2(y - cy, x - cx)
    im *= 1 + .05 * np.sign(np.sin(ang * 14))[..., None]; return Image.fromarray(np.clip(im, 0, 255).astype(np.uint8))


def text(d, xy, s, f, fill, stroke, sw, anchor="mm"): d.text(xy, s, font=f, fill=fill, stroke_width=sw, stroke_fill=stroke, anchor=anchor)


def fit(s, w, mx, kind="b"):
    z = mx
    while z > 12 and font(z, kind).getlength(s) > w: z -= 4
    return font(z, kind)


def panel(p, w, h, seed):
    """앞면 하나 (w×h)"""
    key, sec, shape, name, sub, c1, c2, ct, art, dim = p; im = grad(w, h, c1, c2, seed); d = ImageDraw.Draw(im); dark = tuple(int(v * .35) for v in c2)
    ap = os.path.join(ART, art + ".png")
    r = np.random.default_rng(seed + 1); style = seed % 3
    if os.path.exists(ap):
        a = Image.open(ap).convert("RGB"); sz = int(min(w, h * .72) * 1.02); a = ImageEnhance.Color(a.resize((sz, sz), Image.LANCZOS)).enhance(1.25); m = Image.new("L", (sz, sz), 0); md = ImageDraw.Draw(m)
        if style == 0: md.ellipse((4, 4, sz - 4, sz - 4), fill=255)
        elif style == 1: md.rounded_rectangle((6, 6, sz - 6, sz - 6), sz // 7, fill=255)
        else: md.polygon([(0, sz * .18), (sz, 0), (sz, sz), (0, sz)], fill=255)
        m = m.filter(ImageFilter.GaussianBlur(3)); im.paste(a, ((w - sz) // 2, int(h * .98) - sz if style == 2 else int(h * .93) - sz), m)
    d = ImageDraw.Draw(im); f = fit(name, w * .88, int(h * .24), "x" if style == 1 else "b"); text(d, (w / 2, h * .155), name, f, ct, dark if sum(ct) > 380 else (255, 255, 255), max(3, f.size // 11))
    f2 = font(max(16, int(h * .065)), "r"); tw = f2.getlength(sub) + h * .06; d.rounded_rectangle((w / 2 - tw / 2, h * .28, w / 2 + tw / 2, h * .365), h * .04, fill=dark); text(d, (w / 2, h * .322), sub, f2, (255, 255, 255), dark, 0)
    d.ellipse((w * .05, h * .80, w * .05 + h * .15, h * .95), fill=ct); text(d, (w * .05 + h * .075, h * .875), "새벽\n식품", font(max(12, int(h * .045)), "r"), dark if sum(ct) > 380 else (255, 255, 255), dark, 0)
    text(d, (w * .95, h * .95), "%d%s" % (int(r.integers(4, 30)) * (15 if sec in ("drink", "beer", "dairy") else 5), "ml" if sec in ("drink", "beer", "dairy") else "g"), font(max(12, int(h * .05)), "r"), (255, 255, 255), dark, 2, "rs")
    return im


def back(p, w, h, seed):
    key, sec, shape, name, sub, c1, c2, ct, art, dim = p; im = grad(w, h, c2, c2, seed); d = ImageDraw.Draw(im); r = np.random.default_rng(seed)
    text(d, (w / 2, h * .1), name, fit(name, w * .8, int(h * .12)), ct, tuple(int(v * .4) for v in c2), 3); d.rectangle((w * .08, h * .2, w * .92, h * .66), fill=(248, 248, 244))
    for i in range(11): d.line((w * .11, h * (.235 + i * .038), w * (.5 + .38 * r.random()), h * (.235 + i * .038)), fill=(90, 90, 90), width=max(2, h // 160))
    d.rectangle((w * .5, h * .7, w * .92, h * .92), fill=(255, 255, 255)); x = w * .53
    while x < w * .89: t = r.integers(1, 5) * w / 300; d.rectangle((x, h * .72, x + t, h * .89), fill=(10, 10, 10)); x += t + r.integers(1, 4) * w / 300
    return im


def cell(i, p):
    """아틀라스 한 칸 (512x512): 왼쪽 절반 앞면, 오른쪽 절반 뒷면. 감싸는 모양(캔·컵·병)은 가로로 앞·뒤가 이어진다."""
    c = Image.new("RGB", (CELL, CELL)); w, h = p[9][0], p[9][1]; ph = CELL; fw = CELL // 2
    R = panel(p, 512, int(np.clip(512 * h / w, 220, 900)) if p[2] not in ("cup", "can", "pet", "soju", "tin", "bowl") else {"cup": 560, "can": 760, "pet": 420, "soju": 380, "tin": 230, "bowl": 280}[p[2]], i * 7 + 3)
    B = back(p, 512, 640, i * 7 + 4); c.paste(R.resize((fw, ph), Image.LANCZOS), (0, 0)); c.paste(B.resize((fw, ph), Image.LANCZOS), (fw, 0)); return c


if __name__ == "__main__":
    if sys.argv[1] == "art":
        import torch
        from diffusers import StableDiffusionXLPipeline, DPMSolverMultistepScheduler
        os.makedirs(ART, exist_ok=True)
        pipe = StableDiffusionXLPipeline.from_pretrained(os.path.join(HERE, "RealVisXL"), dtype=torch.float16, variant="fp16", use_safetensors=True)
        pipe.scheduler = DPMSolverMultistepScheduler.from_config(pipe.scheduler.config, use_karras_sigmas=True); pipe.enable_model_cpu_offload(); pipe.vae.enable_tiling()
        for k, v in A.items():
            f = os.path.join(ART, k + ".png")
            if os.path.exists(f): continue
            pipe(prompt=f"{v}, professional food packaging photography, vivid, centered, plain bright background", negative_prompt="text, letters, logo, brand, label, watermark, package, bag, can, bottle, hands, people, blurry", width=768, height=768, num_inference_steps=24, guidance_scale=5.5, generator=torch.Generator("cuda").manual_seed(5)).images[0].save(f); print(k, flush=True)
    else:
        out = sys.argv[2]; os.makedirs(out, exist_ok=True); rows = (len(P) + COLS - 1) // COLS; sheet = Image.new("RGB", (COLS * CELL, rows * CELL), (200, 200, 200))
        for i, p in enumerate(P): sheet.paste(cell(i, p), ((i % COLS) * CELL, (i // COLS) * CELL))
        # 남는 두 칸: 62 = 상품 바탕색 8x8 (상자 옆면·병 몸통), 63 = 공통색 8x8
        def swatch(i, cols):
            c = Image.new("RGB", (CELL, CELL)); d = ImageDraw.Draw(c); z = CELL // 8
            for k, v in enumerate(cols[:64]): d.rectangle(((k % 8) * z, (k // 8) * z, (k % 8) * z + z, (k // 8) * z + z), fill=tuple(v))
            sheet.paste(c, ((i % COLS) * CELL, (i // COLS) * CELL))
        LIQ = {"pt_wat": (205, 228, 238), "pt_col": (40, 16, 12), "pt_cid": (190, 225, 205), "pt_pea": (250, 215, 190), "pt_bar": (150, 95, 40), "pt_gre": (165, 175, 80), "bt_soj": (28, 92, 52), "bt_mak": (238, 236, 222)}
        swatch(62, [LIQ.get(p[0], p[6]) for p in P]); swatch(63, [(245, 245, 245), (30, 30, 32), (190, 194, 198), (225, 228, 230), (210, 30, 40), (30, 90, 180), (40, 150, 80), (250, 205, 40), (120, 122, 126), (236, 226, 205), (18, 60, 40), (90, 60, 40), (240, 130, 30), (90, 40, 110), (250, 170, 190), (70, 74, 80)])
        sheet.save(os.path.join(out, "products_atlas.jpg"), quality=90)
        # 간판·가격표 (위에서부터 64px 씩): 구역 간판, 1+1 표, 가격 띠
        # 12-13 개편: 이 그림 위에 Tools/store/brand_signs.py 가 구역 간판·가격 띠·포스 화면·행사판을 브랜드 꼴로 덮어 그린다.
        #   다시 만들 때 순서: products.py atlas → signs_extra.py → brand_signs.py (Docs/PLAN_STORE_REBRAND.md)
        S = ["라면", "컵라면 · 즉석식품", "과자", "초콜릿 · 사탕", "간편식 · 생활용품", "생수 · 이온음료", "탄산 · 주스", "커피", "우유 · 유제품", "맥주", "소주 · 막걸리", "도시락 · 김밥", "아이스크림", "온수기 · 전자레인지", "담배", "NU24"]
        CC = [(200, 30, 40), (225, 90, 30), (235, 160, 20), (150, 60, 120), (60, 110, 70), (30, 110, 190), (20, 140, 110), (90, 60, 40), (60, 140, 210), (190, 140, 30), (30, 120, 70), (70, 130, 60), (70, 170, 210), (210, 80, 40), (60, 64, 72), (18, 120, 120)]
        sg = Image.new("RGB", (1024, 2048), (255, 255, 255)); d = ImageDraw.Draw(sg)
        for i, (t, c) in enumerate(zip(S, CC)): d.rectangle((0, i * 80, 1024, i * 80 + 79), fill=c); d.rectangle((0, i * 80 + 70, 1024, i * 80 + 79), fill=tuple(int(v * .75) for v in c)); text(d, (512, i * 80 + 36), t, fit(t, 900, 52), (255, 255, 255), c, 0)
        r = np.random.default_rng(3)
        for row in range(4):     # 가격 띠 1280~1535: 한 줄에 가격표 8장
            y = 1280 + row * 64; d.rectangle((0, y, 1024, y + 63), fill=(232, 234, 236))
            for k in range(8):
                x = k * 128 + 10; pr = int(r.integers(8, 38)) * 100; promo = r.random() < .3; d.rectangle((x, y + 5, x + 108, y + 58), fill=(255, 235, 90) if promo else (255, 255, 255)); text(d, (x + 54, y + 38), f"{pr:,}", font(30, "b"), (200, 20, 30) if promo else (30, 30, 34), (255, 255, 255), 0); text(d, (x + 54, y + 15), ["1+1", "2+1"][k % 2] if promo else "상품", font(17, "r"), (200, 20, 30) if promo else (90, 90, 90), (255, 255, 255), 0)
        # 담배 포장 앞면 1536~1791 (지어낸 상표, 경고 문구 자리)
        for k in range(16):
            x = k * 64; c = CC[(k * 5) % 16]; d.rectangle((x + 2, 1538, x + 61, 1660), fill=c); d.rectangle((x + 2, 1538, x + 61, 1578), fill=(240, 240, 236)); d.rectangle((x + 6, 1542, x + 57, 1574), fill=(90, 70, 64)); d.rectangle((x + 12, 1600, x + 51, 1606), fill=(255, 255, 255)); d.ellipse((x + 20, 1615, x + 43, 1638), fill=(250, 240, 200))
        # 전자레인지·포스 화면 1792~2047
        d.rectangle((0, 1792, 255, 2047), fill=(16, 22, 30)); text(d, (128, 1850), "NU24 새벽시장점", font(28), (120, 220, 220), (0, 0, 0), 0); d.rectangle((14, 1880, 242, 2000), fill=(230, 236, 240))
        for k in range(5): d.line((24, 1898 + k * 20, 24 + 100 + (k * 37) % 70, 1898 + k * 20), fill=(60, 70, 80), width=5)
        text(d, (128, 2024), "03:00", font(30), (250, 210, 80), (0, 0, 0), 0); d.rectangle((256, 1792, 511, 2047), fill=(26, 27, 30)); d.rectangle((272, 1812, 440, 2026), fill=(10, 12, 14)); text(d, (475, 1835), "1:30", font(26), (80, 240, 120), (0, 0, 0), 0)
        for k in range(4): d.ellipse((462, 1865 + k * 42, 490, 1893 + k * 42), fill=(110, 112, 118))
        d.rectangle((512, 1792, 1023, 1919), fill=(250, 214, 40)); text(d, (768, 1855), "1 + 1  행사", font(70), (200, 20, 30), (255, 255, 255), 3); d.rectangle((512, 1920, 1023, 2047), fill=(24, 120, 90)); text(d, (768, 1983), "온수 주의 · 뜨거워요", font(44), (255, 255, 255), (0, 0, 0), 0)
        sg.save(os.path.join(out, "signs.png"))
        json.dump({"cols": COLS, "rows": rows, "items": [dict(id=p[0], section=p[1], shape=p[2], name=p[3], index=i, w=p[9][0] / 100, h=p[9][1] / 100, d=p[9][2] / 100, r=p[6][0] / 255, g=p[6][1] / 255, b=p[6][2] / 255) for i, p in enumerate(P)]}, open(os.path.join(out, "products.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1); print(len(P), sheet.size)
