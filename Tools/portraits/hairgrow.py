# 긴 머리의 머리카락 표시(HAIR 덮개)를 늘어진 끝까지 넓힌다. 덮개가 정수리 쪽에만 있어서
# 게임에서 위쪽만 잔머리 층이 붙고 아래는 매끈한 회색 판으로 끊겨 보였다. maps.py 앞. 여러 번 돌려도 된다.
#   python hairgrow.py <Characters 폴더> [id ...]
import sys, os, struct, numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
from PIL import Image
from reshape import Model, sm, smooth

LONG = ["f_05", "f_07", "f_27", "f_31", "f_39", "f_43"]
LUM = np.array([.299, .587, .114])


def grow(D, fid, tol=.16, low=.30, val=.62):
    M = Model(f"{D}/{fid}.bytes"); c = M.c; P = M.P; sp = c.spots; k = P[:, 1].max() / 1.74
    tex = np.asarray(Image.open(f"{D}/{fid}_tex.jpg").convert("RGB")).astype(np.float32) / 255; H, W = tex.shape[:2]
    from scipy.ndimage import gaussian_filter
    bl = gaussian_filter(tex, (2, 2, 0)); px = np.clip((c.UV[:, 0] * W).astype(int), 0, W - 1); py = np.clip(((1 - c.UV[:, 1]) * H).astype(int), 0, H - 1)
    cnt = np.bincount(M.inv, minlength=len(P)).astype(float); vc = np.stack([np.bincount(M.inv, bl[py, px][:, i], len(P)) for i in range(3)], 1) / cnt[:, None]
    hc = np.median(vc[M.hair > .7], 0); ch = np.array(sp["mole_chin"]); ey = (np.array(sp["eye_left"]) + np.array(sp["eye_right"])) / 2
    like = (np.abs(vc - hc).sum(1) < tol) & (P[:, 1] > ch[1] - low * k)                 # 머리카락 빛깔이고 턱 밑 30cm 안
    like &= ~((P[:, 2] > ey[2] - .03 * k) & (np.abs(P[:, 0] - ey[0]) < .05 * k) & (P[:, 1] < ey[1] + .04 * k))   # 얼굴 앞면(눈썹·눈)은 뺀다
    arm = M.weight(lambda n: "Arm" in n or "Hand" in n); like &= arm < .5
    # 원래 덮개에서 이어진 곳만 (검은 옷으로 번지지 않게 한 겹씩 퍼뜨린다)
    on = M.hair > .5; E = np.concatenate([M.F[:, [0, 1]], M.F[:, [1, 2]], M.F[:, [2, 0]]])
    for _ in range(400):
        nb = np.zeros(len(P), bool); nb[E[on[E[:, 0]], 1]] = True; nb[E[on[E[:, 1]], 0]] = True; new = nb & like & ~on
        if not new.any(): break
        on |= new
    add = on & (M.hair <= .5); h = np.maximum(M.hair, smooth(M.F, np.where(on, np.maximum(M.hair, val), M.hair), 2, np.full(len(P), .5)) * on)
    raw = bytearray(open(M.path, "rb").read()); nv, nt, nb_, ns = struct.unpack_from("<iiii", raw, 4); o = 20 + nv * 52 + nt * 12
    for _ in range(nb_): o += 1 + raw[o] + 16
    for _ in range(ns): o += 1 + raw[o] + 12
    assert raw[o:o + 4] == b"HAIR"; raw[o + 16:o + 16 + nv] = np.clip(h[M.inv] * 255 + .5, 0, 255).astype(np.uint8).tobytes(); open(M.path, "wb").write(bytes(raw))
    print("%-7s hair cover %d -> %d verts (+%d)" % (fid, (M.hair > .5).sum(), (h > .5).sum(), add.sum()))


if __name__ == "__main__":
    D = sys.argv[1]
    for f in sys.argv[2:] or LONG: grow(D, f, **({"tol": .26} if f == "f_27" else {}))   # f_27 은 밝은 갈색 결이 섞여 있다
