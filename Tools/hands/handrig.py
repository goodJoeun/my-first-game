# 손의 뼈와 가중치, 자세 잡기 (미리보기용). 게임(FirstPersonHands.cs)과 같은 식이다.
# 관절마다 '반만 도는 뼈'를 하나 더 두어(Half) 굽힌 마디가 빨대처럼 접히지 않고 둥글게 이어진다.
import numpy as np, handshape as hs
from scipy.sparse import coo_matrix

FR = hs.frames(); ORDER = ["Thumb", "Index", "Middle", "Ring", "Little"]
BONES = ["Upper", "ElbowHalf", "Lower", "Twist1", "Twist2", "WristHalf", "Hand"] + [n + s for n in ORDER for s in ("1h", "1", "2h", "2", "3h", "3")] + ["UpperIn", "LowerIn"]
BI = {n: i for i, n in enumerate(BONES)}
JOINT = {}; AXIS = {}
for (n, at, d, dor, side, ln, k) in FR:
    c = [0, ln[0], ln[0] + ln[1]]
    JOINT[n] = [at + d * x for x in c]; AXIS[n] = (d, dor, side)

def sm(x, a, b): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)

def tube_d(v, i):
    n, at, d, dor, side, ln, k = FR[i]; q = v - at; return hs.unit(d), q @ d, q @ side, q @ dor

def weights(v, f):
    W = np.zeros((len(v), len(BONES))); y = v[:, 1]
    # 팔: 팔꿈치, 아래팔 비틀림, 손목
    e = hs.ELBOW; up = 1 - sm(y, e - 60, e + 6); lo = sm(y, e - 6, e + 60); ha = 1 - up - lo
    # 접히는 쪽(엄지 쪽, +x) 살은 양쪽으로 밀려난다: 그대로 두면 위팔 살과 아래팔 살이 서로 파고들어 경계가 톱니처럼 보인다
    inn = np.clip(v[:, 0] / np.maximum(np.hypot(v[:, 0], v[:, 2]), 1), 0, 1); L = sm(y, e - 16, e + 16); slide = inn * (1 - sm(np.abs(y - e), 0, 90))
    up, lo, ha = up * (1 - inn) + (1 - L) * inn, lo * (1 - inn) + L * inn, ha * (1 - inn)
    W[:, 37] = slide * (1 - L); W[:, 38] = slide * L; up, lo, ha = up * (1 - slide), lo * (1 - slide), ha * (1 - slide)
    W[:, 0] = up; W[:, 2] = lo; W[:, 1] = ha
    t1, t2, w1, w2 = sm(y, -215, -130), sm(y, -130, -55), sm(y, -40, -4), sm(y, -4, 22)
    a = W[:, 2].copy(); W[:, 2] = a * (1 - t1); W[:, 3] = a * t1 * (1 - t2); W[:, 4] = a * t1 * t2 * (1 - w1); W[:, 5] = a * t1 * t2 * w1 * (1 - w2); W[:, 6] = a * t1 * t2 * w1 * w2
    hand = W[:, 6].copy(); D = np.zeros((len(v), 5)); part = []
    for i in range(5):
        n, at, d, dor, side, ln, k = FR[i]; q = v - at; s, l, h = q @ d, q @ side, q @ dor
        sc = np.clip(s, 0, sum(ln)); D[:, i] = np.sqrt(((q - sc[:, None] * d) ** 2).sum(1)) / (11.0 * k if n != "Thumb" else 13.0)
        c1, c2 = ln[0], ln[0] + ln[1]; w = np.zeros((len(v), 6)); pal = np.clip(-h / 9, 0, 1)
        if n == "Thumb": g = [(s - 2 - 6 * pal, 22.0, 20.0), (s - c1, 11.0, 11.0), (s - c2, 9.0, 9.0)]
        else: g = [(s - 1.0 - 13.0 * pal, 11.0, 12.0), (s - c1, 8.5 * k, 8.5 * k), (s - c2, 7.0 * k, 7.0 * k)]
        rest = np.ones(len(v))
        for j, (x, ra, rb) in enumerate(g):
            a, b = sm(x, -ra, 0), sm(x, 0, rb)
            w[:, 2 * j] += rest * a * (1 - b); nxt = rest * a * b
            if j == 0: keep = rest * (1 - a)
            else: w[:, 2 * j - 1] += rest * (1 - a)
            rest = nxt
        w[:, 5] += rest; part.append((n, keep, w))
    m = np.exp(-np.clip(D, 0, 6) * 3.2); m /= m.sum(1, keepdims=True)
    for i, (n, keep, w) in enumerate(part):
        W[:, 6] -= hand * m[:, i] * (1 - keep)
        b = BI[n + "1h"]; W[:, b:b + 6] += (hand * m[:, i])[:, None] * w
    # 이웃끼리 고르게 (뼈 경계가 각지지 않게)
    e = np.concatenate([f[:, [0, 1]], f[:, [1, 2]], f[:, [2, 0]]]); e = np.concatenate([e, e[:, ::-1]]); A = coo_matrix((np.ones(len(e)), (e[:, 0], e[:, 1])), (len(v),) * 2).tocsr(); A.data[:] = 1; dg = np.asarray(A.sum(1)); 
    for _ in range(3): W = .5 * W + .5 * (A @ W) / dg
    o = np.argsort(-W, 1)[:, :4]; w4 = np.take_along_axis(W, o, 1); w4 /= w4.sum(1, keepdims=True)
    return o, w4

def rot(ax, deg):
    a = np.radians(deg); x, y, z = ax; c, s = np.cos(a), np.sin(a); C = 1 - c
    return np.array([[c + x * x * C, x * y * C - z * s, x * z * C + y * s], [y * x * C + z * s, c + y * y * C, y * z * C - x * s], [z * x * C - y * s, z * y * C + x * s, c + z * z * C]])
def M(R, p): T = np.eye(4); T[:3, :3] = R; T[:3, 3] = p - R @ p; return T

def pose(fl, splay=None, opp=0.0, wrist=(0, 0), roll=0.0, elbow=0.0):
    """fl: 손가락마다 굽힌 각 셋. opp: 엄지를 손바닥 앞으로 모으는 정도(도). wrist: (굽힘, 옆)"""
    T = [np.eye(4) for _ in BONES]; splay = splay or {}
    E = np.array([0, hs.ELBOW, 0.0])
    T[0] = M(rot((1, 0, 0), elbow), E); T[1] = M(rot((1, 0, 0), elbow / 2), E)
    ry = lambda k: M(rot((0, 1, 0), roll * k), np.zeros(3)); T[3], T[4] = ry(.33), ry(.67)
    sw = lambda k: M(rot((1, 0, 0), wrist[0] * k) @ rot((0, 0, 1), wrist[1] * k), np.zeros(3))
    T[5] = sw(.5) @ ry(.95); T[6] = sw(1) @ ry(1)
    for n in ORDER:
        d, dor, side = AXIS[n]; P = T[6]; b = BI[n + "1h"]
        for j in range(3):
            ax, ang = side, -fl[n][j]
            R = rot(ax, ang); H = rot(ax, ang / 2)
            if j == 0:
                R = rot(dor, splay.get(n, 0)) @ R; H = rot(dor, splay.get(n, 0) / 2) @ H
                if n == "Thumb": ox = hs.unit([0.25, 0.95, 0.15]); R = rot(ox, opp) @ R; H = rot(ox, opp / 2) @ H
            p = JOINT[n][j]; T[b + 2 * j] = P @ M(H, p); P = P @ M(R, p); T[b + 2 * j + 1] = P
    return np.array(T)

def skin(v, n, o, w, T):
    h = np.concatenate([v, np.ones((len(v), 1))], 1); X = np.einsum("ij,ijkl->ikl", w, T[o]); p = np.einsum("ikl,il->ik", X, h)[:, :3]; q = np.einsum("ikl,il->ik", X[:, :3, :3], n); return p, q / np.linalg.norm(q, axis=1, keepdims=True)

REST = {"Index": 0.0, "Middle": 5.0, "Ring": 10.0, "Little": 14.0}
def bend(c, rest):
    """굽힘 c (8 편 손 ~ 64 주먹) → 마디 셋의 각"""
    t = 24.0 + rest + 1.2 * c + .026 * c * c; return tuple(np.clip(np.array([.33, .42, .25]) * t, -10, [78, 100, 62]))
def thumb_bend(c):
    """엄지: (맞섬, 마디 셋). 주먹을 쥐면 검지·중지 위를 덮는다"""
    k = np.clip(c / 64, 0, 1); b = 4 * k * (1 - k); return 10 + 20 * k + 12 * b, (4 + 2 * k + 4 * b, 10 + 20 * k, 8 + 42 * k)
def curl_pose(c):
    fl = {n: bend(c, REST[n]) for n in ORDER[1:]}; opp, fl["Thumb"] = thumb_bend(c); return pose(fl, opp=opp)

if __name__ == "__main__":
    import handview as hv
    from PIL import Image
    v, f, n = hs.build(); np.savez("D:/sdgen/hand/shape.npz", v=v, f=f, n=n); o, w = weights(v, f); ims = []
    for c in (0, 16, 40, 64):
        T = curl_pose(c); p, q = skin(v, n, o, w, T)
        for a in ("등", "1인칭", "엄지 쪽", "바닥"): ims.append(hv.render(p, f, q, np.array(hv.VIEWS[a][0], float), hv.VIEWS[a][1], hv.VIEWS[a][2], W=440, H=440))
    O = Image.new("RGB", (1760, 1760))
    for i, im in enumerate(ims): O.paste(im, (i % 4 * 440, i // 4 * 440))
    O.save("D:/sdgen/hand/pose.jpg", quality=92)
