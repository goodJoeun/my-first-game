# 손님별 전신 사진을 RealVisXL 로 만든다 (3D 모델의 재료). 인물 설명은 신분증 사진과 같은 faces.json.
# 사용: python gen_body.py [얼굴ID ...] [--seeds 1,2] [--out body]
import argparse, json, os, time
import torch
from diffusers import StableDiffusionXLPipeline, StableDiffusionXLImg2ImgPipeline, DPMSolverMultistepScheduler
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
# 3D 로 옮기기 좋은 자세: 정면, 팔을 몸에서 조금 떼고 발을 조금 벌린다. 손에 든 물건·가방은 몸과 붙어 버린다.
# 인물 설명이 길어 77 토큰 뒤가 잘리므로 전신·자세를 맨 앞에 둔다.
STYLE1 = "head to toe full body photo, standing straight facing the camera, arms down at the sides, shoes visible, white background"
STYLE2 = "full length studio photo of a person standing, entire body in frame, plain white background, photorealistic"
NEG = ("close-up, portrait, half body, upper body, cropped, cut off feet, out of frame, sitting, crossed arms, hands in pockets, holding, bag, backpack, "
       "phone, walking, side view, turned away, hat, cap, umbrella, grey background, mole, scar")
NEG2 = ("cartoon, anime, illustration, painting, 3d render, cgi, doll, deformed, extra limbs, bad hands, blurry, lowres, "
        "floor shadow, text, watermark, multiple people")

ap = argparse.ArgumentParser()
ap.add_argument("ids", nargs="*")
ap.add_argument("--seeds", default="1")
ap.add_argument("--steps", type=int, default=30)
ap.add_argument("--out", default=os.path.join(HERE, "body"))
# 자세 틀(회색 마네킹, body_template.png)에서 시작해 구도·자세를 모두 같게 한다 (리깅을 자동으로 하려면 필요)
ap.add_argument("--strength", type=float, default=0.82)
a = ap.parse_args()

faces = json.load(open(os.path.join(HERE, "faces.json"), encoding="utf-8"))
ids = a.ids or [k for k in faces if not k.endswith("_long")]   # _long 은 신분증 옛 사진 전용
seeds = [int(s) for s in a.seeds.split(",")]
os.makedirs(a.out, exist_ok=True)

pipe = StableDiffusionXLPipeline.from_pretrained(os.path.join(HERE, "RealVisXL"), dtype=torch.float16, variant="fp16", use_safetensors=True)
pipe.scheduler = DPMSolverMultistepScheduler.from_config(pipe.scheduler.config, use_karras_sigmas=True)
pipe.enable_model_cpu_offload()
pipe.vae.enable_tiling()
pipe = StableDiffusionXLImg2ImgPipeline(**pipe.components)
template = Image.open(os.path.join(HERE, "body_template.png")).convert("RGB")

for fid in ids:
    subject = faces[fid].replace(", close-up", "").replace(", indoor studio", "")
    neg2 = NEG2 if "eyeglasses" in subject else NEG2 + ", glasses, sunglasses"
    for seed in seeds:
        path = os.path.join(a.out, f"{fid}_{seed}.png")
        if os.path.exists(path): continue
        t = time.time()
        img = pipe(prompt=f"{STYLE1}, {subject}", prompt_2=f"{STYLE2}, {subject}",
                   negative_prompt=NEG, negative_prompt_2=neg2, image=template, strength=a.strength,
                   num_inference_steps=a.steps, guidance_scale=5.0,
                   generator=torch.Generator("cuda").manual_seed(seed)).images[0]
        img.save(path)
        print(f"{fid} seed {seed}: {time.time() - t:.1f}s", flush=True)
