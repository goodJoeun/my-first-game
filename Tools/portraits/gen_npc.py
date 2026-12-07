# 3D 손님의 몸 재료: 팔을 벌린 자세(A 자)의 전신 사진. 신분증 사진의 옷과 맞춘다.
# 인물마다 옷 색을 칠한 마네킹에서 시작해 자세·구도를 같게 하고, 팔·다리가 떨어진 정도로 시드를 고른다.
# 사용: python gen_npc.py [얼굴ID ...] [--seeds 1,2,3]   → npc/{id}_{seed}.png, npc/picks.json
import argparse, json, os
import numpy as np, torch, rembg
from PIL import Image, ImageDraw, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
W, H = 832, 1344
# id: (사람, 윗옷 설명, 아래옷 설명, 신발, 윗옷 색, 아래옷 색, 신발 색, 머리 색, 몸집, 치마·코트 길이 0~1)
K, G, WH = (35, 35, 38), (110, 110, 115), (205, 210, 218)
O = {
 "f_02": ("33 year old Korean man", "white dress shirt and navy necktie", "dark grey suit trousers", "black leather shoes", WH, (70, 72, 80), K, K, 1.0, 0),
 "f_11": ("17 year old Korean boy", "plain light grey hoodie", "dark grey sweatpants", "white sneakers", (185, 185, 185), (75, 75, 80), WH, K, 0.92, 0),
 "f_05": ("29 year old Korean woman nurse", "pale blue nurse jacket over navy scrubs", "navy scrub pants", "white nurse shoes", (195, 208, 225), (40, 50, 80), WH, K, 0.86, 0),
 "f_14": ("50 year old Korean man", "dark navy suit jacket, white shirt, striped tie", "dark navy suit trousers", "black leather shoes", (40, 44, 62), (38, 42, 58), K, K, 1.05, 0),
 "f_09": ("52 year old Korean man", "fluorescent yellow-green reflective safety vest over black jacket", "dark charcoal work pants", "black sneakers", (190, 225, 40), (60, 60, 62), K, K, 1.04, 0),
 "f_07": ("34 year old Korean woman", "white tailored blazer over black blouse", "black slim trousers", "black high heels", WH, (32, 32, 36), K, K, 0.85, 0),
 "f_20": ("58 year old Korean man", "red hiking windbreaker over grey t-shirt", "dark olive hiking pants", "brown hiking boots", (170, 35, 45), (70, 72, 60), (90, 65, 45), G, 1.0, 0),
 "f_16": ("23 year old Korean man", "cream white varsity jacket with navy collar, plain without letters", "navy jeans", "white sneakers", (232, 228, 215), (45, 52, 75), WH, K, 0.95, 0),
 "f_22": ("26 year old chubby Korean man", "black zip-up padded jacket", "black sweatpants", "grey sneakers", (45, 45, 52), (45, 45, 50), (130, 130, 135), K, 1.25, 0),
 "f_26": ("40 year old Korean man", "charcoal grey suit jacket, light blue shirt, blue tie", "charcoal grey suit trousers", "black leather shoes", (60, 62, 72), (58, 60, 70), K, K, 0.98, 0),
 "f_27": ("40 year old Korean woman", "beige trench coat, knee length, buttoned", "black trousers", "black high heels", (200, 172, 130), (40, 40, 44), K, (60, 40, 32), 0.9, 0.45),
 "f_12": ("17 year old Korean boy", "white puffy padded jacket over black hoodie", "black school trousers", "black sneakers", (225, 225, 222), (40, 40, 46), K, K, 1.0, 0),
 "f_17": ("22 year old Korean man", "plain white t-shirt", "blue jeans", "white sneakers", WH, (70, 90, 125), WH, (95, 60, 40), 0.93, 0),
 "f_18": ("28 year old Korean man delivery rider", "dark navy rain jacket", "black waterproof pants", "black boots", (35, 42, 65), (38, 38, 42), K, K, 1.0, 0),
 "f_23": ("31 year old Korean man", "grey zip-up tracksuit jacket", "grey tracksuit pants", "black rubber slides", (165, 165, 165), (130, 130, 132), K, K, 0.95, 0),
 "f_24": ("76 year old Korean grandmother, short", "dark purple quilted padded vest over long sleeve black floral blouse, long sleeves covering arms", "loose dark floral pants", "purple rubber slippers", (72, 48, 84), (70, 60, 70), (110, 70, 110), (150, 150, 148), 0.98, 0),
 "f_25": ("51 year old Korean man laborer", "grey work jacket over dark navy shirt", "navy work pants", "brown work boots", (135, 138, 142), (50, 56, 75), (85, 65, 45), K, 1.05, 0),
 "f_29": ("45 year old Korean man", "black zip windbreaker jumper over black t-shirt", "black pants", "black sneakers", (36, 36, 40), (40, 40, 44), K, (150, 120, 100), 1.05, 0),
 "f_30": ("79 year old Korean old man", "brown wool jacket over beige shirt", "brown wool trousers", "brown leather shoes", (160, 125, 85), (105, 85, 65), (80, 55, 35), (205, 200, 190), 0.95, 0),
 "f_32": ("40 year old overweight Korean man", "plain dark grey sweater", "dark navy pants", "black sneakers", (66, 70, 76), (45, 48, 62), K, K, 1.25, 0),
 "f_33": ("37 year old Korean woman", "grey work uniform blazer over dark shirt", "grey work pants", "black work boots", (145, 145, 148), (120, 120, 124), K, K, 0.88, 0),
 "f_45": ("25 year old Korean man", "light blue denim jacket over navy t-shirt", "dark blue jeans", "brown work boots", (165, 188, 198), (48, 56, 80), (95, 70, 45), K, 0.95, 0),
 "f_28": ("40 year old chubby Korean man", "dark brown chunky knit sweater", "dark grey chino pants", "brown shoes", (105, 78, 58), (70, 70, 74), (90, 65, 45), K, 1.28, 0),
 "f_31": ("31 year old Korean woman", "light grey sweatshirt", "blue jeans", "white sneakers", (185, 186, 190), (80, 98, 130), WH, K, 0.85, 0),
 "f_35": ("42 year old Korean man", "black padded winter jacket", "dark grey pants", "black sneakers", (38, 38, 44), (62, 62, 68), K, K, 1.1, 0),
 "f_36": ("27 year old Korean woman", "oversized beige hoodie", "grey sweatpants", "black rubber slides", (212, 188, 155), (135, 135, 138), K, K, 0.95, 0),
 "f_41": ("78 year old Korean old man", "grey knitted cardigan over grey shirt", "dark grey trousers", "black leather shoes", (150, 150, 152), (72, 72, 76), K, (215, 215, 212), 0.93, 0),
 "f_42": ("44 year old Korean man courier", "dark navy work jacket over white shirt", "navy work pants", "black work boots", (40, 50, 75), (46, 52, 70), K, K, 1.05, 0),
 "f_34": ("38 year old Korean man", "plain white dress shirt", "black trousers", "black leather shoes", WH, (40, 40, 45), K, K, 1.0, 0),
 "f_37": ("42 year old Korean man", "dark navy suit jacket, light blue shirt, grey tie", "dark navy suit trousers", "black leather shoes", (45, 52, 72), (42, 48, 66), K, (60, 50, 45), 1.05, 0),
 "f_38": ("72 year old Korean old man", "long grey wool coat with dark grey scarf", "dark grey trousers", "black leather shoes", (125, 125, 128), (60, 60, 65), K, (190, 190, 188), 1.0, 0.4),
 "f_39": ("29 year old Korean woman", "sleeveless burgundy dress, knee length", "bare legs", "black high heels", (95, 25, 42), (222, 180, 155), K, K, 0.83, 0.38),
 "f_40": ("24 year old athletic Korean man", "plain black zip-up track jacket", "black track pants", "grey running shoes", (36, 36, 40), (40, 40, 44), (140, 140, 145), (120, 95, 80), 1.0, 0),
 "f_43": ("34 year old Korean woman", "cream knit cardigan over white top", "dark navy long pants", "white flat shoes", (236, 226, 205), (48, 54, 74), WH, K, 0.85, 0),
 "f_44": ("33 year old Korean woman", "bright yellow raincoat, thigh length, buttoned", "dark jeans", "black rubber boots", (245, 215, 35), (48, 52, 68), K, K, 0.92, 0.22),
 "clerk": ("24 year old Korean man convenience store worker", "green sleeveless uniform vest with small white name tag over long sleeve white shirt", "dark navy cotton trousers", "white sneakers", (38, 128, 82), (42, 46, 60), WH, K, 0.95, 0),
 "manager": ("52 year old Korean man convenience store manager", "green sleeveless uniform vest with small white name tag over long sleeve light grey dress shirt", "dark grey slacks", "black leather shoes", (38, 118, 76), (62, 62, 68), K, K, 1.04, 0),
 "haeun": ("23 year old Korean woman convenience store worker", "green sleeveless uniform vest with small white name tag over long sleeve white shirt", "black slim pants", "white sneakers", (38, 128, 82), (35, 35, 40), WH, K, 0.84, 0),
 "f_46": ("30 year old Korean man", "khaki field jacket over grey t-shirt", "dark brown pants", "black sneakers", (100, 92, 70), (70, 60, 52), K, K, 1.02, 0),
 "police": ("41 year old Korean man police officer", "dark navy zip-up uniform jacket with dark navy collar and dark navy shoulder epaulettes", "dark navy uniform trousers", "black leather dress shoes", (36, 42, 62), (38, 42, 58), K, K, 1.02, 0),
}
SKIN = (222, 180, 155)


def template(fid):
    who, top, bottom, shoe, ct, cb, cs, ch, bw, long = O[fid]
    im = Image.new("RGB", (W * 2, H * 2), (246, 246, 246)); d = ImageDraw.Draw(im)
    S = lambda *p: [tuple(int(round(v * 2)) for v in q) for q in p]
    cx, top_y, ht = W / 2, 80, 1150
    Y = lambda f: top_y + f * ht          # 0 = 정수리, 1 = 발바닥
    sh, hip = 0.118 * ht * (0.6 + 0.4 * bw), 0.085 * ht * bw
    limb = lambda a, b, ra, rb, c: (d.polygon(S(*quad(a, b, ra, rb)), fill=c), ball(a, ra, c), ball(b, rb, c))
    def quad(a, b, ra, rb):
        v = np.array(b) - np.array(a); n = np.array([-v[1], v[0]]) / (np.linalg.norm(v) + 1e-6)
        return [np.array(a) + n * ra, np.array(b) + n * rb, np.array(b) - n * rb, np.array(a) - n * ra]
    def ball(p, r, c): d.ellipse(S((p[0] - r, p[1] - r), (p[0] + r, p[1] + r)), fill=c)
    short = "t-shirt" in top and "over" not in top or "sleeveless" in top
    for sgn in (-1, 1):
        hipj, knee, ank = (cx + sgn * hip * 0.55, Y(0.5)), (cx + sgn * 0.062 * ht, Y(0.72)), (cx + sgn * 0.072 * ht, Y(0.94))
        limb(hipj, knee, 0.052 * ht * bw ** 0.7, 0.036 * ht * bw ** 0.5, cb); limb(knee, ank, 0.036 * ht * bw ** 0.5, 0.024 * ht, cb)
        d.ellipse(S((ank[0] - 0.034 * ht, Y(0.935)), (ank[0] + 0.034 * ht, Y(1.0))), fill=cs)
        s, e, w = (cx + sgn * sh, Y(0.205)), (cx + sgn * (sh + 0.062 * ht), Y(0.36)), (cx + sgn * (sh + 0.125 * ht), Y(0.50))
        limb(s, e, 0.034 * ht * bw ** 0.6, 0.027 * ht * bw ** 0.5, SKIN if "sleeveless" in top else ct); limb(e, w, 0.027 * ht * bw ** 0.5, 0.019 * ht, SKIN if short else ct)
        limb(w, (w[0] + sgn * 0.018 * ht, w[1] + 0.045 * ht), 0.017 * ht, 0.013 * ht, SKIN)
    tb = 0.53 + 0.0 + long * 0.5
    d.polygon(S((cx - sh, Y(0.185)), (cx + sh, Y(0.185)), (cx + hip * 1.12, Y(0.34)), (cx + hip * 1.1, Y(0.5)), (cx + hip * (1.15 + long * 0.5), Y(tb)), (cx - hip * (1.15 + long * 0.5), Y(tb)), (cx - hip * 1.1, Y(0.5)), (cx - hip * 1.12, Y(0.34))), fill=ct)
    d.rectangle(S((cx - 0.026 * ht, Y(0.12)), (cx + 0.026 * ht, Y(0.19))), fill=SKIN)
    d.ellipse(S((cx - 0.052 * ht, Y(0.0)), (cx + 0.052 * ht, Y(0.135))), fill=ch)
    if 'woman' in who: d.polygon(S((cx - 0.050 * ht, Y(0.06)), (cx + 0.050 * ht, Y(0.06)), (cx + 0.060 * ht, Y(0.19)), (cx - 0.060 * ht, Y(0.19))), fill=ch)
    d.ellipse(S((cx - 0.042 * ht, Y(0.035)), (cx + 0.042 * ht, Y(0.142))), fill=SKIN)
    im = im.resize((W, H), Image.LANCZOS).filter(ImageFilter.GaussianBlur(5))
    n = np.random.default_rng(7).normal(0, 10, (H, W, 3))      # 판판한 색면은 그림처럼 나온다
    return Image.fromarray(np.clip(np.array(im) + n, 0, 255).astype(np.uint8))


def score(alpha):
    """팔 안쪽이 비어 있고 두 다리가 떨어진 정도. (왼팔, 오른팔, 다리 틈, 점수)"""
    ys, xs = np.nonzero(alpha > 128); t, h = ys.min(), ys.max() - ys.min(); cx = np.median(xs)
    res = [0, 0, 0]; rows = 0
    for f in np.linspace(0.30, 0.50, 21):
        r = np.nonzero(alpha[int(t + f * h)] > 128)[0]
        if len(r) == 0: continue
        br = np.nonzero(np.diff(r) > 3)[0]; rows += 1
        mids = [(r[b] + r[b + 1]) / 2 for b in br]
        res[0] += any(m < cx for m in mids); res[1] += any(m > cx for m in mids)
    L = 0
    for f in np.linspace(0.62, 0.92, 16):
        r = np.nonzero(alpha[int(t + f * h)] > 128)[0]; L += (np.diff(r) > 3).any() if len(r) else 0
    sym = 1 - abs(abs(xs.min() - cx) - abs(xs.max() - cx)) / h
    foot = ys.max() < alpha.shape[0] - 4 and t > 3
    v = (min(res[0], res[1]) / max(rows, 1), L / 16)
    return res[0] / max(rows, 1), res[1] / max(rows, 1), L / 16, (v[0] * 2 + v[1] + sym * 0.5) * (1 if foot else 0.3)


if __name__ == "__main__":
    ap = argparse.ArgumentParser(); ap.add_argument("ids", nargs="*"); ap.add_argument("--seeds", default="1,2,3"); ap.add_argument("--strength", type=float, default=0.72)
    a = ap.parse_args(); out = os.path.join(HERE, "npc"); os.makedirs(out, exist_ok=True)
    ids = a.ids or list(O)
    from diffusers import StableDiffusionXLPipeline, StableDiffusionXLImg2ImgPipeline, DPMSolverMultistepScheduler
    pipe = StableDiffusionXLPipeline.from_pretrained(os.path.join(HERE, "RealVisXL"), dtype=torch.float16, variant="fp16", use_safetensors=True)
    pipe.scheduler = DPMSolverMultistepScheduler.from_config(pipe.scheduler.config, use_karras_sigmas=True)
    pipe.enable_model_cpu_offload(); pipe.vae.enable_tiling(); pipe = StableDiffusionXLImg2ImgPipeline(**pipe.components)
    sess = rembg.new_session("u2net"); pf = os.path.join(out, "picks.json"); picks = json.load(open(pf)) if os.path.exists(pf) else {}
    for fid in ids:
        who, top, bottom, shoe = O[fid][:4]
        neg = "hands touching legs, hands in pockets, crossed arms, hands on hips, logo, brand name, letters, text, close-up, cropped, cut off feet, bag, holding object, walking, side view, hat, stethoscope, belt bag, holding shirt, undressing, boots over knee"
        if "woman" in who: neg = "man, male, " + neg
        else: neg = "puffed shoulders, " + neg
        neg2 = "cartoon, illustration, painting, 3d render, cgi, mannequin, doll, deformed, extra limbs, blurry, harsh shadow, multiple people, watermark, stripes logo"
        t = template(fid); best = None
        for seed in [int(x) for x in a.seeds.split(",")]:
            p = os.path.join(out, f"{fid}_{seed}.png")
            if not os.path.exists(p):
                pipe(prompt=f"full body photo of a {who} standing in A-pose, arms spread away from body, {top}, {bottom}, {shoe}",
                     prompt_2=f"{top}, {bottom}, {shoe}, empty open hands, front view, plain white studio background, even soft light, photorealistic",
                     negative_prompt=neg, negative_prompt_2=neg2, image=t, strength=a.strength, num_inference_steps=32, guidance_scale=5.5,
                     generator=torch.Generator("cuda").manual_seed(seed)).images[0].save(p)
            al = np.array(rembg.remove(Image.open(p).convert("RGB"), session=sess))[..., 3]; s = score(al)
            if best is None or s[3] > best[0][3]: best = (s, seed)
        picks[fid] = best[1]; json.dump(picks, open(pf, "w")); print(fid, "seed", best[1], "armL %.2f armR %.2f legs %.2f score %.2f" % best[0], flush=True)
