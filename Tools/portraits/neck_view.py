# 목·어깨를 가까이서 그려 본다 (앞·3/4·옆·뒤). 사용: python neck_view.py <Characters 폴더> 출력.jpg id ...   (한 줄에 두 명)
import sys, os, numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import npr
from chr_io import Chr
from PIL import Image, ImageDraw


def cell(D, f, yaws=(0, 40, 90, 180), w=250, h=250):
    c = Chr(f"{D}/{f}.bytes"); tex = np.array(Image.open(f"{D}/{f}_tex.jpg").convert("RGB")) / 255.; J = {n: p for n, _, p in c.bones}
    cen = (J["Neck"][0], c.spots["mole_chin"][1] - .07, J["Neck"][2])
    im = Image.fromarray(np.concatenate([npr.view(c.P, c.F, None, y, cen, .52, w, h, c.N, c.UV, tex) for y in yaws], 1)); ImageDraw.Draw(im).text((4, 2), f, fill=(220, 0, 0)); return np.asarray(im)


if __name__ == "__main__":
    D, dst, ids = sys.argv[1], sys.argv[2], sys.argv[3:]; cs = [cell(D, f) for f in ids]
    if len(cs) % 2: cs.append(np.full_like(cs[0], 200))
    Image.fromarray(np.concatenate([np.concatenate(cs[i:i + 2], 1) for i in range(0, len(cs), 2)], 0)).save(dst, quality=90)
