# 조끼 가장자리 다시 긋기 (색만): 점장·선배·하은은 초록 조끼 안에 셔츠를 입었는데, 사진에서 만든 몸이라 조끼와 셔츠의 경계가
# 찢어진 듯 들쭉날쭉하고(목선·어깨·겨드랑이), 등·어깨에 셔츠 빛깔이 번지고 거뭇한 점이 묻어 있다 (2026-12-16 점검).
# 옷 정점마다 '조끼(초록)인 정도'를 재어 메시를 따라 부드럽게 해 경계를 매끄럽게 다시 긋고,
# 그 경계에 맞지 않는 화소만(조끼 쪽의 흰·거뭇한 조각, 셔츠 쪽의 초록 조각) 그쪽 옷 빛깔로 바꾼다. 잔결은 남긴다.
# 가슴 앞 이름표·단추 자리(목선 V 아래)는 건드리지 않는다. maps.py 를 다시 돌릴 필요 없다(색만). 여러 번 돌려도 된다.
#   python vest.py <Characters 폴더> [id ...]
import sys, os, numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import npr
from PIL import Image
from scipy.ndimage import gaussian_filter, distance_transform_edt, maximum_filter
from reshape import Model, sm, smooth

IDS = ["clerk", "manager", "haeun"]
# 목선 V (턱 밑 깊이 m, 반폭 m): d0 에서 반폭 v0, vd 에서 0. 원래 사진에서 잰 값 (하은은 둥근 깃이라 목 둘레만)
OPT = {"clerk": dict(v0=.085, d0=.07, vd=.215), "manager": dict(v0=.06, d0=.08, vd=.22), "haeun": dict(v0=.055, d0=.05, vd=.09)}


def chroma(a): return a / (a.sum(-1, keepdims=True) + 1e-3)


def spread(F, val, src, n=120):
    """src(가중치)가 있는 정점의 값을 메시를 따라 둘레로 퍼뜨린다"""
    full = np.ones(len(src)); num = val * src[:, None]; den = src.copy(); keep = src > .5
    for _ in range(n):
        num = smooth(F, num, 1, full); den = smooth(F, den, 1, full)
        num = np.where(keep[:, None], val * src[:, None], num); den = np.where(keep, src, den)
    return num / (den[:, None] + 1e-6)


def clean(D, fid, v0=.07, d0=.07, vd=.2, bottom=.62, preview=False):
    M = Model(f"{D}/{fid}.bytes"); c = M.c; P = M.P; k = P[:, 1].max() / 1.74; chin = np.array(c.spots["mole_chin"]); cz = M.J["Neck"][2]
    path = f"{D}/{fid}_tex.jpg"; tex = np.asarray(Image.open(path).convert("RGB")).astype(np.float32) / 255; H, W = tex.shape[:2]
    msk = np.asarray(Image.open(f"{D}/{fid}_msk.jpg").convert("RGB").resize((W, H)))[..., 0] / 255.; cloth = msk < .25
    d = (chin[1] - P[:, 1]) / k; x = np.abs(P[:, 0] - chin[0]) / k
    front = sm(P[:, 2] - cz, .0, .03 * k)
    px = np.clip((c.UV[:, 0] * W).astype(int), 0, W - 1); py = np.clip(((1 - c.UV[:, 1]) * H).astype(int), 0, H - 1)
    bl = gaussian_filter(tex * cloth[..., None], (2, 2, 0)) / (gaussian_filter(cloth.astype(np.float32), 2)[..., None] + 1e-3); cnt = np.bincount(M.inv, minlength=len(P)).astype(float)
    vc = np.stack([np.bincount(M.inv, bl[py, px][:, i], len(P)) for i in range(3)], 1) / cnt[:, None]
    vcl = np.bincount(M.inv, cloth[py, px].astype(float), len(P)) / cnt
    gr = (vc[:, 1] - np.maximum(vc[:, 0], vc[:, 2]))
    vest_ref = np.median(chroma(vc[(gr > .06) & (vcl > .8)]), 0)
    p = (1 - sm(np.abs(chroma(vc) - vest_ref).sum(1), .05, .11)) * sm(gr, .0, .04)        # 조끼 빛깔인 정도 (날것)
    # 조끼인 곳은 모양으로 정한다: 팔(소매)과 앞의 V 자 안은 셔츠, 나머지 몸통은 조끼
    hw = v0 * np.clip((vd - d) / (vd - d0), 0, 1)
    inV = front * sm(hw - x, -.006, .006)
    arm = sm(M.weight(lambda n: "Arm" in n or "Hand" in n), .4, .6)
    L = (1 - arm) * (1 - inV)                                                               # 조끼인 정도
    L = smooth(M.F, L, 3)
    # 가슴 앞 V 아래(이름표·단추·주머니)는 V 가장자리 띠만 고친다
    edge = 1 - sm(np.abs(x - hw), .02, .03)
    zone = sm(d, -.02, .01) * (1 - sm(d, bottom - .04, bottom)) * (1 - front * sm(d, .11, .13) * (1 - edge * (1 - sm(d, vd - .01, vd + .01))))
    A = np.stack([zone, L], 1)[M.inv]
    o = npr.raster(np.stack([c.UV[:, 0] * W, (1 - c.UV[:, 1]) * H], 1), np.zeros(len(c.P)), c.F, A, W, H); ok = ~np.isnan(o[..., 0]); o = np.nan_to_num(o)
    zn = o[..., 0] * ok * cloth; Lt = o[..., 1]
    lum = lambda a: a @ np.array([.299, .587, .114])
    # 기준색: 판정이 확실한 곳에서 빛깔이 맞는 화소의 가운데값 (조끼 = 초록, 셔츠 = 초록이 아닌 것)
    tg = tex[..., 1] - np.maximum(tex[..., 0], tex[..., 2]); okc = ok & cloth & (zn > .5)
    vref = np.median(tex[okc & (Lt > .95) & (tg > .06)], 0); sref = np.median(tex[okc & (Lt < .05) & (tg < .02)], 0)
    ref = vref * Lt[..., None] + sref * (1 - Lt[..., None])
    dc = np.abs(chroma(tex) - chroma(ref)).sum(-1); r = lum(tex) / (lum(ref) + 1e-3)
    bad = np.maximum(sm(dc, .035, .07), np.maximum(sm(r, 1.22, 1.45), 1 - sm(r, .5, .66)))
    bad = gaussian_filter(maximum_filter(bad * zn, 3), 1.2)
    w = np.clip(bad * 1.4, 0, 1) * zn
    # 바꾸는 빛깔: 기준색에 둘레 멀쩡한 화소의 밝기(크게 흐린 것)를 입힌다
    good = (1 - np.clip(bad * 2, 0, 1)) * zn
    shade = gaussian_filter(lum(tex) / (lum(ref) + 1e-3) * good, 12) / (gaussian_filter(good, 12) + 1e-3)
    shade = np.where(gaussian_filter(good, 12) > .05, np.clip(shade, .7, 1.2), 1.)
    fine = np.clip(tex - gaussian_filter(tex, (3, 3, 0)), -.03, .03)
    out = tex + (ref * shade[..., None] + fine - tex) * w[..., None]
    field = ref * shade[..., None]
    print("%-8s vest: %d px  (vest ref %s)" % (fid, (w > .5).sum(), np.round(vref, 3)))
    if preview: return field, w, out
    Image.fromarray((np.clip(out, 0, 1) * 255 + .5).astype(np.uint8)).save(path, quality=95, subsampling=0)


if __name__ == "__main__":
    D = sys.argv[1]
    for f in sys.argv[2:] or IDS: clean(D, f, **OPT.get(f, {}))
