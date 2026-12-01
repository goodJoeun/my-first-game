# 새 손님 미리 보기: python prev.py D:/sdgen/trial 출력.jpg id ...   (머리 앞·3/4·옆, 전신 앞·옆·뒤, 가중치)
import sys
import numpy as np
from PIL import Image
argv = sys.argv; sys.argv = ["x", argv[1], "x"]
exec(open("D:/sdgen/preview3d.py", encoding="utf-8").read().split("rows = []")[0])
rows = []
for fid in argv[3:]:
    V, N, UV, BI, BW, I, bones, spots, tex = load(fid); H = V[:, 1].max(); w = (PAL[BI] * BW[..., None]).sum(1)
    Vz = (V - [V[V[:, 1] > H * .9, 0].mean(), H * .905, 0]) * 4.6 + [0, .92, 0]
    row = [render(Vz, N, UV, I, tex, y, W=300, Hh=400) for y in (0, 40, 90, 180)] + [render(V, N, UV, I, tex, y, W=260, Hh=400) for y in (0, 40, 180)] + [render(V, N, UV, I, tex, 0, W=260, Hh=400, weights=w)]
    rows.append(np.concatenate(row, 1))
Image.fromarray((np.clip(np.concatenate(rows, 0), 0, 1) * 255).astype(np.uint8)).save(argv[2], quality=88)
