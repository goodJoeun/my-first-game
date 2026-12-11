# 감은 눈 그림 ({id}_lid.jpg, 256x64: 왼쪽 칸 eye_left, 오른쪽 칸 eye_right).  python lidtex.py <Characters> [id ...] [-preview out.jpg]
#   예전에는 눈 자리를 한 가지 살색으로 덮어, 감은 눈이 타원 스티커처럼 보였다 (PLAN_REVIEW 1).
#   텍스처 지도는 조각나 있어(두 눈이 서로 다른 조각) 지도 위에서는 둘레 살을 이어 칠할 수 없다. 그래서 눈을 정면에서 본
#   작은 그림을 따로 만든다: 눈 둘레의 살을 눈 안으로 이어 칠하고(테두리가 없다) 눈두덩의 볼록한 밝기, 주름 그늘,
#   속눈썹 선을 그려 넣는다. 메시의 둘째 좌표(CharacterModels: 가까운 눈에서 잰 x·y·z)로 셰이더(NightCharacter)가 읽는다.
#   칸 하나는 눈 중심에서 가로 ±HW, 세로 ±HH (미터). 셰이더의 LID_HW·LID_HH·LID_A·LID_B 와 같아야 한다.
import sys, os, glob, json
import numpy as np
from PIL import Image
from scipy import ndimage as ndi
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import npr
from maps import Chr

HW, HH, CW, CH, SS = .024, .012, 128, 64, 3
AV, BV = .0170, .0066            # 눈꺼풀이 내려오는 높이(V)를 재는 타원: 속눈썹 선이 아래 눈꺼풀 자리에 온다
AC, BC = .0200, .0082            # 감은 눈 그림이 덮는 타원 (가장자리는 살로 스며든다). 눈꼬리의 속눈썹·아이라인까지 덮게 넉넉히
LASH = np.array([.12, .085, .075])
FIX = {"f_46": [(0, 0), (0, -.005)]}      # 눈 자리 고침 (eye_left, eye_right 의 x, y 미터)
GLASSES = set()                                     # 안경 쓴 얼굴: 눈 둘레의 어두운 테는 안경이라 지우지 않는다 (f_20·f_34·manager 는 unglass.py 로 테를 지웠다)


def photo(c, tex, spot):
    """눈을 정면에서 본 사진 (칸 크기)과 메시가 덮인 곳"""
    H, W = tex.shape[:2]; e = c.P - spot
    near = (np.abs(e[:, 0]) < .05) & (np.abs(e[:, 1]) < .04) & (np.abs(e[:, 2]) < .04); F = c.F[near[c.F].all(1)]
    XY = np.stack([(e[:, 0] + HW) / (2 * HW) * CW * SS, (HH - e[:, 1]) / (2 * HH) * CH * SS], 1)
    o = npr.raster(XY, c.P[:, 2], F, c.UV, CW * SS, CH * SS); ok = ~np.isnan(o[..., 0]); uv = np.nan_to_num(o)
    x, y = uv[..., 0] * W - .5, (1 - uv[..., 1]) * H - .5
    T = np.stack([ndi.map_coordinates(tex[..., k], [y, x], order=1, mode="nearest") for k in range(3)], -1)
    return T.reshape(CH, SS, CW, SS, 3).mean((1, 3)), ok.reshape(CH, SS, CW, SS).mean((1, 3)) > .5


def cell(c, tex, spot, seed, glasses=False):
    T, ok = photo(c, tex, spot)
    ex = ((np.arange(CW) + .5) / CW * 2 - 1) * HW; ey = (1 - (np.arange(CH) + .5) / CH * 2) * HH; ex, ey = np.meshgrid(ex, ey)
    X, Y = ex / AV, ey / BV; V = np.clip((Y - .6 * X * X + 1) / 2, 0, 1)                # V: 0 아래 눈꺼풀 ~ 1 눈 위쪽 가장자리
    r2 = (ex / AC) ** 2 + (ey / BC) ** 2; In = r2 < 1; core = X * X + Y * Y < 1
    # 눈 안과 그 둘레 2픽셀을 둘레의 살로 채운다. 둘레에 걸친 속눈썹·아이라인·안경테(둘레 살보다 훨씬 어두운 곳)는 살로 치지 않는다.
    hole = ndi.binary_dilation(In, iterations=2) | ~ok; ring = ndi.binary_dilation(hole, iterations=8) & ~hole
    lum = T @ np.array([.3, .59, .11]); ref = np.median(lum[ring]) if ring.any() else .5
    dark = ndi.binary_dilation(In, iterations=10) & (lum < ref * .78)
    keep = dark & ~core & ok if glasses else np.zeros_like(dark)                         # 안경테: 채울 때 살로 치지도, 지우지도 않는다
    hole = ndi.binary_closing(hole | dark, iterations=1); known = ~hole
    near = ndi.distance_transform_edt(hole, return_indices=True)[1]; fill = T[near[0], near[1]]     # 가장 가까운 살에서 시작
    for it in range(300):
        fill = ndi.gaussian_filter(fill, (1.5, 1.5, 0), mode="nearest"); fill[known] = T[known]
    # 살결: 채운 곳은 매끈하니 둘레 살의 잔결만큼 낟알을 얹는다
    grain = np.std((lum - ndi.gaussian_filter(lum, 1.5))[ring]) if ring.any() else .01
    rng = np.random.default_rng(seed); g = ndi.gaussian_filter(rng.normal(0, 1, (CH, CW)), .8); g /= g.std() + 1e-6
    fill[hole] *= (1 + g * min(grain, .03) * .35 / max(ref, .05))[hole][:, None]
    # 눈두덩: 가운데가 볼록해 조금 밝고, 속눈썹 바로 위와 눈 머리·꼬리는 조금 어둡다. 쌍꺼풀 자리의 얕은 주름 그늘.
    soft = np.clip((1 - r2) / .5, 0, 1)                                                 # 테두리로 갈수록 0: 그늘도 테두리에서 사라진다
    bulge = np.exp(-((V - .55) / .28) ** 2 - (X / .75) ** 2)
    shade = 1 + soft * (.04 * bulge - .09 * np.clip((.36 - V) / .22, 0, 1) - .04 * np.clip(np.abs(X) - .7, 0, .3) / .3
                        - .05 * np.exp(-((V - .82) / .05) ** 2) * np.clip(1 - np.abs(X) / .85, 0, 1))
    fill = fill * shade[..., None]; fill[keep] = T[keep]
    # 속눈썹 선: 아래 눈꺼풀을 따라 휜 활 (V 0.13). 가운데가 굵고 눈 머리·꼬리로 가늘어진다. 선 아래는 셰이더가 사진을 그대로 둔다.
    taper = np.clip((1 - np.abs(X)) / .30, 0, 1) ** .7
    lash = np.exp(-((V - .13) / (.018 + .024 * taper)) ** 2) * (.25 + .75 * taper) * (np.abs(X) < 1) * (~keep) * .80
    out = fill * (1 - lash[..., None]) + LASH * lash[..., None]
    t = np.clip((r2 - .5) / .5, 0, 1); a = (1 - t * t * (3 - 2 * t)) * np.clip((V - .03) / .05, 0, 1)   # 셰이더가 덮는 세기 (미리 보기용)
    return np.clip(out, 0, 1), np.clip(T, 0, 1), a


def build(D, fid):
    c = Chr(f"{D}/{fid}.bytes")
    if "eye_left" not in c.spots or "eye_right" not in c.spots: print(fid, "no eyes"); return None
    tex = np.asarray(Image.open(f"{D}/{fid}_tex.jpg").convert("RGB")).astype(np.float32) / 255
    # 눈 자리(spots)가 사진의 눈과 어긋난 얼굴은 그만큼 옮긴다 (FIX). 옮긴 만큼은 lids.json 의 eyes 에 적어
    # CharacterModels 가 같은 자리를 쓰게 한다. (눈동자를 찾아 저절로 맞추는 것은 속눈썹·그늘에 속아 5~7mm 씩 틀렸다.)
    off = [np.array([x, y, 0.]) for x, y in FIX.get(fid, [(0, 0), (0, 0)])]
    r = [cell(c, tex, c.spots[k] + off[i], i * 7 + sum(map(ord, fid)), fid in GLASSES) for i, k in enumerate(("eye_left", "eye_right"))]
    Image.fromarray((np.hstack([x[0] for x in r]) * 255 + .5).astype(np.uint8)).save(f"{D}/{fid}_lid.jpg", quality=95, subsampling=0)
    print(fid, [[round(float(x) * 1000, 1) for x in d[:2]] for d in off], flush=True)
    pic = np.hstack([x[1] for x in r]); shut = np.hstack([x[0] * x[2][..., None] + x[1] * (1 - x[2][..., None]) for x in r])
    return np.vstack([pic, shut]), [round(float(x), 4) for d in off for x in d[:2]]


if __name__ == "__main__":
    a = sys.argv[1:]; prev = None
    if "-preview" in a: i = a.index("-preview"); prev = a[i + 1]; a = a[:i] + a[i + 2:]
    D = a[0]; only = a[1:]; tiles = []; path = f"{D}/lids.json"; rows = {x["id"]: x for x in json.load(open(path))["lids"]}
    for f in sorted(only or [os.path.basename(x)[:-6] for x in glob.glob(D + "/*.bytes")]):
        t = build(D, f)
        if t is None: continue
        tiles.append(t[0]); rows.setdefault(f, {"id": f, "rgb": [.7, .55, .47]})["eyes"] = t[1]
    json.dump({"lids": [rows[k] for k in sorted(rows)]}, open(path, "w"))
    if prev and tiles:
        cols = min(len(tiles), 4); rows = -(-len(tiles) // cols); h, w = tiles[0].shape[:2]; sheet = np.zeros((rows * h, cols * w, 3), np.float32)
        for i, t in enumerate(tiles): sheet[(i // cols) * h:(i // cols + 1) * h, (i % cols) * w:(i % cols + 1) * w] = t
        im = Image.fromarray((sheet * 255 + .5).astype(np.uint8)); im.resize((im.width * 2, im.height * 2), Image.LANCZOS).save(prev, quality=92)
