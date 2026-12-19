# 가슴 앞 옷의 얼룩을 손본다 (색만. neck.py·yoke.py 다음, maps.py 앞. 2026-12-10 PLAN_REVIEW C3·C4).
# 사진에서 만든 몸은 셔츠 깃·넥타이·안에 입은 옷이 뭉개져 흰 덩어리·검은 번짐·살색 조각으로 남는다.
#   suit  <id ...>  정장의 V 자 안(셔츠·깃·넥타이)을 다시 그린다. 모양은 SUIT.
#   heal  <id ...>  HEAL 에 적은 자리(타원)를 둘레의 멀쩡한 옷 색으로 메운다.
# 자리는 정면에서 본 mm: sx 는 화면 오른쪽이 + (손님의 왼쪽), d 는 턱 밑으로 내려간 깊이.
# suit 는 여러 번 돌려도 같다. heal 은 메운 자리를 다시 메울 뿐이라 여러 번 돌려도 된다.
#   shoes <id ...>  정장에 신은 흰 신을 가죽 구두 색으로.
#   sneakers <id ...>  신에 살색으로 남은 곳을 흰 신 색으로 (f_40 짝짝이 신).
#   python collar.py <Characters 폴더> suit|heal|shoes|sneakers [id ...]
import sys, os, numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import npr, neck
from PIL import Image
from scipy.ndimage import gaussian_filter, distance_transform_edt
from reshape import Model, sm, smooth

LUM = np.array([.299, .587, .114])

# 정장: top·bottom 은 셔츠가 보이는 V 의 위·아래 깊이, hw 는 (깊이, 반폭) 꺾은선, shirt·tie 는 색 (tie 가 없으면 단추 셔츠), stripe 는 넥타이 줄무늬 색
SUIT = {
    "f_14": dict(hw=[(84, 46), (206, 4)], shirt=(.86, .87, .89), tie=(.15, .18, .31), stripe=(.30, .34, .50)),
    "f_37": dict(hw=[(72, 44), (198, 4)], shirt=(.86, .87, .89), tie=(.19, .21, .26)),
    "f_26": dict(hw=[(66, 44), (210, 4)], shirt=(.77, .83, .91), tie=(.18, .33, .60), clean=(110., .55)),
    "f_30": dict(hw=[(76, 42), (112, 33), (292, 6)], shirt=(.85, .83, .77), tie=(.25, .15, .10)),
    "f_41": dict(hw=[(64, 46), (112, 44), (228, 4)], shirt=(.80, .82, .86), tie=None),
}

# 메울 자리: (sx, d, 반폭, 반높이[, 기울기°]) 타원들. src=(sx, d, 반지름) 을 주면 그 자리의 옷 색으로, 없으면 둘레에서 번져 온 색으로.
# auto=문턱 이면 자리 안에서도 옷 색과 다른 곳만 (작을수록 엄하게).
HEAL = {
    "f_26": [dict(at=[(-78, 100, 62, 78), (72, 92, 46, 58)], src=(-70, 235, 22), auto=.22)],                # 어깨·옷깃의 희끗한 번짐
    "f_14": [dict(at=[(85, 80, 24, 17)])],                                                                 # 오른 깃의 검은 얼룩
    "f_09": [dict(at=[(100, 95, 30, 42)], auto=.8)],                                                       # 형광 조끼의 검은 줄
    "f_20": [dict(at=[(-82, 150, 44, 17), (72, 150, 44, 17)], k=.75), dict(at=[(-30, 66, 20, 12), (-12, 96, 16, 9)])],   # 깃 밑 검은 띠, 회색 조각
    "f_12": [dict(at=[(-118, 98, 40, 50), (74, 80, 30, 30)], auto=.3), dict(at=[(72, 136, 15, 11, 30)])],                                   # 흰 점퍼 깃의 거뭇한 얼룩
        "f_02": [dict(at=[(0, 78, 44, 12)], auto=.7)],                                                         # 셔츠 깃 밑의 회색 번짐
    "f_11": [dict(at=[(-95, 85, 42, 36), (95, 66, 30, 24)], auto=.7)],                                     # 후드의 검은 얼룩
    "f_23": [dict(at=[(92, 55, 17, 15)])],
    "f_28": [dict(at=[(0, 86, 150, 34)], src=(0, 190, 45), auto=.5)],                                      # 털옷 위쪽의 밋밋한 띠
    "f_42": [dict(at=[(-50, 90, 17, 15)])],
    "police": [dict(at=[(0, 86, 22, 14)], auto=.8)],
    # 가슴의 M 자 물결 (PLAN_REVIEW C4): 사진의 깃 아랫선이 구불구불한 검은 줄로 남아 maps.py 가 깊은 골로 만든다
    "f_18": [dict(at=[(0, 135, 165, 34)], src=(-95, 215, 20), auto=.6)],
    "f_32": [dict(at=[(0, 100, 165, 56)], src=(0, 225, 40), auto=.5)],
    "f_42": [dict(at=[(0, 95, 165, 42)], src=(-100, 168, 18), auto=.5)],
    "f_29": [dict(at=[(-62, 85, 52, 28), (62, 85, 52, 28)], src=(-80, 200, 25), auto=.6)],
    "f_22": [dict(at=[(0, 235, 165, 115)], src=(-60, 172, 12), auto=.7, k=.55)],                           # 누빔 줄은 옅게만
}


def load(D, fid):
    M = Model(f"{D}/{fid}.bytes"); c = M.c; m = neck.measure(M, D, fid)
    chin = m["chin"] if m else c.spots["mole_chin"][1]; x0 = m["x0"] if m else c.spots["mole_chin"][0]; cz = m["cz"] if m else M.J["Neck"][2]
    path = f"{D}/{fid}_tex.jpg"; tex = np.asarray(Image.open(path).convert("RGB")).astype(np.float32) / 255; H, W = tex.shape[:2]
    o = npr.raster(np.stack([c.UV[:, 0] * W, (1 - c.UV[:, 1]) * H], 1), np.zeros(len(c.P)), c.F, np.hstack([c.P, M.hair[M.inv][:, None]]), W, H); ok = ~np.isnan(o[..., 0]); q = o[ok]
    p = q[:, :3]; sx = -(p[:, 0] - x0) * 1000; d = (chin - p[:, 1]) * 1000; front = sm(p[:, 2] - cz, -.02, .0) * (q[:, 3] < .3)
    return dict(M=M, path=path, tex=tex, H=H, W=W, ok=ok, sx=sx, d=d, front=front, chin=chin, x0=x0, cz=cz)


def img(L, v):
    z = np.zeros((L["H"], L["W"]) + v.shape[1:], np.float32); z[L["ok"]] = v; return z


def write(L, new, w):
    res = L["tex"].copy(); res[L["ok"]] = new; ok = L["ok"]
    dd, (iy, ix) = distance_transform_edt(~ok, return_indices=True); pad = (~ok) & (dd < 6) & (img(L, w)[iy, ix] > .03); res[pad] = res[iy[pad], ix[pad]]
    Image.fromarray((np.clip(res, 0, 1) * 255 + .5).astype(np.uint8)).save(L["path"], quality=95, subsampling=0)


def grain(L, seed, s1=.9, s2=3.5):
    """천의 잔결: 텍스처 공간의 고운 잡음 + 굵은 잡음 (평균 0, 표준편차 1 쯤)"""
    r = np.random.default_rng(seed).normal(size=(L["H"], L["W"])).astype(np.float32)
    a = gaussian_filter(r, s1); b = gaussian_filter(r, s2); return (a / a.std() * .6 + b / b.std() * .8)[L["ok"]]


def seg(px, py, a, b):
    """점에서 선분까지의 거리 (mm)"""
    ax, ay = a; bx, by = b; t = np.clip(((px - ax) * (bx - ax) + (py - ay) * (by - ay)) / ((bx - ax) ** 2 + (by - ay) ** 2), 0, 1)
    return np.hypot(px - ax - t * (bx - ax), py - ay - t * (by - ay))


def suit(D, fid):
    o_ = SUIT[fid]; L = load(D, fid); sx, d = L["sx"], L["d"]; ax = np.abs(sx); col = L["tex"][L["ok"]].copy(); hwp = o_["hw"]; d0, dV = hwp[0][0], hwp[-1][0]
    hw = np.interp(d, [a for a, _ in hwp], [b for _, b in hwp]); w0 = hwp[0][1]
    top = d0 - 5. * (ax / w0) ** 2                                                                        # 셔츠 윗선: 가운데가 낮은 얕은 U
    inside = (1 - sm(ax - hw, -1., 1.)) * sm(d - top, -1.5, 1.5) * (1 - sm(d, dV - 2, dV + 1)) * L["front"]
    # V 밖에 남은 옛 셔츠·넥타이 조각(희끗한 덩어리, 다른 빛깔)은 둘레의 멀쩡한 재킷 색으로
    reach, t = o_.get("clean", (46., 1.)); far = (L["front"] > .5) & (d > 130) & (d < 240) & (ax > 60) & (ax < 125); gm = np.median(col[far], 0)
    ratio = (col @ LUM + .02) / (gm @ LUM + .02); chm = lambda a: a / (a.sum(-1, keepdims=True) + 1e-3)
    bad = np.maximum.reduce([sm(np.abs(chm(col) - chm(gm[None])).sum(1), .07 * t, .13 * t), sm(ratio, 1 + .30 * t, 1 + .55 * t), sm(1 / ratio, 1.7, 2.3)])
    cz = L["front"] * (1 - inside) * sm(d, d0 - 14, d0 - 4) * (1 - sm(d, dV + 4, dV + 18)) * (1 - sm(ax - hw, reach - 10, reach))
    good = ((L["front"] > .5) & (bad < .25) & (inside < .05) & (d > d0 - 14) & (ax < 150)).astype(np.float32); G = gaussian_filter(img(L, good), 10)[L["ok"]]
    ref = np.stack([gaussian_filter(img(L, col[:, i] * good), 10)[L["ok"]] for i in range(3)], -1) / (G[:, None] + 1e-4); ref = np.where(G[:, None] > .06, ref, gm[None])
    w_c = np.clip(gaussian_filter(img(L, bad * cz), 1.6)[L["ok"]] * 1.8, 0, 1) * (cz > 0)
    lumc = col @ LUM; fine = np.clip(lumc - gaussian_filter(img(L, lumc), 2.5)[L["ok"]], -.02, .02) * .5
    col = col + (np.clip(ref + fine[:, None], 0, 1) - col) * w_c[:, None]
    g = grain(L, sum(map(ord, fid))); shirt = np.array(o_["shirt"])[None] * (1 + .012 * g)[:, None]
    shade = (.80 + .20 * sm(d - top, 0, 40)) * (1 - .20 * np.exp(-np.clip(hw - ax, 0, None) / 5.))       # 턱 밑 그늘, 옷깃(라펠) 밑 그늘
    tie = o_.get("tie"); kw0, kw1, kl = 15., 10.5, 27.                                                    # 매듭: 위 반폭, 아래 반폭, 길이
    tip = (w0 * .62, d0 + 46.); inner = (kw1 + 1.5 if tie is not None else 5., d0 + 24.); outer = (min(w0, np.interp(d0 + 8, [a for a, _ in hwp], [b for _, b in hwp])), d0 + 6.)
    # 셔츠 깃: 매듭 옆에서 깃 끝(tip)으로 내려가 옷깃 밑으로 들어가는 잎. 잎 안은 조금 밝고, 아랫변 아래에 그늘
    e1 = seg(ax, d, inner, tip); e2 = seg(ax, d, tip, outer)
    leaf_side = (ax - inner[0]) * (tip[1] - inner[1]) - (d - inner[1]) * (tip[0] - inner[0])             # 아랫변의 위쪽(+)이 잎
    in_leaf = sm(leaf_side, -40, 40) * (1 - sm(d, tip[1] - 2, tip[1] + 2)) * sm(ax, inner[0] - 3, inner[0])
    shirt = shirt * (1 + .035 * in_leaf)[:, None] * (1 - .16 * np.exp(-e1 / 1.1) - .10 * np.exp(-e2 / 1.1) - .10 * (1 - in_leaf) * np.exp(-e1 / 7.))[:, None]
    if tie is None:
        # 단추 셔츠: 가운데 여밈 선과 단추
        shirt = shirt * (1 - .10 * np.exp(-np.abs(ax - 7.) / .9))[:, None]
        for bd in np.arange(d0 + 42, dV - 20, 42.): shirt = shirt * (1 - .45 * (1 - sm(np.hypot(sx, d - bd), 2.6, 3.8)))[:, None]
        new = shirt * shade[:, None]
    else:
        tw = np.where(d < d0 + 4 + kl, kw0 + (kw1 - kw0) * np.clip((d - d0 - 4) / kl, 0, 1), kw1 + (d - d0 - 4 - kl) * .075)
        in_tie = (1 - sm(ax - tw, -.9, .9)) * sm(d, d0 + 1, d0 + 3.5)
        tc = np.array(tie)[None] * (1 + .03 * g)[:, None] * (1 - .20 * (ax / np.maximum(tw, 1)) ** 2)[:, None]
        if o_.get("stripe"):                                                                              # 비스듬한 줄무늬
            ph = ((sx + d) / 13.) % 1.; st = sm(ph, .0, .08) * (1 - sm(ph, .22, .30)); tc = tc + (np.array(o_["stripe"])[None] - tc) * (st * .8)[:, None]
        knot_edge = np.exp(-np.abs(d - (d0 + 4 + kl)) / 1.4) * (ax < tw + 1)                             # 매듭 밑 주름
        tc = tc * (1 - .30 * knot_edge - .10 * sm(d, d0 + 4 + kl - 8, d0 + 4 + kl) * (d < d0 + 4 + kl))[:, None]
        shirt = shirt * (1 - .14 * np.exp(-np.clip(ax - tw, 0, None) / 2.2) * (d > d0 + 3))[:, None]     # 넥타이가 셔츠에 드리운 그늘
        new = (shirt + (tc - shirt) * in_tie[:, None]) * shade[:, None]
    w = np.clip(gaussian_filter(img(L, inside), .8)[L["ok"]], 0, 1); out = col + (np.clip(new, 0, 1) - col) * w[:, None]
    write(L, out, np.maximum(w, w_c)); print("%-7s suit front: %d px, cleaned %d px" % (fid, (w > .5).sum(), (w_c > .5).sum()), flush=True)


def heal(D, fid):
    L = load(D, fid); M = L["M"]; c = M.c; sx, d = L["sx"], L["d"]; col = L["tex"][L["ok"]].copy(); W, H = L["W"], L["H"]; out = col.copy(); wsum = np.zeros(len(col)); n = 0
    for k, r in enumerate(HEAL[fid]):
        wr = np.zeros(len(col))
        for e in r["at"]:
            cx, cd, rx, rd = e[:4]; a = np.radians(e[4]) if len(e) > 4 else 0.; u = (sx - cx) * np.cos(a) + (d - cd) * np.sin(a); v = -(sx - cx) * np.sin(a) + (d - cd) * np.cos(a)
            wr = np.maximum(wr, 1 - sm(np.hypot(u / rx, v / rd), .82, 1.12))
        wr = wr * (L["front"] if not r.get("back") else 1)
        if r.get("src"):
            qx, qd, qr = r["src"]; s = (np.hypot(sx - qx, d - qd) < qr) & (L["front"] > .5); fill = np.median(col[s], 0)[None].repeat(len(col), 0); sd = float((col[s] @ LUM).std())
        else:
            # 둘레에서 메시를 따라 번져 온 색
            px = np.clip((c.UV[:, 0] * W).astype(int), 0, W - 1); py = np.clip(((1 - c.UV[:, 1]) * H).astype(int), 0, H - 1); bl = gaussian_filter(L["tex"], (2.5, 2.5, 0))
            cnt = np.bincount(M.inv, minlength=len(M.P)).astype(float); vc = np.stack([np.bincount(M.inv, bl[py, px][:, i], len(M.P)) for i in range(3)], 1) / cnt[:, None]
            vw = np.bincount(M.inv, img(L, wr)[py, px], len(M.P)) / cnt; known = (vw < .02).astype(float); num = vc * known[:, None]; den = known.copy(); full = np.ones(len(M.P))
            for _ in range(60): num = smooth(M.F, num, 1, full); den = smooth(M.F, den, 1, full); num = np.where(known[:, None] > .5, vc, num); den = np.where(known > .5, 1., den)
            fv = (num / (den[:, None] + 1e-6))[M.inv]
            o = npr.raster(np.stack([c.UV[:, 0] * W, (1 - c.UV[:, 1]) * H], 1), np.zeros(len(c.P)), c.F, fv, W, H); fill = np.nan_to_num(o)[L["ok"]]
            ring = (wr < .05) & (gaussian_filter(img(L, wr), 6)[L["ok"]] > .02); sd = float((col[ring] @ LUM).std()) if ring.sum() > 50 else .02
        fill = fill * (1 + np.clip(sd, .004, .03) * .9 * grain(L, 7 + k + sum(map(ord, fid)))[:, None] / (fill @ LUM + .08)[:, None])
        if r.get("auto"):
            t = r["auto"]; ratio = (col @ LUM + .02) / (fill @ LUM + .02); ch = lambda a: a / (a.sum(-1, keepdims=True) + 1e-3)
            bad = np.maximum.reduce([sm(np.abs(ch(col) - ch(fill)).sum(1), .05 * t, .10 * t), sm(ratio, 1 + .18 * t, 1 + .36 * t), sm(1 / ratio, 1 + .18 * t, 1 + .36 * t)])
            wr = wr * np.clip(gaussian_filter(img(L, bad * (wr > 0)), 1.6)[L["ok"]] * 1.7, 0, 1)
        w = np.clip(gaussian_filter(img(L, wr), 1.2)[L["ok"]], 0, 1) * r.get("k", 1.); out = out + (np.clip(fill, 0, 1) - out) * w[:, None]; wsum = np.maximum(wsum, w); n += int((w > .5).sum())
    write(L, out, wsum); print("%-7s healed: %d px in %d spots" % (fid, n, len(HEAL[fid])), flush=True)


# 구두: 정장에 흰 운동화처럼 보이는 신을 가죽 구두 색으로 (밝기의 결은 남긴다)
SHOES = {"f_14": (.060, .058, .064), "f_37": (.060, .058, .064), "f_26": (.060, .058, .064), "f_30": (.150, .085, .050)}


def shoes(D, fid):
    M = Model(f"{D}/{fid}.bytes"); c = M.c; k = c.P[:, 1].max() / 1.74
    path = f"{D}/{fid}_tex.jpg"; tex = np.asarray(Image.open(path).convert("RGB")).astype(np.float32) / 255; H, W = tex.shape[:2]
    o = npr.raster(np.stack([c.UV[:, 0] * W, (1 - c.UV[:, 1]) * H], 1), np.zeros(len(c.P)), c.F, c.P, W, H); ok = ~np.isnan(o[..., 0]); y = o[ok][:, 1] / k; col = tex[ok]; lum = col @ LUM
    L = dict(H=H, W=W, ok=ok, tex=tex, path=path); base = np.array(SHOES[fid]); leg = np.median(col[(y > .16) & (y < .25)], 0); low = y < .135
    away = sm(np.linalg.norm(col - leg, axis=1), .07, .16)                                    # 바짓단과 다른 빛깔 = 신
    w = np.maximum(away * (1 - sm(y, .110, .130)), 1 - sm(y, .018, .030)) * low
    w = np.clip(gaussian_filter(img(L, w), 1.2)[ok] / (gaussian_filter(ok.astype(np.float32), 1.2)[ok] + 1e-3), 0, 1) * low     # 조각(UV 섬) 가장자리에서 옅어지지 않게
    ref = np.median(lum[w > .6]); rel = np.clip(lum / (ref + 1e-3), .3, 1.6)
    new = base[None] * (.45 + .75 * rel ** 1.5)[:, None] + .10 * sm(rel, 1.12, 1.45)[:, None]   # 그늘은 그대로, 밝은 곳은 가죽의 윤
    write(L, col + (np.clip(new, 0, 1) - col) * w[:, None], w); print("%-7s shoes: %d px" % (fid, (w > .5).sum()), flush=True)


def sneakers(D, fid):
    """짝짝이 신 (f_40: 왼발 앞쪽이 살색): 신에서 살색으로 남은 곳을 그 사람의 흰 신 색으로. 밝기의 결은 남긴다. 다시 돌려도 같다"""
    M = Model(f"{D}/{fid}.bytes"); c = M.c; k = c.P[:, 1].max() / 1.74
    path = f"{D}/{fid}_tex.jpg"; tex = np.asarray(Image.open(path).convert("RGB")).astype(np.float32) / 255; H, W = tex.shape[:2]
    o = npr.raster(np.stack([c.UV[:, 0] * W, (1 - c.UV[:, 1]) * H], 1), np.zeros(len(c.P)), c.F, c.P, W, H); ok = ~np.isnan(o[..., 0]); y = o[ok][:, 1] / k; col = tex[ok]; lum = col @ LUM
    L = dict(H=H, W=W, ok=ok, tex=tex, path=path); leg = np.median(col[(y > .16) & (y < .25)], 0); low = y < .135
    away = sm(np.linalg.norm(col - leg, axis=1), .07, .16)
    shoe = np.maximum(away * (1 - sm(y, .110, .130)), 1 - sm(y, .018, .030)) * low
    sat = (col.max(1) - col.min(1)) / (col.max(1) + 1e-3); warm = col[:, 0] - col[:, 2]
    white = (shoe > .6) & (sat < .10) & (lum > .45)
    if white.sum() < 200: print("%-7s sneakers: 흰 신을 못 찾음" % fid); return
    ref = np.median(col[white], 0); skin = shoe * sm(sat, .13, .24) * sm(warm, .05, .12)
    w = np.clip(gaussian_filter(img(L, skin), 1.5)[ok] / (gaussian_filter(ok.astype(np.float32), 1.5)[ok] + 1e-3) * 1.6, 0, 1) * low * sm(shoe, .2, .5)
    hit = w > .5
    if hit.sum() < 50: print("%-7s sneakers: 고칠 곳 없음" % fid); return
    rel = np.clip(lum / (np.median(lum[hit]) + 1e-3), .72, 1.12)
    write(L, col + (np.clip(ref[None] * rel[:, None], 0, 1) - col) * w[:, None], w); print("%-7s sneakers: %d px, 흰 신 %s" % (fid, hit.sum(), np.round(ref, 2)), flush=True)


if __name__ == "__main__":
    if sys.argv[2] == "sneakers":
        for f in sys.argv[3:]: sneakers(sys.argv[1], f)
        sys.exit()
    if sys.argv[2] == "shoes":
        for f in sys.argv[3:] or sorted(SHOES): shoes(sys.argv[1], f)
        sys.exit()
    D, mode = sys.argv[1], sys.argv[2]
    for f in sys.argv[3:] or sorted(SUIT if mode == "suit" else HEAL): (suit if mode == "suit" else heal)(D, f)
