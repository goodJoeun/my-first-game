# 어깨·등 위쪽 옷의 얼룩 (색만): neck front 는 앞 깃만 보므로 어깨와 뒷깃에 남은 희끗한·거뭇한 조각을
# 그 아래 옷에서 메시를 따라 올라온 빛깔로 바꾼다. maps.py 앞. 여러 번 돌려도 된다.
#   python yoke.py <Characters 폴더> [id ...]
import sys, os, numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import npr
from PIL import Image
from scipy.ndimage import gaussian_filter, distance_transform_edt
from reshape import Model, sm, smooth

IDS = ["f_26", "f_37", "haeun", "f_20"]
LUM = np.array([.299, .587, .114])


def clean(D, fid, hi=1.16, lo=.80, ch=.05):
    M = Model(f"{D}/{fid}.bytes"); c = M.c; P = M.P; sp = c.spots; k = P[:, 1].max() / 1.74; chin = np.array(sp["mole_chin"]); cz = M.J["Neck"][2]
    path = f"{D}/{fid}_tex.jpg"; tex = np.asarray(Image.open(path).convert("RGB")).astype(np.float32) / 255; H, W = tex.shape[:2]
    msk = np.asarray(Image.open(f"{D}/{fid}_msk.jpg").convert("RGB").resize((W, H)))[..., 0] / 255.; cloth = msk < .25
    d = (chin[1] - P[:, 1]) / k; x = (P[:, 0] - chin[0]) / k; front = sm(P[:, 2] - cz, .0, .03 * k) * (1 - sm(np.abs(x), .09, .13))
    px = np.clip((c.UV[:, 0] * W).astype(int), 0, W - 1); py = np.clip(((1 - c.UV[:, 1]) * H).astype(int), 0, H - 1)
    bl = gaussian_filter(tex * cloth[..., None], (3, 3, 0)) / (gaussian_filter(cloth.astype(np.float32), 3)[..., None] + 1e-3); cnt = np.bincount(M.inv, minlength=len(P)).astype(float)
    vc = np.stack([np.bincount(M.inv, bl[py, px][:, i], len(P)) for i in range(3)], 1) / cnt[:, None]; vcl = np.bincount(M.inv, cloth[py, px].astype(float), len(P)) / cnt
    g = vcl * sm(d, .15, .19) * (1 - sm(d, .34, .40)); full = np.ones(len(P)); num = vc * g[:, None]; den = g.copy()                # 바탕: 어깨 아래 몸통·위팔
    for _ in range(80): num = smooth(M.F, num, 1, full); den = smooth(M.F, den, 1, full); num = np.where(g[:, None] > .5, vc * g[:, None], num); den = np.where(g > .5, g, den)
    fv = num / (den[:, None] + 1e-6); zone = sm(d, .015, .04) * (1 - sm(d, .15, .19)) * (1 - front) * (M.hair < .3) * (den > 1e-3)
    A = np.hstack([zone[:, None], fv])[M.inv]
    o = npr.raster(np.stack([c.UV[:, 0] * W, (1 - c.UV[:, 1]) * H], 1), np.zeros(len(c.P)), c.F, A, W, H); ok = ~np.isnan(o[..., 0]); o = np.nan_to_num(o); zn = o[..., 0]; field = o[..., 1:4]
    lum = tex @ LUM; fl = field @ LUM + 1e-3; r = lum / fl; chroma = lambda a: a / (a.sum(-1, keepdims=True) + 1e-3); dc = np.abs(chroma(tex) - chroma(field)).sum(-1)
    bad = np.maximum(np.maximum(sm(r, hi, hi + .15), 1 - sm(r, lo - .15, lo)), sm(dc, ch, ch * 1.8)); bad = gaussian_filter(bad * zn * cloth * ok, 1.5)
    w = np.clip(bad * 1.6, 0, 1) * ok * cloth; fine = np.clip(tex - gaussian_filter(tex, (4, 4, 0)), -.04, .04)
    out = tex + (field + fine - tex) * w[..., None]
    dd, (iy, ix) = distance_transform_edt(~ok, return_indices=True); pad = (~ok) & (dd < 6); out[pad] = out[iy[pad], ix[pad]]
    Image.fromarray((np.clip(out, 0, 1) * 255 + .5).astype(np.uint8)).save(path, quality=95, subsampling=0); print("%-7s yoke cleaned: %d px" % (fid, (w > .5).sum()))


if __name__ == "__main__":
    D = sys.argv[1]
    for f in sys.argv[2:] or IDS: clean(D, f)
