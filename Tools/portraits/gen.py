# 손님 얼굴(appearance.face)별 신분증 사진을 RealVisXL 로 만든다.
# 사용: python gen.py [얼굴ID ...] [--seeds 1,2] [--steps 30]
import argparse, json, os, sys, time
import torch
from diffusers import StableDiffusionXLPipeline, DPMSolverMultistepScheduler

HERE = os.path.dirname(os.path.abspath(__file__))
# CLIP 은 77 토큰까지만 읽는다. SDXL 의 두 텍스트 인코더에 인물(prompt)과 공통 형식(prompt_2)을 나눠 준다.
# 인물 설명이 30~40 토큰이라 형식 설명은 짧게. 배경색을 적으면 옷 색에 번진다.
STYLE1 = "passport photo, head and shoulders, front view, looking at the camera, neutral expression, soft studio lighting"
STYLE2 = "official ID photo, plain white backdrop, photorealistic, clear skin, sharp focus, DSLR"
# 점·흉터는 게임이 그려 넣는 판별 단서라 사진에 있으면 안 된다 (맨 앞에 둔다)
NEG = ("mole, moles, beauty mark, freckles, birthmark, scar, acne, blemish, spots on skin, mugshot, police, harsh shadow, "
       "grey background, cropped head, smile, teeth, tilted head, looking away, text, watermark")
NEG2 = ("cartoon, anime, illustration, painting, 3d render, cgi, doll, plastic skin, deformed, asymmetric eyes, "
        "blurry, lowres, jpeg artifacts, hat, cap, earrings, necklace, hands")

ap = argparse.ArgumentParser()
ap.add_argument("ids", nargs="*")
ap.add_argument("--seeds", default="1")
ap.add_argument("--steps", type=int, default=30)
ap.add_argument("--out", default=os.path.join(HERE, "out"))
a = ap.parse_args()

faces = json.load(open(os.path.join(HERE, "faces.json"), encoding="utf-8"))
ids = a.ids or list(faces)
seeds = [int(s) for s in a.seeds.split(",")]
os.makedirs(a.out, exist_ok=True)

pipe = StableDiffusionXLPipeline.from_pretrained(os.path.join(HERE, "RealVisXL"), dtype=torch.float16, variant="fp16", use_safetensors=True)
pipe.scheduler = DPMSolverMultistepScheduler.from_config(pipe.scheduler.config, use_karras_sigmas=True)
pipe.enable_model_cpu_offload()
pipe.vae.enable_tiling()

for fid in ids:
    subject = faces[fid]
    neg2 = NEG2 if "eyeglasses" in subject else NEG2 + ", glasses, eyeglasses, sunglasses"
    for seed in seeds:
        path = os.path.join(a.out, f"{fid}_{seed}.png")
        if os.path.exists(path): continue
        t = time.time()
        img = pipe(prompt=f"{subject}, {STYLE1}", prompt_2=f"{subject}, {STYLE2}",
                   negative_prompt=NEG, negative_prompt_2=neg2, width=896, height=1120,
                   num_inference_steps=a.steps, guidance_scale=5.0,
                   generator=torch.Generator("cuda").manual_seed(seed)).images[0]
        img.save(path)
        print(f"{fid} seed {seed}: {time.time() - t:.1f}s", flush=True)
