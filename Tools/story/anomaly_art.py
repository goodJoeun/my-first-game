# 바깥 이상현상의 실사 그림 (StoreWorld.OutsideFear.cs 가 쓴다): 창문의 얼굴, 셔터 밑 얼굴, 셔터 밑에서 뻗는 손, 어둠 속 눈.
# RealVisXL(D:/sdgen/RealVisXL)로 씨앗 몇 개를 그려 D:/sdgen/anom/ 에 두고, 고른 씨앗(PICKS)을 다듬어
# Assets/Resources/Anomaly/*.png 로 내보낸다. 어두운 곳에 놓을 그림이라 바탕은 새카맣게 두고,
# 손·눈처럼 바닥·어둠에 겹칠 것은 밝기로 투명도를 만든다(alpha 가 있는 RGBA).
#   python anomaly_art.py gen [이름 ...]      그리기 (이미 있으면 건너뜀)
#   python anomaly_art.py export               PICKS 로 내보내기
#   python anomaly_art.py export_win           12-10 창 그림 셋(WIN_PICKS)만 내보내기
#   python anomaly_art.py export_creeper       12-16 다가오는 것의 얼굴(CREEPER_PICK)만 내보내기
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
    # 12-10 사용자: "창문에 보이는 실루엣이랑 흰색 귀신 같은 이미지가 너무 현실감 없다". 위 window_face 는 분장한 괴물(대머리·퀭한 눈 분장·
    # 송곳니)이 검은 바탕에서 하얗게 빛나는 사진이라 붙여 놓은 그림 같았다. 밖에서 유리 너머로 찍은 평범한 사람으로 다시 그린다.
    # 유리에 붙은 사람 (밖에서, 유리 너머로)
    "window_press": dict(w=1024, h=832, seeds=[51, 52, 53, 54, 55, 56],
        p="realistic night photo through a dirty window glass, an ordinary gaunt middle aged woman with long greasy black hair and a grey sweater "
          "pressing her cheek and both open palms flat against the inside of the glass, palms flattened and pale where they touch the glass, "
          "blank eyes staring at the camera, breath fog on the glass, dim orange streetlight from below, dark room behind, smudges and reflections, muted colors, high iso noise",
        p2="person pressed against window glass from inside, palms on glass, night, candid realistic photo, muted desaturated colors",
        neg="zombie, makeup, prosthetics, monster, fangs, bald, glowing skin, white skin, studio lighting, black background, movie poster"),
    "window_press_m": dict(w=1024, h=832, seeds=[61, 62, 63, 64],
        p="realistic night photo through a dirty window glass, an ordinary thin middle aged man with messy hair and a dark worn jacket "
          "pressing his face and both open palms flat against the inside of the glass, palms flattened and pale where they touch the glass, "
          "blank eyes staring at the camera, breath fog on the glass, dim orange streetlight from below, dark room behind, smudges and reflections, muted colors, high iso noise",
        p2="person pressed against window glass from inside, palms on glass, night, candid realistic photo, muted desaturated colors",
        neg="zombie, makeup, prosthetics, monster, fangs, bald, glowing skin, white skin, studio lighting, black background, movie poster"),
    # 불 꺼진 방 안쪽 깊이 서 있는 사람 (창문의 얼굴의 처음 모습)
    "window_lurk": dict(w=1024, h=832, seeds=[71, 72, 73, 74, 75, 76],
        p="realistic night photo from the street through a dark apartment window, an unlit room, a thin person standing still far inside the room near the back wall "
          "facing the window, arms hanging down, the face a faint pale blur in the darkness, faint orange streetlight on the ceiling, reflections on the glass, "
          "almost completely dark, muted colors, high iso noise, grainy",
        p2="dark room through window at night, a person standing in the dark far back, barely visible, candid realistic photo",
        neg="glowing, bright, lamp on, studio lighting, movie poster, monster, zombie, makeup"),
    # 위 넷은 프롬프트가 길어 CLIP 77토큰에서 '카메라를 본다' 등이 잘렸다(옆얼굴·뒷모습·창틀이 나왔다). 중요한 것부터 짧게.
    "window_press2": dict(w=1024, h=832, seeds=[91, 92, 93, 94, 95, 96],
        p="close-up front view through window glass at night, a pale thin woman with long black hair presses her face and both palms flat on the glass, "
          "staring straight at the camera, glass fills the frame, dark room behind, realistic photo, muted colors",
        p2="face and two palms squashed on the inside of a dirty window, breath fog, dim orange streetlight from below, high iso noise, candid photo",
        neg="zombie, makeup, prosthetics, monster, fangs, bald, glowing skin, studio lighting, window frame, profile, side view, back view, movie poster"),
    "window_lurk2": dict(w=1024, h=832, seeds=[101, 102, 103, 104],
        p="dark empty room seen through a window at night, a thin person standing far back against the wall facing the camera, barely visible in the dark, "
          "glass fills the frame, realistic photo, muted colors",
        p2="almost pitch black room, faint pale face in the darkness, faint orange streetlight on the ceiling, reflections on glass, high iso noise, grainy",
        neg="glowing, bright, lamp on, window frame, studio lighting, movie poster, monster, zombie, makeup"),
    "window_watcher2": dict(w=1024, h=832, seeds=[111, 112, 113, 114],
        p="lit apartment window at night seen from the street below, the glass fills the frame, warm yellow light, thin sheer white curtain, "
          "dark silhouette of a person standing behind the curtain looking down, realistic photo",
        p2="backlit human silhouette behind sheer curtain, warm room light, high iso noise, muted colors, candid photo",
        neg="face visible, daylight, studio lighting, movie poster, brick wall, building exterior, window frame, multiple windows"),
    # 2차: 얼굴은 사실적이나 따뜻한 조명의 예쁜 인물 사진이라 무섭지 않고 손이 없다. 방 안쪽은 건물 바깥이 나왔다('창 너머'를 빼고 방만).
    "window_press3": dict(w=1024, h=832, seeds=[121, 122, 123, 124, 125, 126],
        p="unsettling close-up, a pale expressionless woman with wet black hair and dead eyes pressing both palms flat against a dirty window from inside at night, staring at the camera",
        p2="dark room behind her, faint cold light from below, smudged glass, breath fog, realistic candid photo, muted desaturated colors, high iso noise",
        neg="smile, makeup, beautiful, portrait lighting, warm light, window frame, zombie, monster, fangs, bald, movie poster"),
    "window_lurk3": dict(w=1024, h=832, seeds=[131, 132, 133, 134, 135],
        p="photo of a pitch dark empty bedroom at night, a thin pale person standing motionless in the far corner facing the camera, arms at sides, barely visible",
        p2="almost black, faint orange streetlight on the ceiling, grainy high iso noise, realistic candid photo, muted colors",
        neg="lamp, bright, window, building exterior, city, monster, zombie, makeup, movie poster"),
    # 3차도 유리에 붙지 않는다(차분한 인물 사진). 예전 그림(git 의 window_face, 두 손바닥과 얼굴을 유리에 붙인 자세)을 바탕으로
    # 사람만 평범하고 사실적으로 다시 그린다 (img2img, init: D:/sdgen/anom/window_face_old.png)
    "window_press4": dict(w=1024, h=832, seeds=[141, 142, 143], init="window_face_old", strength=0.62,
        p="realistic candid night photo through dirty window glass, an ordinary pale thin woman with long wet black hair pressing her face and both palms flat against the glass, staring at the camera",
        p2="dark room behind, smudged glass, breath fog, dim cold light from below, muted desaturated colors, high iso noise",
        neg="bald, zombie, makeup, monster, fangs, shirtless, nude, studio lighting, movie poster"),
    "window_press5": dict(w=1024, h=832, seeds=[151, 152, 153], init="window_face_old", strength=0.72,
        p="realistic candid night photo through dirty window glass, an ordinary pale thin middle aged man in a dark sweater pressing his face and both palms flat against the glass, staring at the camera",
        p2="dark room behind, smudged glass, breath fog, dim cold light from below, muted desaturated colors, high iso noise",
        neg="bald, zombie, makeup, monster, fangs, shirtless, nude, studio lighting, movie poster"),
    # window_lurk3 은 '가로등'이 끼어 모두 가로등 사진이 됐다. 빛 낱말을 빼고 어둠만.
    "window_lurk4": dict(w=1024, h=832, seeds=[161, 162, 163, 164, 165],
        p="realistic photo of a pitch black room at night, a pale woman with long black hair standing in the far corner facing the camera, only her face and hands faintly visible",
        p2="everything else dark, grainy high iso noise, candid photo, muted desaturated colors",
        neg="lamp, street light, light bulb, lantern, window, building, city, ceiling light, monster, zombie, makeup, movie poster"),
    # img2img 4·5차는 자세는 좋으나 스튜디오 모델처럼 깔끔했다. 고른 둘을 바탕으로 한 번 더: 야위고 지친, 며칠 못 잔 사람
    "window_press6": dict(w=1024, h=832, seeds=[171, 172, 173], init="window_press5_152", strength=0.45,
        p="realistic candid night photo through dirty smudged window glass, a gaunt exhausted man with sunken eyes, greasy unwashed hair and pale sickly skin pressing his face and palms on the glass, blank dead stare",
        p2="dark room behind, faint cold light from below, grime and fingerprints on the glass, breath fog, muted desaturated colors, high iso noise",
        neg="handsome, model, studio lighting, makeup, zombie, monster, fangs, movie poster, clean skin"),
    "window_press7": dict(w=1024, h=832, seeds=[181, 182, 183], init="window_press4_142", strength=0.45,
        p="realistic candid night photo through dirty smudged window glass, a gaunt exhausted woman with sunken eyes, greasy unwashed black hair and pale sickly skin pressing her face and palms on the glass, blank dead stare",
        p2="dark room behind, faint cold light from below, grime and fingerprints on the glass, breath fog, muted desaturated colors, high iso noise",
        neg="beautiful, model, studio lighting, makeup, zombie, monster, fangs, movie poster, clean skin, nude"),
    # 유리에 붙는 사람(window_press6_172: 회색 티셔츠의 남자)과 같은 사람이 방 안쪽 깊이 서 있는 모습
    "window_lurk5": dict(w=1024, h=832, seeds=[191, 192, 193, 194],
        p="realistic photo of a pitch black room at night, a thin man in a grey t-shirt standing still far back in the dark facing the camera, arms hanging down, only his pale face faintly visible",
        p2="everything else dark, grainy high iso noise, candid photo, muted desaturated colors",
        neg="woman, lamp, street light, light bulb, lantern, window, building, city, ceiling light, monster, zombie, makeup, movie poster, portrait lighting"),
    # 4일차 출근길: 매장 위층 불 켜진 창에서 내려다보는 사람 (얇은 커튼 뒤 그림자)
    "window_watcher": dict(w=1024, h=832, seeds=[81, 82, 83, 84, 85, 86],
        p="realistic night photo of the inside of a lit apartment window filling the whole frame, warm yellow ceiling light, a thin white sheer curtain, "
          "a dark silhouette of a person standing right behind the curtain looking down, backlit, shoulders and head, face not visible, "
          "seen from below outside, high iso noise, muted colors",
        p2="person silhouette behind sheer curtain in lit window at night, backlit, candid realistic photo",
        neg="face visible, bright daylight, studio lighting, movie poster, brick wall, building exterior, multiple windows"),
    # 12-16 평가: 매장에서 다가오는 것(StoreWorld.Creeper)이 붙잡는 순간 흰 점 둘 달린 검은 실루엣뿐이었다.
    # 들이닥친 얼굴: 잿빛으로 야윈 얼굴이 코앞에서 고개를 꺾고 본다 (새카만 머리 앞에 붙인다, 가장자리는 어둠으로)
    "creeper_face": dict(w=1024, h=1024, seeds=[201, 202, 203, 204, 205, 206],
        p="extreme close-up horror photo, a gaunt grey-skinned face inches from the camera, head tilted sideways, "
          "wide unblinking eyes with tiny pupils staring straight at the camera, cracked lips slightly open, pitch black background",
        p2="face filling the frame, sunken cheeks, waxy grey skin, dim flickering light from above, realistic photograph, film grain, high iso noise",
        neg="smile, makeup, beautiful, model, glowing eyes, studio lighting, colorful, fangs, zombie makeup, mask, cartoon, hands"),
    # 위 것은 평범한 인물 사진(따뜻한 빛·회색 바탕)이 나왔다. 빛은 위에서 한 줄기, 바탕은 새카맣게, 살아 있지 않은 얼굴로
    "creeper_face2": dict(w=1024, h=1024, seeds=[211, 212, 213, 214, 215, 216, 217, 218],
        p="low key horror photo in total darkness, an emaciated corpse-like face lit only by a harsh cold light from directly above, "
          "skull visible under thin grey skin, deep black eye sockets, wide staring eyes with tiny pupils, head tilted, staring at the camera",
        p2="pitch black background, face emerging from darkness, sunken cheeks, dry cracked lips, no hair visible, realistic photograph, film grain, desaturated",
        neg="smile, makeup, beautiful, model, portrait lighting, warm light, grey background, studio backdrop, glowing eyes, colorful, fangs, mask, cartoon, hands, blood"),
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
            neg = NEG + (", " + a["neg"] if "neg" in a else "")
            if "init" in a:   # 바탕 그림의 자세를 두고 다시 그린다
                from diffusers import StableDiffusionXLImg2ImgPipeline
                i2i = StableDiffusionXLImg2ImgPipeline(**pipe.components)
                init = Image.open(os.path.join(RAW, a["init"] + ".png")).convert("RGB").resize((a["w"], a["h"]), Image.LANCZOS)
                img = i2i(prompt=a["p"], prompt_2=a["p2"], negative_prompt=neg, negative_prompt_2=neg, image=init, strength=a["strength"],
                          num_inference_steps=40, guidance_scale=6.0, generator=torch.Generator("cuda").manual_seed(seed)).images[0]
            else:
                img = pipe(prompt=a["p"], prompt_2=a["p2"], negative_prompt=neg, negative_prompt_2=neg, width=a["w"], height=a["h"],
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


# 12-10 창 그림 다시 그리기 (export_win): 고른 그림, 자를 상자(0~1, 왼·위·오른·아래), 얼굴 가운데(자른 그림 안 0~1)
WIN_PICKS = {
    # 회색 티셔츠의 평범한 남자가 두 손바닥과 얼굴을 유리에 붙였다 (예전 그림의 자세를 두고 img2img 두 번)
    "window_face": dict(src="window_press6_172", box=(0, 0, 1, 1), face=(0.48, 0.42)),
    # 방 안쪽: 따로 그린 것은 모두 어긋났다(가로등·건물 바깥·다른 사람). 같은 사람을 작고 어둡고 흐리게 줄여 방 안쪽 깊이 둔다
    "window_lurk": dict(src="@face", scale=0.34, at=(0.5, 0.47), gain=0.8, blur=1.2),
    "window_watcher": dict(src="window_watcher2_112", box=(0.1, 0.0, 0.9, 0.8)),   # 커튼 앞에 선 사람, 머리부터 허리까지
}


def tone(img, sat=0.75, gamma=1.0, gain=1.0, tint=(1.0, 1.0, 1.0)):
    # 색을 줄이고(밤 유리 너머) 어둡게. tint: 곱할 색 (불 켜진 창은 다른 창들의 주황빛에 맞춘다)
    a = np.asarray(img.convert("RGB")).astype(np.float32) / 255.0
    l = (a[..., 0] * 0.3 + a[..., 1] * 0.59 + a[..., 2] * 0.11)[..., None]
    a = l + (a - l) * sat
    a = np.clip(a * gain * np.array(tint, np.float32), 0, 1) ** gamma
    return Image.fromarray((a * 255).astype(np.uint8))


def cropf(img, box):
    W, H = img.size
    return img.crop((int(box[0] * W), int(box[1] * H), int(box[2] * W), int(box[3] * H)))


def export_win():
    os.makedirs(OUT, exist_ok=True)
    def src(k):
        return cropf(Image.open(os.path.join(RAW, WIN_PICKS[k]["src"] + ".png")).convert("RGB"), WIN_PICKS[k]["box"]).resize((1024, 832), Image.LANCZOS)
    # 유리에 붙은 사람: 얼굴·손 둘레를 남기고 둥글게 어둠으로 (StoreWorld.OutsideFear 가 줄여 보일 때 바깥은 검게 이어진다: Clamp).
    # 네모난 가장자리가 보이지 않게 타원으로 부드럽게.
    f = np.asarray(tone(src("window_face"), 0.7, 1.1, 0.95)).astype(np.float32) / 255.0
    h, w = f.shape[:2]
    fx, fy = WIN_PICKS["window_face"]["face"]
    yy, xx = np.mgrid[0:h, 0:w]
    r = np.sqrt(((xx - fx * w) / (0.47 * w)) ** 2 + ((yy - (fy + 0.08) * h) / (0.52 * h)) ** 2)
    m = np.clip(1.25 - r, 0, 1) ** 1.3
    face = Image.fromarray((f * m[..., None] * 255).astype(np.uint8))
    face.save(os.path.join(OUT, "window_face.png"))
    print("window_face face at", (fx, 1 - fy), "(Unity UV, 아래가 0)")
    # 방 안쪽
    lk = WIN_PICKS["window_lurk"]
    if lk["src"] == "@face":
        small = tone(face, 0.6, 1.1, lk["gain"]).filter(ImageFilter.GaussianBlur(lk["blur"]))
        sw, sh = int(w * lk["scale"]), int(h * lk["scale"])
        small = small.resize((sw, sh), Image.LANCZOS)
        canvas = Image.new("RGB", (w, h), (0, 0, 0))
        canvas.paste(small, (int(lk["at"][0] * w - sw / 2), int(lk["at"][1] * h - sh / 2)))
        c = np.asarray(canvas).astype(np.float32) / 255.0
        rng = np.random.default_rng(7)
        c = np.clip(c + rng.normal(0, 0.012, c.shape[:2])[..., None] + 0.012, 0, 1)   # 어두운 방의 알갱이
        Image.fromarray((c * 255).astype(np.uint8)).save(os.path.join(OUT, "window_lurk.png"))
    else:
        vignette(tone(src("window_lurk"), 0.7, 1.15, 0.9), 0.08, 1.2).save(os.path.join(OUT, "window_lurk.png"))
    # 불 켜진 창의 사람: 창 크기 그대로 (불빛이 창틀까지 닿는다)
    tone(src("window_watcher"), 0.9, 1.0, 1.0, (1.0, 0.86, 0.66)).save(os.path.join(OUT, "window_watcher.png"))


# 12-16 다가오는 것의 들이닥친 얼굴 (StoreWorld.Catch.cs, 0.3m 카드): 얼굴 둘레만 남기고 가장자리는 투명하게 (새카만 머리 위에 얹는다).
# 잿빛으로 색을 빼고, 눈두덩은 더 깊게.
CREEPER_PICK = dict(src="creeper_face2_211", center=(0.49, 0.46), size=0.78, face=(0.27, 0.36))


def export_creeper():
    c = CREEPER_PICK
    im = Image.open(os.path.join(RAW, c["src"] + ".png")).convert("RGB")
    W, H = im.size
    s = c["size"] * W
    box = (int(c["center"][0] * W - s / 2), int(c["center"][1] * H - s / 2), int(c["center"][0] * W + s / 2), int(c["center"][1] * H + s / 2))
    a = np.asarray(im.crop(box).resize((512, 512), Image.LANCZOS)).astype(np.float32) / 255.0
    l = a[..., 0] * 0.3 + a[..., 1] * 0.59 + a[..., 2] * 0.11
    a = a * 0.35 + l[..., None] * np.array([0.92, 0.95, 0.9]) * 0.65   # 잿빛
    # 그림이 어둡다 (불빛 없는 Sprites/Default 라 톤매핑 뒤 새카만 머리와 구분이 안 됐다): 밝은 쪽을 0.95 로 끌어올리고 중간도 조금 밝게
    a = np.clip(a / max(1e-3, np.percentile(a, 99.5)) * 0.95, 0, 1) ** 0.8
    h, w = l.shape
    yy, xx = np.mgrid[0:h, 0:w]
    r = np.sqrt(((xx - 0.5 * w) / (c["face"][0] * w)) ** 2 + ((yy - 0.5 * h) / (c["face"][1] * h)) ** 2)
    alpha = np.clip((1.25 - r) / 0.45, 0, 1) ** 1.5
    out = Image.fromarray((np.dstack([a, alpha]) * 255).astype(np.uint8), "RGBA")
    out.save(os.path.join(OUT, "creeper_face.png"))
    print("exported creeper_face")


if __name__ == "__main__":
    cmd = sys.argv[1] if len(sys.argv) > 1 else "gen"
    if cmd == "gen":
        gen(sys.argv[2:] or list(ART))
    elif cmd == "export_win":
        export_win()
    elif cmd == "export_creeper":
        export_creeper()
    else:
        export()
