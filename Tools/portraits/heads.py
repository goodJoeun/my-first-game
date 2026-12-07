# 3D 손님의 머리 둘레를 다듬는다 (build_npc.py 다음, maps.py 앞). necks.py 를 대신한다.
#   0) 고개: 옆으로 돌아가거나 기울어 붙은 머리를 정면으로 돌려 세운다 (머리통이 목 위로 온다)
#   1) 목: 머리와 몸이 만나는 곳의 찢긴 자국·턱·옷깃 조각을 매끈한 목으로 (정점을 목의 둘레로 옮기고 고른 살색)
#   2) 턱 옆·귀 밑·뒷덜미에 붙어 온 옷 조각: 둘레의 얼굴·머리 면으로 눌러 붙인다
#   3) 목덜미 위 '헬멧'처럼 튀어나온 머리카락 밑단을 비스듬히, 정수리의 흰 얼룩과 뒤통수의 번들거리는 얼룩을 머릿결로
#   4) 옷깃: 안쪽은 목 쪽으로 기울이고, 번진 살색·검은 얼룩·톱니를 없앤다
#   5) 긴 머리: 어깨로 내려오는 머리 가닥을 만들어 잘린 자리를 덮는다
#   5') 긴 머리의 턱 밑 선반: 목 기둥 바깥의 턱 밑을 사진의 그늘로 되돌린다 (SHELF)
#   7) 얼굴 좌우의 이음매를 맞추고, 사진이 못 본 옆얼굴의 그늘·모난 조각을 앞얼굴 살빛으로 고른다. 삭발은 뒤통수도 그루터기로
#   8) 어깨선: 목에서 팔까지 흘러내리는 어깨를 '비탈 + 둥근 어깨 끝'으로 (shoulders.py)
#   6) 머리카락 덮개 (CharacterModels 의 잔머리 층): 정점마다 머리카락인 정도를 .bytes 끝에 붙인다 ("HAIR")
# 사용: python heads.py <원본 Characters 폴더> <출력 폴더> [id ...]     (원본은 build_npc.py 가 만든 그대로)
import os, sys, glob, struct
import numpy as np
from PIL import Image
from scipy.ndimage import distance_transform_edt, gaussian_filter, map_coordinates, spline_filter
from scipy.spatial import cKDTree
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import npr, shoulders
from chr_io import Chr

SRC, DST = sys.argv[1], sys.argv[2]; only = sys.argv[3:]
LUM = np.array([.3, .59, .11])
LONG = {"f_05", "f_07", "f_27", "f_31", "f_36", "f_39", "f_43"}      # 긴 머리
HOOD = {"f_44", "f_36"}                                              # 모자를 쓴 머리
BALD = {"f_29", "f_37", "f_40"}
FEM = {"f_05", "f_07", "f_24", "f_27", "f_31", "f_33", "f_36", "f_39", "f_43", "f_44", "haeun"}
BIG = {"f_16", "f_24", "f_32"}                                       # 부풀린 머리: 밑단을 덜 누른다
THIN = {"f_05", "f_16"}                                              # 청진기·줄무늬 깃: 가는 무늬는 둥글리지 않는다
NOEAR = {"f_11"}                                                     # 귀가 머리카락에 가렸다
GRAY = {"f_20", "f_24", "f_30", "f_38", "f_41", "f_14", "f_25"}
SEAM = {"f_45"}                                                     # 앞얼굴 한가운데에서 좌우 밝기가 뚝 갈린다
TAN = {"f_30", "f_27", "f_36"}                                       # 살색과 닮은 옷
BEARD = {"f_46", "f_28", "f_32"}                                     # 턱 옆까지 수염·구레나룻
SHELF = {"f_07", "f_27", "f_31", "f_39", "f_43"}                     # 긴 머리 밑면이 턱 높이에서 목 쪽으로 말려 들어와 턱 밑에 선반이 생겼다 (PLAN_STEAM 4-3)
COLLAR = {"f_09": None, "f_20": ((.40, .41, .42), .50, 0), "f_25": ((.10, .12, .20), .55, 1), "f_22": ("near", .50, 0, 3.0)}   # 옷깃 둘레의 얼룩: (밝게 번진 곳의 원래 색, 밝기 하한, 앞섶 안쪽만[, 목 둘레의 몇 배까지])
#   원래 색 "near": 둘레의 어두운 옷 색 (몸 텍스처가 사진보다 밝게 구워진 옷)
#   f_20 빨간 바람막이의 회색 안감·회색 티, f_25 회색 점퍼 안의 남색 폴로 (몸 사진). f_09 의 검은 깃 안감은 원래 있는 것
#   f_22 검은 패딩 조끼·검은 티 (몸 사진에 밝은 깃이 없다). f_18 후드 안감·f_42 양털 깃·f_32 회색 깃·f_28 셔츠 깃은 사진에 있는 것이라 둔다
SUIT = {"f_30": (.70, .64, .58)}                                     # 살처럼 보이는 낙타색 옷을 짙은 갈색으로 (지문: 낡은 갈색 양복)
GRID = spline_filter(np.random.default_rng(9).normal(size=(48, 48, 48)), order=3, mode="grid-wrap")


def sm(x, lo, hi):
    t = np.clip((x - lo) / (hi - lo), 0, 1); return t * t * (3 - 2 * t)


def ch(c): return c / (c.sum(-1, keepdims=True) + 1e-3)
def noise(p, f, o=0.): return map_coordinates(GRID, ((p * f + o).T) % 48, order=3, mode="grid-wrap", prefilter=False)


def knn(src_p, src_v, p, k=16, eps=.004):
    if len(src_p) == 0: return None
    dd, ii = cKDTree(src_p).query(p, k=min(k, len(src_p)), workers=-1); dd, ii = np.atleast_2d(dd), np.atleast_2d(ii)
    if dd.shape[0] != len(p): dd, ii = dd.T, ii.T
    w = 1 / (dd + eps) ** 2; w /= w.sum(1, keepdims=True); return (src_v[ii] * w[..., None]).sum(1)


def smooth(F, val, n, m=None, lam=.5):
    e = np.vstack([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]); N = len(val); cnt = np.maximum(np.bincount(e[:, 0], minlength=N) + np.bincount(e[:, 1], minlength=N), 1)
    v = val.astype(float).copy()
    for _ in range(n):
        s = np.zeros_like(v); np.add.at(s, e[:, 0], v[e[:, 1]]); np.add.at(s, e[:, 1], v[e[:, 0]]); t = s / (cnt[:, None] if v.ndim == 2 else cnt)
        w = lam if m is None else lam * (m[:, None] if v.ndim == 2 else m); v = v + (t - v) * w
    return v


class Head:
    pass


def straighten(c, J, fid, log):
    """0) 고개: 사진의 얼굴이 옆으로 돌아가 있거나 기울어 있으면, 얼굴은 목 위에 있어도 머리통이 옆으로 비껴 앉아 목이 뒤틀려 보인다.
    두 눈을 기준으로 머리를 정면으로 돌려 세운다 (얼굴은 제자리, 머리통이 목 위로 온다). 목은 높이에 따라 조금씩 따라 돈다"""
    s = c.spots; el, er = s["eye_left"], s["eye_right"]; d = (er - el) * np.sign(er[0] - el[0]); e = (el + er) / 2; chin = s["mole_chin"]; nx, az = J["Neck"][0], J["Neck"][2] + .006
    yaw = float(np.clip(np.arctan2(d[2], d[0]), -.42, .42)); roll = np.arctan2(d[1], d[0])

    def turn(p, a, pz):
        X, Z = p[:, 0] - nx, p[:, 2] - pz; q = p.copy(); q[:, 0] = nx + X * np.cos(a) + Z * np.sin(a); q[:, 2] = pz - X * np.sin(a) + Z * np.cos(a); return q
    if fid in LONG | HOOD: roll *= .7                      # 머리카락·모자에 가려 얼굴의 축을 잴 수 없다
    else:                                                 # 눈썹·눈매가 짝짝이일 수 있다: 얼굴 한가운데 축의 기울기와 평균한다
        Q = turn(c.P, yaw, e[2]); ys = np.arange(chin[1] + .012, e[1] + .035, .008); mx = np.full(len(ys), np.nan)
        for i, yy in enumerate(ys):
            m = (np.abs(Q[:, 1] - yy) < .005) & (Q[:, 2] > e[2] - .035) & (np.abs(Q[:, 0] - e[0]) < .09)
            if m.sum() > 8: mx[i] = (Q[m, 0].min() + Q[m, 0].max()) / 2
        ok = ~np.isnan(mx); roll = (roll - np.arctan(np.polyfit(ys[ok], mx[ok], 1)[0])) / 2 if ok.sum() > 4 else roll * .5
    roll = float(np.clip(roll, -.14, .14))

    def T(p):
        y = p[:, 1] - chin[1]; th = np.degrees(np.arctan2(np.abs(p[:, 0] - nx), p[:, 2] - az)); jaw = np.interp(th, [0, 45, 90, 120, 180], [-.012, -.004, .016, .024, .022])
        wr = sm(y, -.070, -.015); wt = sm(y - jaw, -.035, -.005)                 # 목은 제 축에서 돌기만 하고, 턱 위(머리)만 얼굴을 축으로 옮겨 간다
        q = turn(p, yaw * wr, az + (e[2] - az) * wt); b = roll * wt; X, Y = q[:, 0] - nx, q[:, 1] - e[1]; q[:, 0] = nx + X * np.cos(b) + Y * np.sin(b); q[:, 1] = e[1] - X * np.sin(b) + Y * np.cos(b); return q
    P1 = T(c.P); N1 = T(c.P + c.N * .002) - P1; c.N = N1 / (np.linalg.norm(N1, axis=1, keepdims=True) + 1e-9); c.P = P1
    for k in list(s): s[k] = T(s[k][None])[0]
    log.append("yaw %+.1f roll %+.1f" % (np.degrees(yaw), np.degrees(roll)))


def build(fid):
    c = Chr(f"{SRC}/{fid}.bytes"); tex = np.asarray(Image.open(f"{SRC}/{fid}_tex.jpg").convert("RGB")).astype(np.float32) / 255; H, W = tex.shape[:2]
    J = {n: p for n, _, p in c.bones}; bi = {n: i for i, (n, _, _) in enumerate(c.bones)}; WW = c.W; slog = []; straighten(c, J, fid, slog)
    # UV 경계에서 갈라진 정점을 합쳐서 다룬다
    _, first, inv = np.unique(np.round(c.P * 20000).astype(np.int64), axis=0, return_index=True, return_inverse=True); inv = inv.reshape(-1); P = c.P[first].copy(); F = inv[c.F]; nv = len(P)
    px = lambda uv: tex[np.clip(((1 - uv[:, 1]) * H).astype(int), 0, H - 1), np.clip((uv[:, 0] * W).astype(int), 0, W - 1)]
    vc = np.zeros((nv, 3)); cn = np.zeros(nv); np.add.at(vc, inv, px(c.UV)); np.add.at(cn, inv, 1); vc /= cn[:, None]; vw = WW[first]; hw = vw[:, bi["Head"]] + vw[:, bi["Neck"]]; handw = vw[:, bi["Hand_L"]] + vw[:, bi["Hand_R"]]
    F = F[(F[:, 0] != F[:, 1]) & (F[:, 1] != F[:, 2]) & (F[:, 2] != F[:, 0])]
    chin = c.spots["mole_chin"]; cy = chin[1] - .004; eye = (c.spots["eye_left"] + c.spots["eye_right"]) / 2; fem = fid in FEM; N0 = npr.normals(P, F)
    if (N0 * c.N[first]).sum(1).mean() < 0: N0 = -N0
    ax = np.array([J["Neck"][0], J["Neck"][2] + .006]); cz = lambda y: ax[1] + .20 * np.clip(y - (cy - .035), -.06, .07)
    rel = lambda p: (p[:, 0] - ax[0], p[:, 2] - cz(p[:, 1]))
    dx, dz = rel(P); r = np.hypot(dx, dz) + 1e-6; th = np.degrees(np.arctan2(np.abs(dx), dz))            # 0 앞, 90 옆, 180 뒤
    y = P[:, 1] - cy
    ring = (np.abs(y + .030) < .010) & (r < .10) & (hw > .4); nh = np.clip(np.percentile(r[ring], 12), .044, .060) if ring.sum() > 20 else (.049 if fem else .057)
    nh = np.clip(nh, .046, .052) if fem else np.clip(nh, .054, .062 if fid not in ("f_28", "f_32", "f_22") else .068)
    # 살색·머리색
    ref = np.zeros(nv, bool)
    for k in ("mole_left_cheek", "mole_right_cheek"): ref |= np.linalg.norm(P - c.spots[k], axis=1) < .016
    sk = np.median(vc[ref], 0); sl = sk @ LUM; topz = (P[:, 1] > eye[1] + .075) & (np.abs(dx) < .07) & (hw > .5); hc = np.median(vc[topz], 0) if topz.sum() > 30 else np.array([.06, .05, .05]); hl = hc @ LUM
    if fid in LONG - HOOD:
        sh = (hw > .5) & (th > 45) & (th < 120) & (y > .02) & (y < .15) & ((vc @ LUM) < .32); hc = np.median(vc[sh], 0) if sh.sum() > 40 else hc; hl = hc @ LUM
    if fid in HOOD: hc = np.array([.07, .06, .055]); hl = hc @ LUM
    lum = vc @ LUM; offs = np.abs(ch(vc) - ch(sk[None])).sum(1); isskin = (1 - sm(offs, .09, .16)) * sm(lum, .28 * sl, .48 * sl); ishair = (np.abs(lum - hl) < .13 + .25 * hl) & (np.ptp(vc, axis=1) < np.ptp(hc) + .10)
    Q = P.copy(); paint = np.zeros(nv)
    # ------------------------------------------------------------ 1) 목의 둘레
    back = sm(th, 100, 150); side = 1 - np.abs(np.clip(th, 0, 180) - 90) / 90
    jaw = np.interp(th, [0, 25, 45, 65, 90, 120, 150, 180], [-.012, -.010, -.004, .004, .016, .024, .022, .022])      # 목이 끝나고 턱·머리가 시작하는 높이
    prof = nh * np.interp(y, [-.12, -.085, -.060, -.040, -.015, .02, .04], [1.75, 1.30, 1.10, 1.02, 1.0, 1.04, 1.12]) * np.interp(th, [0, 60, 100, 180], [.97, 1.0, 1.03, 1.0])
    prof = prof * (1 + (.16 if fem else .22) * (1 - sm(th, 12, 70)) * sm(y, -.052, -.032))                                   # 턱 밑 목 앞: 사진의 목은 턱끝보다 6cm 들어가 옆에서 가늘고 턱 밑이 파인다 (사람 4~4.5cm)
    prof = prof + nh * .05 * np.exp(-((th - 0) / 16) ** 2 - ((y + .032) / .012) ** 2) * (0 if fem else 1)                  # 목젖
    prof = prof + nh * .035 * np.exp(-((th - 38 - (y + .03) * 300) / 12) ** 2) * sm(-y, -.01, .02)                           # 목빗근
    necky = (y > -.060) & (y < jaw); headish = hw > (.30 if fid not in LONG else .45)
    sure = sm(jaw - y, 0, .014) * sm(y, -.066, -.050) * headish
    if fid in LONG | HOOD: sure = sure * (1 - sm(th, 48, 66)) * (1 - sm(r, nh * 1.5, nh * 1.8))        # 옆·뒤는 머리카락
    R = r + (prof - r) * sure
    # ------------------------------------------------------------ 2) 턱 옆·귀 밑·뒷덜미의 조각
    ear = eye[1] - cy
    if fid not in LONG | HOOD:
        zone = (y > jaw - .010) & (y < ear * .92) & (hw > .4) & (th > 48)
        # 높이·각도마다 제자리 반지름: 살·머리 정점의 낮은 쪽 중앙값
        nb = 24; by = np.clip(((y + .02) / .004).astype(int), 0, 39); bt = np.clip((th / 180 * nb).astype(int), 0, nb - 1); g = np.full((40, nb), np.nan); good = (hw > .5) & (np.abs(y - .04) < .09) & (th > 30)
        for a in range(40):
            for b in range(nb):
                m = good & (by == a) & (bt == b)
                if m.sum() > 3: g[a, b] = np.percentile(r[m], 45)
        bad = np.isnan(g); ix = distance_transform_edt(bad, return_distances=False, return_indices=True); g = gaussian_filter(g[ix[0], ix[1]], (1.6, 1.2)); gl = map_coordinates(g, [np.clip((y + .02) / .004, 0, 39), np.clip(th / 180 * nb - .5, 0, nb - 1)], order=1, mode="nearest")
        # 뒷덜미에서 머리까지 비스듬히: 밑단이 선반처럼 튀어나오지 않게
        rh = np.interp(th, [40, 90, 130, 180], [9, .107, .116, .116]); s_ = np.clip((y - jaw) / (ear * .95), 0, 1); slope = nh * 1.10 + (np.minimum(gl.max() if False else rh, 9) - nh * 1.10) * s_ ** .68; slope = np.where(th < 72, 9, slope) * (1.12 if fid in BIG else 1.0)
        cloth = (isskin < .35) & ~ishair; lim = np.where(cloth & (th > 55), gl * 1.02, np.minimum(gl * 1.22 + .004, slope)); lim = np.where((th > 92) & (fid not in BIG), np.minimum(lim, slope), lim); over = zone & (r > lim); w2 = sm(y, jaw - .010, jaw) * (1 - sm(y, ear * .50 + ear * .25 * sm(th, 95, 125), ear * .62 + ear * .28 * sm(th, 95, 125))); earz = (np.abs(th - 92) < 26) & (y > ear * .30) & (isskin > .5); w2 = w2 * (1 - earz)
        R = np.where(over, R + (np.minimum(lim, R) - R) * w2, R); dent = zone & (th > 88) & (R < slope * .86) & (slope < 1); R = np.where(dent, R + (slope * .86 - R) * w2 * sm(th, 88, 104), R); paint = np.maximum(paint, (cloth & zone & (th > 55)) * w2)
        bulge = (hw > .5) & (th > 84) & (y > ear * .45) & (y < ear * 1.5) & ~((isskin > .5) & (np.abs(th - 92) < 24)); lim2 = np.interp(th, [84, 110, 180], [.102, .117, .124]) * (1.16 if fid in BIG else 1.0); wb = sm(th, 84, 100) * sm(y, ear * .45, ear * .70) * (1 - sm(y, ear * 1.1, ear * 1.5)); R = np.where(bulge & (R > lim2), R - (R - lim2) * .60 * wb, R)
    k = R / r; Q[:, 0] = ax[0] + dx * k; Q[:, 2] = cz(P[:, 1]) + dz * k
    # ------------------------------------------------------------ 4) 옷깃: 몸 쪽의 잘린 윗면
    rb = np.hypot(P[:, 0] - ax[0], P[:, 2] - ax[1]); fb = P[:, 2] - ax[1]; body = (hw < .55) & (y < -.018) & (y > -.16) & (rb < .16); tn = sk; sk2 = (1 - sm(np.abs(ch(vc) - ch(tn[None])).sum(1), .08, .16)) * sm(lum, .30 * sl, .5 * sl)
    if fid in TAN: sk2 = sk2 * (rb < nh * 1.45)
    frontb = sm(fb / (rb + 1e-4), .25, .7)
    cap_skin = -.046 - 1.05 * np.clip(rb - nh * 1.06, 0, .05) - .5 * np.clip(rb - nh * 1.06 - .05, 0, 1); cap_cloth = -.034 - .75 * np.clip(nh * 1.36 - rb, 0, .05)
    cap = cap_skin * sk2 * frontb + cap_cloth * (1 - sk2 * frontb)
    if fid in LONG: cap = np.minimum(cap, np.where((lum < .42) & (rb > nh * 1.05), -.050 - .9 * np.clip(rb - nh * 1.1, 0, .06), 9))
    dy = np.maximum(0, y - cap) * body; Q[:, 1] -= dy
    # 옮긴 곳을 부드럽게
    moved = np.linalg.norm(Q - P, axis=1); mm = smooth(F, (moved > .0015).astype(float), 3); mm = np.clip(mm, 0, 1) * (np.linalg.norm(P - eye, axis=1) > .07) * (handw < .1); Q = smooth(F, Q, 4, mm * .8); Q = smooth(F, Q, 2, mm * .4)
    # 목은 다시 제 둘레로 (부드럽게 하며 줄어든 만큼)
    d2x, d2z = rel(Q); r2 = np.hypot(d2x, d2z) + 1e-6; R2 = r2 + (prof - r2) * sure * .8; Q[:, 0] = ax[0] + d2x * R2 / r2; Q[:, 2] = cz(Q[:, 1]) + d2z * R2 / r2
    # ------------------------------------------------------------ 8) 어깨뼈대를 올린다 (shoulders.lift): 어깨 관절이 낮아 어깨가 처지고 목이 길어 보였다
    up = .026 if fem else .030; L = np.clip(smooth(F, shoulders.lift(Q, J, cy, J["Chest"][0], hw, vw, bi, nh, up), 6), 0, up) * (handw < .1); Q[:, 1] += L
    for i, (n_, pa, q_) in enumerate(c.bones):
        if n_.startswith("UpperArm_"): q2 = q_ + np.array([0, up, 0]); c.bones[i] = (n_, pa, q2); J[n_] = q2
    #    어깨선: 목 옆에서 어깨 끝까지 비탈, 둥근 어깨 끝 (shoulders.py)
    armw =sum(vw[:, i] for n_, i in bi.items() if "Arm" in n_); Q0 = Q.copy(); Q = shoulders.warp(Q, J, cy, J["Chest"][0], hw, handw, armw, fem, nh, slog, J["Neck"][0])
    ms = np.clip(smooth(F, sm(np.linalg.norm(Q - Q0, axis=1), .002, .010), 3), 0, 1) * (hw < .4) * (handw < .1); Q = smooth(F, Q, 3, ms * .6)
    #    옆모습: 목덜미에서 등까지 S 자로 (옷깃 윗면이 목 뒤에서 선반처럼 튀어나와 있었다)
    if fid not in HOOD:
        Q0 = Q.copy(); Q = shoulders.back(Q, cy, ax, cz, hw, handw, armw, nh, slog)
        mb = np.clip(smooth(F, sm(np.abs(Q[:, 2] - Q0[:, 2]), .002, .010), 3), 0, 1) * (hw < .4) * (handw < .1); Q = smooth(F, Q, 3, mb * .6)
    N1 = npr.normals(Q, F); N1 *= np.where((N1 * N0).sum(1).mean() < 0, -1, 1); ch_ = smooth(F, (np.linalg.norm(Q - P, axis=1) > .0006).astype(float), 2)[:, None]; Nw = N0 * (1 - np.clip(ch_ * 1.5, 0, 1)) + N1 * np.clip(ch_ * 1.5, 0, 1); Nw = np.where(ch_ > 0, smooth(F, Nw, 2, np.clip(ch_[:, 0] * 2, 0, 1)), Nw); Nw /= np.linalg.norm(Nw, axis=1, keepdims=True) + 1e-9
    nQ, nN = Q[inv], Nw[inv]; nN = np.where(ch_[inv] > .01, nN, c.N)
    # ------------------------------------------------------------ 텍스처
    o = npr.raster(np.stack([c.UV[:, 0] * W, (1 - c.UV[:, 1]) * H], 1), np.zeros(len(c.UV)), c.F, np.hstack([nQ, nN, c.P, sure[inv][:, None], paint[inv][:, None], hw[inv][:, None], handw[inv][:, None]]), W, H); ok = ~np.isnan(o[..., 0]); q = o[ok]
    p, n, p0, tsure, tpaint, thw, thand = q[:, :3], q[:, 3:6], q[:, 6:9], q[:, 9], q[:, 10], q[:, 11], q[:, 12]; n = n / (np.linalg.norm(n, axis=1, keepdims=True) + 1e-9); col = tex[ok].astype(float); col0 = col.copy()
    tdx, tdz = rel(p); tr = np.hypot(tdx, tdz); tth = np.degrees(np.arctan2(np.abs(tdx), tdz)); ty = p[:, 1] - cy; tl = col @ LUM; toff = np.abs(ch(col) - ch(sk[None])).sum(1); tskin = (1 - sm(toff, .085, .15)) * sm(tl, .30 * sl, .50 * sl)
    thair = (np.abs(tl - hl) < .10 + .25 * hl) & (np.ptp(col, axis=1) < np.ptp(hc) + .08)
    # 목의 살색: 턱선 바로 위의 멀쩡한 살에서 가져온다
    js = (thw > .6) & (ty > -.004) & (ty < .030) & (tskin > .8) & (tth < 95) & (tl > .5 * sl) & (tl < 1.12 * sl); tone = np.median(col[js], 0) if js.sum() > 400 else sk * np.array([.86, .82, .80]); tone = tone * np.clip((tone @ LUM) / sl, .80, .96) / ((tone @ LUM) / sl); tone = tone * np.array([1.015, .99, .965])
    # 4') 옷깃: 톱니, 검은 얼룩, 번진 살색
    zc = (ty < -.026) & (ty > -.200) & (tr < .20) & (tr > nh * 1.08) & (thand < .1) & (thw < .8); ic = np.nonzero(zc)[0]
    if len(ic) > 100:
        sub = ic[::3]; dd, ii = cKDTree(p[sub]).query(p[ic], k=48, distance_upper_bound=.0085, workers=-1); fin = np.isfinite(dd); near = col0[sub][np.where(fin, ii, 0)]; near[~fin] = np.nan; med = np.nanmedian(near, axis=1); spread = np.nanstd(near @ LUM, axis=1)
        w = sm(spread, .05, .12) * (1 - sm(-ty[ic], .146, .196)) * (fid not in THIN); w = np.where(np.isnan(med[:, 0]), 0, w)[:, None]; col[ic] = col[ic] * (1 - w) + np.nan_to_num(med) * w
        # 둘레 2.4cm 에서 외톨이인 어두운·밝은 얼룩
        sub = ic[::9]; dd, ii = cKDTree(p[sub]).query(p[ic], k=64, distance_upper_bound=.024, workers=-1); fin = np.isfinite(dd); near = col[sub][np.where(fin, ii, 0)]; near[~fin] = np.nan; med = np.nanmedian(near, axis=1); ml = med @ LUM; cl = col[ic] @ LUM
        w = np.maximum(sm(ml - cl, .10 * ml + .05, .30 * ml + .08), sm(np.abs(ch(col[ic]) - ch(med)).sum(1), .10, .20) * .8) * sm(ty[ic], -.125, -.095) * (fid not in THIN); w = np.where(np.isnan(ml), 0, w)[:, None]; col[ic] = col[ic] * (1 - w) + np.nan_to_num(med) * w
    ts2 = (1 - sm(np.abs(ch(col) - ch(tone[None])).sum(1), .07, .14)) * sm(col @ LUM, .35 * sl, .55 * sl); rb2 = np.hypot(p[:, 0] - ax[0], p[:, 2] - ax[1]); fr2 = sm((p[:, 2] - ax[1]) / (rb2 + 1e-4), .35, .75)
    out = sm(rb2, nh * 1.16, nh * 1.30) * (1 - fr2 * (1 - sm(rb2, nh * 2.1, nh * 2.5))); src = (ty < -.036) & (ty > -.210) & (rb2 > nh * 1.35) & (rb2 < .20) & (ts2 < .12) & (thand < .1) & (thw < .5); i2 = np.nonzero((ty < -.018) & (ty > -.150) & (rb2 < .17) & (thw < .75) & (ts2 * out > .03))[0]
    if fid not in LONG | HOOD | TAN and src.sum() > 800 and len(i2):
        s = np.nonzero(src)[0][::7]; a = lambda v: v * [1, 1.6, 1]; cloth = knn(a(p[s]), col[s], a(p[i2]), 24, .006); w = sm(ts2[i2], .04, .34) * out[i2] * sm(np.abs(cloth - tone).sum(1), .12, .30) * sm(ty[i2], -.150, -.085); col[i2] = col[i2] * (1 - w[:, None]) + cloth * w[:, None]
    # 몸의 잘린 윗면(목걸이처럼 보이는 띠): 앞가슴이 살이면 살로, 옷이면 옷으로
    tb = np.degrees(np.arctan2(np.abs(p[:, 0] - ax[0]), p[:, 2] - ax[1])); ringz = (thw < .85) & (ty < -.020) & (ty > -.074) & (tb < 62) & (rb2 < nh * 1.42); below = (thw < .6) & (ty < -.060) & (ty > -.105) & (tb < 32) & (rb2 < nh * 2.0) & (n[:, 2] > .2); openf = ts2[below].mean() if below.sum() > 200 else 0; ir = np.nonzero(ringz)[0]
    if len(ir) > 50 and fid not in HOOD:
        g_ = np.nonzero(below & ((ts2 > .7) if openf > .30 else (ts2 < .2)))[0][::5]
        if len(g_) > 60:
            fill = knn(p[g_] * [1, .5, .5], col[g_], p[ir] * [1, .5, .5], 30, .006); w = sm(62 - tb[ir], 0, 12) * sm(ty[ir], -.074, -.060) * (1 - sm(rb2[ir], nh * 1.28, nh * 1.42)); diff = np.abs(col[ir] - fill).sum(1); w = (w * (np.maximum(sm(diff, .10, .28), .35) if openf > .30 else sm(diff, .10, .30)))[:, None]; col[ir] = col[ir] * (1 - w) + fill * w
    # 옷깃 안쪽은 그늘진다
    inner = sm(nh * 1.34 - rb2, 0, nh * .22) * sm(ty, -.085, -.050) * (1 - sm(ty, -.012, .0)) * (thw < .55) * (1 - ts2 * fr2); col *= (1 - .16 * inner)[:, None]
    # 2') 조각이 있던 자리: 살이면 살, 머리면 머리
    ip = np.nonzero(tpaint > .05)[0]; gs = np.nonzero((thw > .6) & (ty > -.01) & (ty < ear * .8) & (tth > 40) & ((tskin > .85) | (thair & (tth > 60))) & (tpaint < .02))[0][::5]
    if len(ip) and len(gs) > 60: fill = knn(p[gs], col[gs], p[ip], 20, .003); w = sm(tpaint[ip], .05, .35)[:, None]; col[ip] = col[ip] * (1 - w) + fill * w
    # 1') 목의 살: 고른 색 + 잔결 + 턱 밑 그늘
    js2 = np.nonzero((thw > .6) & (ty > -.012) & (ty < .034) & (tskin > .8) & (tth < 110) & (tl > .42 * sl) & (tl < 1.10 * sl) & (n[:, 1] > -.25))[0][::7]      # 턱 밑면(아래를 향한 면)은 사진의 그늘이라 뺀다
    zone = sm(tsure, .15, .75) * (1 - sm(rb2, nh * 1.09, nh * 1.20) * (ty < -.030)); hairy = thair & (tth > 95) & (ty > -.004) & (fid not in BALD); zone = zone * (1 - hairy * sm(ty, -.004, .012)); bodyneck = ts2 * fr2 * sm(ty, -.135, -.085) * (ty < -.02) * (thw < .7) * (1 - sm(rb2, nh * 1.9, nh * 2.4)) * (0 if fid in TAN else 1); zone = np.maximum(zone, bodyneck * .85)
    iz = np.nonzero(zone > .02)[0]
    if len(iz):
        local = knn(p[js2], col[js2], p[iz], 40, .012) if len(js2) > 80 else np.repeat(tone[None], len(iz), 0); near_jaw = sm(ty[iz], -.040, -.004)[:, None]; base = tone[None] * (1 - near_jaw) + (local * .6 + tone * .4) * near_jaw
        shade = 1.02 - .10 * sm(ty[iz], -.050, -.010) * sm(tdz[iz], -.02, .04) - .05 * sm(tth[iz], 90, 170); grain = 1 + .030 * noise(p[iz], 95., 1.) + .018 * noise(p[iz], 320., 4.); warm = np.stack([1 + .018 * noise(p[iz], 60., 7.), np.ones(len(iz)), 1 - .015 * noise(p[iz], 60., 7.)], 1)
        keepd = np.clip((col[iz] @ LUM) / (base @ LUM + 1e-3), .86, 1.08)[:, None] ** .35; w = zone[iz][:, None]; col[iz] = col[iz] * (1 - w) + base * (shade * grain)[:, None] * warm * keepd * w
    # 1'') 긴 머리: 몸 사진에 찍혀 목과 목 밑에 얼룩으로 남은 머리카락을 살로 (머리카락은 가닥 카드가 덮는다). 둘레가 살인 곳만
    if fid in LONG - HOOD:
        zl = (ty < -.014) & (ty > -.115) & (tb < 88) & (rb2 < np.where(thw > .5, nh * 1.45, nh * 2.1)) & (thand < .1); cl_ = col @ LUM; ts4 = (1 - sm(np.abs(ch(col) - ch(tone[None])).sum(1), .07, .15)) * sm(cl_, .40 * sl, .60 * sl)
        dark = zl & (cl_ < .55 * sl) & (np.ptp(col, axis=1) < np.ptp(hc) + .14); sk_ = np.nonzero(zl & (ts4 > .6))[0][::4]; idk = np.nonzero(dark)[0]
        if len(sk_) > 150 and len(idk):
            dd, _ = cKDTree(p[sk_]).query(p[idk], k=6, workers=-1); w = ((1 - sm(dd[:, -1], .016, .040)) * sm(.55 * sl - cl_[idk], 0, .08 * sl))[:, None]
            shade = (1.0 - .08 * sm(ty[idk], -.050, -.010) + .025 * noise(p[idk], 95., 1.))[:, None]; col[idk] = col[idk] * (1 - w) + tone[None] * shade * w
    if fid not in HOOD:
        sa = np.degrees(np.arctan2(p[:, 0] - ax[0], p[:, 2] - ax[1])); ringz = (ty < -.028) & (ty > -.088) & (np.abs(sa) < 84) & (rb2 < nh * 1.62) & (thw < .985); ib = np.clip(((sa + 90) / 6).astype(int), 0, 29); ts3 = (1 - sm(np.abs(ch(col) - ch(tone[None])).sum(1), .07, .15)) * sm(col @ LUM, .40 * sl, .60 * sl); tgt = np.zeros((30, 3)); skn = np.zeros(30); have = np.zeros(30, bool)
        for b in range(30):
            m = (ib == b) & (ty < -.084) & (ty > -.108) & (thw < .55) & (rb2 < nh * 2.3) & (np.abs(sa) < 90)
            if m.sum() < 25: continue
            have[b] = True; top_ = m & (ty > np.percentile(ty[m], 55)); skn[b] = ts3[top_].mean() if top_.sum() > 8 else 0; cm = m & (ts3 < .3); tgt[b] = np.median(col[cm], 0) if cm.sum() > 15 else tone
        if have.sum() > 6:
            xs = np.arange(30); skn = gaussian_filter(np.interp(xs, xs[have], skn[have]), 1.0); tgt = np.stack([gaussian_filter(np.interp(xs, xs[have], tgt[have, k]), .8) for k in range(3)], 1); ir = np.nonzero(ringz)[0]; fb_ = (sa[ir] + 90) / 6 - .5; sk_ = np.interp(fb_, xs, skn); ct = np.stack([np.interp(fb_, xs, tgt[:, k]) for k in range(3)], 1); isn_ = sm(sk_, .18, .42); grain = (1 + .03 * noise(p[ir], 95., 1.) + .018 * noise(p[ir], 320., 4.))[:, None]
            # 목에 붙은 안쪽은 늘 살, 바깥은 아래에 있는 것
            near = 1 - sm(rb2[ir], nh * 1.06, nh * 1.18); want_skin = np.maximum(isn_, near)[:, None]; target = (tone * .97)[None] * grain * want_skin + ct * (1 - want_skin); bad = np.maximum(sm(np.abs(col[ir] - target).sum(1), .10, .26), .25); w = bad * sm(84 - np.abs(sa[ir]), 0, 16) * sm(ty[ir], -.088, -.078) * (1 - sm(ty[ir], -.040, -.028)) * (1 - sm(rb2[ir], nh * 1.46, nh * 1.62)); w = (w * (1 - .6 * (fid in THIN)))[:, None]; col[ir] = col[ir] * (1 - w) + target * w
            # 옷 바로 위에 남은 실낱 같은 살색 띠 (목둘레선이 두 겹으로 보인다)
            i4 = np.nonzero((ty < -.074) & (ty > -.112) & (np.abs(sa) < 60) & (rb2 < nh * 2.1) & (thw < .75))[0]
            if len(i4) and fid not in TAN: f4 = (sa[i4] + 90) / 6 - .5; s4 = np.interp(f4, xs, skn); c4 = np.stack([np.interp(f4, xs, tgt[:, k]) for k in range(3)], 1); t4 = (1 - sm(np.abs(ch(col[i4]) - ch(tone[None])).sum(1), .09, .18)) * sm(col[i4] @ LUM, .30 * sl, .5 * sl); w = (t4 * (1 - sm(s4, .10, .30)) * sm(60 - np.abs(sa[i4]), 0, 12) * sm(ty[i4], -.112, -.102))[:, None]; col[i4] = col[i4] * (1 - w) + c4 * w
    # 턱 옆에 남은 옷 조각·흰 얼룩 (살 한가운데의 살이 아닌 점)
    z3 = (thw > .6) & (ty > -.020) & (ty < ear * .75) & (tth > 30) & (tth < 125) & (tsure < .9); odd = np.maximum(sm(toff, .12, .20) * sm(tl, .30 * sl, .50 * sl), sm(tl, 1.08 * sl, 1.25 * sl) * (np.ptp(col, axis=1) < .16)); odd = np.maximum(odd, sm(toff, .16, .26) * sm(tl, .10 * sl, .2 * sl) * (tth > 70) * (ty < ear * .42)); darkhole = sm(.22 * sl - tl, 0, .06 * sl) * (ty < ear * .36) * (tth > 62) * (tth < 112); odd = np.maximum(odd, darkhole); odd = odd * z3 * (1 - sm(np.abs(p[:, 0] - ax[0]) - .0, .088, .098) * (ty > ear * .25)); earb = (np.abs(tth - 92) < 24) & (ty > ear * .36) & (rb2 > nh * 1.15); odd = odd * (1 - earb)
    iz_ = np.nonzero(z3)[0]
    if len(iz_) > 50:
        sub = iz_[::4]; dd, ii = cKDTree(p[sub]).query(p[iz_], k=40, distance_upper_bound=.009, workers=-1); fin = np.isfinite(dd); near = odd[sub][np.where(fin, ii, 0)] * fin; odd[iz_] = np.maximum(odd[iz_], sm(near.sum(1) / np.maximum(fin.sum(1), 1), .06, .45)) * (1 - earb[iz_])
    io = np.nonzero(odd > .05)[0]
    if len(io) and len(js2) > 80 and fid not in LONG | HOOD:
        g2 = np.nonzero((thw > .6) & (ty > -.02) & (ty < ear) & (tskin > .85) & (tl < 1.05 * sl) & (tl > .35 * sl))[0][::6]; fill = knn(p[g2], col[g2], p[io], 24, .003); w = odd[io][:, None]; col[io] = col[io] * (1 - w) + fill * w
    if fid not in LONG | HOOD:
        tl2 = col @ LUM; to2 = np.abs(ch(col) - ch(sk[None])).sum(1); zu = (thw > .5) & (ty > -.024) & (ty < ear * .40) & (tth > (36 if fid in ('f_38', 'f_20') else 58)) & (tth < 128) & ~earb; iu = np.nonzero(zu)[0]; gd = (thw > .6) & (ty > -.03) & (ty < ear * .8) & (to2 < .13) & (tl2 > .12 * sl) & (tl2 < 1.06 * sl) & (tth > 34) & (tth < 128); ig = np.nonzero(gd)[0][::5]
        if len(iu) and len(ig) > 100:
            dd, ii = cKDTree(p[ig]).query(p[iu], k=90, workers=-1); local = np.median(col[ig][ii], axis=1); ll = local @ LUM; dev = np.maximum(sm(np.abs(ch(col[iu]) - ch(local)).sum(1), .07, .15), sm(np.abs(tl2[iu] / (ll + .01) - 1), .24, .50)); lo_ = 36 if fid in ('f_38', 'f_20') else 58; w = dev * sm(tth[iu], lo_, lo_ + 12) * (1 - sm(ty[iu], ear * .30, ear * .40)) * sm(ty[iu], -.024, -.012)
            sub = np.arange(0, len(iu), 3); dd, jj = cKDTree(p[iu][sub]).query(p[iu], k=30, workers=-1); w = np.maximum(w, sm(w[sub][jj].mean(1), .10, .45) * sm(tth[iu], lo_, lo_ + 12) * (1 - sm(ty[iu], ear * .30, ear * .40)))[:, None]; grain = (1 + .03 * noise(p[iu], 95., 1.) + .018 * noise(p[iu], 320., 4.))[:, None]; col[iu] = col[iu] * (1 - w) + local * grain * w
    if fid not in LONG | HOOD:
        tl2 = col @ LUM; sat = np.ptp(col, axis=1) / (col.max(1) + .02); ez = (thw > .5) & (np.abs(tth - 90) < 34) & (ty > ear * .05) & (ty < ear * 1.0); rag = ez * sm(.20 - sat, 0, .08) * sm(tl2, max(.16, hl + .08), max(.26, hl + .18)) * (fid not in GRAY)
        ie = np.nonzero(ez)[0]
        if len(ie) > 100:
            sub = np.arange(0, len(ie), 3); dd, jj = cKDTree(p[ie][sub]).query(p[ie], k=24, workers=-1); rag[ie] = np.maximum(rag[ie], sm(rag[ie][sub][jj].mean(1), .12, .5))
            ig = np.nonzero((thw > .5) & (ty > -.02) & (ty < ear * 1.2) & (tth > 40) & (tth < 135) & (rag < .02) & ((np.abs(ch(col) - ch(sk[None])).sum(1) < .12) if fid not in NOEAR else (tl2 < hl + .06)) & (tl2 < 1.05 * sl))[0][::5]; ir = np.nonzero(rag > .03)[0]
            if len(ir) and len(ig) > 60: w = rag[ir][:, None]; col[ir] = col[ir] * (1 - w) + knn(p[ig], col[ig], p[ir], 24, .003) * w
    # ------------------------------------------------------------ 7) 얼굴 좌우의 이음매, 옆얼굴의 그늘과 조각
    if fid not in HOOD:
        # 앞얼굴 한가운데에서 좌우 밝기·색이 뚝 갈리는 모델 (f_45): 두 쪽을 평균으로 맞춘다
        tl3 = col @ LUM; to3 = np.abs(ch(col) - ch(sk[None])).sum(1); fz = (thw > .6) & (tth < 62) & (ty > .004) & (ty < ear * 1.55) & (to3 < .15) & (tl3 > .35 * sl) & (tl3 < 1.25 * sl) & (n[:, 2] > .2)
        lft, rgt = fz & (tdx < -.003) & (tdx > -.013), fz & (tdx > .003) & (tdx < .013)      # 가운데 바로 옆의 두 띠: 옆조명의 완만한 차이는 건드리지 않는다
        if lft.sum() > 150 and rgt.sum() > 150:
            ratio = (np.median(col[lft], 0) @ LUM) / (np.median(col[rgt], 0) @ LUM); wl, wr = fz & (tdx < -.014) & (tdx > -.05), fz & (tdx > .014) & (tdx < .05); ml_, mr_ = (np.median(col[wl], 0), np.median(col[wr], 0)) if min(wl.sum(), wr.sum()) > 300 else (np.median(col[lft], 0), np.median(col[rgt], 0))
            if fid in SEAM:      # 코 그림자 때문에 수치만으로는 옆조명과 가를 수 없다: 눈으로 확인한 얼굴만
                mid = np.sqrt(ml_ * mr_); gl_, gr_ = (mid / ml_) ** .75, (mid / mr_) ** .75; sx = sm(tdx, -.010, .010)[:, None]; g_ = gl_[None] * (1 - sx) + gr_[None] * sx
                wz = (sm(thw, .5, .7) * (1 - sm(tth, 75, 110)) * sm(ty, -.02, .0) * (to3 < .2) * (tl3 > .25 * sl))[:, None]; col = np.clip(col * (1 + (g_ - 1) * wz), 0, 1); print(f"  {fid} 좌우 밝기 {ratio:.2f} → 맞춤", flush=True)
        # 옆얼굴·귀 밑: 살빛 텍셀의 큰 밝기를 앞얼굴 쪽으로 고르고, 모난 조각의 경계를 무디게 한다
        tl3 = col @ LUM; to3 = np.abs(ch(col) - ch(sk[None])).sum(1); hairlike = (np.abs(tl3 - hl) < .07 + .2 * hl) & (np.ptp(col, axis=1) < np.ptp(hc) + .07) & (hl < .45 * sl)
        hi_ = 138
        zs = (thw > .6) & (ty > -.012) & (ty < ear * 1.3) & (tth > 60) & (tth < hi_) & (to3 < .17) & (fid not in LONG) & (tl3 > .14 * sl) & (tl3 < 1.2 * sl) & ~hairlike; i7 = np.nonzero(zs)[0]
        if len(i7) > 600:
            sub = i7[::5]; dd, jj = cKDTree(p[sub]).query(p[i7], k=40, distance_upper_bound=.018, workers=-1); fin = np.isfinite(dd); nb_ = col[sub][np.where(fin, jj, 0)]; nb_[~fin] = np.nan
            loc = np.nan_to_num(np.nanmedian(nb_, axis=1), nan=0.); ll = loc @ LUM; okl = ll > .01
            a7 = sm(tth[i7], 62, 84) * (1 - sm(tth[i7], hi_ - 14, hi_)) * sm(ty[i7], -.012, .002) * (1 - sm(ty[i7], ear * .95, ear * 1.3)) * okl      # 뺨은 건드리지 않는다: 귀 앞에서부터
            target = sl * (.96 - .10 * sm(tth[i7], 60, 125)); gain = np.clip(target / (ll + .01), .92, 2.3) ** .75; g1 = (1 + (gain - 1) * a7)[:, None]
            c7 = col[i7] * g1; soft = (.42 * a7)[:, None]; c7 = c7 * (1 - soft) + loc * g1 * soft
            flat = (c7 @ LUM)[:, None] * (sk / sl)[None]; pull = ((.30 + .35 * sm(gain, 1.2, 1.8)) * a7)[:, None]; col[i7] = np.clip(c7 * (1 - pull) + flat * pull, 0, 1)
    # ------------------------------------------------------------ 9) 옆얼굴·귀, 턱 밑, 옷깃 (PLAN_POLISH 2-2~2-4)
    col = polish(fid, col, p, n, tth, ty, tdx, thw, thand, rb2, sk, sl, hc, hl, tone, ear, nh, js2, ok, H, W, slog, ax)
    # ------------------------------------------------------------ 3') 머리카락: 얼룩을 눌러 머릿결로
    cl = col @ LUM; hh = sm(thw, .4, .8) * np.where(ty > 0, 1, 1 - tsure); crown = sm(p[:, 1], eye[1] + .075, eye[1] + .10) * sm(n[:, 1], .25, .6); bk = np.maximum(sm(tth, 85, 130), crown); hairz = hh * bk * sm(ty, .012, .035) * (1 - tskin * (1 - crown) * (cl > hl + .10))
    if fid in LONG: hairz = np.maximum(hairz, hh * sm(tth, 40, 70) * (1 - tskin) * (cl < .5))
    if fid in BALD: hairz = hairz * (1 - sm(cl, hl + .02, hl + .10)) * .6
    if fid in HOOD: hairz *= 0
    if fid == "f_44": hairz *= 0
    if fid not in LONG | HOOD | BALD:
        hline = np.interp(tth, [86, 100, 120, 150, 180], [.060, .046, .034, .028, .026]) + .004 * noise(p, 55., 11.) + .0022 * noise(p, 210., 12.); nape = sm(tth, 88, 98) * (thw > .5) * (ty < ear * .75) * (1 - earb)
        hairz = np.maximum(hairz, nape * sm(ty, hline - .002, hline + .006)); skinn = nape * (1 - sm(ty, hline - .005, hline + .003)) * sm(ty, -.02, -.01); isn = np.nonzero(skinn > .02)[0]; hairz = hairz * (1 - skinn)
        if len(isn):
            base = tone[None] * (.98 + .03 * noise(p[isn], 95., 1.) + .018 * noise(p[isn], 320., 4.))[:, None]; stub = sm(ty[isn], hline[isn] - .014, hline[isn])[:, None] * .35; base = base * (1 - stub) + hc[None] * stub; w = skinn[isn][:, None]; col[isn] = col[isn] * (1 - w) + base * w
    ih = np.nonzero(hairz > .02)[0]
    if len(ih):
        # 큰 밝기(빛 번짐)만 누르고, 결을 따라 가는 가닥을 새로 그린다. 결: 정수리에서 아래로
        bl = np.clip((cl[ih] / (hl + .01)), .55 if fid not in GRAY else .84, 2.6); tgt = hl * np.where(bl > 1, 1 + (bl - 1) * .22, 1 - (1 - bl) * .6); az = np.arctan2(p[ih, 0] - ax[0], p[ih, 2] - cz(p[ih, 1])); st = np.stack([np.cos(az) * .09, (p[ih, 1]) * .05, np.sin(az) * .09], 1); strand = .16 * noise(st, 620., 2.) + .12 * noise(st, 260., 6.) + .06 * noise(p[ih] * [1, .3, 1], 90., 3.)
        tint = hc[None] / (hl + 1e-3); newc = tint * (tgt * np.clip(1 + strand, .55, 1.6))[:, None] + .004; w = (hairz[ih] * (.80 if fid not in BALD else .45))[:, None]; col[ih] = col[ih] * (1 - w) + newc * w
    # 삭발: 사진이 못 본 뒤통수가 새까만 머리로 채워져 있다. 앞머리와 같은 짧은 그루터기로
    if fid in ("f_40", "f_29"):
        cl2 = col @ LUM; dk = hh * sm(tth, 38, 88) * sm(ty, .018, .04) * (1 - sm(cl2, .45 * sl, .62 * sl)); ib_ = np.nonzero(dk > .02)[0]; fb_ = (thw > .6) & (tth < 42) & (p[:, 1] > eye[1] + .072) & (p[:, 1] < eye[1] + .11) & (cl2 > .22 * sl) & (cl2 < .78 * sl); bz = np.median(col[fb_], 0) if fb_.sum() > 200 else tone * .45 + hc * .55; bz = bz * .75 + (bz @ LUM) * .25
        if len(ib_): st_ = bz[None] * (1 + .07 * noise(p[ib_], 1500., 3.) + .04 * noise(p[ib_], 300., 5.))[:, None] * (1 - .08 * sm(tth[ib_], 90, 170))[:, None]; w = (dk[ib_] * .88)[:, None]; col[ib_] = col[ib_] * (1 - w) + st_ * w
    # 긴 머리: 몸에 남은 검은 덩어리·목 옆의 살색 네모를 머리카락 색으로
    if fid in LONG - HOOD:
        sidez = sm(tth, 52, 74) * sm(ty, -.15, -.115) * (1 - sm(ty, -.012 + .030 * sm(tth, 62, 80), .010 + .030 * sm(tth, 62, 80))) * sm(tr, nh * 1.02, nh * 1.15) * (rb2 < .15); blk = np.maximum(sm(thw, .35, .6), 1 - sm(col @ LUM, .34, .46)) * sidez * (1 - (fid == "f_39") * (thw < .5)); ik = np.nonzero(blk > .03)[0]
        if len(ik): w = blk[ik][:, None]; col[ik] = col[ik] * (1 - w) + (hc * (1.05 + .25 * noise(p[ik] * [1, .15, 1], 300., 5.))[:, None] + .004) * w
    # 1''') 긴 머리의 턱 밑 선반 (PLAN_STEAM 4-3, 2026-12-07): 머리카락 덩어리의 밑면이 턱 높이에서 목 쪽으로 말려 들어와 턱 밑에 선반이 있다.
    #   1''(목 얼룩)·9-b(턱 밑)가 목 둘레의 1.45~1.6배까지 살빛으로 칠해 사진의 턱 밑 그늘·머리카락을 지우는 바람에, 선반이 넓고 각진 둘째 턱처럼 보였다.
    #   목 기둥 바깥의 턱 밑은 사진의 밝기로 되돌린다: 사진보다 밝게 칠한 만큼만 낮추고(사진과 같은 곳은 그대로), 낮추는 비율은 6mm 둘레로 고른다.
    #   목 기둥(목 둘레의 1.1배 안)과 몸(옷깃 아래)은 그대로라 목의 얼룩은 다시 생기지 않는다
    if fid in SHELF:
        lw = (thw > .45) * sm(rb2, nh * 1.10, nh * 1.24) * sm(ty, -.034, -.022) * (1 - sm(ty, .030, .050)) * (thand < .1); il = np.nonzero(lw > .01)[0]
        if len(il) > 100:
            ratio = np.clip((col0[il] @ LUM) / (col[il] @ LUM + 1e-3), .30, 1.0); sub = np.arange(0, len(il), 4); dd, jj = cKDTree(p[il][sub]).query(p[il], k=24, distance_upper_bound=.006, workers=-1); fin = np.isfinite(dd)
            rs = np.where(fin, ratio[sub][np.where(fin, jj, 0)], 0).sum(1) / np.maximum(fin.sum(1), 1); ratio = np.where(fin.any(1), rs, ratio)
            col[il] = col[il] * (1 - lw[il, None] * (1 - ratio[:, None])); slog.append("shelf %d" % int(((1 - ratio) * lw[il] > .15).sum()))
        #   머리카락 덩어리의 아래 끝(턱보다 아래, 목 기둥 바깥의 머리 쪽 면)은 머리카락이다: 살빛으로 칠해져 옆모습에서 목 앞의 둘째 턱처럼 보였다
        prof_ = nh * np.interp(ty, [-.12, -.085, -.060, -.040, -.015, .02, .04], [1.75, 1.30, 1.10, 1.02, 1.0, 1.04, 1.12])      # 1) 의 목 둘레 (높이마다)
        tw = sm(thw, .40, .55) * sm(rb2, prof_ * 1.16, prof_ * 1.30) * (1 - sm(ty, -.022, -.010)) * sm(ty, -.17, -.15) * (thand < .1); it = np.nonzero(tw > .01)[0]
        if len(it):
            hcol = hc[None] * (1.05 + .25 * noise(p[it] * [1, .15, 1], 300., 5.))[:, None] + .004; hcol = np.where(((col[it] @ LUM) < (hcol @ LUM))[:, None], col[it], hcol)
            col[it] = col[it] * (1 - tw[it, None]) + hcol * tw[it, None]; slog.append("tips %d" % int((tw > .5).sum()))
    img = np.zeros_like(tex); img[ok] = col; ix = distance_transform_edt(~ok, return_distances=False, return_indices=True); img = np.clip(img[ix[0], ix[1]], 0, 1)
    # ------------------------------------------------------------ 6) 머리카락 덮개: 정점마다
    vcol = np.zeros((nv, 3)); np.add.at(vcol, inv, img[np.clip(((1 - c.UV[:, 1]) * H).astype(int), 0, H - 1), np.clip((c.UV[:, 0] * W).astype(int), 0, W - 1)]); vcol /= cn[:, None]; vl = vcol @ LUM; vs = (1 - sm(np.abs(ch(vcol) - ch(sk[None])).sum(1), .10, .18)) * sm(vl, .42 * sl, .62 * sl)
    yq = Q[:, 1] - cy; qx, qz = rel(Q); qt = np.degrees(np.arctan2(np.abs(qx), qz)); dh = np.abs(ch(vcol) - ch(hc[None])).sum(1); ds = np.abs(ch(vcol) - ch(sk[None])).sum(1); dark = sm(hl + .16 - vl, 0, .06) if hl < .25 else 1.0
    floor_ = np.interp(qt, [0, 40, 70, 90, 104, 130, 180], [1.62, 1.50, 1.12, 1.02, .52, .36, .30]) * ear; place = sm(yq, floor_, floor_ + .012)
    if fid in LONG: place = np.maximum(place, sm(qt, 52, 72) * sm(yq, -.04, 0))
    looks = np.maximum(sm(ds - dh, -.01, .05), (vl < hl + .05) * (ds > .05)) * dark; earv = (np.abs(qt - 92) < 22) & (yq > ear * .30) & (yq < ear * 1.12) & (ds < .13) & (vl > hl + .05); hv = (hw > .55) * (1 - sure) * place * looks * (1 - earv)
    if fid in GRAY - {'f_14', 'f_25'}: hv = hv * sm(qt, 96, 120) * .8
    if fid in HOOD: hv *= 0
    if fid in BALD: hv = hv * .35
    hv = np.clip(smooth(F, hv, 3), 0, 1); hv = np.where(hv < .25, 0, hv)
    # ------------------------------------------------------------ 5) 긴 머리 가닥
    cards = locks(fid, Q, N1, hw, ax, cy, hc, bi) if fid in LONG - HOOD else None
    # ------------------------------------------------------------ 저장
    nP, nN2, UV, FF, BI, BW, HV = nQ, nN, c.UV, c.F, c.bi, c.bw, hv[inv]
    with open(f"{DST}/{fid}.bytes", "wb") as fo:
        fo.write(b"CHR1" + struct.pack("<iiii", len(nP), len(FF), len(c.bones), len(c.spots)))
        for arr, t in ((nP, "<f4"), (nN2, "<f4"), (UV, "<f4"), (BI, np.uint8), (BW, "<f4"), (FF, "<i4")): fo.write(np.asarray(arr).astype(t).tobytes())
        for nm, pa, q_ in c.bones: e = nm.encode(); fo.write(struct.pack("<B", len(e)) + e + struct.pack("<i3f", pa, *q_))
        for nm, q_ in c.spots.items(): e = nm.encode(); fo.write(struct.pack("<B", len(e)) + e + struct.pack("<3f", *q_))
        fo.write(b"HAIR" + struct.pack("<3f", *hc) + (HV * 255).astype(np.uint8).tobytes())
        if cards is not None:
            fo.write(b"LOCK" + struct.pack("<ii", len(cards[0]), len(cards[3])))
            for arr, t in zip(cards, ("<f4", "<f4", "<f4", "<i4", np.uint8, "<f4")): fo.write(np.asarray(arr).astype(t).tobytes())
    Image.fromarray((img * 255 + .5).astype(np.uint8)).save(f"{DST}/{fid}_tex.jpg", quality=92)
    print(f"{fid} {" ".join(slog)} nh {nh:.3f} moved {(np.linalg.norm(Q - P, axis=1) > .004).sum()} paint {(tpaint > .3).sum()} odd {(odd > .3).sum()} hair {(hv > .5).sum()} locks {0 if cards is None else len(cards[0])}", flush=True)


def harmonic(p, val, known, fallback, cell=.0018):
    """알려진 텍셀(known)의 색을 둘레 조건으로 나머지 텍셀을 라플라스 방정식으로 채운다. 1.8mm 격자로 묶어 풀고 텍셀로 되돌린다"""
    from scipy.sparse import coo_matrix
    from scipy.sparse.linalg import spsolve
    key = np.floor(p / cell).astype(np.int64); _, inv = np.unique(key, axis=0, return_inverse=True); inv = inv.reshape(-1); nv = inv.max() + 1
    cnt = np.bincount(inv, minlength=nv).astype(float); pos = np.stack([np.bincount(inv, p[:, k], nv) for k in range(3)], 1) / cnt[:, None]
    kw = np.bincount(inv, known.astype(float), nv); kc = np.stack([np.bincount(inv, val[:, k] * known, nv) for k in range(3)], 1) / (kw[:, None] + 1e-9); fixed = kw / cnt > .5
    dd, jj = cKDTree(pos).query(pos, k=min(9, nv), workers=-1); jj, dd = jj[:, 1:], dd[:, 1:]; wg = (dd < cell * 2.6).astype(float)
    U = np.nonzero(~fixed)[0]; x = kc.copy()
    if len(U):
        ui = -np.ones(nv, int); ui[U] = np.arange(len(U)); eps = 1e-3; r_, c_, d_ = [np.arange(len(U))], [np.arange(len(U))], [wg[U].sum(1) + eps]; b = np.repeat(np.asarray(fallback, float)[None] * eps, len(U), 0)
        for k in range(jj.shape[1]):
            nb = jj[U, k]; ww = wg[U, k]; fu = ui[nb] >= 0
            r_.append(np.nonzero(fu)[0]); c_.append(ui[nb[fu]]); d_.append(-ww[fu]); b[~fu] += ww[~fu, None] * kc[nb[~fu]]
        A = coo_matrix((np.concatenate(d_), (np.concatenate(r_), np.concatenate(c_))), shape=(len(U), len(U))).tocsc()
        x[U] = np.stack([spsolve(A, b[:, k]) for k in range(3)], 1)
    dd, jj = cKDTree(pos).query(p, k=4, workers=-1); w = 1 / (dd + cell * .3) ** 2; w /= w.sum(1, keepdims=True); return np.clip((x[jj] * w[..., None]).sum(1), 0, 1)


def polish(fid, col, p, n, tth, ty, tdx, thw, thand, rb2, sk, sl, hc, hl, tone, ear, nh, js2, ok, H, W, log, ax):
    """9) 텍셀 색을 다듬는다 (PLAN_POLISH 2단계).
    a) 옆얼굴·귀: 정면 사진이 옆으로 늘어나 번진 곳(뺨 바깥 ~ 귀 ~ 귀 뒤)을 둘레의 살빛에서 매끄럽게 이어지는 색(조화 보간)으로 채운다.
       앞얼굴(50도 안쪽)은 그대로라 신분증 사진과 대조하는 정면 모습은 바뀌지 않는다. 귀는 살빛에 원래 음영만 약하게 남긴다.
    b) 턱 밑: 아래를 향한 턱 밑면을 얼굴 아래 가장자리의 살빛으로 칠해 목과 잇는다 (가로 줄무늬·이음매)
    c) 옷깃(COLLAR): 옷깃 둘레를 몇 가지 대표색으로 나눠 얼룩·번진 줄무늬를 이웃 색으로 덮는다. 주름 음영은 남긴다
    d) SUIT: 살처럼 보이는 옷을 짙게"""
    def blur(v, s):
        z = np.zeros((H, W), np.float32); m = ok.astype(np.float32); z[ok] = v; return (gaussian_filter(z, s) / (gaussian_filter(m, s) + 1e-4))[ok]
    tl = col @ LUM; to = np.abs(ch(col) - ch(sk[None])).sum(1); sat = np.ptp(col, axis=1) / (col.max(1) + .02)
    hairlike = (np.abs(tl - hl) < .07 + .2 * hl) & (np.ptp(col, axis=1) < np.ptp(hc) + .07) & ((hl < .45 * sl) | (sat < .10))
    grain = 1 + .035 * noise(p, 40., 13.) + .02 * noise(p, 95., 1.) + .012 * noise(p, 320., 4.)
    nside = nfix = 0
    if os.environ.get("HEADS_DEBUG"):
        fr = (tth < 30) & (rb2 < nh * 1.4)
        for y0 in np.arange(-.11, .03, .005):
            m = fr & (ty >= y0) & (ty < y0 + .005)
            if m.sum() > 10: print("  dbg ty %+.3f n %5d lum %.2f thw %.2f rb %.2f ny %+.2f skin %.2f" % (y0, m.sum(), np.median(tl[m]), thw[m].mean(), np.median(rb2[m]) / nh, np.median(n[m, 1]), np.median((to < .14)[m])))
    # ---- a) 옆얼굴·귀: 둘레(앞뺨·목·머리 밑 살)의 색에서 매끄럽게 이어지는 살빛으로 채운다 (조화 보간)
    if fid not in HOOD | LONG:                                                            # 긴 머리는 옆얼굴을 머리카락이 덮는다
        hi_ = 140; iz = np.nonzero((thw > .45) & (tth > 38) & (tth < hi_ + 8) & (ty > -.045) & (ty < ear * 1.38))[0]
        if len(iz) > 200:
            hl2 = ((np.abs(tl - hl) < .12 + .3 * hl) & (np.ptp(col, axis=1) < np.ptp(hc) + .10) & ((hl < .45 * sl) | (sat < .14)))[iz]       # 결이 밝은 머리카락까지
            sub = np.arange(0, len(iz), 3); _, jj = cKDTree(p[iz][sub]).query(p[iz], k=24, workers=-1); hm = np.clip(hl2[sub][jj].mean(1) * 2.4 - .3, 0, 1)
            if fid not in BEARD: hm = hm * sm(ty[iz], ear * .30, ear * .60)                  # 귀 중간 아래, 턱 옆에는 머리카락이 없다 (어두운 그늘 조각)
            ew = (1 - sm(np.abs(tth[iz] - 92), 20, 28)) * sm(ty[iz], ear * .18, ear * .26) * (1 - sm(ty[iz], ear * 1.08, ear * 1.16)) * (fid not in NOEAR)
            hm = hm * (1 - ew * (1 - sm(ty[iz], ear * .85, ear * 1.05)))                       # 귀의 어두운 오목한 곳은 머리카락이 아니다
            top = ear * (1.30 - .38 * sm(tth[iz], 62, 80))                                      # 관자놀이까지, 귀 위·뒤는 머리카락이라 두지 않는다
            w = sm(tth[iz], 48, 66) * (1 - sm(tth[iz], hi_ - 14, hi_)) * sm(ty[iz], -.03, -.012) * np.maximum(1 - sm(ty[iz], top - ear * .15, top), ew)
            known = (w < .03) & (hm < .3) & (to[iz] < .16) & (tl[iz] > .35 * sl) & (tl[iz] < 1.2 * sl); free = ~known
            base = harmonic(p[iz], col[iz], known, tone)
            lr = np.clip(tl / (blur(tl, 10.) + 1e-3), .6, 1.4)[iz]                         # 작은 결(주름·귀 안쪽)만 남기는 밝기 비
            skin = base * (grain[iz] * np.clip(lr, .92, 1.06) ** .5)[:, None]
            earc = base * np.array([1.04, .97, .94]) * (np.clip(lr, .70, 1.15) ** .6)[:, None]
            fill = skin * (1 - ew[:, None]) + earc * ew[:, None]; w = w * (1 - hm)
            col[iz] = col[iz] * (1 - w[:, None]) + fill * w[:, None]; nside = int((w > .5).sum())
    # ---- b) 턱 밑: 얼굴 아래 가장자리 색으로 목과 잇는다
    if fid not in HOOD and len(js2) > 80:
        iu = np.nonzero((thw > .3) & (ty > -.05) & (ty < .022) & (tth < 125) & (thand < .1) & (rb2 < nh * 1.6))[0]
        if len(iu):
            loc = knn(p[js2], col[js2], p[iu], 40, .012); down = sm(-n[iu, 1], .05, .45); cl_ = col[iu] @ LUM
            dev = sm(np.abs(cl_ / (loc @ LUM + 1e-3) - 1), .08, .28)
            w = np.clip(down * (.6 + .4 * dev) + dev * sm(ty[iu], -.04, -.02) * .5, 0, 1) * (1 - sm(ty[iu], .004, .022)) * (1 - sm(tth[iu], 105, 125))
            tgt = loc * ((1 - .07 * down) * grain[iu])[:, None]; col[iu] = col[iu] * (1 - w[:, None]) + tgt * w[:, None]; nfix = int((w > .5).sum())
    if os.environ.get("HEADS_DEBUG"):
        dk = (col @ LUM < .12) & (thw < .6) & (thand < .1) & (ty < -.01) & (ty > -.25) & (np.abs(tdx) < .12) & (p[:, 2] - ax[1] > 0)
        print("  dark front n", dk.sum(), "ty", np.percentile(ty[dk], [5, 50, 95]).round(3) if dk.any() else "-", "rb/nh", np.percentile(rb2[dk] / nh, [5, 50, 95]).round(2) if dk.any() else "-", "thw", np.percentile(thw[dk], [5, 50, 95]).round(2) if dk.any() else "-")
    # ---- c) 옷깃: 원본 사진의 옷 색으로 (밝게 번진 안감·속옷을 제 색으로), 큰 얼룩은 둘레의 가운데값으로
    if fid in COLLAR:
        tl = col @ LUM; sat = np.ptp(col, axis=1) / (col.max(1) + .02); ts_ = (1 - sm(np.abs(ch(col) - ch(tone[None])).sum(1), .07, .14)) * sm(tl, .35 * sl, .55 * sl)
        fix = COLLAR[fid]; rmax = fix[3] if fix is not None and len(fix) > 3 else 2.3
        ic = np.nonzero((thw < .6) & (thand < .1) & (ty < -.016) & (ty > -.16) & (rb2 < nh * rmax) & (rb2 > nh * 1.02) & ~((ts_ > .5) & (rb2 < nh * 1.3)))[0]
        if fix is not None and len(ic):
            lo = fix[1]
            tgt = np.median(col[ic][tl[ic] < lo - .12], axis=0) if isinstance(fix[0], str) else np.array(fix[0])
            w = (sm(tl[ic], lo, lo + .10) * (1 - sm(sat[ic], .14, .24)))
            fz = (p[ic, 2] - ax[1]) / (rb2[ic] + 1e-4); rg = sm(fz, .55, .80) * (1 - sm(np.abs(tdx[ic]), .045, .065)) * sm(ty[ic], -.15, -.12) if fix[2] else 1.
            sub = np.arange(0, len(ic), 3); _, jj = cKDTree(p[ic][sub]).query(p[ic], k=30, workers=-1); w = np.maximum(w, sm(w[sub][jj].mean(1), .25, .6)) * rg      # 사이에 낀 얼룩도
            shade = np.clip(blur(tl, 3.)[ic] / (np.median(tl[ic][w > .5]) + 1e-3) if (w > .5).sum() > 50 else 1., .8, 1.15) ** .5
            newc = tgt[None] * (shade * (1 + .03 * noise(p[ic], 95., 2.)))[:, None] if np.ndim(shade) else tgt[None]; col[ic] = col[ic] * (1 - w[:, None]) + newc * w[:, None]
        if len(ic) > 200:
            sub = ic[::5]; dd, ii = cKDTree(p[sub]).query(p[ic], k=48, distance_upper_bound=.014, workers=-1); fin = np.isfinite(dd); near = col[sub][np.where(fin, ii, 0)]; near[~fin] = np.nan; med = np.nanmedian(near, axis=1)
            spread = np.nanstd(near @ LUM, axis=1); w = sm(spread, .04, .10) * sm(np.abs(col[ic] - med).sum(1), .10, .30); w = np.where(np.isnan(med[:, 0]), 0, w)[:, None]; col[ic] = col[ic] * (1 - w) + np.nan_to_num(med) * w
        log.append("collar %d" % len(ic))
    # ---- d) 살처럼 보이는 옷
    if fid in SUIT:
        tl = col @ LUM; to2 = np.abs(ch(col) - ch(sk[None])).sum(1); neck = (rb2 < nh * 1.32) & (ty > -.12)
        cm = (thw < .45) & (thand < .1) & (ty < -.03) & ~neck & (to2 < .20) & (tl > .18) & (np.ptp(col, axis=1) > .08)
        w = (cm * (1 - sm(to2, .16, .20)))[:, None]; g = np.array(SUIT[fid]); newc = col * g; newc = newc * .85 + (newc @ LUM)[:, None] * .15; col = col * (1 - w) + newc * w
    if os.environ.get("HEADS_DEBUG"):
        tl = col @ LUM; fr = (tth < 30) & (rb2 < nh * 1.4)
        for y0 in np.arange(-.11, .03, .005):
            m = fr & (ty >= y0) & (ty < y0 + .005)
            if m.sum() > 10: print("  after ty %+.3f lum %.2f" % (y0, np.median(tl[m])))
    log.append("side %d jaw %d" % (nside, nfix)); return np.clip(col, 0, 1)


def locks(fid, Q, N1, hw, ax, cy, hc, bi):
    """어깨로 내려오는 머리 가닥: 휘어진 납작한 카드. 머리 면에서 시작해 몸을 비켜 늘어진다. uv.x 가로(정수부는 가닥 번호), uv.y 뿌리 0 → 끝 1"""
    rng = np.random.default_rng(sum(map(ord, fid))); t = cKDTree(Q); P_, N_, U_, F_, I_, W_ = [], [], [], [], [], []
    long_ = {"f_05": .10, "f_07": .17, "f_27": .135, "f_31": .165, "f_39": .075, "f_43": .17}.get(fid, .15); count = {"f_05": 26, "f_39": 46}.get(fid, 64)
    for k in range(count):
        sd = -1 if k % 2 else 1; f0 = (k // 2 + rng.uniform(0, 1)) / (count / 2); th = np.radians(56 + f0 * 124); h0 = cy + rng.uniform(.035, .100)
        if fid == "f_05": th = np.radians(rng.uniform(125, 180)); h0 = cy + rng.uniform(.02, .06)
        dr = np.array([sd * np.sin(th), 0, np.cos(th)]); m = (np.abs(Q[:, 1] - h0) < .014) & (hw > .5); rel = Q[m] - np.array([ax[0], h0, ax[1]]); al = rel @ dr; perp = np.linalg.norm(rel - al[:, None] * dr, axis=1); m2 = perp < .024
        if m2.sum() < 2: continue
        rad = np.percentile(al[m2], 80); p = np.array([ax[0], h0, ax[1]]) + dr * (rad - .003); L = long_ * rng.uniform(.72, 1.10) + (h0 - cy); n = 16; step = L / n; path = [p.copy()]; dirv = np.array([0, -1., 0]) + dr * .05; wave = rng.uniform(0, 6.28); amp = rng.uniform(.0004, .0018); lift = rng.uniform(.003, .008)
        for i in range(n):
            side = np.array([dr[2], 0, -dr[0]]); dirv = dirv * .62 + np.array([0, -1., 0]) * .38 - dr * .015; p = p + dirv / np.linalg.norm(dirv) * step + side * np.sin(wave + i * .7) * amp
            for _ in range(4):
                dd, ii = t.query(p); nn = N1[ii]; sgn = (p - Q[ii]) @ nn; lim = lift if i > 2 else .002
                if sgn < lim: p = p + nn * (lim - sgn)
                else: break
            path.append(p.copy())
        path = np.array(path)
        for _ in range(3): path[1:-1] = path[1:-1] * .5 + (path[:-2] + path[2:]) * .25
        tn = np.gradient(path, axis=0); tn /= np.linalg.norm(tn, axis=1, keepdims=True); wd = rng.uniform(.013, .024); ns = 5; V, Nn = [], []; prev = None
        for i in range(n + 1):
            f = i / n; taper = (.55 + .45 * min(1, f * 4)) * (1 - .55 * max(0, (f - .6) / .4) ** 2); _, ii = t.query(path[i]); outn = N1[ii] * .5 + dr * .5; outn = outn - tn[i] * (outn @ tn[i]); outn = outn / (np.linalg.norm(outn) + 1e-9); outn = outn if prev is None else (prev * .6 + outn * .4); outn = outn / (np.linalg.norm(outn) + 1e-9); prev = outn; sdv = np.cross(outn, tn[i]); a = np.linspace(-1, 1, ns)
            V.append(path[i][None] + sdv[None] * (a * wd * taper)[:, None] - outn[None] * (a * a * wd * .30 * taper)[:, None]); Nn.append(outn[None] + sdv[None] * (a * .55)[:, None])
        V, Nn = np.vstack(V), np.vstack(Nn); Nn /= np.linalg.norm(Nn, axis=1, keepdims=True) + 1e-9; U = np.stack([np.tile(np.linspace(.001, .999, ns), n + 1) + k, np.repeat(np.linspace(0, 1, n + 1), ns)], 1); b = sum(len(x) for x in P_)
        f_ = np.array([q for i in range(n) for j in range(ns - 1) for q in ([i * ns + j, i * ns + j + 1, (i + 1) * ns + j + 1], [i * ns + j, (i + 1) * ns + j + 1, (i + 1) * ns + j])]); wy = sm(np.repeat(path[:, 1], ns), cy - .085, cy + .005); idx = np.zeros((len(V), 4), np.uint8); idx[:, 0] = bi["Head"]; idx[:, 1] = bi["Neck"]; idx[:, 2] = bi["Chest"]; wt = np.stack([wy, (1 - wy) * .5, (1 - wy) * .5, np.zeros(len(V))], 1)
        P_.append(V); N_.append(Nn); U_.append(U); F_.append(f_ + b); I_.append(idx); W_.append(wt)
    return (np.vstack(P_), np.vstack(N_), np.vstack(U_), np.vstack(F_), np.vstack(I_), np.vstack(W_)) if P_ else None


os.makedirs(DST, exist_ok=True)
for f in sorted(only or [os.path.basename(x)[:-6] for x in glob.glob(SRC + "/*.bytes")]): build(f)
