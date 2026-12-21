# 귀 위·귀 둘레 옆머리를 짧게 친 머리처럼 서서히 옅어지게 한다 (색·재질 지도만. hairline.py 다음, 한 번만 돌린다).
# 사진의 옆머리는 새까만 덩어리가 귀 둘레에서 칼로 자른 듯 끝난다. hairline.py 는 경계의 가는 띠만 가닥 잡음으로 풀어 1m 밖에서는 그대로 보였다.
# 여기서는 경계 안쪽 2~3cm 를 살빛 → 머리 빛깔로 차츰 짙어지게(밑은 살이 비치는 짧은 머리, 위는 원래 머리) 칠하고, 바깥쪽 6mm 남짓은 옅은 솜털로 둔다.
# 잔머리 층(NightHair.shader)은 사진의 색이 머리 빛깔이 아니면 잘리므로, 옅어진 자리에서는 층도 같이 빠져 두께 턱이 사라진다.
# 자리: 옆을 보는 머리(귀 위·관자놀이 뒤·귀 뒤). 앞얼굴·이마·목덜미·정수리는 건드리지 않는다.
# 주의: 경계를 지금 그림의 색으로 잡으므로 두 번 돌리면 경계가 안쪽으로 한 번 더 밀린다 (chin.py 처럼 한 번만).
#   python earfade.py <Characters 폴더> -tidy [-n] id ...   귀를 덮는 머리의 귀 둘레 정리 (아래 tidy)
#   python earfade.py <Characters 폴더> [-n] [id ...]      -n: 쓰지 않고 미리보기만 (earfade_prev/<id>.jpg: 위 = 전, 가운데 = 후, 아래 = 칠한 자리)
import sys, os, glob, numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import npr
from PIL import Image
from scipy.ndimage import gaussian_filter, distance_transform_edt
from reshape import Model, sm, smooth
from hairline import dist, spread, vnoise, LUM

# 민머리·모자·두건, 귀를 덮는 긴 머리·단발 (귀 위 경계가 보이지 않는다)
SKIP = {"f_29", "f_40", "f_44", "f_36", "f_05", "f_07", "f_27", "f_31", "f_39", "f_43"}
# 머리가 귀를 덮어 옅어진 자리가 구멍처럼 보인다: f_11 은 -tidy 로 귀 자리의 살빛 구멍만 메웠고 (12-22), f_17 은 그대로 둔다.
# f_23·하은은 귀 옆에 검은 조각이 남아 뺐다가, -tidy 로 조각을 걷은 뒤 따로 돌려 적용했다 (12-22). 다시 돌리지 않게 여기 남긴다
SKIP |= {"f_11", "f_17", "f_23", "haeun"}
OPT = {}


def fix(D, fid, dry=False, inner=.030, outer=.007, floor=.0, keep=.5, curve=2.2):
    M = Model(f"{D}/{fid}.bytes"); c = M.c; P = M.P; sp = c.spots; k = P[:, 1].max() / 1.74
    if M.hair.max() < .1: print("%-7s no hair cover" % fid); return
    path = f"{D}/{fid}_tex.jpg"; tex = np.asarray(Image.open(path).convert("RGB")).astype(np.float32) / 255; H, W = tex.shape[:2]
    mpath = f"{D}/{fid}_msk.jpg"; msk = np.asarray(Image.open(mpath).convert("RGB")).astype(np.float32) / 255
    mR = np.asarray(Image.fromarray((msk[..., 0] * 255).astype(np.uint8)).resize((W, H), Image.BILINEAR)).astype(np.float32) / 255
    ey = (np.array(sp["eye_left"]) + np.array(sp["eye_right"])) / 2
    N = npr.normals(P, M.F); N = N if (N * c.N[M.first]).sum(1).mean() > 0 else -N
    head = M.weight(lambda n: n in ("Head", "Neck")); ang = np.degrees(np.arctan2(np.abs(N[:, 0]), N[:, 2]))        # 0 = 정면, 90 = 옆, 180 = 뒤
    x = (P[:, 0] - ey[0]) / k; y = (P[:, 1] - ey[1]) / k; z = (P[:, 2] - ey[2]) / k
    px = np.clip((c.UV[:, 0] * W).astype(int), 0, W - 1); py = np.clip(((1 - c.UV[:, 1]) * H).astype(int), 0, H - 1)
    cnt = np.bincount(M.inv, minlength=len(P)).astype(float); bl = gaussian_filter(tex, (2, 2, 0))
    vc = np.stack([np.bincount(M.inv, bl[py, px][:, i], len(P)) for i in range(3)], 1) / cnt[:, None]
    vm = np.bincount(M.inv, mR[py, px], len(P)) / cnt
    hc = np.median(vc[(M.hair > .6) & (head > .5)], 0); fs = (head > .5) & (M.hair < .05) & (ang < 45) & (vm > .8) & (y > -.09) & (y < .05)
    sk = np.median(vc[fs & ((vc @ LUM) > np.percentile(vc[fs] @ LUM, 30))], 0); ax = hc - sk
    if (hc @ LUM) > .45 * (sk @ LUM): print("%-7s hair not dark enough, skipped" % fid); return
    t = np.clip(((vc - sk) @ ax) / (ax @ ax), 0, 1)
    hairv = ((t > .5) & (dist(M, M.hair > .3) < .03 * k) & (vm > .25)) | (M.hair > .6)
    # 머리카락 안의 밝은 점(윤기) 하나가 살로 잡히면 거기까지의 거리가 재어져 띠가 좁아진다: 외딴 점은 메운다
    hairv = smooth(M.F, hairv.astype(float), 3, np.full(len(P), .5)) > .5
    # hairline.dist 는 두 면이 함께 가진 모서리를 두 번 더해 거리를 두 배로 잰다 (다른 도구들이 그 값에 맞춰져 있어 그대로 둔다): 여기서 반으로
    e = (np.where(hairv, dist(M, ~hairv), -dist(M, hairv))) / k * .5                                                       # 경계까지 (m), 머리카락 안 +
    e = smooth(M.F, e, 2, np.full(len(P), .5))                                                                        # 정점 간격(1cm)의 계단을 편다
    sf, sd = spread(M.F, vc, (~hairv) & (e < -.004) & (e > -.03) & (vm > .8) & (t < .3) & (head > .3), 140)
    hf, hd = spread(M.F, vc, hairv & (e > .010) & (t > .7), 90)
    # 자리: 옆을 보는 머리. 높이는 귓불 위부터 눈 위 6cm 까지, 앞얼굴(관자놀이 앞)과 목덜미·뒤통수는 뺀다. 경계 바깥은 귓바퀴를 빼고
    wv = sm(head, .3, .7) * sm(ang, 48, 72) * (1 - sm(ang, 118, 142)) * sm(y, -.065, -.045) * (1 - sm(y, .05, .075)) * sm(-z, .035, .060) * (1 - sm(-z, .135, .160)) * (vm > .25)
    wv *= np.where(e < 0, 1 - sm(np.abs(x), .070, .078), 1.) * (sd > 1e-4) * (hd > .05)                         # 살빛은 머리카락 안 3cm 까지 퍼져야 한다 (.05 로 자르면 띠가 1cm 에서 끊긴다)
    wv = smooth(M.F, wv, 2, np.full(len(P), .5))
    A = np.hstack([wv[:, None], e[:, None], P / k, sf, hf])[M.inv]
    o = npr.raster(np.stack([c.UV[:, 0] * W, (1 - c.UV[:, 1]) * H], 1), np.zeros(len(c.P)), c.F, A, W, H); ok = ~np.isnan(o[..., 0]); o = np.nan_to_num(o)
    w = o[..., 0]; ee = o[..., 1]; pp = o[..., 2:5]; skin = o[..., 5:8]; hair = o[..., 8:11]
    n1 = vnoise(pp / np.array([.0022, .018, .0022])); n2 = vnoise(pp / np.array([.0075, .045, .0075]) + 31.7); n3 = vnoise(pp / .02 + 9.1)
    # 짙기: 바깥 outer 에서 0, 안쪽 inner 에서 1. 타래 잡음으로 등고선을 흔들고, 가운데 짙기에서는 가닥 잡음으로 살이 비친다
    d = sm(ee + (n3 - .5) * .010 + (n2 - .5) * .006, -outer, inner); d = floor + (1 - floor) * d ** curve
    d = np.clip(d + (n1 - .5) * 1.1 * d * (1 - d) * 2, 0, 1)
    win = 1 - sm(ee, inner, inner + .006); a = np.clip(w * 1.3, 0, 1) * win * sm(ee, -outer - .004, -outer) * ok
    low = gaussian_filter(tex, (3, 3, 0)); fine = np.clip(tex - low, -.04, .04)
    skin = skin * (1 - .22 * sm(ee, -.004, .012))[..., None]                                                           # 머리카락 밑의 살은 그늘
    hair = hair * (.82 + .36 * n1)[..., None]
    new = skin * (1 - d)[..., None] + hair * d[..., None] + fine * keep
    out = tex + (new - tex) * a[..., None]
    dd, (iy, ix) = distance_transform_edt(~ok, return_indices=True); pad = (~ok) & (dd < 6); out[pad] = out[iy[pad], ix[pad]]
    print("%-7s earfade: %6d px" % (fid, int((a > .3).sum())), flush=True)
    if not (a > .3).any(): return
    if dry:
        os.makedirs("earfade_prev", exist_ok=True); cen = (ey[0], ey[1] - .01 * k, ey[2] - .08 * k); rows = []; ys = (60, 90, 120, -120, -90, -60)
        hl = np.clip(tex * .45 + np.array([1., 0., 0.]) * a[..., None], 0, 1)
        for t2 in (tex, out, hl):
            rows.append(np.hstack([npr.view(c.P, c.F, yaw=b, center=cen, span=.30 * k, W=380, H=380, N=c.N, uv=c.UV, tex=t2) for b in ys]))
        col = np.stack([sm(e, 0, .03), sm(-e, 0, .03), wv], 1)
        rows.append(np.hstack([npr.view(M.P, M.F, col=col, yaw=b, center=cen, span=.30 * k, W=380, H=380) for b in ys]))
        Image.fromarray(np.vstack(rows)).save(f"earfade_prev/{fid}.jpg", quality=90); return
    Image.fromarray((np.clip(out, 0, 1) * 255 + .5).astype(np.uint8)).save(path, quality=95, subsampling=0)
    # 재질: 살 1, 머리카락 .5
    h, ww = msk.shape[:2]; rs = lambda v: np.asarray(Image.fromarray((np.clip(v, 0, 1) * 255).astype(np.uint8)).resize((ww, h), Image.BILINEAR)).astype(np.float32) / 255
    am = rs(a); mm = rs(d)
    msk[..., 0] += ((1 - .5 * mm) - msk[..., 0]) * am; Image.fromarray((np.clip(msk, 0, 1) * 255 + .5).astype(np.uint8)).save(mpath, quality=95, subsampling=0)


# 귀를 덮는 머리의 귀 둘레 정리 (12-22): 살 위에 떠 있는 검은 조각은 살빛으로, 머리카락 속에 뚫린 살빛 구멍은 머리 빛깔로 메운다.
# 머리카락인지를 정점마다 고르게 편 값(g)으로 큰 모양만 남기고, 그 모양과 어긋나는 픽셀만 다시 칠한다 (neckline.py 와 같은 생각). earfade 앞에 한 번.
# f_11: 귀를 덮은 바가지 머리인데 사진에서는 귀 자리가 검은 조각과 살빛 구멍으로 얼룩졌다. 살로 고르면 넓은 민자리가 되므로 머리 빛깔로만 메운다
TIDY = {"f_11": dict(lo=-1., hi=.45, ylo=-.072, reach=.10)}


def tidy(D, fid, dry=False, K=5, lo=.38, hi=.62, ylo=-.075, reach=.03):
    M = Model(f"{D}/{fid}.bytes"); c = M.c; P = M.P; sp = c.spots; k = P[:, 1].max() / 1.74
    path = f"{D}/{fid}_tex.jpg"; tex = np.asarray(Image.open(path).convert("RGB")).astype(np.float32) / 255; H, W = tex.shape[:2]
    mpath = f"{D}/{fid}_msk.jpg"; msk = np.asarray(Image.open(mpath).convert("RGB")).astype(np.float32) / 255
    mR = np.asarray(Image.fromarray((msk[..., 0] * 255).astype(np.uint8)).resize((W, H), Image.BILINEAR)).astype(np.float32) / 255
    ey = (np.array(sp["eye_left"]) + np.array(sp["eye_right"])) / 2
    N = npr.normals(P, M.F); N = N if (N * c.N[M.first]).sum(1).mean() > 0 else -N
    head = M.weight(lambda n: n in ("Head", "Neck")); ang = np.degrees(np.arctan2(np.abs(N[:, 0]), N[:, 2]))
    x = (P[:, 0] - ey[0]) / k; y = (P[:, 1] - ey[1]) / k; z = (P[:, 2] - ey[2]) / k
    px = np.clip((c.UV[:, 0] * W).astype(int), 0, W - 1); py = np.clip(((1 - c.UV[:, 1]) * H).astype(int), 0, H - 1)
    cnt = np.bincount(M.inv, minlength=len(P)).astype(float); bl = gaussian_filter(tex, (2, 2, 0))
    vc = np.stack([np.bincount(M.inv, bl[py, px][:, i], len(P)) for i in range(3)], 1) / cnt[:, None]
    vm = np.bincount(M.inv, mR[py, px], len(P)) / cnt
    hc = np.median(vc[(M.hair > .6) & (head > .5)], 0); fs = (head > .5) & (M.hair < .05) & (ang < 45) & (vm > .8) & (y > -.09) & (y < .05)
    sk = np.median(vc[fs & ((vc @ LUM) > np.percentile(vc[fs] @ LUM, 30))], 0); ax = hc - sk
    t = np.clip(((vc - sk) @ ax) / (ax @ ax), 0, 1)
    side = sm(np.abs(x), .045, .060)                                                                                   # 귓바퀴는 면이 제각각이라 방향(ang)으로는 빠진다: 자리로 잡는다
    raw = np.where((dist(M, M.hair > .3) < reach * k) & (vm > .25), t, 0.)     # reach: 머리 가중치에서 얼마나 멀리까지 (dist 는 두 배로 잰다). 귀를 덮은 머리는 가중치 밖에 있다; raw = np.maximum(raw, (M.hair > .6) * 1.)
    g = smooth(M.F, raw, K, np.full(len(P), .5))
    sf, sd = spread(M.F, vc, (g < .2) & (vm > .8) & (t < .3) & (head > .3), 140)
    hf, hd = spread(M.F, vc, (g > .8) & (t > .7), 220)
    wv = sm(head, .3, .7) * side * sm(y, ylo, ylo + .02) * (1 - sm(y, .03, .05)) * sm(-z, .025, .045) * (1 - sm(-z, .135, .160)) * (vm > .25) * ((sd > 1e-4) | (lo < 0)) * (hd > 1e-4)
    wv = smooth(M.F, wv, 2, np.full(len(P), .5))
    A = np.hstack([wv[:, None], g[:, None], P / k, sf, hf])[M.inv]
    o = npr.raster(np.stack([c.UV[:, 0] * W, (1 - c.UV[:, 1]) * H], 1), np.zeros(len(c.P)), c.F, A, W, H); ok = ~np.isnan(o[..., 0]); o = np.nan_to_num(o)
    w = np.clip(o[..., 0] * 1.3, 0, 1) * ok; gg = o[..., 1]; pp = o[..., 2:5]; skin = o[..., 5:8]; hair = o[..., 8:11]
    if lo < 0: hair = np.broadcast_to(hc, hair.shape)                                                                 # 메우기만 할 때는 머리 빛깔 그대로 (퍼뜨린 색은 귀 그늘의 갈색이 섞인다)
    n1 = vnoise(pp / np.array([.0022, .018, .0022])); n3 = vnoise(pp / .02 + 9.1); gg = gg + (n3 - .5) * .10 + (n1 - .5) * .08
    tp = np.clip(((bl - sk) @ ax) / (ax @ ax), 0, 1)
    ah = w * sm(gg, hi, hi + .12) * (1 - sm(tp, .35, .65)); asn = w * (1 - sm(gg, lo - .12, lo)) * sm(tp, .35, .65)
    low = gaussian_filter(tex, (3, 3, 0)); fine = np.clip(tex - low, -.04, .04)
    out = tex + (hair * (.82 + .36 * n1)[..., None] + fine * .5 - tex) * ah[..., None]
    out = out + (skin * .9 + fine * .5 - out) * asn[..., None]
    dd, (iy, ix) = distance_transform_edt(~ok, return_indices=True); pad = (~ok) & (dd < 6); out[pad] = out[iy[pad], ix[pad]]
    print("%-7s tidy: hair %6d px, skin %6d px" % (fid, int((ah > .3).sum()), int((asn > .3).sum())), flush=True)
    if dry:
        os.makedirs("earfade_prev", exist_ok=True); cen = (ey[0], ey[1] - .01 * k, ey[2] - .08 * k); rows = []; ys = (60, 90, 120, -120, -90, -60)
        hl = np.clip(tex * .45 + np.array([1., 0., 0.]) * asn[..., None] + np.array([0., .6, 1.]) * ah[..., None], 0, 1)
        for t2 in (tex, out, hl):
            rows.append(np.hstack([npr.view(c.P, c.F, yaw=b, center=cen, span=.30 * k, W=380, H=380, N=c.N, uv=c.UV, tex=t2) for b in ys]))
        Image.fromarray(np.vstack(rows)).save(f"earfade_prev/{fid}_tidy.jpg", quality=90); return
    Image.fromarray((np.clip(out, 0, 1) * 255 + .5).astype(np.uint8)).save(path, quality=95, subsampling=0)
    h, ww = msk.shape[:2]; rs = lambda v: np.asarray(Image.fromarray((np.clip(v, 0, 1) * 255).astype(np.uint8)).resize((ww, h), Image.BILINEAR)).astype(np.float32) / 255
    msk[..., 0] += (.5 - msk[..., 0]) * rs(ah); msk[..., 0] += (1 - msk[..., 0]) * rs(asn)
    Image.fromarray((np.clip(msk, 0, 1) * 255 + .5).astype(np.uint8)).save(mpath, quality=95, subsampling=0)


if __name__ == "__main__":
    a = sys.argv[1:]; dry = "-n" in a; td = "-tidy" in a; a = [v for v in a if v not in ("-n", "-tidy")]; D = a[0]
    if td:
        for fid in a[1:]: tidy(D, fid, dry, **TIDY.get(fid, {}))
        sys.exit()
    ids = a[1:] or sorted(os.path.basename(p)[:-6] for p in glob.glob(f"{D}/*.bytes"))
    for fid in ids:
        if fid in SKIP and not a[1:]: continue
        if not os.path.exists(f"{D}/{fid}_tex.jpg"): continue
        fix(D, fid, dry, **OPT.get(fid, {}))
