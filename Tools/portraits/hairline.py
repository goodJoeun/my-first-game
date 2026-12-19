# 옆·뒤 헤어라인 풀기 (색·재질 지도만): 사진에 그려진 머리카락과 살의 경계가 칼로 자른 듯해, 옆·뒤에서 보면 가발이나 모자처럼 보인다.
# 귀 위·관자놀이·목덜미의 경계 둘레 1cm 남짓(목덜미는 더 넓게)을 머리 가닥 잡음으로 들쭉날쭉하게 다시 칠한다:
# 경계 안쪽은 가닥 사이로 살이 비치고, 바깥쪽은 가닥이 살 위로 내려온다. 잔머리 층(NightHair.shader)은 사진의 색으로 잘리므로 같이 풀린다.
# 살빛·머리 빛깔은 경계에서 조금 떨어진 정점에서 메시를 따라 퍼뜨린다 (텍스처가 조각난 아틀라스라 2D 로는 못 칠한다, blotch.py 와 같은 방식).
# 경계와 칠은 덮개(HAIR)와 경계에서 떨어진 색으로만 정하므로 다시 돌려도 거의 같은 결과가 나온다.
#   python hairline.py <Characters 폴더> [-n] [id ...]      -n: 쓰지 않고 미리보기만 (hairline_prev/<id>.jpg: 위 = 전, 아래 = 후)
import sys, os, glob, numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import npr
from PIL import Image
from scipy.ndimage import gaussian_filter, distance_transform_edt
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import dijkstra
from reshape import Model, sm, smooth

LUM = np.array([.299, .587, .114])
# 민머리·모자·두건, 가닥 카드가 경계를 덮는 긴 머리는 하지 않는다
SKIP = {"f_29", "f_40", "f_44", "f_05", "f_07", "f_27", "f_31", "f_39", "f_43"}
# 미리보기에서 머리 안쪽에 살빛 얼룩이 생긴 손님 (갈색 머리 f_17, 목덜미 머리가 성긴 f_22·f_23)
SKIP |= {"f_17", "f_22", "f_23"}
OPT = {}


def dist(M, src):
    """src 인 정점에서 메시를 따라 잰 거리 (m)"""
    P = M.P; F = M.F; e = np.vstack([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]); d = np.linalg.norm(P[e[:, 0]] - P[e[:, 1]], axis=1)
    n = len(P); src = np.nonzero(src)[0]
    if len(src) == 0: return np.full(n, 1.)
    r = np.concatenate([e[:, 0], e[:, 1], np.full(len(src), n)]); c = np.concatenate([e[:, 1], e[:, 0], src]); v = np.concatenate([d, d, np.full(len(src), 1e-9)])
    G = coo_matrix((v, (r, c)), shape=(n + 1, n + 1)).tocsr()
    return np.nan_to_num(dijkstra(G, directed=False, indices=n, limit=.08)[:n], posinf=.08)


def spread(F, col, seed, n=70):
    """seed 인 정점의 색을 메시를 따라 퍼뜨린다"""
    full = np.ones(len(col)); g = seed.astype(float); num = col * g[:, None]; den = g.copy()
    for _ in range(n):
        num = smooth(F, num, 1, full); den = smooth(F, den, 1, full); num = np.where(g[:, None] > .5, col, num); den = np.where(g > .5, 1., den)
    return num / (den[:, None] + 1e-6), den


def vnoise(p):
    """3D 값 잡음 0~1"""
    i = np.floor(p).astype(np.int64); f = p - i; f = f * f * (3 - 2 * f)
    def h(a, b, c):
        n = (a * 73856093) ^ (b * 19349663) ^ (c * 83492791); n = (n ^ (n >> 13)) * 1274126177; return ((n ^ (n >> 16)) & 0xffff) / 65535.
    o = 0.
    for dx in (0, 1):
        for dy in (0, 1):
            for dz in (0, 1):
                w = (f[..., 0] if dx else 1 - f[..., 0]) * (f[..., 1] if dy else 1 - f[..., 1]) * (f[..., 2] if dz else 1 - f[..., 2])
                o = o + w * h(i[..., 0] + dx, i[..., 1] + dy, i[..., 2] + dz)
    return o


def fix(D, fid, dry=False, band=.022, nape=1.5, keep=.5):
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
    vm = np.bincount(M.inv, mR[py, px], len(P)) / cnt                                                                # 재질: 살 1, 머리 .5, 옷 0
    # 머리 빛깔과 살빛 (전체): 덮개 깊숙한 곳, 앞얼굴
    hc = np.median(vc[(M.hair > .6) & (head > .5)], 0); fs = (head > .5) & (M.hair < .05) & (ang < 45) & (vm > .8) & (y > -.09) & (y < .05)
    sk = np.median(vc[fs & ((vc @ LUM) > np.percentile(vc[fs] @ LUM, 30))], 0); ax = hc - sk
    # 흰머리·잿빛 머리는 살과 밝기가 비슷해 색으로 경계를 못 짚는다 (정수리에 살빛 얼룩이 생겼다): 검은 머리만
    if (hc @ LUM) > .45 * (sk @ LUM): print("%-7s hair not dark enough, skipped" % fid); return
    t = np.clip(((vc - sk) @ ax) / (ax @ ax), 0, 1)
    # 사진의 머리카락: 머리 빛깔이고 덮개에서 이어진 곳. 덮개 깊숙한 곳은 빛을 받아 밝아도 머리카락
    hairv = ((t > .5) & (dist(M, M.hair > .3) < .03 * k) & (vm > .25)) | (M.hair > .6)
    e = (np.where(hairv, dist(M, ~hairv), -dist(M, hairv))) / k                                                       # 경계까지 (m), 머리카락 안 +
    # 색: 경계에서 6mm 넘게 떨어진 살·머리카락에서 퍼뜨린다
    sf, sd = spread(M.F, vc, (~hairv) & (e < -.006) & (e > -.035) & (vm > .8) & (t < .3) & (head > .3))
    hf, hd = spread(M.F, vc, hairv & (e > .006) & (e < .035) & (t > .7))
    # 자리: 옆·뒤를 보는 머리·목. 앞얼굴(눈썹·눈·수염)과 귓바퀴 바깥, 옷은 뺀다. 턱 아래 높이는 뒤통수만
    wv = sm(head, .3, .7) * sm(ang, 45, 70) * ~((z > -.045) & (np.abs(x) < .062)) * (vm > .25)
    wv *= np.where(e < 0, 1 - sm(np.abs(x), .070, .078), 1.) * np.maximum(sm(y, -.06, -.04), sm(-z, .06, .09)) * (sd > .05) * (hd > .05)
    wv = smooth(M.F, wv, 2, np.full(len(P), .5))
    bw = band * (1 + (nape - 1) * sm(ang, 110, 150) * sm(-y, .02, .05)); en = e / bw
    A = np.hstack([wv[:, None], en[:, None], P / k, sf, hf])[M.inv]
    o = npr.raster(np.stack([c.UV[:, 0] * W, (1 - c.UV[:, 1]) * H], 1), np.zeros(len(c.P)), c.F, A, W, H); ok = ~np.isnan(o[..., 0]); o = np.nan_to_num(o)
    w = o[..., 0]; en = o[..., 1]; pp = o[..., 2:5]; skin = o[..., 5:8]; hair = o[..., 8:11]
    # 가닥: 아래로 길다. 1m 밖에서 화면 한 점이 1mm 남짓이라 가는 가닥은 뭉개진다: 너비 2mm 가닥과 7mm 타래로 경계를 들쭉날쭉하게, 끝은 옅게
    n1 = vnoise(pp / np.array([.0022, .018, .0022])); n2 = vnoise(pp / np.array([.0075, .045, .0075]) + 31.7)
    m = sm(en + (n1 - .5) * .7 + (n2 - .5) * 1.1, -.22, .22)
    # 경계 바깥의 솜털: 살이 머리 빛깔 쪽으로 옅게 물들었다가 사라진다
    m = np.maximum(m, .42 * sm(en, -.95, -.05) * (.55 + .9 * n1))
    win = 1 - sm(np.abs(en), .80, 1.20); a = np.clip(w * 1.3, 0, 1) * win * ok
    low = gaussian_filter(tex, (3, 3, 0)); fine = np.clip(tex - low, -.04, .04)
    skin = skin * (1 - .16 * sm(en, -.3, .6))[..., None]                 # 머리카락 밑의 살은 그늘
    hair = hair * (.82 + .36 * n1)[..., None]
    new = skin * (1 - m)[..., None] + hair * m[..., None] + fine * keep
    out = tex + (new - tex) * a[..., None]
    dd, (iy, ix) = distance_transform_edt(~ok, return_indices=True); pad = (~ok) & (dd < 6); out[pad] = out[iy[pad], ix[pad]]
    print("%-7s hairline: %6d px" % (fid, int((a > .3).sum())))
    if not (a > .3).any(): return                                       # 바뀐 것이 없으면 다시 저장하지 않는다 (JPEG 를 거듭 누르지 않게)
    if dry:
        os.makedirs("hairline_prev", exist_ok=True); cen = (ey[0], ey[1] - .03 * k, ey[2] - .09 * k); rows = []
        for t2 in (tex, out):
            rows.append(np.hstack([npr.view(c.P, c.F, yaw=b, center=cen, span=.36 * k, W=380, H=380, N=c.N, uv=c.UV, tex=t2) for b in (90, 135, 180, -135, -90)]))
        hl = np.clip(tex * .45 + np.array([1., 0., 0.]) * a[..., None], 0, 1)
        rows.append(np.hstack([npr.view(c.P, c.F, yaw=b, center=cen, span=.36 * k, W=380, H=380, N=c.N, uv=c.UV, tex=hl) for b in (90, 135, 180, -135, -90)]))
        col = np.stack([hairv * 1., sm(e, -.02, .02), wv], 1)
        rows.append(np.hstack([npr.view(M.P, M.F, col=col, yaw=b, center=cen, span=.36 * k, W=380, H=380) for b in (90, 135, 180, -135, -90)]))
        Image.fromarray(np.vstack(rows)).save(f"hairline_prev/{fid}.jpg", quality=90); return
    Image.fromarray((np.clip(out, 0, 1) * 255 + .5).astype(np.uint8)).save(path, quality=95, subsampling=0)
    # 재질: 살 1, 머리카락 .5
    h, ww = msk.shape[:2]; rs = lambda v: np.asarray(Image.fromarray((np.clip(v, 0, 1) * 255).astype(np.uint8)).resize((ww, h), Image.BILINEAR)).astype(np.float32) / 255
    am = rs(a); mm = rs(m)
    msk[..., 0] += ((1 - .5 * mm) - msk[..., 0]) * am; Image.fromarray((np.clip(msk, 0, 1) * 255 + .5).astype(np.uint8)).save(mpath, quality=95, subsampling=0)


if __name__ == "__main__":
    a = sys.argv[1:]; dry = "-n" in a; a = [v for v in a if v != "-n"]; D = a[0]
    ids = a[1:] or sorted(os.path.basename(p)[:-6] for p in glob.glob(f"{D}/*.bytes"))
    for fid in ids:
        if fid in SKIP and not a[1:]: continue
        if not os.path.exists(f"{D}/{fid}_tex.jpg"): continue
        fix(D, fid, dry, **OPT.get(fid, {}))
