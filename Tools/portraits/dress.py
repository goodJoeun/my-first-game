# 손님의 덧칠 지도 (PLAN_REVIEW C6): 관찰 글에 적힌 얼룩·피·분장이 모델에 실제로 보이게 한다.
# Resources/Characters/{id}_ov_{이름}.png (RGBA, 알파가 덧칠 세기)를 만든다. NightCharacter.shader 의 _OverMap 이 읽고,
# 이벤트 JSON 의 appearance.dress 가 고른다 (StoreWorld.Dress.cs).
#   stain   박 대리(f_02): 와이셔츠 앞섶의 붉은 얼룩 (김칫국물)
#   blood   윤 간호사(f_05): 점퍼 소매 끝과 바지에 튄 마른 피
#   zombie  고등학생(f_12)·대학생(f_17): 회색 분장, 눈가 그늘, 입가의 가짜 피
# 자리는 모델 공간(m)의 매끄러운 함수라 UV 조각 경계에서 끊기지 않는다.
#   python dress.py <Characters 폴더> [이름 ...]
import sys, os, numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import npr
from PIL import Image
from scipy.ndimage import distance_transform_edt, gaussian_filter
from reshape import Model, sm

W, H = 1024, 512
JOBS = {"stain": ["f_02"], "blood": ["f_05"], "zombie": ["f_12", "f_17"]}
LUM = np.array([.299, .587, .114])


def noise(p, seed, f0=40., f1=260., n=14):
    """모델 공간의 잡음 (-1~1 쯤): 무작위 방향의 물결을 더한다"""
    r = np.random.default_rng(seed); o = np.zeros(len(p)); tot = 0.
    for i in range(n):
        f = f0 * (f1 / f0) ** (i / (n - 1)); k = r.normal(size=3); k *= f / np.linalg.norm(k); a = (f0 / f) ** .6
        o += a * np.sin(p @ k + r.uniform(0, 6.283)); tot += a * a
    return o / np.sqrt(tot / 2) / 2.


def load(D, fid):
    M = Model(f"{D}/{fid}.bytes"); c = M.c; k = c.P[:, 1].max() / 1.74
    att = np.hstack([c.P, np.stack([M.weight(lambda n: n.startswith("LowerArm"))[M.inv], M.weight(lambda n: n.startswith("Hand"))[M.inv], M.weight(lambda n: "Leg" in n or n == "Hips")[M.inv]], 1)])
    o = npr.raster(np.stack([c.UV[:, 0] * W, (1 - c.UV[:, 1]) * H], 1), np.zeros(len(c.P)), c.F, att, W, H); ok = ~np.isnan(o[..., 0]); q = o[ok]
    msk = np.asarray(Image.open(f"{D}/{fid}_msk.jpg").convert("RGB").resize((W, H), Image.BILINEAR)).astype(np.float32)[ok] / 255
    tex = np.asarray(Image.open(f"{D}/{fid}_tex.jpg").convert("RGB").resize((W, H), Image.BILINEAR)).astype(np.float32)[ok] / 255
    return dict(M=M, k=k, ok=ok, p=q[:, :3], low=q[:, 3], hand=q[:, 4], leg=q[:, 5], skin=sm(msk[:, 0], .65, .85), raw=msk[:, 0], cloth=1 - sm(msk[:, 0], .15, .35), lid=msk[:, 2], tex=tex, sp=c.spots)


def save(D, fid, name, L, rgb, a):
    ok = L["ok"]; img = np.zeros((H, W, 4), np.float32); img[ok, :3] = rgb; img[ok, 3] = np.clip(a, 0, 1)
    dd, (iy, ix) = distance_transform_edt(~ok, return_indices=True); pad = (~ok) & (dd < 5); img[pad] = img[iy[pad], ix[pad]]
    al = img[..., 3]; has = al > .02; dd, (iy, ix) = distance_transform_edt(~has, return_indices=True); img[..., :3] = img[iy, ix, :3]      # 알파 밖에도 같은 빛깔 (가장자리가 검게 번지지 않게)
    Image.fromarray((np.clip(img, 0, 1) * 255 + .5).astype(np.uint8), "RGBA").save(f"{D}/{fid}_ov_{name}.png", optimize=True)
    print("%-6s %-6s %d px" % (fid, name, (al > .3).sum()), flush=True)


def stain(D, fid):
    L = load(D, fid); p = L["p"]; k = L["k"]; ch = L["sp"]["mole_chin"]; sx = -(p[:, 0] - ch[0]) / k * 1000; d = (ch[1] - p[:, 1]) / k * 1000; front = p[:, 2] > 0
    n1 = noise(p, 3, 25, 180); n2 = noise(p, 5, 120, 500)
    r = np.hypot((sx - 62) / 56, (d - 212) / 76) + .30 * n1 + .08 * n2
    a = (1 - sm(r, .78, 1.0)) * (.62 + .2 * np.clip(n1, -1, 1))
    for cx, cd, rr in [(128, 240, 7), (18, 282, 5), (104, 138, 5), (36, 318, 9), (92, 312, 6), (136, 190, 4)]:                              # 튄 방울
        a = np.maximum(a, (1 - sm(np.hypot(sx - cx, d - cd) / rr + .25 * n2, .7, 1.0)) * .7)
    a = np.maximum(a, (1 - sm(np.abs(sx - 52 - 4 * n1) / 5, .6, 1.)) * sm(d, 262, 284) * (1 - sm(d, 330, 372)) * .6)                       # 흘러내린 줄
    white = sm(L["tex"] @ LUM, .38, .55)                                                                                                   # 셔츠에만 (넥타이는 그대로)
    a = a * front * L["cloth"] * white
    rim = sm(r, .55, .80) * (1 - sm(r, .80, 1.0))                                                                                          # 마른 얼룩은 테두리가 짙다
    rgb = np.array([.74, .20, .09])[None] * (1 - .28 * rim)[:, None] * (1 + .10 * n2)[:, None]
    save(D, fid, "stain", L, rgb, a)


def blood(D, fid):
    L = load(D, fid); p = L["p"]; k = L["k"]; J = L["M"].J; n1 = noise(p, 11, 30, 200); n2 = noise(p, 13, 150, 700); a = np.zeros(len(p))
    for side, amt in (("R", 1.), ("L", .6)):                                                                                               # 소매 끝: 오른쪽이 더 많다
        # 손목 관절 둘레는 거의 맨살이라(소매는 그보다 위에서 끝난다), 팔을 따라 잰 자리에서 옷이 끝나는 곳을 찾아 거기서부터 위로 물들인다
        h, e = np.array(J["Hand_" + side]), np.array(J["LowerArm_" + side]); d = h - e; ln = np.linalg.norm(d); t = (p - e) @ (d / ln)
        on = L["low"] * (np.sign(p[:, 0]) == (1 if side == "R" else -1)); sel = (on > .4) & (L["cloth"] > .6)
        if sel.sum() < 50: continue
        u = (np.percentile(t[sel], 98) - t) / k; near = (1 - sm(u, .045, .12)) * on
        a = np.maximum(a, near * sm(n1 + 1.1 * (1 - u / .10) * amt, .30, .70) * .9)
        a = np.maximum(a, near * sm(n2, .50, .78) * .85 * amt)
    # 바지: 오른 허벅지 앞에 튄 자국과 문지른 자국
    x = p[:, 0] / k; y = p[:, 1] / k; front = sm(p[:, 2] / k, -.01, .03) * L["leg"]
    zone = (1 - sm(np.hypot((x - .095) / .075, (y - .63) / .17), .7, 1.1)) * front
    a = np.maximum(a, zone * sm(n2 + .25 * n1, .38, .62) * .85)
    a = np.maximum(a, (1 - sm(np.hypot((x - .085) / .030, (y - .70) / .055) + .35 * n1, .7, 1.0)) * front * .75)
    a = np.maximum(a, (1 - sm(np.hypot((x + .10) / .05, (y - .52) / .09), .7, 1.1)) * front * sm(n2, .5, .72) * .8)                         # 왼 무릎 위에 조금
    a = a * L["cloth"]
    rgb = np.array([.36, .045, .035])[None] * (1 + .18 * n2)[:, None]
    save(D, fid, "blood", L, rgb, a)


def zombie(D, fid):
    L = load(D, fid); p = L["p"]; k = L["k"]; sp = L["sp"]; el, er, ch = np.array(sp["eye_left"]), np.array(sp["eye_right"]), np.array(sp["mole_chin"]); mid = (el + er) / 2
    n1 = noise(p, 21, 30, 220); n2 = noise(p, 23, 160, 700); head = sm(p[:, 1], ch[1] - .19 * k, ch[1] - .15 * k) * np.maximum(L["skin"], sm(L["raw"], .56, .70) * sm(L["tex"][:, 0] - L["tex"][:, 2], .06, .14))
    eye = 1 - sm(L["lid"], .10, .20)                                                                                                       # 눈알은 그대로
    grey = np.array([.60, .63, .60])[None] * (1 + .07 * n1)[:, None]; a = head * eye * (.74 + .08 * n1)
    # 눈가 그늘: 눈구멍을 따라 검게
    de = np.minimum(np.hypot((p[:, 0] - el[0]) / 1.35, p[:, 1] - el[1] + .002 * k), np.hypot((p[:, 0] - er[0]) / 1.35, p[:, 1] - er[1] + .002 * k)) / k
    ring = (1 - sm(de, .011, .024)) * (p[:, 2] > mid[2] - .05 * k) * head
    rgb = grey + (np.array([.15, .13, .17])[None] - grey) * (ring * .85)[:, None]; a = np.maximum(a, ring * eye * .85)
    # 가짜 피: 입꼬리에서 턱 밑으로 흘러내린다 (손님의 오른쪽이 굵다)
    my = ch[1] + .027 * k; red = np.zeros(len(p))
    for cx, wd, ln, amt in ((.021, .0042, .085, 1.), (-.017, .0026, .050, .8), (.004, .0022, .034, .7)):
        t = (my - p[:, 1]) / k; xx = (p[:, 0] - mid[0]) / k - cx - .004 * np.sin(t * 60 + cx * 300) * sm(t, 0, .02)
        red = np.maximum(red, (1 - sm(np.abs(xx) / (wd * (1 + .5 * sm(t, ln - .02, ln))) + .2 * n2, .7, 1.05)) * sm(t, -.004, .002) * (1 - sm(t, ln - .006, ln)) * amt)
    red = np.maximum(red, (1 - sm(np.hypot(((p[:, 0] - mid[0]) / k - .006) / .026, (p[:, 1] - my) / k / .008) + .3 * n2, .7, 1.0)) * .75)     # 입술에 묻은 피
    red = red * (p[:, 2] > mid[2] - .06 * k) * sm(L["skin"] + L["cloth"], .3, .6)
    rgb = rgb + (np.array([.50, .03, .03])[None] - rgb) * red[:, None]; a = np.maximum(a, red * .92)
    save(D, fid, "zombie", L, rgb, a)


if __name__ == "__main__":
    D = sys.argv[1]
    for name in sys.argv[2:] or list(JOBS):
        for fid in JOBS[name]: globals()[name](D, fid)
