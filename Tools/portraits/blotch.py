# 옆·뒤에서 보이는 머리 빛깔 얼룩 지우기 (색·재질 지도만): 정면 사진의 머리카락이 귀·관자놀이·턱선·옆목·뒷목의 살 위에
# 조각조각 묻어, 옆이나 뒤에서 보면 검은 얼룩·줄로 보인다. 머리카락 덮개(HAIR) 밖, 옆·뒤를 보는 머리·목 면에서
# 둘레 살빛보다 많이 어두운 곳을 앞얼굴에서 메시를 따라 퍼뜨린 살빛(오목한 곳은 그늘)으로 덮는다.
# 텍스처가 조각난 아틀라스라 2D 로는 못 칠한다: 살빛을 정점에서 퍼뜨리고 UV 로 래스터한다 (sideskin.py 와 같은 방식).
# sideskin.py 는 살빛인 곳만 고르게 하므로 어두운 얼룩은 그대로 남는다. 이것은 그 반대(어두운 곳만)라 여러 번 돌려도 된다.
# 재질 지도(_msk R: 살 1)도 같이 살로 바꾸고 노멀의 머리카락 결을 편다. maps.py 를 다시 돌릴 필요 없다.
#   python blotch.py <Characters 폴더> [-n] [id ...]      -n: 쓰지 않고 미리보기만 (blotch_prev/<id>.jpg: 위 = 전, 아래 = 후)
import sys, os, numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import npr
from PIL import Image
from scipy.ndimage import gaussian_filter, distance_transform_edt
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import dijkstra
from reshape import Model, sm, smooth

LUM = np.array([.299, .587, .114])
# 옆·뒤에 머리 빛깔 얼룩이 보이는 손님 (2026-12-11 옆·뒤 점검). 안경다리·모자·수염·긴 머리는 넣지 않는다 (살로 칠해진다)
IDS = ["f_02", "f_09", "f_14", "f_16", "f_22", "f_23", "f_32", "f_33", "f_45"]
# dark: 기대 살빛의 이 비율보다 어두우면 얼룩 (lo 아래는 다, hi 위는 그대로). reach: 덮개에 이어진 머리카락으로 남기는 거리 (옆, 목덜미 m)
SKIP = {"f_11"}   # 귀를 덮는 바가지 머리: 옆머리가 잘려 나간다
# 손님별 (reach 를 줄이고 erode 를 늘리면 덮개에 붙은 줄을 더 지운다). f_02·f_09 의 귀 앞 줄은 색이 아니라 메시의 홈이었다 → groove
OPT = {}


def mblur(a, m, s):
    if a.ndim == 3: return gaussian_filter(a * m[..., None], (s, s, 0)) / (gaussian_filter(m, s)[..., None] + 1e-4)
    return gaussian_filter(a * m, s) / (gaussian_filter(m, s) + 1e-4)


def hair_dist(M, k, dark, src=None):
    """머리카락 덮개(또는 src)에서 dark 인 정점만 밟고 메시를 따라 잰 거리 (m, 키 1.74 기준). 덮개에 이어진 머리카락(구레나룻·목덜미)을 가린다"""
    P = M.P; F = M.F; e = np.vstack([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]); e = e[dark[e[:, 0]] & dark[e[:, 1]]]; d = np.linalg.norm(P[e[:, 0]] - P[e[:, 1]], axis=1)
    n = len(P); src = np.nonzero(M.hair > .08 if src is None else src)[0]
    if len(src) == 0: return np.full(n, 1.)
    r = np.concatenate([e[:, 0], e[:, 1], np.full(len(src), n)]); c = np.concatenate([e[:, 1], e[:, 0], src]); v = np.concatenate([d, d, np.full(len(src), 1e-9)])
    G = coo_matrix((v, (r, c)), shape=(n + 1, n + 1)).tocsr()
    return np.nan_to_num(dijkstra(G, directed=False, indices=n)[:n], posinf=1.) / k


def ring(F, v, n):
    """이웃 정점까지의 가장 큰 값 (n 겹)"""
    e = np.vstack([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]); v = v.copy()
    for _ in range(n):
        u = v.copy(); np.maximum.at(u, e[:, 0], v[e[:, 1]]); np.maximum.at(u, e[:, 1], v[e[:, 0]]); v = u
    return v


def fix(D, fid, dry=False, dark=(.60, .82), reach=(.015, .035), erode=1, grow=2, top=.05, cav=.9, under=.16, keep=.35):
    M = Model(f"{D}/{fid}.bytes"); c = M.c; P = M.P; sp = c.spots; k = P[:, 1].max() / 1.74
    path = f"{D}/{fid}_tex.jpg"; tex = np.asarray(Image.open(path).convert("RGB")).astype(np.float32) / 255; H, W = tex.shape[:2]
    mpath = f"{D}/{fid}_msk.jpg"; msk = np.asarray(Image.open(mpath).convert("RGB")).astype(np.float32) / 255
    npath = f"{D}/{fid}_nrm.jpg"; nrm = np.asarray(Image.open(npath).convert("RGB")).astype(np.float32) / 255
    mR = np.asarray(Image.fromarray((msk[..., 0] * 255).astype(np.uint8)).resize((W, H), Image.BILINEAR)).astype(np.float32) / 255
    ey = (np.array(sp["eye_left"]) + np.array(sp["eye_right"])) / 2; ch = np.array(sp["mole_chin"])
    N = npr.normals(P, M.F); N = N if (N * c.N[M.first]).sum(1).mean() > 0 else -N
    head = M.weight(lambda n: n in ("Head", "Neck")); ang = np.degrees(np.arctan2(np.abs(N[:, 0]), N[:, 2]))        # 0 = 정면, 90 = 옆, 180 = 뒤
    x = (P[:, 0] - ey[0]) / k; y = (P[:, 1] - ey[1]) / k; z = (P[:, 2] - ey[2]) / k; cy = (ch[1] - ey[1]) / k
    zone = sm(head, .3, .7) * sm(y, cy - .09, cy - .05) * (M.hair < .35)
    # 옆·뒤를 보는 면. 귓바퀴 앞면처럼 앞을 보지만 머리 옆에 있는 면도 넣는다 (눈꼬리 6cm 밖)
    sidev = np.maximum(sm(ang, 38, 62), sm(np.abs(x), .058, .072)) * zone
    # 눈·눈썹 꼬리·코·입은 어두워도 그대로
    face = (z > -.045) & (np.abs(x) < .062)
    sidev *= ~face
    # 머리 꼭대기 쪽(이마 위 머리선)은 덮개 가장자리라 그대로
    sidev *= 1 - sm(y, top + .03, top + .06) * (ang < 100)
    base = smooth(M.F, P, 8, np.full(len(P), .6)); cv = ((base - P) * N).sum(1) / k; cv = smooth(M.F, cv, 1, np.full(len(P), .5))    # 오목 +, 볼록 -
    # 살빛: 앞얼굴의 살인 정점에서 메시를 따라 퍼뜨린다 (UV 조각 경계를 넘는다)
    lum = tex @ LUM; chroma = lambda a: a / (a.sum(-1, keepdims=True) + 1e-3)
    px = np.clip((c.UV[:, 0] * W).astype(int), 0, W - 1); py = np.clip(((1 - c.UV[:, 1]) * H).astype(int), 0, H - 1)
    zf = sm(head, .3, .7) * sm(y, cy - .09, cy - .05) * (1 - sm(y, top, top + .03)) * (M.hair < .35)
    front = sm(ang, 38, 62) * zf
    f0 = (zf[M.inv] > .5) & (front[M.inv] < .2); l0 = lum[py, px]; f0 &= l0 > np.percentile(l0[f0], 25); sk = np.median(tex[py, px][f0], 0); skl = sk @ LUM
    dc = np.abs(chroma(tex) - chroma(sk)).sum(-1); skinpx = sm(lum / skl, .18, .30) * (1 - sm(dc, .14, .22)) * sm(tex[..., 0] - tex[..., 2], .02, .05)
    bl = mblur(tex, skinpx.astype(np.float32) + 1e-3, 3.); cnt = np.bincount(M.inv, minlength=len(P)).astype(float)
    vc = np.stack([np.bincount(M.inv, bl[py, px][:, i], len(P)) for i in range(3)], 1) / cnt[:, None]; vs = np.bincount(M.inv, skinpx[py, px], len(P)) / cnt
    # 씨앗: 살빛이 뚜렷하고 밝은 정점 (앞얼굴 + 옆의 멀쩡한 살). 얼룩 둘레의 어둑한 살은 씨앗이 아니다
    g = vs * zf * sm((vc @ LUM) / skl, .62, .78) * (1 - .5 * sm(front, .3, .6)); full = np.ones(len(P))
    num = vc * g[:, None]; den = g.copy()
    for _ in range(80): num = smooth(M.F, num, 1, full); den = smooth(M.F, den, 1, full); num = np.where(g[:, None] > .5, vc * g[:, None], num); den = np.where(g > .5, g, den)
    fv = np.where(den[:, None] > 1e-4, num / (den[:, None] + 1e-6), sk); fv = smooth(M.F, fv, 6, np.full(len(P), .6))
    # 뒷목·옆목은 앞얼굴보다 조금 어둡다 (형광등이 위에서)
    fv = fv * (1 - .10 * sm(ang, 90, 150))[:, None]
    shadev = 1 - np.clip(cv / .003, -.5, 1.) * .38 * cav - under * sm(-N[:, 1], .25, .8)                              # 오목한 곳·아래를 보는 면은 어둡게
    A = np.hstack([sidev[:, None], (fv * shadev[:, None])])[M.inv]
    o = npr.raster(np.stack([c.UV[:, 0] * W, (1 - c.UV[:, 1]) * H], 1), np.zeros(len(c.P)), c.F, A, W, H); ok = ~np.isnan(o[..., 0]); o = np.nan_to_num(o)
    side = o[..., 0]; field = o[..., 1:4]; fl = field @ LUM + 1e-4
    # 얼룩: 기대 살빛보다 많이 어둡다. 살빛이 아니고(잿빛·검정) 조금 어두운 것도 얼룩
    ratio = gaussian_filter(lum, .7) / fl
    blot = 1 - sm(ratio, dark[0], dark[1])
    gray = (1 - sm(tex[..., 0] - tex[..., 2], .015, .045)) * (1 - sm(ratio, dark[1], dark[1] + .14))
    blot = np.maximum(blot, gray)
    blot = blot * ok * (mR > .22)                       # 옷(재질 0)은 건드리지 않는다
    # 덮개에 이어진 머리카락은 남긴다: 덮개에서 어두운 정점만 밟아 reach 까지 (옆 1.5cm, 목덜미 3.5cm). 그보다 멀리 내려온 줄·떨어진 조각이 얼룩이다
    # 정점의 어두움: UV 조각 경계의 정점은 조각 밖을 집으므로 갈라진 정점 가운데 가장 큰 값 + 이웃 한 겹
    bb = gaussian_filter(blot, 1.5); dv = np.zeros(len(P)); np.maximum.at(dv, M.inv, bb[py, px]); dv = np.maximum(dv, ring(M.F, dv, 1) * .9)
    # 가는 줄(정점 한두 개 너비)은 덮개에 닿아 있어도 머리카락으로 치지 않는다: 둘레가 다 어두운 정점만 밟는다
    # (실제 너비 1cm 로 가르면 f_23·f_33 의 머리카락까지 파먹는다: 정점 한 겹이 안전하다)
    dk = ((dv > .35) | (M.hair > .08)).astype(float); core = -ring(M.F, -dk, erode) > .5
    hd = hair_dist(M, k, core | (M.hair > .08)); rc = reach[0] + (reach[1] - reach[0]) * sm(ang, 100, 150)
    far = 1 - ring(M.F, 1 - sm(hd / rc, .6, 1.), grow)      # 머리선의 반쯤 걸친 세모까지 남기게 두 겹 넓힌다
    farp = np.nan_to_num(npr.raster(np.stack([c.UV[:, 0] * W, (1 - c.UV[:, 1]) * H], 1), np.zeros(len(c.P)), c.F, far[M.inv][:, None], W, H)[..., 0])
    w = side * farp * blot
    w = np.clip(gaussian_filter(w, 1.2) * 1.5, 0, 1) * ok * (side > .05)
    rng = np.random.default_rng(7); grain = gaussian_filter(rng.standard_normal((H, W)).astype(np.float32), .8) * .014
    low = gaussian_filter(tex, (4, 4, 0)); fine = np.clip(tex - low, -.03, .03)
    new = field * (1 + grain)[..., None] + fine * keep
    out = tex + (new - tex) * w[..., None]
    dd, (iy, ix) = distance_transform_edt(~ok, return_indices=True); pad = (~ok) & (dd < 6); out[pad] = out[iy[pad], ix[pad]]
    n = int((w > .3).sum()); print("%-7s blotch: %6d px (%.1f%% of side skin)" % (fid, n, 100. * n / max(1, ((side > .5) & ok).sum())))
    if dry:
        os.makedirs("blotch_prev", exist_ok=True); cen = (ey[0], ey[1] - .03 * k, ey[2] - .09 * k); rows = []
        for t in (tex, out):
            rows.append(np.hstack([npr.view(c.P, c.F, yaw=a, center=cen, span=.36 * k, W=260, H=260, N=c.N, uv=c.UV, tex=t) for a in (90, 135, 180, -135, -90)]))
        hl = np.clip(tex * .45 + np.array([1., 0., 0.]) * w[..., None], 0, 1)
        rows.append(np.hstack([npr.view(c.P, c.F, yaw=a, center=cen, span=.36 * k, W=260, H=260, N=c.N, uv=c.UV, tex=hl) for a in (90, 135, 180, -135, -90)]))
        rt = np.repeat(np.clip(ratio, 0, 1.2)[..., None] / 1.2, 3, 2); rows.append(np.hstack([npr.view(c.P, c.F, yaw=a, center=cen, span=.36 * k, W=260, H=260, N=c.N, uv=c.UV, tex=rt) for a in (90, 135, 180, -135, -90)]))
        for val in (sidev, M.hair, dv, 1 - far):
            col = np.stack([val, val * .5 + .2, 1 - val], 1)
            rows.append(np.hstack([npr.view(M.P, M.F, col=col, yaw=a, center=cen, span=.36 * k, W=260, H=260) for a in (90, 135, 180, -135, -90)]))
        Image.fromarray(np.vstack(rows)).save(f"blotch_prev/{fid}.jpg", quality=90); return
    Image.fromarray((np.clip(out, 0, 1) * 255 + .5).astype(np.uint8)).save(path, quality=95, subsampling=0)
    # 재질: 살(R 1). 노멀: 머리카락 결을 편다
    h, ww = msk.shape[:2]; wm = np.asarray(Image.fromarray((w * 255).astype(np.uint8)).resize((ww, h), Image.BILINEAR)).astype(np.float32) / 255
    msk[..., 0] += (1 - msk[..., 0]) * wm; Image.fromarray((np.clip(msk, 0, 1) * 255 + .5).astype(np.uint8)).save(mpath, quality=95, subsampling=0)
    h, ww = nrm.shape[:2]; wn = np.asarray(Image.fromarray((w * 255).astype(np.uint8)).resize((ww, h), Image.BILINEAR)).astype(np.float32) / 255
    nrm += (np.array([.5, .5, 1.], np.float32) - nrm) * (wn * .7)[..., None]; Image.fromarray((np.clip(nrm, 0, 1) * 255 + .5).astype(np.uint8)).save(npath, quality=95, subsampling=0)


def fade(D, fid, dry=False, depth=.08, side=.04):
    """짧게 깎은 머리가 귀 위 높이에서 가로로 뚝 끊기고 그 아래 뒤통수가 맨살인 것 (f_40): 깎은 자국을 목덜미까지 차츰 옅어지게 잇는다"""
    M = Model(f"{D}/{fid}.bytes"); c = M.c; P = M.P; sp = c.spots; k = P[:, 1].max() / 1.74
    path = f"{D}/{fid}_tex.jpg"; tex = np.asarray(Image.open(path).convert("RGB")).astype(np.float32) / 255; H, W = tex.shape[:2]
    mpath = f"{D}/{fid}_msk.jpg"; msk = np.asarray(Image.open(mpath).convert("RGB")).astype(np.float32) / 255
    ey = (np.array(sp["eye_left"]) + np.array(sp["eye_right"])) / 2
    N = npr.normals(P, M.F); N = N if (N * c.N[M.first]).sum(1).mean() > 0 else -N
    head = M.weight(lambda n: n in ("Head", "Neck")); ang = np.degrees(np.arctan2(np.abs(N[:, 0]), N[:, 2]))
    x = (P[:, 0] - ey[0]) / k; y = (P[:, 1] - ey[1]) / k; z = (P[:, 2] - ey[2]) / k
    px = np.clip((c.UV[:, 0] * W).astype(int), 0, W - 1); py = np.clip(((1 - c.UV[:, 1]) * H).astype(int), 0, H - 1)
    bl = gaussian_filter(tex, (3, 3, 0)); cnt = np.bincount(M.inv, minlength=len(P)).astype(float)
    vc = np.stack([np.bincount(M.inv, bl[py, px][:, i], len(P)) for i in range(3)], 1) / cnt[:, None]
    stub = (1 - sm(vc[:, 0] - vc[:, 2], .10, .17)) * (head > .5) * (y > -.02)           # 깎은 자국: 잿빛 (살은 붉다)
    back = (z < -.10) & (np.abs(x) < .05) & (stub > .5)
    yl = np.percentile(y[back], 4); sc = np.median(vc[(stub > .7) & (y > yl + .02) & (z < -.08)], 0)
    print("%-7s stubble line %.3f above the eyes, colour %s" % (fid, yl, np.round(sc, 2)))
    # 뒤통수 가운데는 depth 만큼, 귀 쪽으로 갈수록 얕게 (귀 뒤 목덜미선은 둥글게 올라간다). 귓바퀴는 뺀다
    d = side + (depth - side) * (1 - sm(np.abs(x), .03, .075)); t = np.clip((yl - y) / d, -1, 1.5)
    wv = np.where(t < 0, sm(t, -.35, 0.), 1 - sm(t, .35, 1.1)) * sm(ang, 75, 105) * (head > .5) * (1 - sm(np.abs(x), .074, .082)) * (1 - stub * (t < 0))
    wv = smooth(M.F, wv, 2, np.full(len(P), .5))
    o = npr.raster(np.stack([c.UV[:, 0] * W, (1 - c.UV[:, 1]) * H], 1), np.zeros(len(c.P)), c.F, wv[M.inv][:, None], W, H); ok = ~np.isnan(o[..., 0]); w = np.nan_to_num(o[..., 0])
    # 깎은 자국의 잔결: 고운 점. 옅어지는 곳은 점이 성기게 남는다 (고르게 흐려지면 그을음 같다)
    rng = np.random.default_rng(11); g = gaussian_filter(rng.standard_normal((H, W)).astype(np.float32), .7); g /= g.std()
    dots = sm(g + (w - .42) * 3.6, -.5, .3)
    new = sc[None, None] * (1 + .10 * g)[..., None]; a = (w > .01) * dots * np.clip(w * 1.6, 0, 1) * .92
    out = tex + (new - tex) * a[..., None]
    dd, (iy, ix) = distance_transform_edt(~ok, return_indices=True); pad = (~ok) & (dd < 6); out[pad] = out[iy[pad], ix[pad]]
    if dry:
        os.makedirs("blotch_prev", exist_ok=True); cen = (ey[0], ey[1] - .03 * k, ey[2] - .09 * k)
        rows = [np.hstack([npr.view(c.P, c.F, yaw=b, center=cen, span=.36 * k, W=260, H=260, N=c.N, uv=c.UV, tex=t2) for b in (90, 135, 180, -135, -90)]) for t2 in (tex, out)]
        Image.fromarray(np.vstack(rows)).save(f"blotch_prev/{fid}.jpg", quality=90); return
    Image.fromarray((np.clip(out, 0, 1) * 255 + .5).astype(np.uint8)).save(path, quality=95, subsampling=0)
    h, ww = msk.shape[:2]; wm = np.asarray(Image.fromarray((a * 255).astype(np.uint8)).resize((ww, h), Image.BILINEAR)).astype(np.float32) / 255
    msk[..., 0] += (.5 - msk[..., 0]) * wm; Image.fromarray((np.clip(msk, 0, 1) * 255 + .5).astype(np.uint8)).save(mpath, quality=95, subsampling=0)


def groove(D, fid, dry=False, gain=1.):
    """귀 앞에서 뺨으로 내려오는 검은 줄 (f_02·f_09): 색이 아니라 앞얼굴 메시와 옆머리가 만나는 자리의 홈이라, 위에서 비추는
    형광등 아래 그늘이 줄로 보인다. 뺨 옆면(귀 앞 ~ 눈꼬리, 턱선 ~ 눈 높이)의 오목한 정점을 둘레를 고르게 한 면까지 메운다.
    .bytes 의 정점·노멀과 그늘 지도(_msk G)를 고친다. 한 번만."""
    M = Model(f"{D}/{fid}.bytes"); c = M.c; P = M.P; sp = c.spots; k = P[:, 1].max() / 1.74
    ey = (np.array(sp["eye_left"]) + np.array(sp["eye_right"])) / 2; ch = np.array(sp["mole_chin"]); cy = (ch[1] - ey[1]) / k
    N = npr.normals(P, M.F); N = N if (N * c.N[M.first]).sum(1).mean() > 0 else -N
    head = M.weight(lambda n: n in ("Head", "Neck")); x = (P[:, 0] - ey[0]) / k; y = (P[:, 1] - ey[1]) / k; z = (P[:, 2] - ey[2]) / k
    # 귀: 머리에서 가장 옆으로 나온 곳. 귓바퀴 앞 끝(가운데에서 3cm 남짓)부터 눈꼬리 뒤 1.5cm 까지가 뺨 옆면
    earz = np.array([np.median(z[(head > .5) & (np.sign(x) == s) & (np.abs(x) > np.percentile(np.abs(x[(head > .5) & (np.abs(y + .02) < .03)]), 97)) & (np.abs(y + .02) < .03)]) for s in (-1, 1)])
    ez = np.where(x < 0, earz[0], earz[1])
    band = sm(z, ez + .026, ez + .038) * (1 - sm(z, -.03, -.015)) * sm(np.abs(x), .035, .048) * sm(y, cy + .01, cy + .03) * (1 - sm(y, .0, .02)) * sm(head, .3, .7) * (M.hair < .35)
    Q = P.copy(); tot = np.zeros(len(P))
    for _ in range(3):
        base = smooth(M.F, Q, 10, np.full(len(P), .6)); Nq = npr.normals(Q, M.F); Nq = Nq if (Nq * N).sum(1).mean() > 0 else -Nq
        cv = ((base - Q) * Nq).sum(1); d = smooth(M.F, np.clip(cv, 0, .006 * k) * band, 1, np.full(len(P), .4)) * gain
        Q += Nq * d[:, None]; tot += d
    print("%-7s groove: %d vertices moved, up to %.1f mm (ears at z %.3f %.3f)" % (fid, (tot > 2e-4).sum(), tot.max() * 1000, earz[0], earz[1]))
    if dry:
        os.makedirs("blotch_prev", exist_ok=True); cen = (ey[0], ey[1] - .03 * k, ey[2] - .05 * k); rows = []
        for V in (P, Q): rows.append(np.hstack([npr.view(V, M.F, yaw=a, center=cen, span=.26 * k, W=330, H=330) for a in (90, 60, -60, -90)]))
        col = np.stack([.6 + .4 * band, .6 - .3 * band, .6 - .3 * band], 1); rows.append(np.hstack([npr.view(P, M.F, col=col, yaw=a, center=cen, span=.26 * k, W=330, H=330) for a in (90, 60, -60, -90)]))
        Image.fromarray(np.vstack(rows)).save(f"blotch_prev/{fid}_groove.jpg", quality=90); return
    M.save(Q)
    mpath = f"{D}/{fid}_msk.jpg"; msk = np.asarray(Image.open(mpath).convert("RGB")).astype(np.float32) / 255; h, ww = msk.shape[:2]
    o = npr.raster(np.stack([c.UV[:, 0] * ww, (1 - c.UV[:, 1]) * h], 1), np.zeros(len(c.P)), c.F, sm(tot, 1e-4, 8e-4)[M.inv][:, None], ww, h); w = np.nan_to_num(o[..., 0])
    msk[..., 1] += (np.maximum(msk[..., 1], gaussian_filter(msk[..., 1], 6)) - msk[..., 1]) * w + (1 - msk[..., 1]) * w * .5
    Image.fromarray((np.clip(msk, 0, 1) * 255 + .5).astype(np.uint8)).save(mpath, quality=95, subsampling=0)


if __name__ == "__main__":
    a = sys.argv[1:]; dry = "-n" in a; a = [v for v in a if v != "-n"]; D = a[0]
    if len(a) > 2 and a[1] == "groove":         # python blotch.py <폴더> groove f_02 f_09   (한 번만)
        for f in a[2:]: groove(D, f, dry)
    elif len(a) > 2 and a[1] == "fade":           # python blotch.py <폴더> fade f_40   (한 번만: 다시 돌리면 선이 더 내려간다)
        for f in a[2:]: fade(D, f, dry)
    else:
        for f in a[1:] or IDS:
            if f not in SKIP: fix(D, f, dry, **OPT.get(f, {}))
