# 목과 옷깃의 경계를 고른다 (색·재질·노멀 지도만. sideface.py·hairline.py 다음).
# 사진에서 만든 텍스처는 살과 옷이 만나는 선이 톱니처럼 삐죽하다: 살빛 조각이 옷 위로 흘러내리고, 옷·그늘 조각이 목 위로 올라와 있다.
#  1) 정점마다 살인지 옷인지 가르고(머리카락은 빼고), 그 값을 메시를 따라 번지게 한 뒤 반에서 다시 자른다 → 톱니가 사라진 매끈한 선.
#  2) 새 선 위쪽에 남은 살 아닌 조각은 목 살빛(둘레 살에서 퍼뜨린 색 + 살결)으로, 아래쪽에 남은 살빛 조각과 선 가까운 얼룩은 옷 빛깔로 칠한다.
#  3) 선 바로 위 살에는 옷깃이 드리운 옅은 그늘을 넣는다.
# 선에서 먼 곳과 머리카락은 건드리지 않는다. 다시 돌리면 이미 고른 선이라 거의 바뀌지 않는다.
#   python neckline.py <Characters 폴더> [-n] [id ...]      -n: 쓰지 않고 미리보기만 (neckline_prev/<id>.jpg: 위 = 전, 가운데 = 후, 아래 = 칠한 자리(빨강 살, 파랑 옷))
import sys, os, glob, numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import npr
from PIL import Image
from scipy.ndimage import gaussian_filter, distance_transform_edt
from reshape import Model, sm, smooth
from hairline import dist, spread
from blotch import hair_dist, ring, mblur

LUM = np.array([.299, .587, .114])
SKIP = {"f_36", "f_44",    # 두건: 얼굴 둘레가 온통 천이라 목둘레 선이 따로 없다
        "f_30",            # 재질 지도로 가르면 셔츠 깃·양복 깃이 섞인 회색 띠가 목에 생긴다 (그대로가 낫다)
        "f_39"}            # 머리카락이 목둘레를 다 덮어 칠할 자리가 없다
OPT = {}   # 예: {"f_39": dict(top=.03)} — 턱 점이 높게 찍혀 입술이 목둘레로 잡힐 때 위 끝을 내린다


def fix(D, fid, dry=False, K=10, reach=.30, shade=.16, grain=1., fringe=.10, bymask=False, top=0.):
    M = Model(f"{D}/{fid}.bytes"); c = M.c; P = M.P; sp = c.spots; k = P[:, 1].max() / 1.74
    path = f"{D}/{fid}_tex.jpg"; tex = np.asarray(Image.open(path).convert("RGB")).astype(np.float32) / 255; H, W = tex.shape[:2]
    mpath = f"{D}/{fid}_msk.jpg"; msk = np.asarray(Image.open(mpath).convert("RGB")).astype(np.float32) / 255
    npath = f"{D}/{fid}_nrm.jpg"; nrm = np.asarray(Image.open(npath).convert("RGB")).astype(np.float32) / 255
    ey = (np.array(sp["eye_left"]) + np.array(sp["eye_right"])) / 2; ch = np.array(sp["mole_chin"])
    N = npr.normals(P, M.F); N = N if (N * c.N[M.first]).sum(1).mean() > 0 else -N
    head = M.weight(lambda n: n in ("Head", "Neck")); ang = np.degrees(np.arctan2(np.abs(N[:, 0]), N[:, 2]))
    x = (P[:, 0] - ey[0]) / k; y = (P[:, 1] - ch[1]) / k; z = (P[:, 2] - ey[2]) / k                                  # y: 턱끝에서 위로 +
    px = np.clip((c.UV[:, 0] * W).astype(int), 0, W - 1); py = np.clip(((1 - c.UV[:, 1]) * H).astype(int), 0, H - 1)
    cnt = np.bincount(M.inv, minlength=len(P)).astype(float); full = np.ones(len(P))
    vert = lambda a: (np.stack([np.bincount(M.inv, a[py, px][:, i], len(P)) for i in range(a.shape[2])], 1) if a.ndim == 3 else np.bincount(M.inv, a[py, px], len(P))) / (cnt[:, None] if a.ndim == 3 else cnt)
    # 살빛: 앞얼굴의 밝은 살
    lum = tex @ LUM; chroma = lambda a: a / (a.sum(-1, keepdims=True) + 1e-3)
    face = (head[M.inv] > .5) & (ang[M.inv] < 35) & (y[M.inv] > .0) & (y[M.inv] < .16) & (M.hair[M.inv] < .2); l0 = lum[py, px]; face &= l0 > np.percentile(l0[face], 25)
    sk = np.median(tex[py, px][face], 0); skl = sk @ LUM
    dc = np.abs(chroma(tex) - chroma(sk)).sum(-1); skinpx = (sm(lum / skl, .18, .30) * (1 - sm(dc, .14, .22)) * sm(tex[..., 0] - tex[..., 2], .02, .05)).astype(np.float32)
    # 옷이 살빛(갈색·베이지·붉은빛)이거나 어두우면 빛깔로는 못 가른다 (옷이 살로, 또는 통째로 머리카락으로 잡힌다: f_20·f_24·f_27·f_28·f_30·f_39·f_43·f_46).
    # 그때는 bymask: 재질 지도(살 1, 머리 .5, 옷 0)로 가르고, 칠할 조각은 "살빛과 옷 빛깔 가운데 어느 쪽에 가까운가" 로 고른다
    mR = np.asarray(Image.fromarray((msk[..., 0] * 255).astype(np.uint8)).resize((W, H), Image.BILINEAR)).astype(np.float32) / 255
    if bymask: skinpx = (sm(mR, .62, .85) * sm(lum / skl, .18, .30)).astype(np.float32)
    vs = vert(gaussian_filter(skinpx, 1.2)); vc = vert(mblur(tex, skinpx + 1e-3, 3.)); raw = vert(gaussian_filter(tex, (1.5, 1.5, 0)))
    # 머리카락 (sideface.py 와 같은 방법): 덮개와 이어진 머리 빛깔 정점
    hsel = (M.hair > .6) & (head > .5); hc = np.median(vc[hsel], 0) if hsel.sum() > 20 else sk * .2; ax = hc - sk
    t = np.clip(((raw - sk) @ ax) / (ax @ ax + 1e-6), 0, 1) * (np.abs(ax).sum() > .15)
    if bymask: mv = vert(mR); t = t * (mv > .25) * (mv < .8)                                                       # 어두운 옷도, 그늘진 목 살도 머리카락이 아니다
    t = np.maximum(t, ring(M.F, t, 1) * .8)
    hairv = hair_dist(M, k, (t > .42) | (M.hair > .08), M.hair > .3) < .9
    nohair = sm(dist(M, hairv) / k, .004, .012) * ~hairv
    # 목둘레: 턱 아래(옆·뒤는 귓불 높이까지), 팔은 뺀다
    r = np.hypot(x, z + .06)
    up = .06 * sm(ang, 50, 80) * sm(-z, .03, .06)                                                                   # 옆·뒤는 귓불 높이까지 (코·입 옆은 아니다)
    if bymask: up = up * .3                                                                                        # 재질 지도는 볼 주름도 살이 아니라고 해서, 귀 밑 볼까지 올리면 얼굴에 칠한다 (f_30)
    area = sm(-y - top, -.012 - up, .004 - up) * (1 - sm(-y, .17, .20)) * (1 - sm(r, .15, .18))
    arm = M.weight(lambda n: any(s in n for s in ("Arm", "Hand", "Elbow", "Wrist", "Finger"))); area *= 1 - sm(arm, .3, .6)
    # 1) 살/옷을 번지게 한 뒤 반에서 자른다 (머리카락은 빈칸)
    valid = (~hairv).astype(float); num = vs * valid; den = valid.copy()
    for _ in range(K): num = smooth(M.F, num, 1, full); den = smooth(M.F, den, 1, full)
    s = np.where(den > .05, num / (den + 1e-6), vs)
    # 살빛·옷 빛깔: 선에서 떨어진 제 쪽에서 퍼뜨린다
    seedS = (vs > .8) & (s > .8) & ~hairv & (area > .2) & ((vc @ LUM) / skl > .55)
    seedC = (vs < .15) & (s < .2) & ~hairv & (y < .0) & (y > -.26) & (arm < .3)
    if (seedS.sum() < 30 or seedC.sum() < 30) and not bymask: return fix(D, fid, dry, max(K, 30), max(reach, .36), shade, grain, fringe, True, top)   # 재질 지도는 선이 날카로워 더 넓게 번지게
    if seedS.sum() < 30 or seedC.sum() < 30: print("%-7s neckline: 살·옷을 못 찾음 (살 %d, 옷 %d)" % (fid, seedS.sum(), seedC.sum())); return
    fS, _ = spread(M.F, vc, seedS, 60); fS = smooth(M.F, fS, 6, np.full(len(P), .6))
    fC, _ = spread(M.F, smooth(M.F, raw, 2, np.full(len(P), .5)), seedC, 40)
    base = smooth(M.F, P, 8, np.full(len(P), .6)); cv = ((base - P) * N).sum(1) / k; cv = smooth(M.F, cv, 1, np.full(len(P), .5))
    shadev = 1 - np.clip(cv / .003, -.5, 1.) * .30 - .14 * sm(-N[:, 1], .25, .8)
    gate = area * nohair * (1 - sm(np.abs(s - .5), reach, reach + .07))
    gate = smooth(M.F, gate, 1, np.full(len(P), .5))
    if os.environ.get("NKDBG"): print("  dbg hairv %d/%d area>.5 %d nohair&area %d band %d gate>.3 %d seedS %d seedC %d" % (hairv.sum(), len(P), (area > .5).sum(), ((area > .5) & (nohair > .5)).sum(), ((area > .5) & (np.abs(s - .5) < reach)).sum(), (gate > .3).sum(), seedS.sum(), seedC.sum()))
    A = np.hstack([s[:, None], gate[:, None], fS * shadev[:, None], fC, ring(M.F, hairv.astype(float), 2)[:, None]])[M.inv]
    o = npr.raster(np.stack([c.UV[:, 0] * W, (1 - c.UV[:, 1]) * H], 1), np.zeros(len(c.P)), c.F, A, W, H); ok = ~np.isnan(o[..., 0]); o = np.nan_to_num(o)
    sp_, g, fs, fc, near = o[..., 0], o[..., 1] * ok, o[..., 2:5], o[..., 5:8], o[..., 8]
    tp = np.clip(((gaussian_filter(tex, (1.5, 1.5, 0)) - sk) @ ax) / (ax @ ax + 1e-6), 0, 1) * (np.abs(ax).sum() > .15); g = g * (1 - sm(tp, .35, .6) * np.clip(near * 1.5, 0, 1))
    side = sm(sp_, .47, .53)                                                                                        # 1 = 살 쪽
    rng = np.random.default_rng(11); rn = lambda q: (lambda a: a / a.std())(gaussian_filter(rng.standard_normal((H, W)).astype(np.float32), q))
    tone = (.016 * rn(.7) + .020 * rn(2.2) + .022 * rn(7.)) * grain
    low = gaussian_filter(tex, (4, 4, 0)); fine = tex - low
    # 2) 살 쪽: 살이 아닌 조각과, 살이어도 둘레보다 많이 어두운 얼룩 → 살빛
    dim = 1 - sm(lum / (fs @ LUM + 1e-3), .62, .82)
    ws = g * side * np.maximum(1 - skinpx, dim)
    newS = fs * (1 + tone)[..., None] + np.clip(fine, -.03, .03) * .3
    # 옷 쪽: 살빛 조각은 어디든, 옷보다 어두운 테두리는 선 가까이에서만 → 옷 빛깔
    off = sm(fc @ LUM - lum, fringe, fringe + .10) * (1 - sm(np.abs(sp_ - .5), .10, .20))          # 옷보다 어두운 테두리만 (줄무늬 깃·안에 입은 옷은 둔다)
    wc = g * (1 - side) * np.maximum(skinpx, off)
    if bymask:
        tb = gaussian_filter(tex, (1.2, 1.2, 0)); dS = np.abs(tb - fs).sum(-1); dC = np.abs(tb - fc).sum(-1)
        ws = g * side * np.maximum(sm(dS - dC, .03, .12), dim * sm(dS - dC, -.05, .02))
        wc = g * (1 - side) * np.maximum(sm(dC - dS, .03, .12), off)
        band = (1 - sm(np.abs(sp_ - .5), .10, .30)) * .9                                                           # 빛깔로 못 고르니 선 가까운 띠는 통째로 제 쪽 빛깔
        ws = np.maximum(ws, g * side * band); wc = np.maximum(wc, g * (1 - side) * band)
    newC = fc * (1 + tone * .6)[..., None] + np.clip(fine, -.04, .04) * .5
    out = tex + (newS - tex) * ws[..., None]; out = out + (newC - out) * wc[..., None]
    # 3) 옷깃 그늘: 선 바로 위 살
    out = out * (1 - shade * g * side * (1 - sm(sp_, .53, .80)))[..., None]
    w = np.maximum(ws, wc)
    dd, (iy, ix) = distance_transform_edt(~ok, return_indices=True); pad = (~ok) & (dd < 6); out[pad] = out[iy[pad], ix[pad]]
    print("%-7s neckline%s: skin %6d px, cloth %6d px" % (fid, " (재질 지도)" if bymask else "", int((ws > .3).sum()), int((wc > .3).sum())), flush=True)
    if dry:
        os.makedirs("neckline_prev", exist_ok=True); cen = (ch[0], ch[1] - .07 * k, ey[2] - .08 * k); rows = []; ys = (0, 40, 90, 180, -90, -40)
        hl = np.clip(tex * .45 + np.array([1., 0., 0.]) * ws[..., None] + np.array([0., .5, 1.]) * wc[..., None], 0, 1)
        for t2 in (tex, out, hl):
            rows.append(np.hstack([npr.view(c.P, c.F, yaw=b, center=cen, span=.34 * k, W=380, H=380, N=c.N, uv=c.UV, tex=t2) for b in ys]))
        Image.fromarray(np.vstack(rows)).save(f"neckline_prev/{fid}.jpg", quality=90); return
    Image.fromarray((np.clip(out, 0, 1) * 255 + .5).astype(np.uint8)).save(path, quality=95, subsampling=0)
    # 재질: 살 1 / 옷 0. 노멀: 칠한 조각의 모서리 굴곡을 편다
    rs = lambda a, hw: np.asarray(Image.fromarray((np.clip(a, 0, 1) * 255).astype(np.uint8)).resize((hw[1], hw[0]), Image.BILINEAR)).astype(np.float32) / 255
    a, b = rs(ws, msk.shape[:2]), rs(wc, msk.shape[:2]); msk[..., 0] += (1 - msk[..., 0]) * a; msk[..., 0] *= 1 - b
    Image.fromarray((np.clip(msk, 0, 1) * 255 + .5).astype(np.uint8)).save(mpath, quality=95, subsampling=0)
    wn = rs(w, nrm.shape[:2]); nrm += (np.array([.5, .5, 1.], np.float32) - nrm) * (wn * .6)[..., None]
    Image.fromarray((np.clip(nrm, 0, 1) * 255 + .5).astype(np.uint8)).save(npath, quality=95, subsampling=0)


if __name__ == "__main__":
    a = sys.argv[1:]; dry = "-n" in a; a = [v for v in a if v != "-n"]; D = a[0]
    ids = a[1:] or sorted(os.path.basename(p)[:-6] for p in glob.glob(f"{D}/*.bytes"))
    for fid in ids:
        if fid in SKIP and not a[1:]: continue
        if not os.path.exists(f"{D}/{fid}_tex.jpg"): continue
        fix(D, fid, dry, **OPT.get(fid, {}))
