# 광대·관자놀이 굴곡 (12-16): 사진에서 만든 얼굴은 눈에서 귀 사이 볼·관자놀이가 굴곡 없는 넓은 면이라, 옆·비스듬히 보면
# 얼굴이 판처럼 보인다 (가로·세로 단면의 큰 꼴은 기준 인체와 맞다, round.py). 눈·코끝 자리를 기준으로
#   광대(앞으로 볼록) · 광대활(옆으로 이어지는 낮은 등성이) · 광대 밑(오목) · 관자놀이(오목) · 눈꼬리 바깥 테(살짝 볼록)
# 를 면의 노멀 쪽으로 민다. 눈 둘레·코·입은 그대로. 머리카락 덮개·가닥(LOCK)·얼굴 자리(spots)는 같이 옮긴다.
# 모양만 바꾸고 maps.py 는 다시 돌리지 않는다(굴곡의 그늘은 메시 노멀로 생기고, 다시 돌리면 blotch 등이 고친 지도가 지워진다).
# 순서: -d(잘게 나누기) 한 번 → 굴곡 한 번 (다시 돌리면 또 민다).
#   python cheek.py <Characters 폴더> [id ...] [-d|-n]   -d: 잘게 나누기만, -n: 고치지 않고 cheek_prev/<id>.jpg 에 전·후
import os, sys
import numpy as np
from PIL import Image
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import npr
from reshape import Model, sm, smooth
from relief import spot
from round import nose_tip

# (이름, 옆 = 눈 반폭 + mm, 높이 기준('eye'|'nose') + mm, 미는 양 mm, 가로 σ mm, 세로 σ mm)
BUMPS = [
    ("cheekbone", 11, ("eye", -21), +4.2, 15, 10),
    ("arch",      29, ("eye", -24), +2.4, 12, 7),
    ("hollow",    13, ("nose", -24), -3.0, 14, 10),
    ("temple",    25, ("eye", +14), -3.4, 10, 13),
    ("orbit",     15, ("eye", +3), +1.8, 7, 10),
]
SCALE = {}          # 손님별 배율 (없으면 1)


def fix_normals(path):
    """얼굴 둘레에서 저장된 노멀이 모양(둘레 면을 고르게 한 노멀)과 60° 넘게 어긋난 정점을 모양의 노멀로 (검은 금이 되던 곳)"""
    M = Model(path); P = M.P; sp = M.c.spots; ey = (np.array(sp["eye_left"]) + np.array(sp["eye_right"])) / 2; k = P[:, 1].max() / 1.74
    G = npr.normals(P, M.F)
    if (G * M.c.N[M.first]).sum(1).mean() < 0: G = -G
    G = smooth(M.F, G, 3); G /= np.linalg.norm(G, axis=1, keepdims=True) + 1e-9; G = G[M.inv]
    bad = ((M.c.N * G).sum(1) < .5) & (np.linalg.norm((M.c.P - ey) / k, axis=1) < .16)
    if bad.any():
        N = M.c.N.copy(); N[bad] = G[bad]; M.raw[20 + M.nv * 12:20 + M.nv * 24] = N.astype("<f4").tobytes(); open(path, "wb").write(bytes(M.raw))
    return int(bad.sum())


def densify(D, fid, box=(.088, -.13, .065, -.085), edge=.004, times=2):
    """얼굴·볼·관자놀이 면을 잘게 나눈다 (touch.subdivide 와 같은 방식, 범위가 넓다). 사진에서 만든 얼굴은 변이 14mm 안팎(얼굴 정점 130개)이라
    굴곡을 빚을 수 없고 옆에서 보면 판처럼 보인다. 새 정점은 두 끝의 노멀로 휜 곡선의 가운데에 놓는다 (원 위라면 활꼴 높이 c²/8R):
    각진 면이 매끈한 곡면이 되고 원래 정점은 그대로다. box: |x| 최대, y 아래·위, z 최소 (눈 가운데 기준 m, 키 1.74)"""
    import struct
    path = f"{D}/{fid}.bytes"; added = 0
    for _ in range(times):
        M = Model(path); c = M.c; raw = bytes(M.raw); nv, nt = len(c.P), len(c.F); k = c.P[:, 1].max() / 1.74; sp = c.spots
        ey = (np.array(sp["eye_left"]) + np.array(sp["eye_right"])) / 2; Q = (c.P - ey) / k; g = M.inv
        Ng = npr.normals(M.P, M.F)
        if (Ng * c.N[M.first]).sum(1).mean() < 0: Ng = -Ng
        Ng = smooth(M.F, Ng, 1); Ng /= np.linalg.norm(Ng, axis=1, keepdims=True) + 1e-9
        head = M.weight(lambda n: n in ("Head", "Neck"))[g]
        m = Q[c.F].mean(1); pick = (np.abs(m[:, 0]) < box[0]) & (m[:, 1] > box[1]) & (m[:, 1] < box[2]) & (m[:, 2] > box[3]) & (head[c.F].min(1) > .5)
        L = [np.linalg.norm(Q[c.F[:, a]] - Q[c.F[:, b]], axis=1) for a, b in ((0, 1), (1, 2), (2, 0))]; pick &= np.max(L, 0) > edge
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
            while not (s[0] and (n == 1 or s[1])): s = s[1:] + s[:1]; A, B, C = B, C, A
            x = half(A, B)
            if n == 1: F += [(A, x, C), (x, B, C)]
            else: y = half(B, C); F += [(x, B, y), (A, x, y), (A, y, C)]
        new = np.array(new); a, b = new[:, 0], new[:, 1]
        na, nb = Ng[g[a]], Ng[g[b]]; nm = na + nb; nm /= np.linalg.norm(nm, axis=1, keepdims=True) + 1e-9
        e = c.P[b] - c.P[a]; h = (e * (nb - na)).sum(1) / 8                                      # 활꼴 높이 (볼록 +)
        cosang = (na * nb).sum(1); h *= sm(cosang, .35, .6)                                       # 날카롭게 꺾인 곳(귀 가장자리·콧구멍)은 곧게
        h = np.clip(h, -.2 * np.linalg.norm(e, axis=1), .2 * np.linalg.norm(e, axis=1))
        Pm = (c.P[a] + c.P[b]) / 2 + nm * h[:, None]
        N = c.N[a] + c.N[b]; N /= np.linalg.norm(N, axis=1, keepdims=True) + 1e-9
        W = (c.W[a] + c.W[b]) / 2; bi = np.argsort(-W, 1)[:, :4]; bw = np.take_along_axis(W, bi, 1); bw /= bw.sum(1, keepdims=True)
        o = 20 + nv * 52 + nt * 12; tail = raw[o:]; hh = tail.find(b"HAIR"); out = tail
        if hh >= 0:
            hb = np.frombuffer(tail[hh + 16:hh + 16 + nv], np.uint8).astype(int); out = tail[:hh + 16 + nv] + ((hb[a] + hb[b]) // 2).astype(np.uint8).tobytes() + tail[hh + 16 + nv:]
        F = np.array(F, "<i4")
        with open(path, "wb") as f:
            f.write(raw[:4] + struct.pack("<ii", nv + len(new), len(F)) + raw[12:20])
            for v, w in ((c.P, Pm), (c.N, N), (c.UV, (c.UV[a] + c.UV[b]) / 2)): f.write(np.vstack([v, w]).astype("<f4").tobytes())
            f.write(np.vstack([c.bi, bi]).astype(np.uint8).tobytes()); f.write(np.vstack([c.bw, bw]).astype("<f4").tobytes()); f.write(F.tobytes()); f.write(out)
        added += len(new)
    # 접힌 면을 편다: 뒤집힌 면(둘레 면의 노멀과 반대)의 정점만 둘레 쪽으로. 원래 메시의 작은 접힘이 나뉘며 검은 금으로 보였다
    M = Model(path); P = M.P.copy(); k = P[:, 1].max() / 1.74; sp = M.c.spots; ey = (np.array(sp["eye_left"]) + np.array(sp["eye_right"])) / 2
    near = np.linalg.norm((P - ey) / k, axis=1) < .16
    for it in range(8):
        n = np.cross(P[M.F[:, 1]] - P[M.F[:, 0]], P[M.F[:, 2]] - P[M.F[:, 0]]); n /= np.linalg.norm(n, axis=1, keepdims=True) + 1e-12
        vn = np.zeros_like(P)
        for j in range(3): np.add.at(vn, M.F[:, j], n)
        vn = smooth(M.F, vn, 4); bad = (n * vn[M.F].mean(1)).sum(1) < 0
        bad &= near[M.F].all(1)
        if not bad.any(): break
        m = np.zeros(len(P)); m[np.unique(M.F[bad])] = 1; m = np.clip(smooth(M.F, m, 1) * 3, 0, 1)
        P = smooth(M.F, P, 3, m)
    M.save(P, M.lock_points(), np.ones(len(P))); nf = fix_normals(path)
    print("%-7s densify: +%d verts, folds left %d, normals fixed %d" % (fid, added, int(bad.sum()), nf))


def field(M):
    P = M.P; k = P[:, 1].max() / 1.74; sp = M.c.spots
    el, er = np.array(sp["eye_left"]), np.array(sp["eye_right"]); ey = (el + er) / 2; ex = abs(el[0] - er[0]) / 2; nt = nose_tip(P, k)
    N = npr.normals(P, M.F)
    if (N * M.c.N[M.first]).sum(1).mean() < 0: N = -N
    head = M.weight(lambda n: n in ("Head", "Neck"))
    fwd = N[:, 2] > -.2
    d = np.zeros(len(P))
    for _, dx, (ref, dy), amt, sh, sv in BUMPS:
        y = (ey[1] if ref == "eye" else nt[1]) + dy / 1000 * k
        for side in (-1, 1):
            x = ey[0] + side * (ex + dx / 1000 * k)
            # 그 자리(앞에서 보아)의 가장 앞 면 점
            r = np.hypot(P[:, 0] - x, P[:, 1] - y) / k * 1000; r[~fwd] = 1e9
            near = np.argsort(r)[:12]; near = near[r[near] < 12]          # 앞에서 보아 그 자리의 가장 앞 면 점 (메시가 성기다)
            if len(near) == 0: continue
            A = P[near[np.argmax(P[near, 2])]]
            dh = np.hypot(P[:, 0] - A[0], P[:, 2] - A[2]) / k * 1000; dv = (P[:, 1] - A[1]) / k * 1000
            d += amt * np.exp(-.5 * ((dh / sh) ** 2 + (dv / sv) ** 2))
    # 눈 둘레·입은 그대로, 머리·목 뼈대 밖은 안 민다
    for e in (el, er): d *= sm(np.linalg.norm(P - e, axis=1) / k * 1000, 13, 19)
    d *= sm(head, .4, .7)
    d = smooth(M.F, d, 3) / 1000 * k          # -d 로 나눈 뒤(변 3~4mm). 나누기 전(변 14mm)에는 다듬으면 굴곡이 퍼져 사라졌다
    return d[:, None] * N, d


def apply(D, fid, prev=False):
    M = Model(f"{D}/{fid}.bytes"); mv, d = field(M); mv *= SCALE.get(fid, 1.); Q = M.P + mv; k = M.P[:, 1].max() / 1.74
    print("%-7s cheek: out %.1f  in %.1f mm" % (fid, d.max() / k * 1000, -d.min() / k * 1000))
    if prev:
        sp = M.c.spots; ey = (np.array(sp["eye_left"]) + np.array(sp["eye_right"])) / 2; cen = (ey[0], ey[1] - .03 * k, ey[2] - .06 * k)
        sys.path.insert(0, HERE); from neck_view import wview
        uv = np.zeros((len(M.P), 2)); tex = np.full((2, 2, 3), .72)
        rows = [np.hstack([wview(A, M.F, a, cen, .26 * k, 240, 260, npr.normals(A, M.F) * (1 if (npr.normals(A, M.F) * M.c.N[M.first]).sum(1).mean() > 0 else -1), uv, tex, L=(.45, .65, .6)) for a in (0, 30, 55, 90)]) for A in (M.P, Q)]
        os.makedirs("cheek_prev", exist_ok=True); Image.fromarray(np.vstack(rows)).save(f"cheek_prev/{fid}.jpg", quality=90); return
    lk = M.lock_points()
    if lk is not None:
        from scipy.spatial import cKDTree
        dist, idx = cKDTree(M.P).query(lk, k=4); w = 1 / (dist + 1e-6); w /= w.sum(1, keepdims=True)
        lk = lk + (mv[idx] * w[..., None]).sum(1)
    M.save(Q, lk)
    for nm, p in M.c.spots.items():
        p = np.array(p); i = np.argsort(np.linalg.norm(M.P - p, axis=1))[:4]; q = p + mv[i].mean(0)
        if np.linalg.norm(q - p) > 1e-5: spot(M.path, nm, q)
    fix_normals(M.path)


if __name__ == "__main__":
    a = [x for x in sys.argv[1:] if not x.startswith("-")]; D = a[0]
    ids = a[1:] or sorted(f[:-6] for f in os.listdir(D) if f.endswith(".bytes"))
    for f in ids:
        if "-d" in sys.argv: densify(D, f)
        else: apply(D, f, "-n" in sys.argv)
