# 3D 손님의 질감 지도를 만든다 (모델·색 텍스처는 그대로 두고 덧붙인다).
#   {id}_nrm.jpg  탄젠트 공간 노멀: 옷 주름(관절·허리에 몰리는 주름 + 사진의 주름), 피부 결, 머리카락 결
#   {id}_msk.jpg  R 재질 (0 옷, 0.5 머리카락·신발, 1 피부)  G 옴폭한 곳의 그늘(AO)  B 눈꺼풀 (위 0.3 ~ 아래 1, 눈이 아니면 0)
#   lids.json     눈꺼풀 색
# 사용: python maps.py <Characters 폴더> [id ...]
import os, sys, json, glob
import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter, distance_transform_edt, map_coordinates, spline_filter
from scipy.spatial import cKDTree
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import npr
from chr_io import Chr

D = sys.argv[1] if len(sys.argv) > 1 else "."; only = sys.argv[2:]
LUM = np.array([.3, .59, .11])
LONG = {"f_05", "f_07", "f_27", "f_31", "f_36", "f_39", "f_43"}      # heads.py 와 같다
TAN = {"f_30", "f_27", "f_36"}                                       # 살색과 닮은 옷
GRID = spline_filter(np.random.default_rng(5).normal(size=(48, 48, 48)), order=3, mode="grid-wrap")


def sm(x, lo, hi):
    t = np.clip((x - lo) / (hi - lo), 0, 1); return t * t * (3 - 2 * t)


def ch(c): return c / (c.sum(-1, keepdims=True) + 1e-3)
def noise(p, f, o=0.): return map_coordinates(GRID, ((p * f + o).T) % 48, order=3, mode="grid-wrap", prefilter=False)
def mblur(a, m, s): return gaussian_filter(a * m, s) / (gaussian_filter(m, s) + 1e-4)


def ridged(p, fx, fy, o):   # 비스듬히 늘어진 주름
    q = np.stack([p[:, 0] * fx + p[:, 1] * fy * .35, p[:, 1] * fy - p[:, 0] * fx * .25, p[:, 2] * fx], 1)
    q = q + np.stack([noise(p, 9., o + 3.1), noise(p, 9., o + 7.7), noise(p, 9., o + 1.3)], 1) * .55
    n = noise(q, 1., o); return 1 - np.sqrt(n * n + .04)


def weave(x, seed): return noise(x * [1, .22, 1], 520., seed + 5.) + noise(x * [.22, 1, .22], 520., seed + 9.)       # 천의 잔결: 가로·세로로 늘인 가는 결 (PLAN_POLISH 2-4)
def folds(x, near, seed): return ridged(x, 11., 24., seed) * (.0027 + .0045 * near) + ridged(x, 26., 46., seed + 11) * (.0005 + .0008 * near) + noise(x, 160., seed) * .00006 + weave(x, seed) * .00005
def pores(x, near, seed): return noise(x, 420., 2.) * .00006 + noise(x, 190., 9.) * .00009
def strands(x, near, seed): return noise(x * [1, .16, 1], 330., 4.) * .00016 + noise(x * [1, .22, 1], 130., 8.) * .00026


LID_A, LID_B = .0170, .0069     # 눈꺼풀이 덮는 타원의 반지름 (가로, 세로). lidtex.py 의 감은 눈 그림도 같은 타원을 쓴다


def lid_value(c, p, n):
    """눈꺼풀 지도 (B): 눈 위쪽 가장자리 0.3 ~ 아래 눈꺼풀 1, 눈이 아니면 0. 값이 같은 선은 아래로 볼록한 활(눈꼬리가 높다)이라
    감은 눈의 속눈썹 선이 아래 눈꺼풀을 따라 휜다. 위가 낮은 값인 까닭: 지도가 흐려지는 테두리에서 값이 0 으로 떨어질 때
    속눈썹 값(높은 쪽)을 지나는 곳이 아래쪽뿐이어야 눈 둘레에 검은 테가 안 생긴다 (NightCharacter.shader, lidmask.py)."""
    lid = np.zeros(len(p))
    for k in ("eye_left", "eye_right"):
        if k not in c.spots: continue
        e = p - c.spots[k]; inside = ((e[:, 0] / LID_A) ** 2 + (e[:, 1] / LID_B) ** 2 < 1) & (n[:, 2] > .1) & (np.abs(e[:, 2]) < .025)
        lid[inside] = 1. - .7 * np.clip((e[inside, 1] - .6 * LID_B * (e[inside, 0] / LID_A) ** 2 + LID_B) / (2 * LID_B), 0, 1)
    return lid


def build(fid, lids):
    c = Chr(f"{D}/{fid}.bytes"); tex = np.asarray(Image.open(f"{D}/{fid}_tex.jpg").convert("RGB")).astype(np.float32) / 255
    H, W = tex.shape[:2]; P, N, UV, F = c.P, c.N, c.UV, c.F; ht = P[:, 1].max(); J = {n: p for n, _, p in c.bones}; bi = {n: i for i, (n, _, _) in enumerate(c.bones)}; WW = c.W
    # 탄젠트 (Unity 의 RecalculateTangents 와 같은 방식)
    a, b, d = P[F[:, 0]], P[F[:, 1]], P[F[:, 2]]; u0, u1, u2 = UV[F[:, 0]], UV[F[:, 1]], UV[F[:, 2]]; e1, e2 = b - a, d - a; s, t = u1 - u0, u2 - u0
    det = s[:, 0] * t[:, 1] - t[:, 0] * s[:, 1]; r = np.where(np.abs(det) < 1e-12, 0, 1 / np.where(det == 0, 1, det))[:, None]
    td, bd = (e1 * t[:, 1:2] - e2 * s[:, 1:2]) * r, (e2 * s[:, 0:1] - e1 * t[:, 0:1]) * r; Tn, Bn = np.zeros_like(P), np.zeros_like(P)
    for k in range(3): np.add.at(Tn, F[:, k], td); np.add.at(Bn, F[:, k], bd)
    Tn -= N * (Tn * N).sum(1, keepdims=True); Tn /= np.linalg.norm(Tn, axis=1, keepdims=True) + 1e-9
    sg = np.where((np.cross(N, Tn) * Bn).sum(1) < 0, -1., 1.); Bn = np.cross(N, Tn) * sg[:, None]
    # 그늘
    tree = cKDTree(P); ao = np.ones(len(P))
    for dist, w in ((.012, .22), (.028, .30), (.055, .30), (.10, .22)):
        q, _ = tree.query(P + N * dist); ao -= w * np.clip(1 - q / dist, 0, 1)
    ao = np.clip(ao, 0, 1); armw = WW[:, [i for n, i in bi.items() if "Arm" in n or n.startswith("Hand")]].sum(1); ao = ao * (1 - .5 * armw) + .5 * armw * np.maximum(ao, .85)
    headw = WW[:, bi["Head"]] + WW[:, bi["Neck"]]; handw = WW[:, bi["Hand_L"]] + WW[:, bi["Hand_R"]]
    XY = np.stack([UV[:, 0] * W, (1 - UV[:, 1]) * H], 1)
    o = npr.raster(XY, np.zeros(len(UV)), F, np.hstack([P, N, Tn, Bn, ao[:, None], headw[:, None], handw[:, None]]), W, H); ok = ~np.isnan(o[..., 0]); q = o[ok]
    p, n, tn, bn = q[:, :3], q[:, 3:6], q[:, 6:9], q[:, 9:12]; n = n / (np.linalg.norm(n, axis=1, keepdims=True) + 1e-9); col = tex[ok]; lum = col @ LUM
    # 재질 나누기
    ref = np.zeros(len(p), bool)
    for k in ("mole_left_cheek", "mole_right_cheek"):
        if k in c.spots: ref |= np.linalg.norm(p - c.spots[k], axis=1) < .012
    sk = np.median(col[ref], 0) if ref.sum() > 20 else np.array([.75, .58, .48]); off = np.abs(ch(col) - ch(sk[None])).sum(1)
    isskin = (1 - sm(off, .10, .17)) * sm(lum, .28 * (sk @ LUM), .50 * (sk @ LUM)); chin = c.spots.get("mole_chin", J["Head"])
    head = sm(q[:, 13], .25, .6); hand = sm(q[:, 14], .3, .6); low = 1 - sm(p[:, 1], .035 * ht, .055 * ht); armz = np.zeros(len(p))
    for sd in "LR":                     # 걷은 소매·반팔의 맨팔
        A, B_ = J["UpperArm_" + sd], J["Hand_" + sd]; u = B_ - A; al = np.clip(((p - A) @ u) / (u @ u), 0, 1); dd = np.linalg.norm(p - A - al[:, None] * u, axis=1); armz = np.maximum(armz, (dd < .09) * sm(al, .25, .4))
    neck = sm(p[:, 1], chin[1] - .13, chin[1] - .09); up = np.maximum(np.maximum(head, neck), hand); skin = np.maximum(isskin * np.maximum(up, armz), hand)
    # 턱 아래, 목 둘레 밖은 옷깃이다: 흰 깃·털깃·살색 옷이 피부로 잡히면 번들거리는 얼룩이 된다. 색이 또렷한 살(브이넥)만 피부로 둔다.
    rbn = np.hypot(p[:, 0] - J["Neck"][0], p[:, 2] - J["Neck"][2]); under = (1 - sm(p[:, 1], chin[1] - .042, chin[1] - .024)) * sm(rbn, .058, .070) * (1 - hand) * (1 - armz)
    sat = np.ptp(col, axis=1) / (col.max(1) + .02); strict = (1 - sm(off, .06, .11)) * sm(sat, .16, .26) * sm(lum, .38 * (sk @ LUM), .58 * (sk @ LUM)) * (0 if fid in TAN else 1)
    skin = skin * (1 - under) + np.minimum(skin, strict) * under

    def img(v):
        z = np.zeros((H, W), np.float32); z[ok] = v; return z
    M = ok.astype(np.float32); skin = np.clip(mblur(img(skin), M, 1.6), 0, 1)[ok]; underh = (1 - sm(p[:, 1], chin[1] - .042, chin[1] - .024)) * (1 - ((lum < .30) if fid in LONG else 0)); hair = np.clip(head * (1 - skin) * (1 - underh), 0, 1) * (0 if fid in ('f_44', 'f_36') else 1); shoe = low * (1 - skin); cloth = np.clip(1 - skin - hair - shoe, 0, 1)
    # 사진의 명암에서 얻은 높이 (텍스처 공간): 잔결과 굵은 주름
    L = img(lum); L1, L2_, L3 = mblur(L, M, .8), mblur(L, M, 3.), mblur(L, M, 11.)
    amp_f = img(cloth * .0012 + skin * .0011 + hair * .0011 + shoe * .0012); amp_m = img(cloth * .0125 + skin * .0020 + hair * .0022 + shoe * .0050)
    eye = np.zeros(len(p))
    for k in ("eye_left", "eye_right"):
        if k in c.spots: e = p - c.spots[k]; eye = np.maximum(eye, 1 - sm(np.hypot(e[:, 0] / .026, e[:, 1] / .020), .75, 1.2))
    keep = img(1 - .85 * eye * (n[:, 2] > 0)); rel = 1 / (L3 + .10)                # 검은 옷·흰 옷의 주름이 같은 깊이로
    h = ((L1 - L2_) * amp_f + np.clip(L2_ - L3, -.12, .12) * amp_m) * rel * keep * .55
    # 텍셀 한 칸의 길이 (m): 넓이 비로
    area3 = np.linalg.norm(np.cross(e1, e2), axis=1).sum() / 2; areat = (np.abs(det) / 2).sum() * W * H; mpt = np.sqrt(area3 / areat)
    edge = distance_transform_edt(ok); safe = np.clip((edge - 1) / 3, 0, 1); gy, gx = np.gradient(np.where(ok, h, 0)); gx, gy = np.clip(gx / mpt, -.9, .9) * safe, np.clip(gy / mpt, -.9, .9) * safe
    # 옷 주름 (모델 공간이라 조각 경계에서 끊기지 않는다): 관절·허리·겨드랑이에 몰린다
    near = np.zeros(len(p))
    for k, rr in (("LowerArm_L", .13), ("LowerArm_R", .13), ("LowerLeg_L", .15), ("LowerLeg_R", .15), ("UpperArm_L", .12), ("UpperArm_R", .12), ("Spine", .16), ("Foot_L", .15), ("Foot_R", .15), ("UpperLeg_L", .13), ("UpperLeg_R", .13), ("Hand_L", .10), ("Hand_R", .10)):
        near = np.maximum(near, 1 - sm(np.linalg.norm((p - J[k]) * [1, 1.1, .7], axis=1), rr * .25, rr * 1.35))
    seed = sum(map(ord, fid)) % 41 + .37; g3 = np.zeros((len(p), 3)); eps = .0009
    for fn, w in ((folds, cloth), (pores, skin * (1 - eye)), (strands, hair)):
        i = np.nonzero(w > .02)[0]
        if len(i) == 0: continue
        f0 = fn(p[i], near[i], seed)
        for k in range(3):
            x = p[i].copy(); x[:, k] += eps; g3[i, k] += (fn(x, near[i], seed) - f0) / eps * w[i]
    g3 = np.clip(g3, -.8, .8); tx = -(g3 * tn).sum(1) - gx[ok]; ty = -(g3 * bn).sum(1) + gy[ok]       # 그림의 아래쪽 = v 의 반대
    nt = np.stack([tx, ty, np.ones(len(p))], 1); nt /= np.linalg.norm(nt, axis=1, keepdims=True); ix = distance_transform_edt(~ok, return_distances=False, return_indices=True)

    def save(v, name, size, q_):
        im = np.zeros((H, W, 3), np.float32); im[ok] = v; im = im[ix[0], ix[1]]
        Image.fromarray((np.clip(im, 0, 1) * 255 + .5).astype(np.uint8)).resize(size, Image.BOX).save(f"{D}/{fid}_{name}.jpg", quality=q_, subsampling=0)
    save(nt * .5 + .5, "nrm", (W, H), 90)
    # 눈꺼풀
    lid = lid_value(c, p, n); lc = []
    for k in ("eye_left", "eye_right"):
        if k not in c.spots: continue
        e = p - c.spots[k]
        m = (np.abs(e[:, 0]) < .010) & (e[:, 1] > .0085) & (e[:, 1] < .0125) & (n[:, 2] > .1) & (np.abs(e[:, 2]) < .025)
        if m.sum() > 4: lc.append(np.median(col[m], 0))
    lids[fid] = [round(float(x), 3) for x in (np.mean(lc, 0) if lc else sk)]
    crease = np.clip((L3 - L2_)[ok] * rel[ok] * 1.6, 0, .35) * (cloth + shoe); crease = crease + np.clip(.5 + .35 * weave(p, seed), 0, 1) * .07 * cloth     # 결 사이의 잔 그늘: 찰흙처럼 매끈한 옷을 피한다
    save(np.stack([np.clip(skin + .5 * (hair + shoe), 0, 1), np.clip(q[:, 12] * (1 - crease), 0, 1), lid], 1), "msk", (W // 2, H // 2), 92)
    print(fid, "mpt %.2fmm skin %.2f hair %.2f lid %d slope50 %.2f slope95 %.2f" % (mpt * 1000, skin.mean(), hair.mean(), (lid > 0).sum(), np.percentile(np.hypot(tx, ty), 50), np.percentile(np.hypot(tx, ty), 95)), flush=True)


if __name__ == "__main__":
    path = f"{D}/lids.json"; old = json.load(open(path)) if os.path.exists(path) else None
    lids = {x["id"]: x["rgb"] for x in old["lids"]} if old else {}
    for f in sorted(only or [os.path.basename(x)[:-6] for x in glob.glob(D + "/*.bytes")]): build(f, lids)
    json.dump({"lids": [{"id": k, "rgb": v} for k, v in sorted(lids.items())]}, open(path, "w"))      # JsonUtility 가 읽는 모양
