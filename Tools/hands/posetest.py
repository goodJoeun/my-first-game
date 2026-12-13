# 살갗을 입힌 채 여러 자세로 굽혀 본다: python posetest.py 나갈그림 [굽힘,굽힘,...]
import sys, numpy as np, handrig as hr, handview as hv
from PIL import Image
def load():
    M = dict(np.load("D:/sdgen/hand/mix_mesh.npz")); s = np.load("D:/sdgen/hand/shape.npz"); o, w = hr.weights(s["v"], s["f"]); M["o"], M["w"] = o[M["vm"]], w[M["vm"]]
    return M, {k: np.asarray(Image.open(f"D:/sdgen/hand/mix_{t}.png").convert("RGB"), float) / 255 for k, t in (("base", "tex"), ("nrm", "nrm"), ("msk", "msk"))}
def show(out, poses, views=("등", "1인칭", "엄지 쪽", "바닥"), S=480):
    M, L = load(); O = Image.new("RGB", (S * len(views), S * len(poses)))
    for j, T in enumerate(poses):
        p, q = hr.skin(M["v"], M["n"], M["o"], M["w"], T); R = np.einsum("ij,ijkl->ikl", M["w"], T[M["o"]][:, :, :3, :3]); t = np.concatenate([hv.unit(np.einsum("ikl,il->ik", R, M["t"][:, :3])), M["t"][:, 3:]], 1)
        for i, a in enumerate(views): O.paste(hv.render(p, M["f"], q, np.array(hv.VIEWS[a][0], float), hv.VIEWS[a][1], hv.VIEWS[a][2], W=S, H=S, uv=M["uv"], tan=t, **L), (i * S, j * S))
    O.save(out, quality=92)
if __name__ == "__main__": show(sys.argv[1], [hr.curl_pose(float(c)) for c in sys.argv[2].split(",")])
