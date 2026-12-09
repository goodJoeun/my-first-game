# 눈꺼풀 지도만 다시 굽는다 ({id}_msk.jpg 의 B). maps.py 와 같은 식이고 훨씬 빠르다.   python lidmask.py <Characters> [id ...]
#   B: 눈이 아니면 0, 눈 위쪽 가장자리 0.3 ~ 아래 눈꺼풀 1.  (2026-12-10 에 위아래를 뒤집었다: 전에는 아래 0.3 ~ 위 1 이라,
#   지도가 흐려지는 위쪽 테두리에서 값이 1 → 0 으로 떨어지며 속눈썹 값(0.3 언저리)을 지나 눈 둘레에 검은 테가 생겼다.)
import sys, os, glob
import numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import npr
from maps import Chr, lid_value

D = sys.argv[1]; only = sys.argv[2:]
for f in sorted(only or [os.path.basename(x)[:-6] for x in glob.glob(D + "/*.bytes")]):
    c = Chr(f"{D}/{f}.bytes"); path = f"{D}/{f}_msk.jpg"; old = np.asarray(Image.open(path).convert("RGB")).copy(); h, w = old.shape[:2]; W, H = w * 2, h * 2
    XY = np.stack([c.UV[:, 0] * W, (1 - c.UV[:, 1]) * H], 1)
    o = npr.raster(XY, np.zeros(len(c.UV)), c.F, np.hstack([c.P, c.N]), W, H); ok = ~np.isnan(o[..., 0]); q = o[ok]
    lid = np.zeros((H, W), np.float32); lid[ok] = lid_value(c, q[:, :3], q[:, 3:6])
    old[..., 2] = np.asarray(Image.fromarray((np.clip(lid, 0, 1) * 255 + .5).astype(np.uint8)).resize((w, h), Image.BOX))
    Image.fromarray(old).save(path, quality=92, subsampling=0); print(f, int((lid > 0).sum()), flush=True)
