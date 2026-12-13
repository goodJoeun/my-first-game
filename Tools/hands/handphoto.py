# 손을 정면에서 고르게 비춰 그린 그림에 사진 같은 살결을 입힌다 (RealVisXL img2img). 결과는 handmix.py 가 다시 손에 입힌다.
import sys, os, numpy as np, torch
from PIL import Image
import handshape as hs, handview as hv
OUT = "D:/sdgen/hand/"
# 이름: (눈 쪽, 가운데, 위, 높이 mm, 설명)
FAR = 6000.0
SHOTS = {
    "back": ((8, 78, FAR), (8, 78, 0), (0, 1, 0), 226.0),
    "palm": ((8, 78, -FAR), (8, 78, 0), (0, 1, 0), 226.0),
    "thumb": ((FAR, 78, 0), (0, 78, 0), (0, 1, 0), 226.0),
    "ulnar": ((-FAR, 78, 0), (0, 78, 0), (0, 1, 0), 226.0),
    "armback": ((0, -108, FAR), (0, -108, 0), (0, 1, 0), 226.0),
    "armpalm": ((0, -108, -FAR), (0, -108, 0), (0, 1, 0), 226.0),
}
FLAT = [((0.0, .15, 1.0), (1, 1, 1), 1.75), ((-.7, .5, .6), (1, 1, 1), .55), ((.7, .5, .6), (1, 1, 1), .55)]
P = {
    "back": "macro photograph of the back of a young korean man's left hand, fingers spread, real human skin, visible pores and fine skin lines, natural wrinkled knuckles, faint veins and tendons, short clean natural fingernails with cuticles",
    "palm": "macro photograph of the palm of a young korean man's hand, fingers spread, real human skin, natural palm creases, fingerprint ridges, slightly pink mottled palm, finger joint creases",
    "thumb": "macro photograph of a young korean man's hand seen from the thumb side, real human skin, visible pores, natural thumbnail with cuticle, skin folds",
    "ulnar": "macro photograph of a young korean man's hand seen from the little finger side, real human skin, visible pores, skin folds",
    "armback": "macro photograph of the forearm and wrist of a young korean man, smooth healthy young human skin, tiny pores, faint veins, even skin tone, few freckles",
    "armpalm": "macro photograph of the inner forearm of a young korean man, pale smooth real human skin, visible pores, faint blue veins under the skin",
}
TAIL = ", soft even diffuse light, dermatology reference photo, sharp focus, 100mm macro lens, plain dark gray background, raw photo"
NEG = "painting, cgi, 3d render, plastic, doll, mannequin, wax, smooth airbrushed skin, nail polish, ring, jewelry, tattoo, extra fingers, missing fingers, fused fingers, harsh shadow, glossy, wet, blood, wound, text"

def view(name, M, maps, size=1024):
    e, a, u, hmm = SHOTS[name]; fov = np.degrees(2 * np.arctan(hmm / 2 / FAR))
    return hv.render(M["v"], M["f"], M["n"], np.array(e, float), a, u, fov=fov, W=size, H=size, ss=2, uv=M["uv"], tan=M["t"], base=maps[0], nrm=maps[1], msk=maps[2], lights=FLAT)

def load():
    M = dict(np.load(OUT + "mesh.npz")); return M, [np.asarray(Image.open(OUT + t + ".png").convert("RGB"), float) / 255 for t in ("tex", "nrm", "msk")]

if __name__ == "__main__":
    names = sys.argv[1].split(","); st = [float(x) for x in sys.argv[2].split(",")]; seeds = [int(x) for x in sys.argv[3].split(",")]
    M, maps = load(); ims = {n: view(n, M, maps) for n in names}
    for n, im in ims.items(): im.save(OUT + f"in_{n}.png")
    from diffusers import StableDiffusionXLImg2ImgPipeline, DPMSolverMultistepScheduler
    pipe = StableDiffusionXLImg2ImgPipeline.from_pretrained("D:/sdgen/RealVisXL", dtype=torch.float16, variant="fp16", use_safetensors=True)
    pipe.scheduler = DPMSolverMultistepScheduler.from_config(pipe.scheduler.config, use_karras_sigmas=True); pipe.enable_model_cpu_offload(); pipe.vae.enable_tiling(); pipe.set_progress_bar_config(disable=True)
    for n in names:
        for s in st:
            for sd in seeds:
                o = pipe(prompt=P[n] + TAIL, negative_prompt=NEG, image=ims[n], strength=s, guidance_scale=5.0, num_inference_steps=40, generator=torch.Generator("cpu").manual_seed(sd)).images[0]; o.save(OUT + f"ph_{n}_{int(s * 100)}_{sd}.png"); print(n, s, sd, flush=True)
