# 손님 한 명씩의 손질 (neck.py·neck front·neck even 다음, maps.py 앞). 여러 번 돌리면 겹치므로 한 번만.
#   python touch.py <Characters 폴더> [id ...]
import sys, os, numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
from PIL import Image
from reshape import Model, sm, smooth

LUM = np.array([.299, .587, .114])


def gray_hair(D, fid, keep=.12):
    """머리카락 빛깔을 뺀다: 앞은 흰머리인데 옆·뒤는 누렇게 나온 손님 (색만)"""
    import npr
    from scipy.ndimage import distance_transform_edt
    M = Model(f"{D}/{fid}.bytes"); c = M.c; path = f"{D}/{fid}_tex.jpg"; tex = np.asarray(Image.open(path).convert("RGB")).astype(np.float32) / 255; H, W = tex.shape[:2]
    o = npr.raster(np.stack([c.UV[:, 0] * W, (1 - c.UV[:, 1]) * H], 1), np.zeros(len(c.P)), c.F, M.hair[M.inv][:, None], W, H); ok = ~np.isnan(o[..., 0])
    w = np.zeros((H, W), np.float32); w[ok] = sm(o[ok][:, 0], .35, .7)
    dd, (iy, ix) = distance_transform_edt(~ok, return_indices=True); pad = (~ok) & (dd < 6); w[pad] = w[iy[pad], ix[pad]]
    g = (tex @ LUM)[..., None] * np.array([.99, 1., 1.03]); out = tex + (g - tex) * (w * (1 - keep))[..., None]
    Image.fromarray((np.clip(out, 0, 1) * 255 + .5).astype(np.uint8)).save(path, quality=95, subsampling=0); print(fid, "hair greyed: %d px" % (w > .5).sum())


def flat_back(D, fid, back=.85, front=.5):
    """부푼 점퍼의 등·아랫배 혹을 누른다: 어깨뼈 높이와 밑단을 잇는 곧은 선보다 튀어나온 만큼"""
    M = Model(f"{D}/{fid}.bytes"); P = M.P; J = M.J; y = P[:, 1]; z = P[:, 2]
    arm = M.weight(lambda n: "Arm" in n or "Hand" in n or "Shoulder" in n); body = M.weight(lambda n: n in ("Hips", "Spine", "Chest"))
    y0 = J["Hips"][1] + .01; y1 = J["Chest"][1] + .10; t = (body > .5) & (arm < .3) & (np.abs(P[:, 0]) < .19)
    ys = np.arange(y0, y1 + .005, .01); zb = np.array([np.percentile(z[t & (np.abs(y - v) < .012)], 4) for v in ys]); zf = np.array([np.percentile(z[t & (np.abs(y - v) < .012)], 96) for v in ys])
    cz = (zb + zf) / 2; u = (ys - y0) / (y1 - y0); tb = zb[0] + (zb[-1] - zb[0]) * u; tf = zf[0] + (zf[-1] - zf[0]) * u
    eb = np.clip(tb - zb, 0, None) * back; ef = np.clip(zf - tf, 0, None) * front
    print(fid, "back bulge max %.1f cm, front %.1f cm" % (np.clip(tb - zb, 0, None).max() * 100, np.clip(zf - tf, 0, None).max() * 100))
    I = lambda a: np.interp(y, ys, a); c_, zb_, zf_ = I(cz), I(zb), I(zf); inr = sm(y, y0 - .03, y0 + .02) * (1 - sm(y, y1 - .02, y1 + .03)) * (body > .3) * (1 - sm(arm, .2, .6))
    dz = np.where(z < c_, I(eb) * np.clip((c_ - z) / np.maximum(c_ - zb_, 1e-3), 0, 1.2), -I(ef) * np.clip((z - c_) / np.maximum(zf_ - c_, 1e-3), 0, 1.2)) * inr
    d = np.zeros_like(P); d[:, 2] = dz; d = smooth(M.F, d, 6, np.clip(smooth(M.F, (np.abs(dz) > 1e-5).astype(float), 3) * 1.5, 0, 1) * .6); M.save(P + d)


def slim_neck(D, fid, rx=.046, rz=.053, low=.075):
    """목을 두른 깃 뭉치(고리 모양으로 튀어나온 곳)를 목 굵기로 누른다: 목 둘레 타원 밖 1~2배 사이를 안으로 당긴다"""
    import neck
    M = Model(f"{D}/{fid}.bytes"); m = neck.measure(M, D, fid); P = M.P; y = P[:, 1]; d = m["chin"] - y; k = P[:, 1].max() / 1.74
    grow = 1 + .30 * sm(d, .035, low + .02)                                   # 아래로 갈수록 조금 굵게 (어깨로 이어진다)
    dx = P[:, 0] - m["x0"]; dz = P[:, 2] - m["cz"]; s = np.hypot(dx / (rx * k * grow), dz / (rz * k * grow))
    s2 = np.where(s < 1, s, np.where(s < 2, 1 + (s - 1) ** 2, s)); arm = M.weight(lambda n: "Arm" in n or "Hand" in n)
    up = .028 * sm(m["th"], 45, 85)                                         # 옆·뒤는 턱선 위(귀 밑)까지: 고리가 턱 옆으로 올라와 있다
    w = sm(d + up, .004, .022) * (1 - sm(d, low, low + .045)) * (M.hair < .3) * (1 - sm(arm, .2, .6)); f = 1 + (s2 / np.maximum(s, 1e-6) - 1) * w
    Q = P.copy(); Q[:, 0] = m["x0"] + dx * f; Q[:, 2] = m["cz"] + dz * f
    mv = np.linalg.norm(Q - P, axis=1); print(fid, "neck ring pressed: max %.1f cm, %d verts" % (mv.max() * 100, (mv > .002).sum()))
    ws = np.clip(smooth(M.F, (mv > 5e-4).astype(float), 3) * 1.5, 0, 1) * (M.hair < .3); Q = P + smooth(M.F, Q - P, 4, ws * .6); Q = smooth(M.F, Q, 5, ws * .7 * sm(d + up, .012, .03)); M.save(Q)


def side_face(D, fid, back=.82, lips=.006, under=.012, nape=.022):
    """옆모습 손질 (relief.py 다음): 뒤로 부푼 뒷머리를 당기고, 코만큼 나온 입을 넣고, 턱 밑·목 앞을 뒤로 물린다"""
    M = Model(f"{D}/{fid}.bytes"); P = M.P; sp = M.c.spots; k = P[:, 1].max() / 1.74
    ey = (np.array(sp["eye_left"]) + np.array(sp["eye_right"])) / 2; x = (P[:, 0] - ey[0]) / k; y = (P[:, 1] - ey[1]) / k; z = (P[:, 2] - ey[2]) / k
    head = M.weight(lambda n: n in ("Head", "Neck"))
    wm = sm(y, -.115, -.095) * (1 - sm(y, -.05, -.04)) * sm(z, -.045, -.02) * (1 - sm(np.abs(x), .03, .05)) * (M.hair < .3); Q = smooth(M.F, P, 8, wm * .6)   # 입·턱의 패인 곳
    zc = -.11; wb = sm(y, -.045, .0) * sm(-(z - zc), 0, .03) * sm(head, .3, .7); Q[:, 2] += (zc + (z - zc) * back - z) * wb * k          # 뒷머리
    wl = np.exp(-((y + .062) / .016) ** 2 - (x / .028) ** 2) * sm(z, -.03, .0) * (M.hair < .3); Q[:, 2] -= lips * k * wl                   # 입
    wu = np.exp(-((y + .128) / .030) ** 2) * (1 - sm(np.abs(x), .035, .075)) * sm(z, -.07, -.03) * (M.hair < .3) * sm(head, .2, .6); Q[:, 2] -= under * k * wu   # 턱 밑
    arm = M.weight(lambda n: "Arm" in n or "Shoulder" in n); wn = np.exp(-((y + .085) / .038) ** 2) * sm(-z, .085, .11) * sm(head, .2, .6) * (1 - sm(arm, .1, .4)); Q[:, 2] -= nape * k * wn   # 뒷목: 앞뒤로 얇아 뒷머리가 선반처럼 나와 있다
    d = smooth(M.F, Q - P, 3, np.full(len(P), .5)); mv = np.linalg.norm(d, axis=1); print(fid, "side face: max %.1f mm" % (mv.max() * 1000)); M.save(P + d)


def chin_fwd(D, fid, y0=-.094, amp=.016, sy=.011, sx=.026):
    """턱끝을 앞으로 내민다 (reshape.py jaw 다음): 입술에서 목까지 한 비탈로 이어져 턱이 안 보이는 손님 (f_26).
    눈 아래 y0 둘레 턱끝 덩어리(앞쪽 절반)를 통째로 앞으로 옮겨 턱 밑 면이 생기게 한다"""
    M = Model(f"{D}/{fid}.bytes"); P = M.P; sp = M.c.spots; k = P[:, 1].max() / 1.74
    ey = (np.array(sp["eye_left"]) + np.array(sp["eye_right"])) / 2; x = (P[:, 0] - ey[0]) / k; y = (P[:, 1] - ey[1]) / k; z = (P[:, 2] - ey[2]) / k
    head = M.weight(lambda n: n in ("Head", "Neck"))
    w = np.exp(-((y - y0) / sy) ** 4 * .5 - ((y - y0) / (sy * 1.6)) ** 2) * np.exp(-(x / sx) ** 4) * sm(z, -.07, -.04) * (M.hair < .3) * sm(head, .2, .6)
    d = np.zeros_like(P); d[:, 2] = amp * k * w; d = smooth(M.F, d, 4, np.full(len(P), .5))
    print(fid, "chin forward: max %.1f mm, %d verts > 3mm" % (d[:, 2].max() * 1000, (d[:, 2] > .003).sum())); M.save(P + d, M.lock_points())


def slim_face(D, fid, keep=.030, k=.80, neck=.5):
    """볼·턱 옆을 가운데로 당긴다 (f_16): 눈·코·입이 작고 얼굴 옆이 넓어 납작하게 눌려 보이는 손님.
    눈 아래부터 턱까지 가운데에서 keep 보다 먼 곳만 그 바깥 폭을 k 배로 (이목구비는 그대로), 목은 neck 만큼만. 머리 가닥도 같이"""
    M = Model(f"{D}/{fid}.bytes"); P = M.P; sp = M.c.spots; kk = P[:, 1].max() / 1.74
    ey = (np.array(sp["eye_left"]) + np.array(sp["eye_right"])) / 2

    def move(Q):
        x = (Q[:, 0] - ey[0]) / kk; y = (Q[:, 1] - ey[1]) / kk; z = (Q[:, 2] - ey[2]) / kk
        wy = sm(-y, .005, .055) * (1 - (1 - neck) * sm(-y, .105, .135)) * (1 - sm(-y, .17, .20))
        w = wy * sm(z, -.085, -.050)
        ax = np.abs(x); nx = np.where(ax > keep, keep + (ax - keep) * k, ax) * np.sign(x)
        R = Q.copy(); R[:, 0] += (nx - x) * w * kk; return R
    Q = move(P); d = smooth(M.F, Q - P, 2, np.full(len(P), .5)); lk = M.lock_points()
    print(fid, "slim face: max %.1f mm" % (np.abs(d[:, 0]).max() * 1000)); M.save(P + d, move(lk) if lk is not None else None)


def long_face(D, fid, y0=-.030, y1=-.085, add=.008, low=.19):
    """아래 얼굴을 늘인다 (slim_face 다음, f_16): 눈·코·입이 작고 턱이 높아 얼굴이 위아래로 눌려 보이는 손님.
    코 밑(y0)에서 턱끝(y1)까지를 add 만큼 아래로 늘이고, 턱 밑·목 앞은 그만큼 내렸다가 옷깃(눈 아래 low)에서 0 으로. 앞쪽 절반만"""
    M = Model(f"{D}/{fid}.bytes"); P = M.P; sp = M.c.spots; kk = P[:, 1].max() / 1.74
    ey = (np.array(sp["eye_left"]) + np.array(sp["eye_right"])) / 2
    y = (P[:, 1] - ey[1]) / kk; z = (P[:, 2] - ey[2]) / kk
    t = np.clip((y0 - y) / (y0 - y1), 0, 1); t = t * t * (3 - 2 * t)
    t *= 1 - sm(-y, -y1 + .03, low)
    head = M.weight(lambda n: n in ("Head", "Neck")); arm = M.weight(lambda n: "Arm" in n or "Shoulder" in n)
    w = t * sm(z, -.09, -.055) * (1 - sm(arm, .1, .4))
    d = np.zeros_like(P); d[:, 1] = -add * kk * w; d = smooth(M.F, d, 2, np.full(len(P), .5))
    print(fid, "long face: max %.1f mm" % (-d[:, 1].min() * 1000)); M.save(P + d, M.lock_points())


def side_tone(D, fid, ear=.82, back=.92, grain=.014, cav=.35, seed=7):
    """옆얼굴이 가면처럼 밋밋한 손님 (police, sideskin 다음·maps 앞, 색만): 귀가 얼굴보다 밝고 귓바퀴 안이 안 보인다.
    귀는 ear 배로 어둡게 하고 오목한 곳(귓바퀴 안·귀 뒤)에 그늘을, 뺨 옆은 뒤로 갈수록 back 배로, 둘 다 잔 결(grain)을 넣는다"""
    import npr
    from scipy.ndimage import gaussian_filter, distance_transform_edt
    M = Model(f"{D}/{fid}.bytes"); c = M.c; sp = c.spots; kk = M.P[:, 1].max() / 1.74
    path = f"{D}/{fid}_tex.jpg"; tex = np.asarray(Image.open(path).convert("RGB")).astype(np.float32) / 255; H, W = tex.shape[:2]
    msk = np.asarray(Image.open(f"{D}/{fid}_msk.jpg").convert("RGB").resize((W, H), Image.BILINEAR))[..., 0] / 255.
    N = npr.normals(M.P, M.F); N = N if (N * c.N[M.first]).sum(1).mean() > 0 else -N
    nb = np.zeros_like(M.P); cnt = np.zeros(len(M.P))
    for i, j in ((0, 1), (1, 2), (2, 0), (1, 0), (2, 1), (0, 2)): np.add.at(nb, M.F[:, i], M.P[M.F[:, j]]); np.add.at(cnt, M.F[:, i], 1)
    cv = ((nb / np.maximum(cnt, 1)[:, None] - M.P) * N).sum(1) / kk; cv = np.clip(cv / (np.percentile(np.abs(cv), 95) + 1e-6), -1, 1)
    o = npr.raster(np.stack([c.UV[:, 0] * W, (1 - c.UV[:, 1]) * H], 1), np.zeros(len(c.P)), c.F, np.hstack([c.P, M.hair[M.inv][:, None], cv[M.inv][:, None]]), W, H); ok = ~np.isnan(o[..., 0]); q = o[ok]
    ey = (np.array(sp["eye_left"]) + np.array(sp["eye_right"])) / 2; p = (q[:, :3] - ey) / kk; x = np.abs(p[:, 0]); y = p[:, 1]; z = p[:, 2]
    skin = sm(msk[ok], .5, .7) * (1 - sm(q[:, 3], .2, .4))
    w_ear = sm(x, .052, .064) * sm(-z, .066, .078) * sm(y, -.058, -.045) * (1 - sm(y, .03, .042)) * skin
    w_side = sm(x, .040, .058) * sm(-z, .02, .045) * sm(y, -.095, -.075) * (1 - sm(y, .02, .04)) * skin * (1 - w_ear)
    depth = np.clip((-z - .02) / .06, 0, 1)
    rng = np.random.default_rng(seed); g = np.zeros((H, W), np.float32)
    nz = gaussian_filter(rng.standard_normal((H, W)).astype(np.float32), .8) + .5 * gaussian_filter(rng.standard_normal((H, W)).astype(np.float32), 2.5)
    nz = (nz / nz[ok].std())[ok]
    f_ear = ear * (1 - cav * np.clip(q[:, 4], 0, 1)) * (1 + grain * 1.3 * nz)
    f_side = (1 - (1 - back) * depth) * (1 + grain * nz)
    fac = 1 + (f_ear - 1) * w_ear + (f_side - 1) * w_side
    # 정면 사진의 밝은 빛이 옆으로 늘어난 얼룩: 둘레 살빛보다 밝은 만큼 누른다 (눈 앞면 뒤쪽, 가운데에서 3.5cm 밖)
    L = np.zeros((H, W), np.float32); L[ok] = tex[ok] @ LUM; sw = np.zeros((H, W), np.float32); sw[ok] = skin
    near = gaussian_filter(L * sw, 4) / (gaussian_filter(sw, 4) + 1e-4); wide = gaussian_filter(L * sw, 40) / (gaussian_filter(sw, 40) + 1e-4)
    w_hi = sm(x, .036, .048) * sm(-z, .010, .030) * sm(y, -.10, -.085) * (1 - sm(y, .015, .03)) * skin * (1 - w_ear)
    over = np.clip(near[ok] - wide[ok] - .015, 0, None); fac *= 1 - np.minimum(.18, w_hi * over * .9 / (near[ok] + .05))
    col = tex[ok] * fac[:, None]; res = tex.copy(); res[ok] = col
    wt = np.zeros((H, W), np.float32); wt[ok] = np.maximum(w_ear, w_side)
    dd, (iy, ix) = distance_transform_edt(~ok, return_indices=True); pad = (~ok) & (dd < 6) & (wt[iy, ix] > .03); res[pad] = res[iy[pad], ix[pad]]
    Image.fromarray((np.clip(res, 0, 1) * 255 + .5).astype(np.uint8)).save(path, quality=95, subsampling=0)
    print(fid, "side tone: ear %d px, side %d px" % ((w_ear > .5).sum(), (w_side > .5).sum()))


def neck_lump(D, fid, gain=.9, keep=1.5, low=-8., hi=45., top=62.):
    """한쪽 목 옆만 혹처럼 부푼 것을 누른다 (12-11 f_20: 왼쪽 목이 귀 아래부터 턱 밑까지 부풀어 정면 실루엣이 반대쪽보다 16mm 넓었다).
    목 축 둘레 원통 지도(각도·높이마다 가장 바깥 면까지 반지름)에서 반대쪽을 거울에 비춘 면보다 더 나온 만큼(keep mm 는 남긴다)을
    그 자리 정점에서 목 축 쪽으로 당긴다. 턱 밑 기준 low ~ hi mm 는 다, top(귀 높이)으로 갈수록 덜. 더 많이 나온 쪽만 고친다. 한 번만"""
    import neck, npr
    from scipy.ndimage import gaussian_filter, map_coordinates
    M = Model(f"{D}/{fid}.bytes"); m = neck.measure(M, D, fid); P = M.P; x0, cz, chin = m["x0"], m["cz"], m["chin"]; k = P[:, 1].max() / 1.74
    G, Y0, Y1 = 2., 100., -60.                                                 # 원통 지도: 1도·1mm 에 2칸, 턱 밑 기준 높이(mm)
    polar = lambda Q: (np.degrees(np.arctan2(Q[:, 0] - x0, -(Q[:, 2] - cz))), np.hypot(Q[:, 0] - x0, Q[:, 2] - cz))   # 0 = 뒤, ±90 = 옆, ±180 = 앞
    th, r = polar(P); F = M.F[np.ptp(th[M.F], axis=1) < 90]                    # 앞 가운데 이음매를 건너는 삼각형은 뺀다
    R = npr.raster(np.stack([(th + 180) * G, (Y0 - (P[:, 1] - chin) / k * 1000) * G], 1), -r, F, r[:, None], int(360 * G), int((Y0 - Y1) * G))[..., 0] / k * 1000
    dy = (np.arange(R.shape[0]) * -1 / G + Y0)[:, None]; band = sm(dy, low, low + 8) * (1 - sm(dy, hi, top))
    E = np.nan_to_num(R - R[:, ::-1]) * band                                   # 거울 쪽보다 더 나온 만큼 (mm)
    half = np.arange(R.shape[1]) / G - 180 < 0; ex = [E[:, ~half].clip(0).sum(), E[:, half].clip(0).sum()]; side = -1 if ex[1] > ex[0] else 1
    E = gaussian_filter(np.clip(E - keep, 0, None), 3 * G) * (half if side < 0 else ~half)[None]
    def move(Q):
        t, rr = polar(Q); d = map_coordinates(E, [(Y0 - (Q[:, 1] - chin) / k * 1000) * G, (t + 180) * G], order=1, mode="constant") * gain / 1000 * k
        u = np.stack([Q[:, 0] - x0, np.zeros(len(Q)), Q[:, 2] - cz], 1) / np.maximum(rr, 1e-6)[:, None]; return Q - u * d[:, None]
    arm = M.weight(lambda n: "Arm" in n or "Hand" in n); Q = move(P); Q = P + (Q - P) * (1 - sm(arm, .2, .5))[:, None]
    Q = P + smooth(M.F, Q - P, 3, np.full(len(P), .5)); mv = np.linalg.norm(Q - P, axis=1) / k * 1000
    print(fid, "neck lump on %s side (excess %.0f vs %.0f): max %.1f mm, %d verts > 2 mm" % ("-x" if side < 0 else "+x", max(ex), min(ex), mv.max(), (mv > 2).sum()))
    lk = M.lock_points(); M.save(Q, move(lk) if lk is not None else None)
    from relief import spot
    for nm, p in M.c.spots.items():                                            # 얼굴에 붙는 점도 같이 (목 옆에는 거의 없다)
        p = np.array(p); i = np.argsort(np.linalg.norm(P - p, axis=1))[:4]; q = p + (Q[i] - P[i]).mean(0)
        if np.linalg.norm(q - p) > 1e-5: spot(M.path, nm, q)


def ears_in(D, fid, keep=.55):
    """귀를 머리 쪽으로 붙인다: 머리카락이 없어 귀가 그대로 드러나는 짧게 깎은 머리 (relief.py 가 내민 것을 줄인다)"""
    M = Model(f"{D}/{fid}.bytes"); P = M.P; sp = M.c.spots; k = P[:, 1].max() / 1.74
    ey = (np.array(sp["eye_left"]) + np.array(sp["eye_right"])) / 2; ch = np.array(sp["mole_chin"]); x = P[:, 0] - ey[0]; y = P[:, 1]; z = P[:, 2]
    head = M.weight(lambda n: n in ("Head", "Neck")); skin = np.maximum(M.hair < .3, hair) * sm(head, .3, .7)      # hair: 귀가 머리카락 영역에 든 손님 (f_16·f_33)
    side = skin * sm(np.abs(x), .055 * k, .07 * k) * (1 - sm(z, ey[2] - .075 * k, ey[2] - .05 * k)) * sm(z, ey[2] - .16 * k, ey[2] - .13 * k) * sm(y, ch[1], ch[1] + .02) * (1 - sm(y, ey[1] + .02 * k, ey[1] + .04 * k))
    b2 = smooth(M.F, P, 120 if hair else 20, np.clip(side * 1.5, 0, 1)); ex = np.clip((P[:, 0] - b2[:, 0]) * np.sign(x), 0, None); Q = P.copy(); Q[:, 0] -= np.sign(x) * ex * (1 - keep) * side
    print(fid, "ears in: max %.1f mm" % (np.abs(Q - P).max() * 1000)); M.save(Q)


def ears_fit(D, fid, target=.0115, over=.014, hair=False):
    """귀가 정면에서 지느러미처럼 옆으로 나온 손님: 한쪽씩, 머리 옆면에서 over 넘게 나온 귀만 target 까지 붙인다.
    (다시 돌려도 더 줄지 않는다. 2026-12-10 PLAN_REVIEW C2)"""
    M = Model(f"{D}/{fid}.bytes"); P = M.P; sp = M.c.spots; k = P[:, 1].max() / 1.74
    ey = (np.array(sp["eye_left"]) + np.array(sp["eye_right"])) / 2; ch = np.array(sp["mole_chin"]); x = P[:, 0] - ey[0]; y = P[:, 1]; z = P[:, 2]
    head = M.weight(lambda n: n in ("Head", "Neck")); skin = (M.hair < .3) * sm(head, .3, .7)
    side = skin * sm(np.abs(x), .055 * k, .07 * k) * (1 - sm(z, ey[2] - .075 * k, ey[2] - .05 * k)) * sm(z, ey[2] - .16 * k, ey[2] - .13 * k) * sm(y, ch[1], ch[1] + .02) * (1 - sm(y, ey[1] + .02 * k, ey[1] + .04 * k))
    b2 = smooth(M.F, P, 20, np.clip(side * 1.5, 0, 1)); ex = np.clip((P[:, 0] - b2[:, 0]) * np.sign(x), 0, None); Q = P.copy(); note = []
    for sg in (-1, 1):
        m = (np.sign(x) == sg) & (side > .5)
        if m.sum() < 30: continue
        top = ex[m].max()
        if top <= over * k: continue
        keep = target * k / top; Q[:, 0] -= sg * ex * (1 - keep) * side * (np.sign(x) == sg); note.append("%s %.1f->%.1f mm" % ("L" if sg < 0 else "R", top * 1000, target * k * 1000))
    if note: M.save(Q)
    print(fid, "ears fit:", ", ".join(note) or "-", flush=True)


def ears_clamp(D, fid, extra=.014, keep=.25):
    """ears_fit 로도 정면에서 귀가 옆으로 뻗은 손님 (f_16·f_33: 귀 둘레가 통째로 부풀어 있어 '머리 옆면에서 나온 만큼'으로는 잡히지 않는다).
    광대 너비 + extra 를 넘는 귀 높이의 옆면을 그 선으로 당긴다 (넘친 만큼의 keep 배만 남긴다). 다시 돌려도 조금만 더 준다."""
    M = Model(f"{D}/{fid}.bytes"); P = M.P; sp = M.c.spots; k = P[:, 1].max() / 1.74
    ey = (np.array(sp["eye_left"]) + np.array(sp["eye_right"])) / 2; ch = np.array(sp["mole_chin"]); x = P[:, 0] - ey[0]; y = P[:, 1]; z = P[:, 2]
    head = M.weight(lambda n: n in ("Head", "Neck"))
    cheek = (head > .5) & (M.hair < .3) & (z > ey[2] - .05 * k) & (y > ey[1] - .05 * k) & (y < ey[1]); lim = np.percentile(np.abs(x[cheek]), 97) + extra * k
    side = sm(head, .3, .7) * (1 - sm(z, ey[2] - .075 * k, ey[2] - .05 * k)) * sm(z, ey[2] - .17 * k, ey[2] - .14 * k) * sm(y, ch[1] - .01, ch[1] + .02) * (1 - sm(y, ey[1] + .015 * k, ey[1] + .04 * k))
    over = np.clip(np.abs(x) - lim, 0, None); Q = P.copy(); Q[:, 0] -= np.sign(x) * over * (1 - keep) * side; M.save(Q)
    print(fid, "ears clamp: limit %.1f mm, widest %.1f -> %.1f mm" % (lim * 1000, np.abs(x[side > .5]).max() * 1000, np.abs(Q[side > .5, 0] - ey[0]).max() * 1000), flush=True)


def ears_small(D, fid, target=.078, press=.72, lo=.72, save=True):
    """주걱 같은 큰 귀 (12-11, sideback 점검의 f_25·f_29·f_37·f_40·f_41·f_42): 뒤·비스듬히 보면 귀가 넓적한 판처럼 머리 옆에서 뻗어 있다.
    머리 옆면(귀 둘레를 150번 부드럽게 한 면)에서 4mm 넘게 나온 곳의 세로 길이를 재어 target(키 1.74 기준 78mm, 보통 손님 f_02·f_12 는 60~83)까지
    귀 가운데로 줄이고(한 쪽씩, 배율은 lo 아래로 내리지 않는다), 머리 옆면에서 나온 만큼도 press 배로 붙인다.
    한 번만 (다시 돌리면 또 준다). 돌린 뒤 maps.py·lidtex.py 를 다시."""
    M = Model(f"{D}/{fid}.bytes"); P = M.P; sp = M.c.spots; k = P[:, 1].max() / 1.74
    ey = (np.array(sp["eye_left"]) + np.array(sp["eye_right"])) / 2; ch = np.array(sp["mole_chin"]); x = P[:, 0] - ey[0]; y = P[:, 1]; z = P[:, 2]
    head = M.weight(lambda n: n in ("Head", "Neck"))
    side = sm(head, .3, .7) * sm(np.abs(x), .055 * k, .07 * k) * (1 - sm(z, ey[2] - .075 * k, ey[2] - .05 * k)) * sm(z, ey[2] - .16 * k, ey[2] - .13 * k) * sm(y, ch[1], ch[1] + .02) * (1 - sm(y, ey[1] + .02 * k, ey[1] + .04 * k))
    b = smooth(M.F, P, 150, np.clip(side * 1.5, 0, 1)); ex = np.clip((P[:, 0] - b[:, 0]) * np.sign(x), 0, None)
    w = side * sm(ex, .0015 * k, .006 * k); w = smooth(M.F, w, 4)                     # 귀 (둘레는 차츰)
    Q = P.copy(); note = []
    for sg in (-1, 1):
        on = np.sign(x) == sg; m = on & (side > .5) & (ex > .004 * k)
        if m.sum() < 30: continue
        h = y[m].max() - y[m].min(); sc = float(np.clip(target * k / h, lo, 1.0))
        wt = ex[m] ** 2; cy = (y[m] * wt).sum() / wt.sum(); cz = (z[m] * wt).sum() / wt.sum()
        ww = w * on; f = 1 - (1 - sc) * ww
        Q[:, 1] = np.where(on, cy + (Q[:, 1] - cy) * f, Q[:, 1]); Q[:, 2] = np.where(on, cz + (Q[:, 2] - cz) * f, Q[:, 2])
        Q[:, 0] -= sg * ex * (1 - press) * ww
        note.append("%s h %.0f -> %.0f mm (x%.2f)" % ("L" if sg < 0 else "R", h * 1000 / k, h * sc * 1000 / k, sc))
    if save and note: M.save(Q)
    print(fid, "ears small:", ", ".join(note) or "-", flush=True)
    return M, Q


def sideburn(D, fid, cover=.6, paint=.75, seed=3):
    """관자놀이·구레나룻 (짧은 머리, 12-12 manager): 머리카락 덮개가 이마 모서리에서 귀 뒤로 비스듬히 잘려 있어 옆에서 보면
    머리카락이 모자처럼 위에만 얹혀 있고 귀 앞이 넓은 맨살이었다. 짧게 깎은 남자 머리처럼 관자놀이를 덮고 귀 앞으로 구레나룻을
    (귀 위쪽 3분의 1 높이까지) 내린다: 덮개(HAIR, 잔머리 층이 짧게 붙는 cover)를 넓히고 그 자리 텍스처를 옆머리 빛깔로 칠한다.
    maps.py 앞 (재질 지도의 머리카락 칸이 바뀐다). 한 번만"""
    import npr, struct
    from scipy.ndimage import gaussian_filter, distance_transform_edt
    M = Model(f"{D}/{fid}.bytes"); c = M.c; sp = c.spots; k = M.P[:, 1].max() / 1.74
    ey = (np.array(sp["eye_left"]) + np.array(sp["eye_right"])) / 2; p = (M.P - ey) / k; ax = np.abs(p[:, 0]); y = p[:, 1]; z = p[:, 2]
    head = M.weight(lambda n: n in ("Head", "Neck"))
    zf = np.interp(y, [-.035, -.02, .0, .02, .04, .06, .08, .10], [-.081, -.080, -.073, -.054, -.041, -.031, -.022, -.013])   # 머리선 앞 (눈에서 뒤로)
    ear = sm(ax, .064, .071) * sm(-z, .097, .103) * (1 - sm(-z, .135, .145)) * (1 - sm(y, .008, .017)) * sm(y, -.07, -.06)
    want = cover * sm(zf - z, 0, .006) * sm(y, -.026, -.016) * sm(ax, .040, .050) * (1 - ear) * sm(head, .3, .7)
    h = np.maximum(M.hair, want); add = h - M.hair
    raw = bytearray(open(M.path, "rb").read()); nv, nt, nb_, ns = struct.unpack_from("<iiii", raw, 4); o = 20 + nv * 52 + nt * 12
    for _ in range(nb_): o += 1 + raw[o] + 16
    for _ in range(ns): o += 1 + raw[o] + 12
    assert raw[o:o + 4] == b"HAIR"; raw[o + 16:o + 16 + nv] = np.clip(h[M.inv] * 255 + .5, 0, 255).astype(np.uint8).tobytes(); open(M.path, "wb").write(bytes(raw))
    # 텍스처: 넓힌 곳을 옆머리 빛깔로 (짧은 머리라 가장자리는 살이 조금 비친다), 잔 결을 넣는다
    path = f"{D}/{fid}_tex.jpg"; tex = np.asarray(Image.open(path).convert("RGB")).astype(np.float32) / 255; H, W = tex.shape[:2]
    o2 = npr.raster(np.stack([c.UV[:, 0] * W, (1 - c.UV[:, 1]) * H], 1), np.zeros(len(c.P)), c.F, np.stack([add[M.inv], M.hair[M.inv], ax[M.inv]], 1), W, H); ok = ~np.isnan(o2[..., 0])
    side = ok & (o2[..., 1] > .85) & (o2[..., 2] > .05); hc = np.median(tex[side], 0)
    rng = np.random.default_rng(seed); nz = gaussian_filter(rng.standard_normal((H, W)).astype(np.float32), (2.2, .7)); nz /= nz[ok].std() + 1e-6
    a = np.zeros((H, W), np.float32); a[ok] = np.clip(o2[ok][:, 0] / cover, 0, 1) ** 1.6 * paint
    col = hc[None, None, :] * (1 + .16 * nz[..., None]); res = tex * (1 - a[..., None]) + col * a[..., None]
    dd, (iy, ix) = distance_transform_edt(~ok, return_indices=True); pad = (~ok) & (dd < 6) & (a[iy, ix] > .03); res[pad] = res[iy[pad], ix[pad]]
    Image.fromarray((np.clip(res, 0, 1) * 255 + .5).astype(np.uint8)).save(path, quality=95, subsampling=0)
    print(fid, "sideburn: hair cover +%d verts (>.3), hair colour %s, painted %d px" % ((add > .3).sum(), np.round(hc * 255).astype(int), (a > .3).sum()))


def under_jaw(D, fid, amt=.020, zc=-.085):
    """턱 밑 (12-12 manager): 턱끝 바로 밑에서 목 앞이 곧장 내려가 (눈 아래 13cm 에서 목 앞이 눈보다 1.8cm 뒤, 다른 사람은 3~4.5cm)
    옆에서 보면 턱과 목이 한 판으로 이어져 턱선이 안 보였다. 턱끝(눈 아래 11cm)은 두고 그 밑 목 앞쪽 절반을 목 가운데(zc) 쪽으로
    눌러 턱 밑 면을 만든다 (가장 앞이 amt 만큼 뒤로). 옷깃(눈 아래 17cm 남짓)에서 0. 고친 뒤 maps.py 로 노멀·그늘을 다시"""
    M = Model(f"{D}/{fid}.bytes"); P = M.P; sp = M.c.spots; k = P[:, 1].max() / 1.74
    ey = (np.array(sp["eye_left"]) + np.array(sp["eye_right"])) / 2; x = (P[:, 0] - ey[0]) / k; y = (P[:, 1] - ey[1]) / k; z = (P[:, 2] - ey[2]) / k
    headn = M.weight(lambda n: n in ("Head", "Neck")); arm = M.weight(lambda n: "Arm" in n or "Shoulder" in n)
    wy = sm(-y, .108, .124) * (1 - sm(-y, .160, .180))
    zs = np.arange(-.20, -.095, .005); zf = np.array([z[(np.abs(y - v) < .004) & (np.abs(x) < .03)].max() for v in zs])
    zfront = np.interp(y, zs, zf); s = 1 - amt / np.maximum(zfront - zc, .02)              # 가장 앞이 amt 만큼 들어가게 줄이는 비율
    w = wy * sm(z, zc, zc + .02) * sm(headn, .2, .6) * (1 - sm(arm, .1, .4)) * (M.hair < .3) * (1 - sm(np.abs(x), .07, .095))
    Q = P.copy(); Q[:, 2] += ((zc + (z - zc) * s) - z) * w * k
    d = smooth(M.F, Q - P, 4, np.full(len(P), .5)); mv = -d[:, 2] / k * 1000
    print(fid, "under jaw: max %.1f mm, %d verts > 5mm" % (mv.max(), (mv > 5).sum())); M.save(P + d, M.lock_points())


def subdivide(D, fid, box=(.044, -.122, -.030, -.045), times=2):
    """입·코밑·턱 둘레의 면을 잘게 나눈다 (모양은 그대로, 정점만 는다). 사진에서 만든 얼굴은 입 둘레 정점이 40개뿐(간격 1cm)이라
    입술과 턱끝을 따로 빚을 수가 없다. box: |x| 최대, y 아래·위, z 최소 (눈 가운데 기준 m, 키 1.74). 이웃한 큰 면은 맞물리게 나눈다"""
    import struct
    path = f"{D}/{fid}.bytes"; added = 0
    for _ in range(times):
        M = Model(path); c = M.c; raw = bytes(M.raw); nv, nt = len(c.P), len(c.F); k = c.P[:, 1].max() / 1.74; sp = c.spots
        ey = (np.array(sp["eye_left"]) + np.array(sp["eye_right"])) / 2; Q = (c.P - ey) / k; g = M.inv
        m = Q[c.F].mean(1); pick = (np.abs(m[:, 0]) < box[0]) & (m[:, 1] > box[1]) & (m[:, 1] < box[2]) & (m[:, 2] > box[3])
        L = [np.linalg.norm(Q[c.F[:, a]] - Q[c.F[:, b]], axis=1) for a, b in ((0, 1), (1, 2), (2, 0))]; pick &= np.max(L, 0) > .0035
        cut = set()
        for t in c.F[pick]:
            for a, b in ((0, 1), (1, 2), (2, 0)): cut.add((min(g[t[a]], g[t[b]]), max(g[t[a]], g[t[b]])))
        mid, new, F = {}, [], []
        def half(a, b):
            q = (min(a, b), max(a, b))
            if q not in mid: mid[q] = nv + len(new); new.append(q)
            return mid[q]
        for t in c.F:
            s = [(min(g[t[a]], g[t[b]]), max(g[t[a]], g[t[b]])) in cut for a, b in ((0, 1), (1, 2), (2, 0))]; n = sum(s); A, B, C = int(t[0]), int(t[1]), int(t[2])
            if n == 0: F.append((A, B, C)); continue
            if n == 3: x, y, z = half(A, B), half(B, C), half(C, A); F += [(A, x, z), (x, B, y), (z, y, C), (x, y, z)]; continue
            while not (s[0] and (n == 1 or s[1])): s = s[1:] + s[:1]; A, B, C = B, C, A      # 첫 변(과 둘째 변)이 나뉘게 돌린다
            x = half(A, B)
            if n == 1: F += [(A, x, C), (x, B, C)]
            else: y = half(B, C); F += [(x, B, y), (A, x, y), (A, y, C)]
        new = np.array(new); a, b = new[:, 0], new[:, 1]
        N = c.N[a] + c.N[b]; N /= np.linalg.norm(N, axis=1, keepdims=True) + 1e-9
        W = (c.W[a] + c.W[b]) / 2; bi = np.argsort(-W, 1)[:, :4]; bw = np.take_along_axis(W, bi, 1); bw /= bw.sum(1, keepdims=True)
        o = 20 + nv * 52 + nt * 12; tail = raw[o:]; h = tail.find(b"HAIR"); out = tail
        if h >= 0:                                                                    # 머리카락 덮개는 정점마다 한 바이트
            hb = np.frombuffer(tail[h + 16:h + 16 + nv], np.uint8).astype(int); out = tail[:h + 16 + nv] + ((hb[a] + hb[b]) // 2).astype(np.uint8).tobytes() + tail[h + 16 + nv:]
        F = np.array(F, "<i4")
        with open(path, "wb") as f:
            f.write(raw[:4] + struct.pack("<ii", nv + len(new), len(F)) + raw[12:20])
            for v, w in ((c.P, (c.P[a] + c.P[b]) / 2), (c.N, N), (c.UV, (c.UV[a] + c.UV[b]) / 2)): f.write(np.vstack([v, w]).astype("<f4").tobytes())
            f.write(np.vstack([c.bi, bi]).astype(np.uint8).tobytes()); f.write(np.vstack([c.bw, bw]).astype("<f4").tobytes()); f.write(F.tobytes()); f.write(out)
        added += len(new)
    print(fid, "subdivide: +%d verts" % added)


# 옆얼굴 가운데 선 (눈 아래 mm, 눈보다 앞으로 mm). 코밑이 들어가고 윗입술·아랫입술·입술 밑 홈·턱끝이 저마다 있는 사람 얼굴
PROFILE = {"police": [(-44, 41), (-48, 34), (-52, 26), (-56, 24), (-60, 25), (-64, 26.5), (-68, 25), (-71, 21.5), (-75, 23.5), (-79, 21.5), (-83, 17.5), (-87, 16.5), (-91, 18),
                      (-95, 20), (-99, 20), (-103, 17.5), (-107, 10), (-111, 0), (-115, -10), (-119, -19), (-124, -27), (-130, -32)]}


def profile_fit(D, fid):
    """얼굴 가운데 옆선을 PROFILE 에 맞춘다 (12-12 police: 윗입술이 코끝 가까이까지 나오고 턱끝은 1.5cm 물러나 부리처럼 보였다).
    subdivide 다음, maps.py 앞에 한 번. 가운데에서 잰 차이를 옆으로 갈수록 줄여 얹는다"""
    import npr
    M = Model(f"{D}/{fid}.bytes"); sp = M.c.spots; k = M.P[:, 1].max() / 1.74; ey = (np.array(sp["eye_left"]) + np.array(sp["eye_right"])) / 2; P0 = M.P.copy()
    GXm = np.arange(-30, 31); GYm = np.arange(-160, 1); head = M.weight(lambda n: n in ("Head", "Neck"))
    ty, tz = np.array(PROFILE[fid])[::-1].T
    P = M.P.copy()
    def rel(): return (P - ey) / k * 1000
    q = rel(); ax = np.abs(q[:, 0]); top = np.interp(ax, [10, 18], [52, 42])        # 콧방울 옆은 조금 위에서부터
    soft = sm(-q[:, 1], top, top + 8) * (1 - sm(-q[:, 1], 108, 120)) * (1 - sm(ax, np.interp(-q[:, 1], [80, 100], [36, 24]), np.interp(-q[:, 1], [80, 100], [50, 40]))) * sm(q[:, 2], -40, -15) * (M.hair < .3)
    # 큰 면의 모서리를 편다: 앞에서 본 깊이 그림(1mm 칸)을 흐려 그 깊이로. 옆으로는 밀지 않는다 (밀면 입술 그림이 일그러진다)
    from scipy.ndimage import gaussian_filter
    gx = np.arange(-60, 61); gy = np.arange(-140, -29); u = smooth(M.F, npr.normals(P, M.F), 2); soft = soft * sm(u[:, 2] * np.sign((u * M.c.N[M.first]).sum(1)), .15, .45)
    def relax(P, w, s):
        q = (P - ey) / k * 1000; Z = npr.raster(np.stack([q[:, 0] - gx[0], gy[-1] - q[:, 1]], 1), q[:, 2], M.F, q[:, 2:3], len(gx), len(gy))[..., 0][::-1]
        X, Y = np.meshgrid(gx, gy); ok = ~np.isnan(Z) & (Z > -45) & (-Y > np.interp(np.abs(X), [9, 17], [50, 40])); B = gaussian_filter(np.where(ok, Z, 0), s) / np.maximum(gaussian_filter(ok.astype(float), s), .02)
        i = np.clip(q[:, 1] - gy[0], 0, len(gy) - 1.001); j = np.clip(q[:, 0] - gx[0], 0, len(gx) - 1.001); i0, j0 = i.astype(int), j.astype(int); fi, fj = i - i0, j - j0
        zb = B[i0, j0] * (1 - fi) * (1 - fj) + B[i0 + 1, j0] * fi * (1 - fj) + B[i0, j0 + 1] * (1 - fi) * fj + B[i0 + 1, j0 + 1] * fi * fj
        P = P.copy(); P[:, 2] += (zb - q[:, 2]) * (1 - sm(np.abs(zb - q[:, 2]), 5, 10)) * smooth(M.F, w, 2) * k / 1000; return P
    P = relax(P, soft, 3.2)
    for it in range(4):
        q = rel(); XY = np.stack([q[:, 0] - GXm[0], GYm[-1] - q[:, 1]], 1); Z = npr.raster(XY, q[:, 2], M.F, q[:, 2:3], len(GXm), len(GYm))[..., 0][::-1]
        now = np.nanmedian(Z[:, 27:34], 1); want = np.interp(GYm, ty, tz); d = np.where((GYm <= ty.max()) & (GYm >= ty.min()), want - now, 0.); d = np.where(np.isnan(d), 0, d)
        fade = sm(GYm.astype(float), -130, -118) * (1 - sm(GYm.astype(float), -48, -42)); d = np.convolve(d * fade, np.array([1, 2, 3, 2, 1]) / 9, "same")
        dy = np.interp(q[:, 1], GYm, d); ax = np.abs(q[:, 0]); wide = np.interp(-q[:, 1], [44, 54, 70, 84, 98, 120], [12, 25, 27, 25, 23, 26])
        w = np.exp(-(ax / wide) ** 2 * .8 - (ax / (wide * 1.35)) ** 4) * sm(q[:, 2], -45, -25) * (M.hair < .3) * sm(head, .2, .6)
        P[:, 2] += smooth(M.F, dy * w, 1, np.full(len(P), .5)) * k / 1000
    for _ in range(3): P = relax(P, soft * np.clip(sm(ax, 17, 27) + sm(-q[:, 1], 101, 107), 0, 1), 2.6)      # 입술 밖으로 퍼지는 잔주름
    print(fid, "profile: max %.1f mm" % (np.linalg.norm(P - P0, axis=1).max() * 1000)); M.save(P, M.lock_points(), np.clip(soft * 2, 0, 1))


def chest_smooth(D, fid, lo=1.17, hi=1.47, keep=.15):
    """윗가슴을 가로지르는 M 자 물결 능선 (PLAN_REVIEW C4): 색이 아니라 메시의 굴곡이다. 앞가슴(깃 아래 ~ 명치)의 깊이(z)를
    x·y 의 4차 곡면으로 맞추고 그 곡면 쪽으로 당긴다: 가슴의 큰 둥글기는 남고 2~5 cm 물결만 사라진다 (keep 만큼은 남긴다).
    돌린 뒤 maps.py 를 다시 돌린다. 여러 번 돌려도 더 변하지 않는다."""
    M = Model(f"{D}/{fid}.bytes"); P = M.P; k = P[:, 1].max() / 1.74; y = P[:, 1] / k; x = P[:, 0] / k
    arm = M.weight(lambda b: "Arm" in b or b.startswith("Hand")); body = M.weight(lambda b: b in ("Chest", "Spine", "Hips"))
    zc = np.median(P[(y > lo) & (y < hi) & (np.abs(x) < .05) & (P[:, 2] > 0), 2])
    m = sm(y, lo, lo + .04) * (1 - sm(y, hi - .035, hi)) * (1 - sm(np.abs(x), .12, .165)) * sm(P[:, 2], zc - .09 * k, zc - .05 * k) * sm(body, .3, .6) * (1 - sm(arm, .15, .4)) * (M.hair < .3)
    sel = m > .02; u, v = x[sel] / .16, (y[sel] - (lo + hi) / 2) / ((hi - lo) / 2)
    A = np.stack([u ** a * v ** b for a in range(5) for b in range(5 - a)], 1); w = np.sqrt(.05 + m[sel])
    co, *_ = np.linalg.lstsq(A * w[:, None], P[sel, 2] * w, rcond=None)
    Q = P.copy(); Q[sel, 2] += (A @ co - P[sel, 2]) * m[sel] * (1 - keep); d = np.abs(Q[:, 2] - P[:, 2]); M.save(Q)
    print(fid, "chest smooth: %d verts, moved max %.1f mm, mean %.2f mm" % ((m > .5).sum(), d.max() * 1000, d[m > .5].mean() * 1000), flush=True)


if __name__ == "__main__":
    D = sys.argv[1]
    only = sys.argv[2:]
    one = not {"earsfit", "chest", "earsclamp", "earsmall", "lump"} & set(only)                        # earsfit 뒤의 id 는 귀만 손본다 (아래 셋은 한 번만 돌려야 한다)
    if one and (not only or "f_30" in only): gray_hair(D, "f_30")
    if one and (not only or "f_12" in only): flat_back(D, "f_12")
    if one and (not only or "f_20" in only): slim_neck(D, "f_20")
    if "ears" in only: ears_in(D, "f_29"); ears_in(D, "f_40")   # relief.py 를 돌린 뒤에 한 번
    if "earsfit" in only:                              # python touch.py <폴더> earsfit [id ...]  (긴 머리·후드는 뺀다)
        import glob
        skip = {"f_05", "f_07", "f_27", "f_31", "f_36", "f_39", "f_43", "f_44"}; ids = [i for i in only if i != "earsfit"] or sorted(os.path.basename(f)[:-6] for f in glob.glob(D + "/*.bytes"))
        for i in ids:
            if i not in skip: ears_fit(D, i, hair=i in ("f_16", "f_33"))
    if "earsclamp" in only:                            # python touch.py <폴더> earsclamp  (f_16·f_33, 한 번만)
        for i in ("f_16", "f_33"): ears_clamp(D, i)
    if "earsmall" in only:                             # python touch.py <폴더> earsmall [id ...]  (한 번만. 큰 귀를 줄인다)
        for i in [i for i in only if i != "earsmall"] or ["f_25", "f_29", "f_37", "f_40", "f_41", "f_42"]: ears_small(D, i)
    if "chest" in only:                                # python touch.py <폴더> chest [id ...]  (한 번만. 어두운 점퍼의 윗가슴 물결)
        for i in [i for i in only if i != "chest"] or ["f_18", "f_22", "f_29", "f_32", "f_35", "f_42"]: chest_smooth(D, i)
    if "chin" in only: chin_fwd(D, "f_26")              # reshape.py jaw 다음에 한 번: python touch.py <폴더> chin
    if "slim" in only: slim_face(D, "f_16"); long_face(D, "f_16")   # 한 번만: python touch.py <폴더> slim
    if "tone" in only: side_tone(D, "police")          # sideskin 다음에 한 번 (색만): python touch.py <폴더> tone
    if "mouth" in only: chin_fwd(D, "police", y0=-.072, amp=.010, sy=.016, sx=.030)   # 코만 나오고 입이 꺼진 옆모습 (한 번만)
    if "sideburn" in only: sideburn(D, "manager")       # 12-12 hairshape.py 다음, maps 앞 (한 번만): python touch.py <폴더> sideburn
    if "underjaw" in only: under_jaw(D, "manager")      # 12-12 한 번만, 다음에 maps.py: python touch.py <폴더> underjaw
    if "profile" in only: subdivide(D, "police"); profile_fit(D, "police")   # 12-12 한 번만, 다음에 maps.py police, mouthtex.py police: python touch.py <폴더> profile
    if "side" in only: side_face(D, "f_22")            # relief.py 를 돌린 뒤에: python touch.py <폴더> side
    if "lump" in only:                                 # python touch.py <폴더> lump [id ...]  (한 번만. 한쪽만 부푼 목 옆)
        for i in [i for i in only if i != "lump"] or ["f_20"]: neck_lump(D, i)
