# 여섯 쪽 사진(handphoto.py)을 손에 되입힌다: 빛을 걷어 낸 색 + 사진의 주름에서 뽑은 요철. 게임에 넣을 그림을 굽는다.
import sys, time, numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter, map_coordinates
from scipy.spatial import cKDTree
import handshape as hs, handview as hv, handskin as sk, handphoto as hp
OUT = "D:/sdgen/hand/"
PICK = {"back": "48_21", "palm": "48_22", "thumb": "48_22", "ulnar": "48_23", "armback": "42_32", "armpalm": "42_31"}
PX = 226.0 / 1024                                   # 사진 한 칸 (mm)
DR = .22                                            # 그린 주름을 남기는 정도

def lin(c): return np.clip(c, 0, 1) ** 2.2
def blur(a, s, m=None):
    g = lambda x: gaussian_filter(x, (s, s) + (0,) * (x.ndim - 2))
    if m is None: return g(a)
    w = g(m.astype(float)); w = w if a.ndim == 2 else w[..., None]; mm = m if a.ndim == 2 else m[..., None]; return g(a * mm) / np.maximum(w, 1e-4)

def shots(M, maps, log=True):
    S = {}
    for n, (e, a, u, hmm) in hp.SHOTS.items():
        R = hv.look(np.array(e, float), a, u); fov = np.degrees(2 * np.arctan(hmm / 2 / hp.FAR)); fl = 512 / np.tan(np.radians(fov / 2)); C = (M["v"] - np.array(e, float)) @ R.T
        Z, I, B = hv.raster(np.stack([512 + C[:, 0] / C[:, 2] * fl, 512 - C[:, 1] / C[:, 2] * fl, C[:, 2]], 1), M["f"], 1024, 1024); m = I >= 0
        sh = lin(np.asarray(hv.render(M["v"], M["f"], M["n"], np.array(e, float), a, u, fov=fov, W=1024, H=1024, ss=1, color=(.80, .80, .80), lights=hp.FLAT), float) / 255)
        ph = lin(np.asarray(Image.open(OUT + f"ph_{n}_{PICK[n]}.png").convert("RGB"), float) / 255); un = lambda t: t / np.maximum(1 - .25 * t, .2)
        al = un(ph) / np.maximum(un(sh), .02) * .80 ** 2.2
        # 큰 얼룩의 빛(사진이 만들어 낸 그늘)은 반쯤 눌러 고르게 한다
        inner = gaussian_filter(m.astype(float), 2.5) > .97; L = np.log(np.maximum(al, 1e-3)); lo = blur(L, 45, inner); mid = np.median(L[inner], 0); L = L - .45 * (lo - mid) * inner[..., None]
        lum = L @ np.array([.35, .5, .15]); band = blur(lum, 1.0, inner) - blur(lum, 2.4 / PX, inner); band *= gaussian_filter(inner.astype(float), 2.0)
        S[n] = dict(R=R, e=np.array(e, float), fl=fl, Z=Z, L=L, lum=lum, band=np.clip(band, -.35, .2), m=inner)
    return S

def sample(s, key, P):
    C = (P - s["e"]) @ s["R"].T; x = 512 + C[:, 0] / C[:, 2] * s["fl"] - .5; y = 512 - C[:, 1] / C[:, 2] * s["fl"] - .5; A = s[key]
    f = lambda a: map_coordinates(a, [y, x], order=1, mode="nearest")
    return f(A) if A.ndim == 2 else np.stack([f(A[..., k]) for k in range(3)], 1)

def mirror(P):
    """위팔은 아래팔 사진을 팔꿈치에서 접어 다시 쓴다 (소매에 거의 가린다)"""
    Q = P.copy(); y = P[:, 1]; t = y < -206; Q[:, 1] = np.where(t, np.clip(-206 + (-206 - y) * .5, -206, -40), y); r = np.interp(Q[:, 1], hs.A_PROF[::-1, 0], hs.A_PROF[::-1, 1]) / np.interp(y, hs.A_PROF[::-1, 0], hs.A_PROF[::-1, 1]); Q[t, 0] *= r[t]; Q[t, 2] *= r[t]; return Q

def weight(S, P, N):
    W = {}; Q = mirror(P); arm = sk_ss(-P[:, 1] + 5 * np.sin(P[:, 0] * .13 + P[:, 2] * .09), 6, 26)
    for n, s in S.items():
        v = hv.unit(s["e"] - P); c = (v * N).sum(1); C = (Q - s["e"]) @ s["R"].T; x = 512 + C[:, 0] / C[:, 2] * s["fl"] - .5; y = 512 - C[:, 1] / C[:, 2] * s["fl"] - .5
        ins = map_coordinates(s["m"].astype(float), [y, x], order=1, mode="constant"); Z = np.where(s["Z"] > 1e8, 1e5, s["Z"]); vis = (C[:, 2] < map_coordinates(Z, [y, x], order=1, mode="nearest") + 1.6) if not n.startswith("arm") else 1.0
        W[n] = (np.clip((c - .06) / .94, 0, 1) ** 1.6 if n.startswith('arm') else np.clip((c - .22) / .78, 0, 1) ** 2.2) * ins * vis * (arm if n.startswith("arm") else 1 - arm if n in ("back", "palm") else (1 - arm) * .85)
        # 옆쪽 사진은 손바닥 날과 엄지에만 쓴다 (손가락 옆은 서로 가려 그림이 어긋난다)
        if n in ("thumb", "ulnar"): W[n] *= np.where(P[:, 1] > 84, .25, 1.0)
    return W, Q

def sk_ss(x, a, b): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)

def run(target=None):
    t0 = time.time(); M = dict(np.load(OUT + "mesh.npz")); v, n, uv, f, T = M["v"], M["n"], M["uv"], M["f"], M["t"]
    S = shots(M, None); m, P, N, TT, sg = sk.texels(v, n, T, uv, f, sk.SIZE); P = hs.project(P, 2); Ns = hs.grad(P); O = sk.detail(P, Ns, sk.VS, sk.LS, DR); A = np.log(np.maximum(lin(sk.tone(P, O, Ns).astype(float)), 1e-3))
    W, Q = weight(S, P, Ns); tot = sum(W.values()) + 1e-6; base = .05
    # 장마다 색을 맞춘다: 겹치는 곳에서 손등·손바닥 사진과 같은 밝기가 되게
    L = {k: sample(s, "L", Q) for k, s in S.items()}; gain = {"back": 0 * A[0]}
    # 손등 → 옆 → 손바닥, 손등 → 팔 순서로 이어 맞춘다
    def match(a, b):
        w = W[a] * W[b]; o = w > np.quantile(w, .97) * .3; return np.median((L[b][o] + gain[b]) - L[a][o], 0) if o.sum() > 500 else np.median(L[b], 0) + gain[b] - np.median(L[a], 0)
    for a, b in (("thumb", "back"), ("ulnar", "back")): gain[a] = match(a, b) * .9
    hb = (P[:, 1] > 0) & (P[:, 1] < 40) & (Ns[:, 2] > .7); ab = (P[:, 1] < -10) & (P[:, 1] > -40) & (Ns[:, 2] > .7); hp_ = (P[:, 1] > -5) & (P[:, 1] < 25) & (Ns[:, 2] < -.7); ap = (P[:, 1] < -10) & (P[:, 1] > -40) & (Ns[:, 2] < -.7)
    gain["armback"] = np.median(L["back"][hb], 0) - np.median(L["armback"][ab], 0)
    # 손바닥은 손등보다 붉고 조금 밝다
    gain["palm"] = np.median(L["back"][hb], 0) + np.array([.10, .10, .16]) - np.median(L["palm"][hp_], 0)
    gain["armpalm"] = np.median(L["back"][hb], 0) + np.array([.10, .13, .20]) - np.median(L["armpalm"][ap], 0)
    print({k: np.round(g, 2).tolist() for k, g in gain.items()})
    Ph = sum(W[k][:, None] * (L[k] + gain[k]) for k in S) / tot[:, None]; ok = tot > .12
    off = np.median(Ph[ok & hb], 0) - np.median(A[hb], 0); k = np.clip(tot / .30, 0, 1)[:, None] * (1 - .0 * O[:, 2:3])
    C = Ph * k + (A + off) * (1 - k)
    # 손톱은 그린 것과 반씩 (윤곽이 또렷하게)
    nail = O[:, 2:3]; C = C * (1 - .35 * nail) + (A + off) * .35 * nail
    # 얇은 이음매를 없앤다: 낮은 띠는 넓게 섞는다
    if target is not None: C += np.log(np.array(target) ** 2.2) - np.median(C[hb], 0)
    col = np.exp(C) ** (1 / 2.2); sk.hair(P, Ns, col)
    # 요철
    def H(X):
        h = sk.detail(X, Ns, sk.VS, sk.LS, DR)[:, 0].astype(float); Y = mirror(X); b = 0
        for kk, s in S.items(): b = b + W[kk] * sample(s, "band", Y) * (.55 if kk.startswith("arm") else 1.0)
        return h + 1.55 * b / np.maximum(tot, .12) * (1 - .92 * O[:, 2])
    TT = hv.unit(TT - N * (TT * N).sum(1, keepdims=True)); BB = np.cross(N, TT) * sg[:, None]; e = .13
    hx, hy = (H(P + TT * e) - H(P - TT * e)) / (2 * e), (H(P + BB * e) - H(P - BB * e)) / (2 * e)
    G = np.stack([(Ns * TT).sum(1), (Ns * BB).sum(1), np.maximum((Ns * N).sum(1), .3)], 1); G /= G[:, 2:]; nt = hv.unit(np.stack([np.clip(G[:, 0], -.6, .6) - np.clip(hx, -.9, .9), np.clip(G[:, 1], -.6, .6) - np.clip(hy, -.9, .9), np.ones(len(P))], 1))
    ao = np.ones(len(P))
    for d_, w in ((2.5, .30), (6.0, .30), (12.0, .25)): ao -= w * np.clip(1 - hs.sdf(P + Ns * d_) / d_, 0, 1)
    ao = np.clip(ao, 0, 1); gl = np.clip(.36 + .08 * O[:, 7] + .05 * O[:, 6] - .06 * O[:, 8], 0, 1) * (1 - O[:, 2]) + .76 * O[:, 2]
    img = lambda a: (lambda q: (q.__setitem__(m, a), sk.fill(q, m))[1])(np.zeros((sk.SIZE, sk.SIZE, 3)))
    r = img(col), img(nt * .5 + .5), img(np.stack([np.ones(len(P)), ao, gl], 1)); print("mix", round(time.time() - t0, 1)); return M, r

if __name__ == "__main__":
    M, (col, nrm, msk) = run((.780, .612, .520)); sk.save(M, col, nrm, msk, "mix_")
    hv.sheet(M["v"], M["f"], M["n"], OUT + "mix.jpg", uv=M["uv"], tan=M["t"], base=col, nrm=nrm, msk=msk, size=640)
