# 목과 옷깃 둘레를 바로잡는다 (arms.py 다음, maps.py 앞. .bytes 를 그 자리에서 고친다. 한 번만 돌린다).
#   사진에서 만든 몸은 옷깃 윗면이 턱 밑 5~6cm 에 가로로 놓인 선반이고, 목이 그 선반에 직각으로 꽂혀 있다.
#   사람은 옷깃이 앞은 낮고(턱 밑 8cm 쯤) 옆·뒤는 높은 비스듬한 고리이고, 목 옆은 승모근 비탈로 어깨에 이어진다.
#   drop  앞쪽 옷깃 둘레를 내려 목 앞을 길게 한다 (살↔옷 경계가 같이 내려가 U 자가 된다)
#   rise  목 옆의 선반을 목 쪽으로 갈수록 올려 비탈을 만든다
#   둘 다 자리(x, y, z)의 매끄러운 함수라 어깨에 얹힌 머리카락·옷깃이 함께 움직이고 찢어지지 않는다. 얼굴·팔·뼈는 그대로.
# 사용: python neck.py <Characters 폴더> id ...
import sys, os, struct
import numpy as np
from PIL import Image
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
from reshape import Model, sm, smooth

LUM = np.array([.3, .59, .11])


def ch(c): return c / (c.sum(-1, keepdims=True) + 1e-3)

FRONT = .080      # 앞 옷깃이 턱 밑 이만큼까지 내려오게 (m)
DROP = .028       # 많아야 이만큼 내린다
RISE = .014       # 목 옆 선반을 올리는 높이
KEEP_COLLAR = {"clerk", "haeun", "manager", "police", "f_20"}   # 옷깃 색을 그대로 둘 사람: 근무복은 조끼 밑에 흰 셔츠가 맞다. f_20 은 회색 깃이 제 모양, police 는 어깨 견장
FRONT_TOO = {"f_18", "f_28", "f_32", "f_35", "f_40"}   # 앞쪽 깃 덩어리도 칠할 손님 (안에 밝은 옷이 없다)
OPEN_NECK = {"f_17", "f_24"}                           # 목둘레가 넓어 어깨 쪽 살이 제 것인 손님
HEAD_UP, HEAD_BACK = .035, .010                        # Head 뼈: 턱 밑면 위 3.5cm(귓불 높이), 뒤로 1cm. 턱 높이에 있으면 끄덕일 때 턱에서 꺾인다
SKIP = {"f_36", "f_44"}                        # 모자를 쓴 손님은 그대로 (shoulders.back 과 같다)
TAPER = .92       # 목 폭을 줄이는 배율의 아래 끝


def measure(M, D, fid):
    """목 가운데 축(x0, cz)·반지름(rx, rz)·턱 밑 높이, 각도마다 옷깃 윗면 높이"""
    P = M.P; J = M.J; x0 = J["Neck"][0]; chin = M.c.spots["mole_chin"][1] - .012
    msk = np.asarray(Image.open(f"{D}/{fid}_msk.jpg").convert("RGB"))[..., 0] / 255.; h, w = msk.shape; uv = M.c.UV[M.first]
    skin = msk[np.clip(((1 - uv[:, 1]) * h).astype(int), 0, h - 1), np.clip((uv[:, 0] * w).astype(int), 0, w - 1)]
    bare = (skin > .75) & (M.hair < .3)
    m = bare & (P[:, 1] < chin - .018) & (P[:, 1] > chin - .042) & (np.abs(P[:, 0] - x0) < .09)
    if m.sum() < 30: return None
    z0, z1 = np.percentile(P[m, 2], [3, 97]); cz = (z0 + z1) / 2; rz = (z1 - z0) / 2; rx = np.percentile(np.abs(P[m, 0] - x0), 97)
    th = np.degrees(np.arctan2(np.abs(P[:, 0] - x0), P[:, 2] - cz)); rho = np.hypot((P[:, 0] - x0) / rx, (P[:, 2] - cz) / rz)
    cloth = (skin < .35) & (M.hair < .3) & (rho < 1.45) & (P[:, 1] < chin - .01) & (P[:, 1] > chin - .16)
    bins = np.arange(0, 181, 20); yc = np.full(len(bins) - 1, np.nan)
    for i in range(len(yc)):
        k = cloth & (th >= bins[i]) & (th < bins[i + 1])
        if k.sum() > 4: yc[i] = np.percentile(P[k, 1], 92)
    return dict(x0=x0, cz=cz, rx=rx, rz=rz, chin=chin, th=th, rho=rho, yc=yc, skin=skin)


def paint(D, fid, M, m, fem):
    """옷깃 둘레(목 옆·뒤, 어깨 윗면)에 뭉친 흰·회색 덩어리를 둘레 옷 색으로 되칠한다. 앞 가운데(셔츠·넥타이·안에 입은 옷)는 그대로.
    색 텍스처 {id}_tex.jpg 를 그 자리에서 고친다"""
    import npr
    from scipy.ndimage import gaussian_filter, maximum_filter, distance_transform_edt
    c = M.c; path = f"{D}/{fid}_tex.jpg"; tex = np.asarray(Image.open(path).convert("RGB")).astype(np.float32) / 255; H, W = tex.shape[:2]
    o = npr.raster(np.stack([c.UV[:, 0] * W, (1 - c.UV[:, 1]) * H], 1), np.zeros(len(c.P)), c.F, np.hstack([c.P, M.hair[M.inv][:, None]]), W, H); ok = ~np.isnan(o[..., 0]); q = o[ok]; p = q[:, :3]
    skin = np.asarray(Image.open(f"{D}/{fid}_msk.jpg").convert("RGB").resize((W, H), Image.BILINEAR))[..., 0][ok] / 255.
    th = np.degrees(np.arctan2(np.abs(p[:, 0] - m["x0"]), p[:, 2] - m["cz"])); dist = (np.hypot((p[:, 0] - m["x0"]) / m["rx"], (p[:, 2] - m["cz"]) / m["rz"]) - 1) * (m["rx"] + m["rz"]) / 2
    y = m["chin"] - p[:, 1]; col = tex[ok]; lum = col @ LUM; cloth = (skin < .35) & (q[:, 3] < .3)
    far = cloth & (th > 30) & (dist > .10) & (dist < .22) & (y > .02) & (y < .26)
    if far.sum() < 500: return 0
    med = np.median(col[far], 0); ml = med @ LUM
    good = (cloth & (np.abs(ch(col) - ch(med[None])).sum(1) < .07) & (lum > ml * .45) & (lum < ml * 1.5)).astype(np.float32)

    def img(v, n=1):
        z = np.zeros((H, W) + ((n,) if n > 1 else ()), np.float32); z[ok] = v; return z
    G = gaussian_filter(img(good), 24); R = np.stack([gaussian_filter(img(col[:, k] * good), 24) for k in range(3)], -1) / (G[..., None] + 1e-4)
    ref = np.where(G[ok][:, None] > .02, R[ok], med[None]); rl = ref @ LUM
    sat = np.ptp(col, axis=1) / (col.max(1) + .02); ratio = lum / (rl + .02)
    # 덩어리 = 둘레 옷보다 밝고 빛깔이 없는(희거나 회색) 곳. 살(빛깔 있음)·머리카락(어두움)·흰 옷(둘레와 같음)은 걸리지 않는다
    bad = sm(ratio, 1.2, 1.5) * (1 - sm(sat, .18, .30)) * np.maximum(sm(np.abs(ch(col) - ch(ref)).sum(1), .05, .12), sm(ratio, 1.35, 1.8))
    ring = (q[:, 3] < .3) * (1 - sm(dist, .10, .15)) * sm(y, 0., .012) * (1 - sm(y, .15, .20))
    zone = ring * (1 if fid in FRONT_TOO else sm(th, 28, 50))
    w = np.clip(gaussian_filter(maximum_filter(img(bad * zone), 7), 3.)[ok] * 1.25, 0, 1) * (1 - sm(sat, .30, .42))
    # 옷으로 번진 살색: 목 기둥에서 2cm 넘게 떨어진 옆·뒤의 살빛 (앞 가운데의 트인 깃과, 목둘레가 넓은 옷은 그대로)
    if not fem and fid not in OPEN_NECK:
        ref_sk = np.zeros(len(p), bool)
        for k in ("mole_left_cheek", "mole_right_cheek"):
            if k in c.spots: ref_sk |= np.linalg.norm(p - c.spots[k], axis=1) < .012
        if ref_sk.sum() > 20:
            sk = np.median(col[ref_sk], 0); like = (1 - sm(np.abs(ch(col) - ch(sk[None])).sum(1), .09, .15)) * sm(lum, .3 * (sk @ LUM), .5 * (sk @ LUM)) * sm(sat, .14, .24)
            bib = (np.abs(p[:, 0] - m["x0"]) < m["rx"] * .8) & (p[:, 2] > m["cz"])
            bleed = like * sm(np.abs(ch(col) - ch(ref)).sum(1), .04, .09) * sm(dist, .016, .030) * ring * (1 - bib)
            w = np.maximum(w, np.clip(gaussian_filter(maximum_filter(img(bleed), 5), 2.)[ok] * 1.25, 0, 1) * (1 - sm(dist, .008, .016) * 0) * sm(dist, .008, .018))
    if (w > .5).sum() < 50: return 0.                                           # 칠할 것이 없으면 파일을 다시 쓰지 않는다
    fine = (lum - gaussian_filter(img(lum), 2.5)[ok]) * .2                       # 잔결은 남긴다
    new = np.clip(ref * (1 + fine[:, None] / (rl[:, None] + .1)), 0, 1); out = tex.copy(); out[ok] = col + (new - col) * w[:, None]
    # 조각 가장자리 밖의 여백도 같이 칠한다 (그리지 않으면 이음매를 따라 흰 점선이 남는다)
    dd, (iy, ix) = distance_transform_edt(~ok, return_indices=True); pad = (~ok) & (dd < 6) & (img(w)[iy, ix] > .03); out[pad] = out[iy[pad], ix[pad]]
    Image.fromarray((np.clip(out, 0, 1) * 255 + .5).astype(np.uint8)).save(path, quality=95, subsampling=0)
    return float((w > .5).sum()) / max(1, (zone > .5).sum())


def bone(path, name, pos):
    """뼈 하나의 자리를 고쳐 쓴다"""
    raw = bytearray(open(path, "rb").read()); nv, nt, nb, ns = struct.unpack_from("<iiii", raw, 4); o = 20 + nv * 52 + nt * 12
    for _ in range(nb):
        l = raw[o]; n = raw[o + 1:o + 1 + l].decode(); o += 1 + l
        if n == name: struct.pack_into("<3f", raw, o + 4, *pos)
        o += 16
    open(path, "wb").write(bytes(raw))


def fix(D, fid):
    if fid in SKIP: print(fid, "neck: skipped (hood)"); return
    M = Model(f"{D}/{fid}.bytes"); m = measure(M, D, fid)
    if m is None: print(fid, "neck: no bare neck found, skipped"); return
    P = M.P; H = P[:, 1].max(); fem = H < 1.66
    pa = paint(D, fid, M, m, fem) if fid not in KEEP_COLLAR else 0
    chin, th, rho, yc = m["chin"], m["th"], m["rho"], m["yc"]; rm = (m["rx"] + m["rz"]) / 2; dist = (rho - 1) * rm      # 목 겉면에서 바깥으로 (m)
    ycf = np.nanmedian(yc[:2]) if not np.isnan(yc[:2]).all() else chin - .2; ycs = np.nanmedian(yc[3:6]) if not np.isnan(yc[3:6]).all() else ycf
    y = P[:, 1]; dy = np.zeros(len(P))
    # 앞 내리기
    drop = float(np.clip(ycf - (chin - FRONT), 0, DROP))
    if drop > .003:
        a = 1 - sm(th, 40, 85); g = 1 - sm(dist, .03, .11)
        v = sm(chin - .008 - y, 0, chin - .008 - ycf) * (1 - sm(ycf - .02 - y, 0, .13))
        dy -= drop * a * g * v
    # 옆 올리기
    rise = RISE if ycs < chin - .035 else 0.
    if rise > 0:
        b = sm(th, 40, 75) * (1 - .5 * sm(th, 125, 165)); f = 1 - sm(dist, .004, .075)
        u = (1 - sm(y - ycs, 0, .035)) * sm(y - (ycs - .09), 0, .05)
        dy += rise * b * f * u
    hw = M.weight(lambda n: n == "Head"); arm = M.weight(lambda n: "Arm" in n or "Hand" in n)
    dy *= (1 - sm(y, chin - .012, chin + .004)) * (1 - sm(arm, .3, .8))
    d = np.zeros_like(P); d[:, 1] = dy
    # 목 기둥 가늘게: 턱 밑 2.5cm 부터 옷깃까지, 턱 모서리보다 넓던 목 밑동을 줄인다 (선반은 목에서 멀수록 그대로)
    want = (.050 if fem else .058) * H / (1.60 if fem else 1.74); k = float(np.clip(want / m["rx"], TAPER, 1))
    if k < .995:
        t = sm(chin - y, .008, .028) * sm(y - (ycs - .05), 0, .04) * (1 - sm(rho, 1.08, 1.7)) * (1 - sm(y, chin - .012, chin + .004)) * (1 - sm(arm, .3, .8))
        d[:, 0] = (P[:, 0] - m["x0"]) * (k - 1) * t; d[:, 2] = (P[:, 2] - m["cz"]) * (k - 1) * t * .6
    mv = np.linalg.norm(d, axis=1) > 1e-5
    d = smooth(M.F, d, 4, np.clip(smooth(M.F, mv.astype(float), 2) * 1.5, 0, 1) * .6); Q = P + d
    # 목 겉면 고르기: 턱 밑부터 옷깃 조금 아래까지의 잔 굴곡을 편다
    ws = (M.hair < .3) * (1 - sm(rho, 1.25, 1.7)) * sm(chin - y, .012, .03) * sm(y - (min(ycs, ycf) - .06), 0, .03) * (1 - sm(arm, .3, .8))
    Q = smooth(M.F, Q, 6, ws * .8)
    lp = M.lock_points(); lq = None
    if lp is not None:
        from scipy.spatial import cKDTree
        dd, ii = cKDTree(P).query(lp, k=8); ww = 1 / (dd + .004) ** 2; ww /= ww.sum(1, keepdims=True); lq = lp + (d[ii] * ww[..., None]).sum(1) * (1 - sm(dd[:, 0], .004, .02))[:, None]
    print(fid, "neck: r %.1f/%.1fcm  collar front chin-%.1f side chin-%.1f  drop %.1f rise %.1f cm  width x%.2f  repainted %.0f%%" % (m["rx"] * 100, m["rz"] * 100, (chin - ycf) * 100, (chin - ycs) * 100, drop * 100, rise * 100, k, pa * 100))
    M.save(Q, lq)
    hj = M.J["Head"]; bone(M.path, "Head", [hj[0], chin + HEAD_UP, hj[2] - HEAD_BACK])


# 앞 가운데 트인 깃: 손님마다 손으로 정한 모양. 값은 (턱 밑 깊이 mm, 가운데에서 반폭 mm) 꺾은선.
#   tol 얼룩으로 보는 문턱(작을수록 엄하게)
#   skin  이 안만 살, 밖의 살색은 둘레 옷 색으로        fill  참이면 skin 안의 빈 곳도 살로 메운다
#   inner 셔츠·넥타이·안에 입은 옷 자리 (그대로 둔다)     clean 이 깊이까지, skin·inner 밖에서 옷 색과 다른 얼룩(희끗함·검은 번짐)을 옷 색으로   xmax clean 의 옆 한계
R0 = [(0, 62), (45, 58), (60, 48), (72, 32), (80, 0)]                                           # 목에 붙는 둥근 깃
OPENING = {
    "f_30": dict(skin=[(0, 60), (45, 58), (60, 50), (100, 22), (230, 22)]),                                  # 정장: 셔츠 깃까지 V
    "f_35": dict(skin=[(0, 60), (45, 58), (62, 46), (80, 38), (100, 36), (112, 28), (119, 0)], fill=True),   # 둥근 목 티셔츠: U
    "f_40": dict(skin=[(0, 62), (55, 60), (75, 54), (92, 40), (102, 24), (107, 0)], fill=True),              # 깃 없는 점퍼: 얕고 넓은 U
    "f_14": dict(skin=[(0, 62), (50, 58), (70, 50), (88, 30), (96, 0)], fill=True),
    "f_26": dict(skin=[(0, 62), (45, 58), (60, 48), (72, 36), (80, 0)], fill=True, inner=[(0, 0), (70, 0), (78, 48), (110, 46), (150, 26), (215, 14), (230, 14)], clean=175, tol=.45),
    "f_37": dict(skin=[(0, 62), (45, 58), (60, 48), (70, 34), (76, 0)], inner=[(0, 0), (62, 0), (70, 44), (100, 36), (140, 24), (200, 16), (230, 16)], clean=120),
    "f_34": dict(skin=R0), "f_23": dict(skin=[(0, 62), (45, 58), (62, 48), (72, 30), (78, 0)]), "f_18": dict(skin=R0),
    "f_41": dict(skin=[(0, 62), (45, 58), (60, 50), (75, 36), (86, 0)]),
    "f_45": dict(skin=[(0, 62), (45, 58), (65, 50), (85, 40), (98, 24), (104, 0)], fill=True),
    "f_28": dict(skin=[(0, 62), (40, 60), (55, 54), (66, 40), (72, 0)], fill=True),
    "f_33": dict(skin=[(0, 62), (45, 58), (60, 46), (100, 14), (118, 0)], clean=130, strength=.7),
    "haeun": dict(skin=[(0, 62), (45, 58), (62, 50), (75, 36), (84, 0)], fill=True, clean=75),
    "manager": dict(skin=[(0, 62), (45, 58), (62, 46), (82, 22), (90, 0)], inner=[(0, 0), (60, 0), (70, 60), (95, 56), (110, 36), (215, 4), (230, 4)], clean=110),
    "police": dict(skin=[(0, 62), (45, 58), (60, 46), (70, 32), (78, 0)]),
    "f_20": dict(skin=[(0, 62), (45, 58), (65, 52), (85, 40), (100, 20), (106, 0)], fill=True, clean=140),   # 회색 깃 뭉치를 점퍼 색으로
    "f_09": dict(skin=[(0, 62), (45, 58), (58, 48), (66, 30), (72, 0)], inner=[(0, 0), (62, 0), (70, 45), (120, 40), (160, 22), (230, 18)], clean=150, xmax=85),
}


def front(D, fid):
    """앞 가운데 트인 깃을 OPENING 의 모양으로 다듬는다 (neck.py 를 돌린 다음, 색만. 여러 번 돌려도 된다)"""
    import npr
    from scipy.ndimage import gaussian_filter, distance_transform_edt
    o_ = OPENING[fid]; shape = o_["skin"]; fill = o_.get("fill", False); M = Model(f"{D}/{fid}.bytes"); m = measure(M, D, fid); c = M.c
    path = f"{D}/{fid}_tex.jpg"; tex = np.asarray(Image.open(path).convert("RGB")).astype(np.float32) / 255; H, W = tex.shape[:2]
    o = npr.raster(np.stack([c.UV[:, 0] * W, (1 - c.UV[:, 1]) * H], 1), np.zeros(len(c.P)), c.F, np.hstack([c.P, M.hair[M.inv][:, None]]), W, H); ok = ~np.isnan(o[..., 0]); q = o[ok]; p = q[:, :3]
    x = np.abs(p[:, 0] - m["x0"]) * 1000; d = (m["chin"] - p[:, 1]) * 1000; col = tex[ok]; lum = col @ LUM
    zone = (p[:, 2] > m["cz"]) & (q[:, 3] < .3) & (d > 25) & (d < 230) & (x < 135)
    sk = np.median(col[zone & (d < 50) & (x < 30)], 0); gm = np.median(col[zone & (d > 120) & (x > 70)], 0)
    ds, dg = np.linalg.norm(col - sk, axis=1), np.linalg.norm(col - gm, axis=1); sat = np.ptp(col, axis=1) / (col.max(1) + .02)
    skinlike = sm(dg - ds, -.02, .06) * sm(sat, .12, .22)                          # 옷보다 살에 가깝고 빛깔이 있다 (흰 셔츠는 아니다)
    hw = np.interp(d, [a for a, _ in shape], [b for _, b in shape]); out_ = sm(x - hw, -1.5, 1.5)
    edge = sm(d, 25, 40) * (1 - sm(d, 210, 230)) * (1 - sm(x, 120, 135)) * zone
    inn = o_.get("inner"); keep = 1 - sm(x - np.interp(d, [a for a, _ in inn], [b for _, b in inn]), -1.5, 1.5) if inn else np.zeros(len(d))

    def img(v):
        z = np.zeros((H, W), np.float32); z[ok] = v; return z
    w_out = np.clip(gaussian_filter(img(skinlike * out_ * edge), 1.5)[ok] * 1.6, 0, 1) * out_
    # 얼룩: 옷 색과 빛깔이 다르거나 훨씬 밝거나 어두운 곳
    ratio = (lum + .02) / (gm @ LUM + .02); t_ = o_.get("tol", 1.); bad = np.maximum.reduce([sm(np.abs(ch(col) - ch(gm[None])).sum(1), .06 * t_, .12 * t_), sm(ratio, 1 + .35 * t_, 1 + .7 * t_), sm(1 / ratio, 1.6, 2.2)])
    if o_.get("clean"):
        cz_ = edge * out_ * (1 - keep) * (1 - sm(d, o_["clean"] - 15, o_["clean"])) * (1 - sm(x, o_.get("xmax", 120) - 10, o_.get("xmax", 120)))
        w_out = np.maximum(w_out, np.clip(gaussian_filter(img(bad * cz_), 1.5)[ok] * 1.6, 0, 1) * out_ * (1 - keep) * o_.get("strength", 1.))
    # 칠할 옷 색: 가까운 곳의 멀쩡한 옷 (셔츠 안이면 셔츠 색이 된다)
    g = (zone & (skinlike < .3) & ((bad < .3) | (keep > .5))).astype(np.float32); G = gaussian_filter(img(g), 9)
    R = np.stack([gaussian_filter(img(col[:, k] * g), 9) for k in range(3)], -1)[ok] / (G[ok][:, None] + 1e-4); cref = np.where(G[ok][:, None] > .05, R, gm[None])
    if o_.get("clean"): cref = np.where((keep > .5)[:, None], cref, gm[None] * .5 + cref * .5)
    fine = (lum - gaussian_filter(img(lum), 2.5)[ok]) * .2; new = col.copy()
    new += (np.clip(cref * (1 + fine[:, None] / (cref @ LUM + .1)[:, None]), 0, 1) - new) * w_out[:, None]
    if fill:
        w_in = np.clip(gaussian_filter(img((1 - skinlike) * (1 - out_) * edge * (1 - sm(d, shape[-1][0] - 12, shape[-1][0] - 4))), 1.5)[ok] * 1.6, 0, 1) * (1 - out_)
        g = (zone & (d < 110) & (x < hw - 4) & (skinlike > .6)).astype(np.float32); G = gaussian_filter(img(g), 14)
        R = np.stack([gaussian_filter(img(col[:, k] * g), 14) for k in range(3)], -1)[ok] / (G[ok][:, None] + 1e-4); ref = np.where(G[ok][:, None] > .02, R, sk[None])
        new += (ref - new) * w_in[:, None]
    else: w_in = np.zeros(len(col))
    wt = np.maximum(w_out, w_in); res = tex.copy(); res[ok] = new
    dd, (iy, ix) = distance_transform_edt(~ok, return_indices=True); pad = (~ok) & (dd < 6) & (img(wt)[iy, ix] > .03); res[pad] = res[iy[pad], ix[pad]]
    Image.fromarray((np.clip(res, 0, 1) * 255 + .5).astype(np.uint8)).save(path, quality=95, subsampling=0)
    print(fid, "front opening: %d px to cloth, %d px to skin" % ((w_out > .5).sum(), (w_in > .5).sum()))


EVEN = {"f_30": .75, "f_38": .75, "f_41": .5}   # 목 살이 얼룩덜룩하거나 얼굴과 빛깔이 다른 손님: 고르게 펴는 세기


def even(D, fid):
    """목 살의 얼룩을 고르게 펴고 빛깔을 얼굴(턱 옆)에 맞춘다 (색만, neck.py·front 다음)"""
    import npr
    from scipy.ndimage import gaussian_filter, distance_transform_edt
    k = EVEN[fid]; M = Model(f"{D}/{fid}.bytes"); m = measure(M, D, fid); c = M.c
    path = f"{D}/{fid}_tex.jpg"; tex = np.asarray(Image.open(path).convert("RGB")).astype(np.float32) / 255; H, W = tex.shape[:2]
    o = npr.raster(np.stack([c.UV[:, 0] * W, (1 - c.UV[:, 1]) * H], 1), np.zeros(len(c.P)), c.F, np.hstack([c.P, M.hair[M.inv][:, None]]), W, H); ok = ~np.isnan(o[..., 0]); q = o[ok]; p = q[:, :3]
    msk = np.asarray(Image.open(f"{D}/{fid}_msk.jpg").convert("RGB").resize((W, H), Image.BILINEAR))[..., 0][ok] / 255.
    x = np.abs(p[:, 0] - m["x0"]) * 1000; d = (m["chin"] - p[:, 1]) * 1000; col = tex[ok]; lum = col @ LUM; front_ = p[:, 2] > m["cz"]
    rho = np.hypot((p[:, 0] - m["x0"]) / m["rx"], (p[:, 2] - m["cz"]) / m["rz"]); dt = d + np.clip(m["cz"] - p[:, 2], 0, .08) * 600     # 뒤는 목덜미가 높다
    face = front_ & (msk > .75) & (q[:, 3] < .3) & (d > -45) & (d < -8) & (x > 25) & (x < 60); fc = np.median(col[face], 0)
    core = front_ & (msk > .75) & (q[:, 3] < .3) & (d > 15) & (d < 45) & (x < 40); sk = np.median(col[core], 0)
    gm = np.median(col[front_ & (q[:, 3] < .3) & (d > 120) & (d < 230) & (x > 70) & (x < 135)], 0)
    skinlike = sm(np.linalg.norm(col - gm, axis=1) - np.linalg.norm(col - sk, axis=1), -.02, .06)
    tgt = (q[:, 3] < .3) & (((msk > .6) & (rho < 1.25)) | ((skinlike > .5) & (fid in OPENING))) & (d < 230) & (x < 135)   # 트인 깃을 정한 손님만 가슴 살까지
    if fid in OPENING:
        sh = OPENING[fid]["skin"]; tgt &= ~(front_ & (x > np.interp(d, [a for a, _ in sh], [b for _, b in sh]) - 1))
    w = tgt * sm(dt, 4, 24) * k

    def img(v):
        z = np.zeros((H, W), np.float32); z[ok] = v; return z
    g = (tgt & (np.linalg.norm(col - sk, axis=1) < .12)).astype(np.float32); G = gaussian_filter(img(g), 12)
    R = np.stack([gaussian_filter(img(col[:, i] * g), 12) for i in range(3)], -1)[ok] / (G[ok][:, None] + 1e-4); ref = np.where(G[ok][:, None] > .02, R, sk[None])
    ref = ref * (1 + (fc / sk - 1) * .7)[None]                                  # 얼굴 빛깔 쪽으로
    ref *= (1 - .10 * (1 - sm(dt, 10, 45)))[:, None]                            # 턱 밑 그늘
    fine = (lum - gaussian_filter(img(lum), 2.)[ok]) * .5
    new = np.clip(ref * (1 + fine[:, None] / (lum[:, None] + .1)), 0, 1); wi = np.clip(gaussian_filter(img(w), 1.2)[ok], 0, 1) * (w > 0)
    res = tex.copy(); res[ok] = col + (new - col) * wi[:, None]
    dd, (iy, ix) = distance_transform_edt(~ok, return_indices=True); pad = (~ok) & (dd < 6) & (img(wi)[iy, ix] > .03); res[pad] = res[iy[pad], ix[pad]]
    Image.fromarray((np.clip(res, 0, 1) * 255 + .5).astype(np.uint8)).save(path, quality=95, subsampling=0)
    print(fid, "neck skin evened: %d px, face/neck gain" % (wi > .3).sum(), np.round(fc / sk, 2))


if __name__ == "__main__":
    if sys.argv[1] == "even":
        for f in sys.argv[3:] or sorted(EVEN): even(sys.argv[2], f)
        sys.exit()
    if sys.argv[1] == "front":
        for f in sys.argv[3:] or sorted(OPENING): front(sys.argv[2], f)
        sys.exit()
    for f in sys.argv[2:]: fix(sys.argv[1], f)
