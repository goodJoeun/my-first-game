# 다 만든 손님 모델(heads.py 다음, maps.py 앞)의 모양을 다른 손님들에 맞춰 바로잡는다. .bytes 를 그 자리에서 고친다
# (뼈·얼굴 자리·머리카락 덮개·머리 가닥은 그대로, 정점 자리와 노멀만 바뀐다). 바꾼 다음에는 maps.py 를 다시 돌린다.
#   jaw   <id> <기준 id ...>  턱 밑·턱선: 사진에서 만든 얼굴은 턱끝에서 목까지 벽처럼 내려와 옆모습이 납작하다.
#                             눈을 기준으로 잰 기준 얼굴들(가운데값)의 앞면보다 앞에 나온 턱 옆·턱 밑·목 앞을 그 자리까지 민다.
#   torso <id> <기준 id ...>  몸통·소매: 두꺼운 옷이 자루처럼 부풀어 허리·밑단이 없다. 겨드랑이 아래 몸통의 높이마다
#                             좌우·앞뒤 폭을 기준 몸들(가운데값)의 폭 × 여유(1.04)까지 줄이고, 풍선 같은 아래팔 소매를 가늘게 한다.
# 사용: python reshape.py <Characters 폴더> jaw f_23 f_02 f_09 f_34 f_45 f_26
#       python reshape.py <Characters 폴더> jaw f_43 f_05 f_07 f_27 f_33 f_39 haeun     (목 앞이 상자처럼 두껍다)
#       python reshape.py <Characters 폴더> torso f_43 f_05 f_07 f_27 f_33 f_39 haeun
#   neck  <id> <폭 배율> <앞뒤 배율>  목: 턱선 아래부터 목 밑동(Neck 뼈 3cm 위)까지 목을 제 굵기의 배율로 가늘게 한다. 얼굴(턱선 위)·
#                             머리카락·어깨는 그대로. 턱이 갸름한 얼굴에 어른 목이 붙어 목이 턱보다 넓어 보일 때 (2026-12-06 f_11, f_07)
#       python reshape.py <Characters 폴더> neck f_11 0.84 0.90
#       python reshape.py <Characters 폴더> jaw f_07 f_24 f_33 haeun   다음   neck f_07 0.86 0.92   (f_43 을 고친 뒤에: f_43 이 f_07 을 기준으로 쓴다)
#   fin   <id>               목 밑 지느러미: 몸 사진에서 어깨에 걸친 긴 머리카락 때문에 몸 메시의 목둘레 앞쪽에 쐐기처럼 튀어나온 조각을,
#                             둘레를 크게 부드럽게 한 면까지 눌러 편다 (1.4cm 넘게 튀어나온 곳만. 머리카락·팔·목 뒤쪽은 그대로).
#                             옆모습에서 목 앞에 둘째 턱처럼 보였다 (2026-12-07 f_31, PLAN_STEAM 4-3)
#       python reshape.py <Characters 폴더> fin f_31
import os, sys, struct
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import npr
from chr_io import Chr


def sm(x, lo, hi):
    t = np.clip((x - lo) / (hi - lo), 0, 1); return t * t * (3 - 2 * t)


def smooth(F, val, n, m=None, lam=.5):
    e = np.vstack([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]); N = len(val); cnt = np.maximum(np.bincount(e[:, 0], minlength=N) + np.bincount(e[:, 1], minlength=N), 1)
    v = val.astype(float).copy()
    for _ in range(n):
        s = np.zeros_like(v); np.add.at(s, e[:, 0], v[e[:, 1]]); np.add.at(s, e[:, 1], v[e[:, 0]]); t = s / (cnt[:, None] if v.ndim == 2 else cnt)
        w = lam if m is None else lam * (m[:, None] if v.ndim == 2 else m); v = v + (t - v) * w
    return v


class Model:
    """.bytes 를 읽고, 정점 자리·노멀과 머리 가닥(LOCK) 자리만 바꿔 쓴다"""
    def __init__(s, path):
        s.path = path; s.raw = bytearray(open(path, "rb").read()); s.c = Chr(path)
        nv, nt, nb, ns = struct.unpack_from("<iiii", s.raw, 4); s.nv = nv
        o = 20 + nv * (12 + 12 + 8 + 4 + 16) + nt * 12
        for _ in range(nb): o += 1 + s.raw[o] + 16
        for _ in range(ns): o += 1 + s.raw[o] + 12
        s.lock = None; hair = np.zeros(nv)
        if s.raw[o:o + 4] == b"HAIR":
            hair = np.frombuffer(bytes(s.raw[o + 16:o + 16 + nv]), np.uint8) / 255.
            o += 4 + 12 + nv
            if s.raw[o:o + 4] == b"LOCK":
                ln, lf = struct.unpack_from("<ii", s.raw, o + 4); s.lock = (o + 12, ln)
        # UV 경계에서 갈라진 정점을 합친 메시 (부드럽게 할 때)
        _, first, inv = np.unique(np.round(s.c.P * 20000).astype(np.int64), axis=0, return_index=True, return_inverse=True)
        s.first, s.inv = first, inv.reshape(-1); F = s.inv[s.c.F]; s.F = F[(F[:, 0] != F[:, 1]) & (F[:, 1] != F[:, 2]) & (F[:, 2] != F[:, 0])]
        s.hair = hair[first]   # 머리카락인 정도 (heads.py 의 덮개)
        s.P = s.c.P[first].copy(); s.W = s.c.W[first]; s.names = [n for n, _, _ in s.c.bones]; s.J = {n: p for n, _, p in s.c.bones}

    def weight(s, pred):
        return sum(s.W[:, i] for i, n in enumerate(s.names) if pred(n))

    def lock_points(s):
        if s.lock is None: return None
        o, n = s.lock; return np.frombuffer(bytes(s.raw[o:o + n * 12]), "<f4").reshape(-1, 3).astype(float)

    def save(s, Q, lockQ=None, pure=None):
        N0 = npr.normals(s.P, s.F); N1 = npr.normals(Q, s.F)
        if (N0 * s.c.N[s.first]).sum(1).mean() < 0: N0, N1 = -N0, -N1
        Nn = s.c.N + (N1 - N0)[s.inv]; Nn /= np.linalg.norm(Nn, axis=1, keepdims=True) + 1e-9   # 원래 노멀에 바뀐 만큼만 더한다
        if pure is not None: g = pure[s.inv][:, None]; Nn = Nn * (1 - g) + N1[s.inv] * g; Nn /= np.linalg.norm(Nn, axis=1, keepdims=True) + 1e-9   # 새로 빚은 곳은 새 모양의 노멀 그대로
        moved = np.linalg.norm(Q - s.P, axis=1)[s.inv] > 1e-6
        Nn = np.where(moved[:, None], Nn, s.c.N)
        s.raw[20:20 + s.nv * 12] = Q[s.inv].astype("<f4").tobytes()
        s.raw[20 + s.nv * 12:20 + s.nv * 24] = Nn.astype("<f4").tobytes()
        if lockQ is not None: o, n = s.lock; s.raw[o:o + n * 12] = lockQ.astype("<f4").tobytes()
        open(s.path, "wb").write(bytes(s.raw))


def eye_frame(c):
    return (c.spots["eye_left"] + c.spots["eye_right"]) / 2


# ------------------------------------------------------------ 턱 밑·턱선

GX = np.arange(0, .0901, .005); GY = np.arange(-.175, -.0549, .005)


def front_map(D, fid):
    """눈 기준 (|dx|, dy) 칸마다 얼굴·목 앞면의 z (눈보다 앞 +)"""
    c = Chr(f"{D}/{fid}.bytes"); e = eye_frame(c); P = c.P - e; ax = np.abs(P[:, 0]); Z = np.full((len(GY), len(GX)), np.nan)
    front = c.N[:, 2] > -.3
    for i, y in enumerate(GY):
        my = (np.abs(P[:, 1] - y) < .004) & front
        for j, x in enumerate(GX):
            m = my & (np.abs(ax - x) < .004)
            if m.sum() > 2: Z[i, j] = np.percentile(P[m, 2], 95)
    return Z


def jaw(D, fid, refs):
    M = Model(f"{D}/{fid}.bytes"); e = eye_frame(M.c)
    Zr = np.nanmedian(np.stack([front_map(D, r) for r in refs]), 0)
    # 비어 있는 칸은 옆 칸에서
    for _ in range(4):
        bad = np.isnan(Zr)
        if not bad.any(): break
        pad = np.pad(Zr, 1, constant_values=np.nan); nb = np.stack([pad[:-2, 1:-1], pad[2:, 1:-1], pad[1:-1, :-2], pad[1:-1, 2:]]); Zr = np.where(bad, np.nanmean(nb, 0), Zr)
    P = M.P - e; ax = np.abs(P[:, 0]); dy = P[:, 1]
    fi = np.clip((dy - GY[0]) / .005, 0, len(GY) - 1.001); fj = np.clip(ax / .005, 0, len(GX) - 1.001)
    i0, j0 = fi.astype(int), fj.astype(int); u, v = fi - i0, fj - j0
    lim = (Zr[i0, j0] * (1 - u) * (1 - v) + Zr[i0 + 1, j0] * u * (1 - v) + Zr[i0, j0 + 1] * (1 - u) * v + Zr[i0 + 1, j0 + 1] * u * v) + .001
    lim = np.where(np.isnan(lim), 9, lim)
    hw = M.weight(lambda n: n in ("Head", "Neck"))
    # 턱끝(눈 아래 8.5cm 안팎)은 그대로, 그 아래 턱 밑과 목 앞, 입보다 아래의 턱 옆. 옷깃(몸)과 귀 쪽은 건드리지 않는다
    w = sm(-dy, .080, .098) * (1 - sm(-dy, .150, .166)) * (1 - sm(ax, .074, .088)) * sm(hw, .25, .6) * (M.c.N[M.first][:, 2] > -.3) * (1 - sm(M.hair, .2, .5))   # 늘어진 머리카락은 그대로
    region = np.clip(smooth(M.F, (w > .01).astype(float), 3) * 1.5, 0, 1)
    d = np.zeros_like(M.P)
    for _ in range(3):   # 밀고 부드럽게 하면 덜 밀린다: 몇 번 되풀이한다
        over = np.maximum(0, P[:, 2] + d[:, 2] - lim)
        d[:, 2] -= over * w
        d = smooth(M.F, d, 4, region)
    Q = M.P + d
    print(fid, "jaw: moved %d verts, max %.1fmm, mean %.1fmm" % ((np.abs(d[:, 2]) > .001).sum(), -d[:, 2].min() * 1000, -d[np.abs(d[:, 2]) > .001, 2].mean() * 1000))
    M.save(Q, M.lock_points())


# ------------------------------------------------------------ 몸통·소매

BANDS = np.arange(.46, .845, .01)


def torso_profile(M):
    """높이(키의 비율)마다 몸통의 오른쪽·왼쪽 폭, 앞·뒤 깊이 (몸 가운데 축에서, 키로 나눈 값)"""
    H = M.P[:, 1].max(); arm = M.weight(lambda n: "Arm" in n or "Hand" in n); head = M.weight(lambda n: n in ("Head", "Neck"))
    cx, cz = M.J["Hips"][0], M.J["Spine"][2]
    tor = (arm < .3) & (head < .5); out = np.full((len(BANDS), 4), np.nan)
    for i, fr in enumerate(BANDS):
        m = tor & (np.abs(M.P[:, 1] - fr * H) < .006)
        if m.sum() < 20: continue
        x = M.P[m, 0] - cx; z = M.P[m, 2] - cz
        out[i] = [np.percentile(x, 98), -np.percentile(x, 2), np.percentile(z, 98), -np.percentile(z, 2)]
    return out / H, H, cx, cz


def sleeve_radius(M, a, b):
    A, B = M.J[a], M.J[b]; d = B - A; L = np.linalg.norm(d); d /= L; arm = M.weight(lambda n: "Arm" in n)
    t = (M.P - A) @ d; r = np.linalg.norm(M.P - A - np.outer(t, d), axis=1); m = (arm > .6) & (t > .3 * L) & (t < .7 * L) & (r < .12)
    return np.median(r[m]) / M.P[:, 1].max()


def torso(D, fid, refs, loose=1.04):
    M = Model(f"{D}/{fid}.bytes"); prof, H, cx, cz = torso_profile(M)
    R = [Model(f"{D}/{r}.bytes") for r in refs]; ref = np.nanmedian(np.stack([torso_profile(r)[0] for r in R]), 0) * loose
    k = np.where(np.isnan(prof) | np.isnan(ref), 1, np.minimum(1, ref / np.where(prof > 0, prof, 1)))
    k = np.clip(k, .72, 1)
    # 겨드랑이(키의 72%) 위로는 어깨·가슴이 팔과 이어져 있어 그대로 둔다. 엉덩이 아래(바지)도 그대로.
    keep = 1 - sm(BANDS, .70, .735) * 1; keep = keep * sm(BANDS, .475, .50)
    k = 1 - (1 - k) * keep[:, None]
    for _ in range(3): k[1:-1] = k[1:-1] * .5 + (k[:-2] + k[2:]) * .25
    fr = M.P[:, 1] / H
    kk = np.stack([np.interp(fr, BANDS, k[:, j]) for j in range(4)], 1)
    arm = M.weight(lambda n: "Arm" in n or "Hand" in n); head = M.weight(lambda n: n in ("Head", "Neck"))
    w = (1 - sm(arm, .05, .45)) * (1 - sm(head, .2, .6))
    x = M.P[:, 0] - cx; z = M.P[:, 2] - cz
    sx = np.where(x > 0, kk[:, 0], kk[:, 1]); sz = np.where(z > 0, kk[:, 2], kk[:, 3])
    Q = M.P.copy(); Q[:, 0] = cx + x * (1 + (sx - 1) * w); Q[:, 2] = cz + z * (1 + (sz - 1) * w)
    # 아래팔 소매: 기준들의 가운데값 × 여유까지 (손목 끝과 팔꿈치 쪽은 조금만)
    want = np.median([sleeve_radius(r, "LowerArm_L", "Hand_L") for r in R]) * loose * 1.04; now = sleeve_radius(M, "LowerArm_L", "Hand_L"); f = min(1, want / now)
    hand = M.weight(lambda n: "Hand" in n or "Fingers" in n or "Tips" in n)
    for s in ("L", "R"):
        A, B = M.J["LowerArm_" + s], M.J["Hand_" + s]; d = B - A; L = np.linalg.norm(d); d /= L
        lw = M.W[:, M.names.index("LowerArm_" + s)] + M.W[:, M.names.index("UpperArm_" + s)] * .0
        t = (Q - A) @ d; foot = A + np.outer(t, d); rv = Q - foot; tt = t / L
        g = sm(tt, -.05, .30) * (1 - .45 * sm(tt, .80, 1.0)) * sm(lw, .2, .6) * (1 - sm(hand, .05, .3))
        Q = foot + rv * (1 + (f - 1) * g)[:, None]
    d = Q - M.P; mv = np.linalg.norm(d, axis=1) > 1e-5
    d = smooth(M.F, d, 4, np.clip(smooth(M.F, mv.astype(float), 2) * 1.5, 0, 1) * .8); Q = M.P + d
    # 머리 가닥: 가까운 몸 정점이 움직인 만큼 따라간다
    lp = M.lock_points(); lq = None
    if lp is not None:
        from scipy.spatial import cKDTree
        dd, ii = cKDTree(M.P).query(lp, k=8); ww = 1 / (dd + .004) ** 2; ww /= ww.sum(1, keepdims=True); lq = lp + (d[ii] * ww[..., None]).sum(1) * sm(-(lp[:, 1] - (M.J["Neck"][1])), 0, .04)[:, None]
    print(fid, "torso: bands", " ".join("%.2f:%.2f/%.2f" % (b, k[i, 0], k[i, 2]) for i, b in enumerate(BANDS) if i % 3 == 0), "| forearm %.4f -> %.4f (x%.2f)" % (now, want, f))
    M.save(Q, lq)


# ------------------------------------------------------------ 목 굵기

def neck(D, fid, args):
    sx, sz = float(args[0]), float(args[1])
    M = Model(f"{D}/{fid}.bytes"); e = eye_frame(M.c); P = M.P - e; dy, z = P[:, 1], P[:, 2]
    hn = M.weight(lambda n: n in ("Head", "Neck", "Chest")); arm = M.weight(lambda n: "Arm" in n or "Hand" in n)
    skin = (1 - sm(M.hair, .15, .45)) * (1 - sm(arm, .05, .3)) * sm(hn, .3, .7)
    mc = M.c.spots["mole_chin"] - e                     # 턱끝 (점 자리). 가운데 줄에서 가장 낮은 살은 브이넥의 가슴일 수 있어 쓰지 않는다
    chin, zc = mc[1] - .012, mc[2]                      # 턱끝 아랫면
    neckY = M.J["Neck"][1] - e[1]
    # 턱선: 턱끝(앞, 낮다) → 턱 모서리(귀 밑, 눈 아래 7cm 안팎) → 목덜미(머리카락 끝). 이 선보다 2cm 아래부터 다 줄인다
    top = np.interp(z, [zc - .16, zc - .075, zc + .01], [-.065, -.072, chin - .006])
    wy = sm(top - dy, 0., .02) * sm(dy, neckY + .006, neckY + .036)   # 아래는 Neck 뼈 3.6cm 위부터 옷깃 쪽으로 줄어 0
    w = np.clip(wy, 0, 1) * skin
    # 높이마다 목의 가운데 (앞뒤는 그 높이 목의 앞·뒤 끝 가운데, 좌우는 Neck 뼈)
    cx = M.J["Neck"][0] - e[0]
    band = np.arange(neckY, chin + .02, .005); czb = np.full(len(band), np.nan)
    core = (w > .5)
    for i, b in enumerate(band):
        m = core & (np.abs(dy - b) < .004)
        if m.sum() > 6: czb[i] = (np.percentile(z[m], 97) + np.percentile(z[m], 3)) / 2
    ok = ~np.isnan(czb); czb = np.interp(band, band[ok], czb[ok])
    for _ in range(3): czb[1:-1] = czb[1:-1] * .5 + (czb[:-2] + czb[2:]) * .25
    cz = np.interp(dy, band, czb)
    Q = M.P.copy()
    Q[:, 0] = M.P[:, 0] + (P[:, 0] - cx) * (sx - 1) * w
    Q[:, 2] = M.P[:, 2] + (z - cz) * (sz - 1) * w
    d = Q - M.P; mv = np.linalg.norm(d, axis=1) > 1e-5
    d = smooth(M.F, d, 3, np.clip(smooth(M.F, mv.astype(float), 2) * 1.5, 0, 1) * .7); Q = M.P + d
    lp = M.lock_points(); lq = None
    if lp is not None:   # 머리 가닥은 가까운 몸 정점이 움직인 만큼 조금만 따라간다 (목에 붙은 끝만)
        from scipy.spatial import cKDTree
        dd, ii = cKDTree(M.P).query(lp, k=8); ww = 1 / (dd + .004) ** 2; ww /= ww.sum(1, keepdims=True)
        lq = lp + (d[ii] * ww[..., None]).sum(1) * (1 - sm(dd[:, 0], .004, .02))[:, None]
    mm = np.linalg.norm(d, axis=1)
    print(fid, "neck: x%.2f z%.2f chin %.1fcm neckJ %.1fcm, moved %d verts, max %.1fmm" % (sx, sz, chin * 100, neckY * 100, (mm > .001).sum(), mm.max() * 1000))
    M.save(Q, lq)


def fin(D, fid, args):
    M = Model(f"{D}/{fid}.bytes"); P = M.P; J = M.J; chin = M.c.spots["mole_chin"][1]
    arm = M.weight(lambda n: "Arm" in n or "Hand" in n); ax = np.array([J["Neck"][0], J["Neck"][2]])
    rb = np.hypot(P[:, 0] - ax[0], P[:, 2] - ax[1]); y = P[:, 1] - chin; th = np.degrees(np.arctan2(np.abs(P[:, 0] - ax[0]), P[:, 2] - ax[1]))    # 0 앞, 90 옆
    # 목 밑 둘레(턱끝 2~15cm 아래, 목에서 15cm 안)의 앞쪽 몸만
    reg = sm(y, -.15, -.13) * (1 - sm(y, -.035, -.02)) * (1 - sm(rb, .12, .15)) * (1 - sm(arm, .05, .3)) * (1 - sm(M.hair, .3, .6)) * (1 - sm(th, 80, 100))
    d = smooth(M.F, P, 40, reg) - P; dl = np.linalg.norm(d, axis=1)                # 크게 부드럽게 한 면까지
    w = np.clip(smooth(M.F, sm(dl, .006, .014) * reg, 3), 0, 1)                     # 둥근 어깨·쇄골은 조금만 움직이고, 쐐기 끝만 다 눌린다
    Q = P + d * w[:, None]; mm = np.linalg.norm(Q - P, axis=1)
    print(fid, "fin: moved %d verts > 3mm, max %.1fmm" % ((mm > .003).sum(), mm.max() * 1000))
    M.save(Q)


if __name__ == "__main__":
    D, mode, fid, refs = sys.argv[1], sys.argv[2], sys.argv[3], sys.argv[4:]
    {"jaw": jaw, "torso": torso, "neck": neck, "fin": fin}[mode](D, fid, refs)
