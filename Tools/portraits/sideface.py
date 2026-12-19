# 옆얼굴 살 다시 칠하기 (색·재질·노멀 지도만): 정면 사진을 옆까지 늘여 붙인 텍스처라 눈꼬리 바깥부터 귀·턱선·옆목까지
# 물감 번진 듯한 얼룩 조각(밝기가 다른 각진 조각, 사진 조명의 그늘, 잔결 없음)이 남아 옆에서 보면 뭉개져 보인다.
#  1) 옆을 보는 살(귀 앞 뺨·관자놀이·턱선·옆목·귀): 앞얼굴에서 메시를 따라 퍼뜨린 살빛 + 오목한 곳 그늘 + 만든 살결로 통째로 다시 칠한다.
#     sideskin.py(살빛인 곳만)·blotch.py(어두운 곳만, 9명)가 남긴 것까지 색을 가리지 않고 덮는다. 머리카락(덮개와 이어진 어두운 곳)은 둔다.
#  2) 그 앞의 비스듬한 뺨(눈꼬리 바깥 ~ 광대 옆): 잔결은 두고 큰 밝기 얼룩만 살빛 쪽으로 고른다 (사진의 한쪽 그늘·번진 조각).
# 눈·눈썹·코·입 둘레는 건드리지 않는다. 살빛은 앞얼굴에서만 가져오므로 다시 돌려도 거의 같은 결과가 나온다.
# 이 뒤에 hairline.py 를 다시 돌린다 (헤어라인 바깥 잔머리가 살로 덮인다).
#   python sideface.py <Characters 폴더> [-n] [id ...]      -n: 쓰지 않고 미리보기만 (sideface_prev/<id>.jpg: 위 = 전, 가운데 = 후, 아래 = 칠한 자리)
import sys, os, glob, numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import npr
from PIL import Image
from scipy.ndimage import gaussian_filter, distance_transform_edt
from reshape import Model, sm, smooth
from hairline import dist
from blotch import hair_dist, ring

LUM = np.array([.299, .587, .114])
# 두건(f_44·f_36), 미리보기에서 나빠진 손님: 짧게 깎은 머리가 살로 칠해짐(f_40), 흰머리가 번짐(f_41), 관자놀이 머리가 파임(f_23), 앞에서 뺨이 얼룩져 보임(f_37)
SKIP = {"f_44", "f_36", "f_40", "f_41", "f_23", "f_37"}
# top: 눈 위 이 높이(m)까지만 (짧게 깎은 머리·물들인 머리가 살로 칠해지지 않게). keep·clip: 남기는 잔결 (주름 많은 노인은 크게)
OPT = {"f_29": dict(top=-.005), "f_40": dict(top=-.005), "f_17": dict(top=-.01), "f_20": dict(top=-.02),
       "f_24": dict(keep=1., clip=.14, top=.0), "f_38": dict(keep=1., clip=.2, top=.0), "f_30": dict(keep=.9, clip=.12), "f_41": dict(keep=.9, clip=.12)}


def mblur(a, m, s):
    if a.ndim == 3: return gaussian_filter(a * m[..., None], (s, s, 0)) / (gaussian_filter(m, s)[..., None] + 1e-4)
    return gaussian_filter(a * m, s) / (gaussian_filter(m, s) + 1e-4)


def fix(D, fid, dry=False, keep=.25, clip=.03, top=.05, cav=.9, under=.16, even=.75, grain=1., mix=.5):
    M = Model(f"{D}/{fid}.bytes"); c = M.c; P = M.P; sp = c.spots; k = P[:, 1].max() / 1.74
    path = f"{D}/{fid}_tex.jpg"; tex = np.asarray(Image.open(path).convert("RGB")).astype(np.float32) / 255; H, W = tex.shape[:2]
    mpath = f"{D}/{fid}_msk.jpg"; msk = np.asarray(Image.open(mpath).convert("RGB")).astype(np.float32) / 255
    npath = f"{D}/{fid}_nrm.jpg"; nrm = np.asarray(Image.open(npath).convert("RGB")).astype(np.float32) / 255
    mR = np.asarray(Image.fromarray((msk[..., 0] * 255).astype(np.uint8)).resize((W, H), Image.BILINEAR)).astype(np.float32) / 255
    ey = (np.array(sp["eye_left"]) + np.array(sp["eye_right"])) / 2; ch = np.array(sp["mole_chin"])
    N = npr.normals(P, M.F); N = N if (N * c.N[M.first]).sum(1).mean() > 0 else -N
    head = M.weight(lambda n: n in ("Head", "Neck")); ang = np.degrees(np.arctan2(np.abs(N[:, 0]), N[:, 2]))        # 0 = 정면, 90 = 옆, 180 = 뒤
    x = (P[:, 0] - ey[0]) / k; y = (P[:, 1] - ey[1]) / k; z = (P[:, 2] - ey[2]) / k; cy = (ch[1] - ey[1]) / k
    px = np.clip((c.UV[:, 0] * W).astype(int), 0, W - 1); py = np.clip(((1 - c.UV[:, 1]) * H).astype(int), 0, H - 1)
    cnt = np.bincount(M.inv, minlength=len(P)).astype(float); full = np.ones(len(P))
    vm = np.bincount(M.inv, mR[py, px], len(P)) / cnt                                                                # 재질: 살 1, 머리 .5, 옷 0
    zone = sm(head, .3, .7) * sm(y, cy - .09, cy - .05) * (1 - sm(y, top, top + .03)) * (M.hair < .35) * (vm > .25)
    base = smooth(M.F, P, 8, np.full(len(P), .6)); cv = ((base - P) * N).sum(1) / k; cv = smooth(M.F, cv, 1, np.full(len(P), .5))    # 오목 +, 볼록 -
    # 살빛: 앞얼굴의 밝은 살에서만 메시를 따라 퍼뜨린다
    lum = tex @ LUM; chroma = lambda a: a / (a.sum(-1, keepdims=True) + 1e-3)
    f0 = (zone[M.inv] > .5) & (ang[M.inv] < 35); l0 = lum[py, px]; f0 &= l0 > np.percentile(l0[f0], 25); sk = np.median(tex[py, px][f0], 0); skl = sk @ LUM
    dc = np.abs(chroma(tex) - chroma(sk)).sum(-1); skinpx = sm(lum / skl, .18, .30) * (1 - sm(dc, .14, .22)) * sm(tex[..., 0] - tex[..., 2], .02, .05)
    bl = mblur(tex, skinpx.astype(np.float32) + 1e-3, 3.)
    vc = np.stack([np.bincount(M.inv, bl[py, px][:, i], len(P)) for i in range(3)], 1) / cnt[:, None]; vs = np.bincount(M.inv, skinpx[py, px], len(P)) / cnt
    g = vs * zone * sm((vc @ LUM) / skl, .70, .85) * (1 - sm(ang, 28, 42)) * (np.abs(x) > .012)
    num = vc * g[:, None]; den = g.copy()
    for _ in range(90): num = smooth(M.F, num, 1, full); den = smooth(M.F, den, 1, full); num = np.where(g[:, None] > .5, vc * g[:, None], num); den = np.where(g > .5, g, den)
    fv = np.where(den[:, None] > 1e-4, num / (den[:, None] + 1e-6), sk); fv = smooth(M.F, fv, 8, np.full(len(P), .6))
    fv = fv * (1 - .10 * sm(ang, 90, 150))[:, None]                                                                  # 뒷목·옆목은 조금 어둡다 (형광등이 위에서)
    shadev = 1 - np.clip(cv / .003, -.5, 1.) * .38 * cav - under * sm(-N[:, 1], .25, .8)                              # 오목한 곳·아래를 보는 면은 어둡게
    # 머리카락: 덮개와 이어진 어두운 곳. 흰머리처럼 살과 밝기가 비슷하면 덮개만 믿는다
    hsel = (M.hair > .6) & (head > .5); hc = np.median(vc[hsel], 0) if hsel.sum() > 20 else sk * .2; ax = hc - sk
    # 덮개에서 머리 빛깔 정점만 밟아 닿는 곳은 거리와 상관없이 머리카락이다 (귀를 덮은 머리, 뺨 옆으로 내려온 긴 머리, 구레나룻).
    # 떨어져 있는 어두운 조각만 얼룩으로 보고 칠한다. 머리와 살의 빛깔이 거의 같으면 덮개만 믿는다
    raw = np.stack([np.bincount(M.inv, gaussian_filter(tex, (1.5, 1.5, 0))[py, px][:, i], len(P)) for i in range(3)], 1) / cnt[:, None]
    t = np.clip(((raw - sk) @ ax) / (ax @ ax + 1e-6), 0, 1) * (np.abs(ax).sum() > .15); t = np.maximum(t, ring(M.F, t, 1) * .8)
    hairv = hair_dist(M, k, (t > .42) | (M.hair > .08), M.hair > .3) < .9
    e = -dist(M, hairv) / k; nohair = sm(-e, .003, .010) * ~hairv; near = ring(M.F, hairv.astype(float), 2)
    # 1) 통째로 칠할 자리: 옆·뒤를 보는 면과 귀 (눈꼬리 6cm 밖). 눈·눈썹 꼬리·코·입은 뺀다
    face = (z > -.045) & (np.abs(x) < .062)
    wr = np.maximum(sm(ang, 40, 60), sm(np.abs(x), .058, .072)) * zone * ~face * nohair
    wr = smooth(M.F, wr, 1, np.full(len(P), .5))
    # 2) 밝기만 고를 자리: 비스듬한 뺨. 눈 둘레(눈썹 꼬리까지)와 코·입 둘레는 뺀다
    eye = (y > -.024) & (y < .040) & (np.abs(x) < .060)
    we = sm(ang, 18, 34) * zone * sm(np.abs(x), .030, .044) * ~eye * nohair     # 정면에서 보이는 뺨은 건드리지 않는다 (사진의 생기가 죽는다)
    we = smooth(M.F, we, 2, np.full(len(P), .5))
    vlow = smooth(M.F, vc, 3, np.full(len(P), .6)); r = np.clip((fv * shadev[:, None] + .02) / (vlow + .02), .72, 1.6); r = 1 + (r - 1) * (even * we)[:, None]
    A = np.hstack([wr[:, None], we[:, None], r, fv * shadev[:, None], near[:, None]])[M.inv]
    o = npr.raster(np.stack([c.UV[:, 0] * W, (1 - c.UV[:, 1]) * H], 1), np.zeros(len(c.P)), c.F, A, W, H); ok = ~np.isnan(o[..., 0]); o = np.nan_to_num(o)
    tp = np.clip(((gaussian_filter(tex, (1.5, 1.5, 0)) - sk) @ ax) / (ax @ ax + 1e-6), 0, 1) * (np.abs(ax).sum() > .15); guard = 1 - sm(tp, .35, .6) * np.clip(o[..., 8] * 1.5, 0, 1)   # 머리카락 가장자리의 가닥
    w = np.clip(o[..., 0] * 1.25, 0, 1) * ok * (mR > .22) * guard; wq = o[..., 1] * ok * guard; ratio = np.where(ok[..., None], o[..., 2:5], 1.); field = o[..., 5:8]
    # 살결: 고운 낟알 + 모공 크기의 얼룩 + 손바닥만 한 옅은 얼룩 (고르기만 하면 밀랍 같다)
    rng = np.random.default_rng(7); rn = lambda s: (lambda a: a / a.std())(gaussian_filter(rng.standard_normal((H, W)).astype(np.float32), s))
    tone = (.016 * rn(.7) + .020 * rn(2.2) + .022 * rn(7.)) * grain
    low = gaussian_filter(tex, (4, 4, 0)); fine = np.clip(tex - low, -clip, clip)
    out = tex * ratio
    # 비스듬한 뺨은 밝기를 고른 뒤에도 번진 조각이 남는다: 살빛을 반쯤 섞는다 (잔결은 더 남긴다)
    soft = field * (1 + tone)[..., None] + np.clip(tex - low, -.06, .06) * .8
    out = out + (soft - out) * (wq * mix)[..., None]
    new = field * (1 + tone)[..., None] + fine * keep
    out = out + (new - out) * w[..., None]
    dd, (iy, ix) = distance_transform_edt(~ok, return_indices=True); pad = (~ok) & (dd < 6); out[pad] = out[iy[pad], ix[pad]]
    print("%-7s side face: repaint %6d px, even %6d px" % (fid, int((w > .3).sum()), int((wq > .3).sum())))
    if dry:
        os.makedirs("sideface_prev", exist_ok=True); cen = (ey[0], ey[1] - .03 * k, ey[2] - .06 * k); rows = []; ys = (0, 25, 45, 90, -90, -45, -25)
        for t2 in (tex, out):
            rows.append(np.hstack([npr.view(c.P, c.F, yaw=b, center=cen, span=.30 * k, W=380, H=380, N=c.N, uv=c.UV, tex=t2) for b in ys]))
        hl = np.clip(tex * .45 + np.array([1., 0., 0.]) * w[..., None] + np.array([0., .6, 1.]) * (wq * (1 - w))[..., None], 0, 1)
        rows.append(np.hstack([npr.view(c.P, c.F, yaw=b, center=cen, span=.30 * k, W=380, H=380, N=c.N, uv=c.UV, tex=hl) for b in ys]))
        Image.fromarray(np.vstack(rows)).save(f"sideface_prev/{fid}.jpg", quality=90); return
    Image.fromarray((np.clip(out, 0, 1) * 255 + .5).astype(np.uint8)).save(path, quality=95, subsampling=0)
    # 재질: 살(R 1). 노멀: 얼룩 조각의 모서리가 굴곡으로 구워져 있다 → 편다
    h, ww = msk.shape[:2]; wm = np.asarray(Image.fromarray((w * 255).astype(np.uint8)).resize((ww, h), Image.BILINEAR)).astype(np.float32) / 255
    msk[..., 0] += (1 - msk[..., 0]) * wm; Image.fromarray((np.clip(msk, 0, 1) * 255 + .5).astype(np.uint8)).save(mpath, quality=95, subsampling=0)
    h, ww = nrm.shape[:2]; wn = np.asarray(Image.fromarray((w * 255).astype(np.uint8)).resize((ww, h), Image.BILINEAR)).astype(np.float32) / 255
    nrm += (np.array([.5, .5, 1.], np.float32) - nrm) * (wn * .6)[..., None]; Image.fromarray((np.clip(nrm, 0, 1) * 255 + .5).astype(np.uint8)).save(npath, quality=95, subsampling=0)


if __name__ == "__main__":
    a = sys.argv[1:]; dry = "-n" in a; a = [v for v in a if v != "-n"]; D = a[0]
    ids = a[1:] or sorted(os.path.basename(p)[:-6] for p in glob.glob(f"{D}/*.bytes"))
    for fid in ids:
        if fid in SKIP and not a[1:]: continue
        if not os.path.exists(f"{D}/{fid}_tex.jpg"): continue
        fix(D, fid, dry, **OPT.get(fid, {}))
