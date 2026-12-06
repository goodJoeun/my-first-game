# 바깥 이상현상의 실사 그림 (StoreWorld.OutsideFear.cs 가 쓴다): 창문의 얼굴, 셔터 밑 얼굴, 셔터 밑에서 뻗는 손, 어둠 속 눈.
# RealVisXL(D:/sdgen/RealVisXL)로 씨앗 몇 개를 그려 D:/sdgen/anom/ 에 두고, 고른 씨앗(PICKS)을 다듬어
# Assets/Resources/Anomaly/*.png 로 내보낸다. 어두운 곳에 놓을 그림이라 바탕은 새카맣게 두고,
# 손·눈처럼 바닥·어둠에 겹칠 것은 밝기로 투명도를 만든다(alpha 가 있는 RGBA).
#   python anomaly_art.py gen [이름 ...]      그리기 (이미 있으면 건너뜀)
#   python anomaly_art.py export               PICKS 로 내보내기
import os, sys, json
import numpy as np
from PIL import Image, ImageFilter

SD = "D:/sdgen"
RAW = os.path.join(SD, "anom")
OUT = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "Resources", "Anomaly")

NEG = ("cartoon, illustration, painting, drawing, anime, 3d render, cgi, doll, mannequin, text, watermark, logo, letters, "
       "blood, gore, wound, extra fingers, fused fingers, deformed hands, extra limbs, multiple people, daylight, bright room, colorful")

ART = {
    # 창문 안쪽에서 얼굴과 두 손바닥을 유리에 붙인 사람 (창 1.5 x 1.2 m)
    "window_face": dict(w=1024, h=832, seeds=[15, 16, 17, 18],
        p="horror photo, a pale gaunt bald man with hollow dark eyes pressing his face and both open palms flat against a pane of glass, "
          "face and palms squashed on the glass, staring straight at the camera, mouth slightly open, breath fog on the glass, "
          "pitch black background, cold dim light from below, head and shoulders, centered, realistic photograph, film grain",
        p2="pale man, two palms flat on glass, face pressed on glass, black background, photorealistic"),
    # 반쯤 올라간 셔터 밑, 바닥에 엎드려 밖을 보는 얼굴 (눈만 겨우)
    "shutter_face": dict(w=1216, h=704, seeds=[21, 22, 23, 24],
        p="extreme low angle photo at floor level, a pale person lying flat on their stomach on a dirty concrete floor in total darkness, chin touching the floor, "
          "only the top half of the face visible from the nose up, wide open bloodshot eyes staring straight at the camera, messy dark hair, "
          "flashlight beam reflecting in the eyes, everything else pitch black, realistic photograph, horror",
        p2="face on the floor, eyes staring, pitch black darkness, photorealistic, film grain"),
    # 셔터 밑에서 바닥을 짚으며 뻗어 나오는 손 (위에서 내려다본 모습, 손목은 위쪽 어둠에서)
    "reach_hand": dict(w=832, h=1024, seeds=[31, 32, 33, 34],
        p="top down photo of one pale emaciated human hand lying flat on dark wet asphalt, palm down, long thin fingers spread and clawing forward toward the camera, "
          "dirty long fingernails, bony knuckles, the wrist and forearm disappearing into pitch black darkness at the top of the frame, harsh flashlight, black background, realistic photograph, horror",
        p2="one hand, five fingers, pale skin, dark asphalt, black background, photorealistic"),
    # 어둠 속에서 이쪽을 보는 눈 한 쌍 (얼굴은 거의 안 보인다)
    "dark_eyes": dict(w=1216, h=640, seeds=[41, 42, 43, 44],
        p="a pair of human eyes peering out of total darkness, only the eyes and the bridge of the nose faintly visible, the rest of the face lost in black shadow, "
          "pupils reflecting a small light, staring straight at the camera, black background, realistic photograph, horror, film grain",
        p2="two eyes in darkness, pitch black background, photorealistic"),
    # 위 것은 얼굴이 너무 밝았다: 눈 위에만 가는 빛줄기가 걸린 얼굴 (나머지는 새카맣다)
    "dark_eyes2": dict(w=1216, h=640, seeds=[45, 46, 47, 48],
        p="low key horror photo, a thin horizontal strip of light falling only across the eyes of a gaunt pale man hiding in total darkness, "
          "forehead mouth and cheeks completely lost in pitch black shadow, wide open eyes staring straight at the camera, small pupils, wet eyes, "
          "black background, realistic photograph, film grain",
        p2="only the eyes lit, everything else pitch black, photorealistic"),
}

# 고른 씨앗 (gen 뒤 그림을 보고 정한다)
PICKS = {"window_face": 18, "shutter_face": 21, "reach_hand": 33, "dark_eyes": 42}


def gen(names):
    import torch
    from diffusers import StableDiffusionXLPipeline, DPMSolverMultistepScheduler
    os.makedirs(RAW, exist_ok=True)
    pipe = StableDiffusionXLPipeline.from_pretrained(os.path.join(SD, "RealVisXL"), dtype=torch.float16, variant="fp16", use_safetensors=True)
    pipe.scheduler = DPMSolverMultistepScheduler.from_config(pipe.scheduler.config, use_karras_sigmas=True)
    pipe.enable_model_cpu_offload()
    pipe.vae.enable_tiling()
    for name in names:
        a = ART[name]
        for seed in a["seeds"]:
            p = os.path.join(RAW, f"{name}_{seed}.png")
            if os.path.exists(p):
                continue
            img = pipe(prompt=a["p"], prompt_2=a["p2"], negative_prompt=NEG, negative_prompt_2=NEG, width=a["w"], height=a["h"],
                       num_inference_steps=30, guidance_scale=6.0, generator=torch.Generator("cuda").manual_seed(seed)).images[0]
            img.save(p)
            print("saved", p, flush=True)


def vignette(img, edge=0.12, power=1.6):
    # 가장자리를 검게: 창에 붙일 때 그림 테두리가 보이지 않고, 텍스처를 축소해 보일 때(물러서 있는 모습) 바깥이 검게 이어진다
    a = np.asarray(img).astype(np.float32) / 255.0
    h, w = a.shape[:2]
    y = np.minimum(np.arange(h), np.arange(h)[::-1]) / (h * edge)
    x = np.minimum(np.arange(w), np.arange(w)[::-1]) / (w * edge)
    m = np.clip(np.minimum(y[:, None], x[None, :]), 0, 1) ** power
    a[..., :3] *= m[..., None]
    return Image.fromarray(np.clip(a * 255, 0, 255).astype(np.uint8))


def luma_alpha(img, lo, hi, blur=2.0):
    # 밝기로 투명도: lo 아래는 투명, hi 위는 불투명. 색은 그대로 둔다 (투명한 곳은 검정).
    a = np.asarray(img.convert("RGB")).astype(np.float32) / 255.0
    l = a[..., 0] * 0.3 + a[..., 1] * 0.59 + a[..., 2] * 0.11
    al = np.clip((l - lo) / (hi - lo), 0, 1)
    al = np.asarray(Image.fromarray((al * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(blur))).astype(np.float32) / 255.0
    rgba = np.dstack([a, al])
    return Image.fromarray(np.clip(rgba * 255, 0, 255).astype(np.uint8), "RGBA")


def export():
    os.makedirs(OUT, exist_ok=True)
    def src(name):
        return Image.open(os.path.join(RAW, f"{name}_{PICKS[name]}.png")).convert("RGB")
    # 창문: 불투명 (어두운 유리에 그대로). 가장자리 검게.
    vignette(src("window_face"), 0.10).resize((1024, 832), Image.LANCZOS).save(os.path.join(OUT, "window_face.png"))
    # 셔터 밑 얼굴: 거꾸로 누운 머리가 틈(0.42m)의 30% 너비가 되게 잘라 낸다. 불투명, 가장자리 검게.
    sf = src("shutter_face")
    W, H = sf.size
    cx, cy, cw = 0.49 * W, 0.56 * H, 0.73 * W
    ch = cw / 1.73
    box = (int(cx - cw / 2), int(max(0, cy - ch / 2)), int(cx + cw / 2), int(min(H, cy - ch / 2 + ch)))
    # 머리 둘레만 남기고 바닥은 어둠으로 (틈의 검은 판과 이어져 네모가 보이지 않게)
    f = np.asarray(vignette(sf.crop(box), 0.18, 2.0).resize((1024, 592), Image.LANCZOS)).astype(np.float32) / 255.0
    h, w = f.shape[:2]
    yy, xx = np.mgrid[0:h, 0:w]
    r = np.sqrt(((xx - FACE_AT[0] * w) / (0.21 * w)) ** 2 + ((yy - FACE_AT[1] * h) / (0.44 * h)) ** 2)
    m = np.clip(1.35 - r, 0, 1) ** 1.4
    f = np.clip(f * 1.15, 0, 1) ** 1.15 * m[..., None]
    Image.fromarray((f * 255).astype(np.uint8)).save(os.path.join(OUT, "shutter_face.png"))
    # 손: 바닥에 눕히므로 투명도. 밝기 문턱에 열기·닫기를 해 자갈 알갱이는 빼고 손·팔뚝은 꽉 차게.
    # 팔뚝(위쪽)은 셔터 밑 어둠에서 나오도록 위로 갈수록 투명하게.
    hs = src("reach_hand").crop((150, 100, 690, 920))
    l = np.asarray(hs.convert("L")).astype(np.float32) / 255.0
    mk = Image.fromarray(((l > 0.16) * 255).astype(np.uint8))
    mk = mk.filter(ImageFilter.MinFilter(9)).filter(ImageFilter.MaxFilter(9))      # 알갱이 빼기
    mk = mk.filter(ImageFilter.MaxFilter(15)).filter(ImageFilter.MinFilter(15))    # 손가락 사이 그늘 메우기
    mk = mk.filter(ImageFilter.GaussianBlur(3))
    a = np.dstack([np.asarray(hs).astype(np.float32), np.asarray(mk).astype(np.float32)])
    ramp = np.clip(np.linspace(-0.15, 1.9, a.shape[0]), 0, 1)[:, None]
    a[..., 3] *= ramp
    Image.fromarray(np.clip(a, 0, 255).astype(np.uint8), "RGBA").resize((512, 778), Image.LANCZOS).save(os.path.join(OUT, "reach_hand.png"))
    # 어둠 속 눈: 두 눈 둘레만 남기고 나머지는 어둠으로 (투명). 실제 크기로 붙인다 (StoreWorld.OutsideFear.EyeAt 과 맞춘다).
    de = np.asarray(src("dark_eyes")).astype(np.float32) / 255.0
    H, W = de.shape[:2]
    y0, y1 = int(0.12 * H), int(0.78 * H)
    de = de[y0:y1]
    h = de.shape[0]
    yy, xx = np.mgrid[0:h, 0:W]
    ey = (EYES_Y * H - y0)
    m = np.zeros((h, W), np.float32)
    for ex in EYES_X:
        m = np.maximum(m, np.exp(-(((xx - ex * W) / (0.15 * W)) ** 2 + ((yy - ey) / (0.2 * h)) ** 2)))
    m = np.maximum(m, 0.55 * np.exp(-(((xx - 0.5 * W) / (0.09 * W)) ** 2 + ((yy - ey) / (0.22 * h)) ** 2)))   # 콧등
    rgb = np.clip(de * 0.85, 0, 1) ** 1.25 * np.clip(m * 1.2, 0, 1)[..., None]
    alpha = np.clip(m * 1.5 - 0.08, 0, 1)
    out = Image.fromarray((np.dstack([rgb, alpha]) * 255).astype(np.uint8), "RGBA")
    out.resize((1024, int(1024 * h / W)), Image.LANCZOS).save(os.path.join(OUT, "dark_eyes.png"))
    print("dark_eyes eyes at u", EYES_X, "v", round(1 - ey / h, 3), "aspect", round(W / h, 3))
    print("exported to", os.path.abspath(OUT))


# dark_eyes 그림(PICKS)에서 두 눈동자 자리 (가로, 위에서부터 세로)
EYES_X = (0.255, 0.745)
EYES_Y = 0.45
# shutter_face 를 잘라 낸 그림에서 머리 가운데 (가로, 위에서부터 세로)
FACE_AT = (0.48, 0.47)


if __name__ == "__main__":
    cmd = sys.argv[1] if len(sys.argv) > 1 else "gen"
    if cmd == "gen":
        gen(sys.argv[2:] or list(ART))
    else:
        export()
