# 얼굴 굴곡 키우기: 옆·비스듬히 볼 때 얼굴이 평평해 보이는 것 (touch.py 다음, maps.py 앞). 겹치므로 한 번만.
#   python relief.py <Characters 폴더> [id ...]
import sys, os, struct, numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import npr
from reshape import Model, sm, smooth

GAIN = 1.45       # 얼굴의 잔 굴곡(코·입술·턱·눈두덩)을 이만큼 곱한다
EYE = .003        # 눈구멍을 더 판다 (m, 키 1.74 기준)
EAR = 1.5         # 귀가 옆으로 나온 정도


def spot(path, name, pos):
    raw = bytearray(open(path, "rb").read()); nv, nt, nb, ns = struct.unpack_from("<iiii", raw, 4); o = 20 + nv * 52 + nt * 12
    for _ in range(nb): o += 1 + raw[o] + 16
    for _ in range(ns):
        n = raw[o]; nm = raw[o + 1:o + 1 + n].decode()
        if nm == name: struct.pack_into("<fff", raw, o + 1 + n, *pos); open(path, "wb").write(bytes(raw)); return
        o += 1 + n + 12


def relief(D, fid):
    M = Model(f"{D}/{fid}.bytes"); P = M.P; sp = M.c.spots; k = P[:, 1].max() / 1.74
    el, er, ch = np.array(sp["eye_left"]), np.array(sp["eye_right"]), np.array(sp["mole_chin"]); ey = (el + er) / 2; x0 = ey[0]; x = P[:, 0] - x0; y = P[:, 1]; z = P[:, 2]
    head = M.weight(lambda n: n in ("Head", "Neck")); skin = (M.hair < .3) * sm(head, .3, .7)
    # 얼굴: 턱 밑부터 이마까지, 눈보다 6cm 뒤(귀 앞)부터 앞
    face = skin * sm(y, ch[1] - .012, ch[1] + .01) * (1 - sm(y, ey[1] + .045 * k, ey[1] + .075 * k)) * sm(z, ey[2] - .075 * k, ey[2] - .045 * k)
    base = smooth(M.F, P, 14, np.clip(face * 1.5, 0, 1)); d = P - base; N = npr.normals(base, M.F); dn = smooth(M.F, (d * N).sum(1), 2, np.full(len(P), .6))   # 잔 울퉁불퉁함은 키우지 않는다
    Q = P + N * (dn * (GAIN - 1) * face)[:, None]
    # 눈구멍: 눈 둘레를 안으로 (코등은 남긴다)
    for e in (el, er):
        r = np.hypot((P[:, 0] - e[0]) / (.017 * k), (y - e[1] - .002 * k) / (.011 * k)); Q[:, 2] -= EYE * k * np.exp(-r * r) * face * sm(np.abs(x), .008 * k, .016 * k)
    # 귀: 머리 옆에서 튀어나온 만큼을 더 내민다
    side = skin * sm(np.abs(x), .055 * k, .07 * k) * (1 - sm(z, ey[2] - .075 * k, ey[2] - .05 * k)) * sm(z, ey[2] - .16 * k, ey[2] - .13 * k) * sm(y, ch[1], ch[1] + .02) * (1 - sm(y, ey[1] + .02 * k, ey[1] + .04 * k))
    b2 = smooth(M.F, P, 20, np.clip(side * 1.5, 0, 1)); ex = (P[:, 0] - b2[:, 0]) * np.sign(x); Q[:, 0] += np.sign(x) * np.clip(ex, 0, None) * (EAR - 1) * side
    Q = P + smooth(M.F, Q - P, 1, np.full(len(P), .5))
    mv = np.linalg.norm(Q - P, axis=1); M.save(Q)
    for nm, p in sp.items():                                                   # 얼굴에 붙는 점·눈 위치도 같이 옮긴다
        p = np.array(p); i = np.argsort(np.linalg.norm(P - p, axis=1))[:4]; q = p + (Q[i] - P[i]).mean(0)
        if np.linalg.norm(q - p) > 1e-5: spot(M.path, nm, q)
    t = np.abs(x) < .006; pz = lambda A: A[t & (y > ch[1] + .03) & (y < ey[1] - .01), 2].max() - A[t & (np.abs(y - ey[1]) < .01), 2].min()
    print("%-7s moved max %.1f mm  nose-nasion %.0f -> %.0f mm" % (fid, mv.max() * 1000, pz(P) * 1000 / k, pz(Q) * 1000 / k))


if __name__ == "__main__":
    D = sys.argv[1]; ids = sys.argv[2:] or sorted(f[:-6] for f in os.listdir(D) if f.endswith(".bytes"))
    for f in ids: relief(D, f)
