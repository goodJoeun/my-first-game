# 목·어깨를 가까이서 그려 본다 (앞·3/4·옆·뒤). 사용: python neck_view.py <Characters 폴더> 출력.jpg id ...   (한 줄에 두 명)
import sys, os, numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import npr
from chr_io import Chr
from PIL import Image, ImageDraw


def wview(V, F, yaw, center, span, W, H, N, uv, tex, L=(0., .8, .6), amb=.3, ss=2):
    """npr.view 와 같지만 빛이 세계에 고정된다(천장 등처럼 위·앞). npr.view 는 빛이 카메라를 따라와 옆에서 보아도 정면에서 비춰
    옆얼굴에 그늘이 안 지고 평면처럼 보였다 (12-16)"""
    W *= ss; H *= ss; c, s = np.cos(np.radians(yaw)), np.sin(np.radians(yaw)); P = V - np.array(center); X = P[:, 0] * c - P[:, 2] * s; Z = P[:, 0] * s + P[:, 2] * c
    k = H / span; XY = np.stack([W / 2 - X * k, H / 2 - P[:, 1] * k], 1); L = np.array(L) / np.linalg.norm(L)
    sh = amb + (1 - amb) * np.clip(N @ L, 0, 1)
    o = npr.raster(XY, Z, F, np.hstack([uv, sh[:, None]]), W, H); m = ~np.isnan(o[..., 0]); im = np.full((H, W, 3), .82)
    th, tw = tex.shape[:2]; im[m] = tex[np.clip(((1 - o[m][:, 1]) * th).astype(int), 0, th - 1), np.clip((o[m][:, 0] * tw).astype(int), 0, tw - 1)] * o[m][:, 2:3]
    im = np.clip(im, 0, 1).reshape(H // ss, ss, W // ss, ss, 3).mean((1, 3)); return (im * 255).astype(np.uint8)


def cell(D, f, yaws=(0, 40, 90, 180), w=250, h=250):
    c = Chr(f"{D}/{f}.bytes"); tex = np.array(Image.open(f"{D}/{f}_tex.jpg").convert("RGB")) / 255.; J = {n: p for n, _, p in c.bones}
    cen = (J["Neck"][0], c.spots["mole_chin"][1] - .07, J["Neck"][2])
    im = Image.fromarray(np.concatenate([wview(c.P, c.F, y, cen, .52, w, h, c.N, c.UV, tex) for y in yaws], 1)); ImageDraw.Draw(im).text((4, 2), f, fill=(220, 0, 0)); return np.asarray(im)


if __name__ == "__main__":
    D, dst, ids = sys.argv[1], sys.argv[2], sys.argv[3:]; cs = [cell(D, f) for f in ids]
    if len(cs) % 2: cs.append(np.full_like(cs[0], 200))
    Image.fromarray(np.concatenate([np.concatenate(cs[i:i + 2], 1) for i in range(0, len(cs), 2)], 0)).save(dst, quality=90)
