# 옆얼굴 피부 다시 칠하기 (색만): 정면 사진을 옆까지 늘여 붙여 얼룩지고 밋밋한 관자놀이~귀~턱선~옆목.
# 얼룩은 뺨에서 이어지는 고른 살빛으로 바꾸고, 메시의 오목한 곳(귀 안·귀 뒤·턱 밑)에 그늘을 구워 넣는다.
# relief.py·touch side 다음, maps.py 앞. 한 번만.   python sideskin.py <Characters 폴더> [id ...]
import sys, os, numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import npr
from PIL import Image
from scipy.ndimage import gaussian_filter, distance_transform_edt
from reshape import Model, sm, smooth

LUM = np.array([.299, .587, .114])
# 건드리면 나빠지는 손님: 짧게 깎은 머리(살로 칠해진다), 주름 많은 노인(주름이 조각난다), 모자, 밝게 물들인 머리, 안경다리·짙은 그늘
SKIP = {"f_27", "f_30", "f_36", "f_44"}   # 긴 물들인 머리, 살빛이 얼굴과 달라지는 노인, 모자
# 따로 맞춘 손님. top: 눈 위 이 높이(m)까지만 (짧게 깎은 머리·물들인 머리가 살로 칠해지지 않게), keep·clip: 잔결을 남기는 정도 (주름),
# lo: 이보다 어두운 살은 그늘로 보고 둔다 (낮추면 짙은 그늘도 살빛으로)
OPT = {"f_29": dict(top=-.005), "f_40": dict(top=-.005), "f_17": dict(top=-.01),
       "f_24": dict(keep=1., clip=.14, top=.0),
       "f_25": dict(lo=.08), "f_20": dict(lo=.08, top=-.02), "f_38": dict(keep=1., clip=.2, top=.0, lo=.04, ctol=2.2)}


def mblur(a, m, s):
    if a.ndim == 3: return gaussian_filter(a * m[..., None], (s, s, 0)) / (gaussian_filter(m, s)[..., None] + 1e-4)
    return gaussian_filter(a * m, s) / (gaussian_filter(m, s) + 1e-4)


def paint(D, fid, keep=.45, cav=.9, under=.16, top=.05, clip=.05, lo=.18, ctol=1.):
    M = Model(f"{D}/{fid}.bytes"); c = M.c; P = M.P; sp = c.spots; k = P[:, 1].max() / 1.74
    path = f"{D}/{fid}_tex.jpg"; tex = np.asarray(Image.open(path).convert("RGB")).astype(np.float32) / 255; H, W = tex.shape[:2]
    ey = (np.array(sp["eye_left"]) + np.array(sp["eye_right"])) / 2; ch = np.array(sp["mole_chin"])
    N = npr.normals(P, M.F); N = N if (N * c.N[M.first]).sum(1).mean() > 0 else -N
    head = M.weight(lambda n: n in ("Head", "Neck")); ang = np.degrees(np.arctan2(np.abs(N[:, 0]), N[:, 2]))        # 0 = 정면, 90 = 옆, 180 = 뒤
    y = (P[:, 1] - ey[1]) / k; zone = sm(head, .3, .7) * sm(y, (ch[1] - ey[1]) / k - .09, (ch[1] - ey[1]) / k - .05) * (1 - sm(y, top, top + .03)) * (M.hair < .35)
    base = smooth(M.F, P, 8, np.full(len(P), .6)); cv = ((base - P) * N).sum(1) / k; cv = smooth(M.F, cv, 1, np.full(len(P), .5))    # 오목 +, 볼록 -
    # 살빛은 UV 조각 경계를 넘지 못하므로 텍스처가 아니라 메시 위에서 퍼뜨린다
    lum = tex @ LUM; chroma = lambda a: a / (a.sum(-1, keepdims=True) + 1e-3)
    px = np.clip((c.UV[:, 0] * W).astype(int), 0, W - 1); py = np.clip(((1 - c.UV[:, 1]) * H).astype(int), 0, H - 1)
    sidev = sm(ang, 38, 62) * zone; f0 = (zone[M.inv] > .5) & (sidev[M.inv] < .2); l0 = lum[py, px]; f0 &= l0 > np.percentile(l0[f0], 25); sk = np.median(tex[py, px][f0], 0); skl = sk @ LUM
    dc = np.abs(chroma(tex) - chroma(sk)).sum(-1); skinpx = sm(lum / skl, lo, lo + .12) * (1 - sm(dc, .14 * ctol, .22 * ctol)) * sm(tex[..., 0] - tex[..., 2], .02, .05)
    bl = mblur(tex, skinpx.astype(np.float32) + 1e-3, 3.); cnt = np.bincount(M.inv, minlength=len(P)).astype(float)
    vc = np.stack([np.bincount(M.inv, bl[py, px][:, i], len(P)) for i in range(3)], 1) / cnt[:, None]; vs = np.bincount(M.inv, skinpx[py, px], len(P)) / cnt
    g = vs * (1 - sm(sidev, .3, .6)) * zone * sm((vc @ LUM) / skl, .6, .75); full = np.ones(len(P))
    num = vc * g[:, None]; den = g.copy()
    for _ in range(60): num = smooth(M.F, num, 1, full); den = smooth(M.F, den, 1, full); num = np.where(g[:, None] > .5, vc * g[:, None], num); den = np.where(g > .5, g, den)
    fv = np.where(den[:, None] > 1e-4, num / (den[:, None] + 1e-6), sk); fv = smooth(M.F, fv, 6, np.full(len(P), .6))
    shadev = 1 - np.clip(cv / .003, -.5, 1.) * .38 * cav - under * sm(-N[:, 1], .25, .8)                              # 오목한 곳·아래를 보는 면은 어둡게
    A = np.hstack([sidev[:, None], (fv * shadev[:, None])])[M.inv]
    o = npr.raster(np.stack([c.UV[:, 0] * W, (1 - c.UV[:, 1]) * H], 1), np.zeros(len(c.P)), c.F, A, W, H); ok = ~np.isnan(o[..., 0]); o = np.nan_to_num(o)
    side = o[..., 0]; field = o[..., 1:4]
    if (ok & (side > .5) & (skinpx > .5)).sum() < 300: print(fid, "skipped"); return
    low = mblur(tex, skinpx.astype(np.float32) + 1e-3, 5.); fine = np.clip(tex - low, -clip, clip)
    rng = np.random.default_rng(7); grain = gaussian_filter(rng.standard_normal((H, W)).astype(np.float32), .8) * .012
    new = field * (1 + grain)[..., None] + fine * keep
    w = side * skinpx * ok
    out = tex + (new - tex) * w[..., None]
    dd, (iy, ix) = distance_transform_edt(~ok, return_indices=True); pad = (~ok) & (dd < 6); out[pad] = out[iy[pad], ix[pad]]
    Image.fromarray((np.clip(out, 0, 1) * 255 + .5).astype(np.uint8)).save(path, quality=95, subsampling=0); print("%-7s side skin: %d px" % (fid, (w > .3).sum()))


if __name__ == "__main__":
    D = sys.argv[1]; ids = sys.argv[2:] or sorted(f[:-6] for f in os.listdir(D) if f.endswith(".bytes"))
    for f in ids:
        if f not in SKIP: paint(D, f, **OPT.get(f, {}))
