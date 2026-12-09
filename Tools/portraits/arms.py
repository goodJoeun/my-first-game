# 팔을 고친다 (reshape.py 다음, maps.py 앞). .bytes 를 그 자리에서 고친다. PLAN_MODEL 1단계 (2026-12-09)
#   사진에서 만든 몸은 팔을 19도 벌린 채이고, 위팔 안쪽이 팔꿈치 근처까지 몸통과 한 덩어리다 (겨드랑이가 관절 아래 26~30cm).
#   그 붙은 면은 팔 가중치가 0.1~0.3 뿐이라, 게임이 팔을 내리면 위팔 바깥쪽만 돌고 안쪽은 몸통에 남아 팔이 활처럼 휜다.
#   1) 굵기: 팔 축을 따라 단면을 재서, 축을 가운데로 한 원통으로 옮긴다. 어깨 → 손목으로 차츰 가늘게 (위팔 가운데 잘록함·굵은 아래팔을 없앤다)
#   2) 가중치: 팔 축에서 팔 굵기 안에 든 면은 둘레 전체가 팔을 따른다 (겨드랑이는 관절 아래 PIT 부터 갈린다)
#   3) 기준 자세: 팔을 REST 도까지 내린 모양으로 굽는다. 뼈(아래팔·손)도 같이 돈다. 게임에서 서 있을 때 어깨 회전이 거의 없어진다
# 사용: python arms.py <Characters 폴더> id ...        (한 번만 돌린다: 두 번 돌리면 팔이 더 내려간다 → 벌어진 각도가 REST+2 아래면 건너뛴다)
import os, sys, struct
import numpy as np
from scipy.ndimage import gaussian_filter1d
from scipy.spatial import cKDTree
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
from reshape import Model, sm, smooth

REST = 8.0      # 굽는 팔의 벌어진 각도 (도). CharacterModels 의 armSpread 는 4~9
PIT = .105      # 겨드랑이: 어깨 관절 아래 (m, 키 1.74 기준)
ARM = ("UpperArm_", "LowerArm_", "Hand_")


def frame(J, s, x0):
    S, Hd = J["UpperArm_" + s], J["Hand_" + s]; d = Hd - S; L = np.linalg.norm(d); u = d / L
    sd = np.sign(S[0] - x0); n = np.array([-u[1], u[0], 0.]); n *= np.sign(n[0] * sd)      # 앞에서 본 평면에서 팔 축에 수직, 바깥이 +
    return S, u, n, L, sd


def profile(P, aw, hand, S, u, n, L, k):
    """팔 축을 따라 단면: 가운데(e, z)와 반지름(e, z). 위팔은 안쪽이 몸통에 붙어 있어 바깥 끝과 앞뒤 두께로 잰다"""
    t = (P - S) @ u; e = (P - S) @ n; z = P[:, 2] - S[2] - t * u[2]
    ts = np.arange(.02 * k, L * .93, .01); ce = np.full(len(ts), np.nan); re = ce.copy(); cz = ce.copy(); rz = ce.copy()
    for i, tt in enumerate(ts):
        m = (np.abs(t - tt) < .008) & (aw > .85) & (hand < .05)
        if m.sum() < 10: continue
        zz = z[m]; ee = e[m]; z0, z1 = np.percentile(zz, 2), np.percentile(zz, 98); e1 = np.percentile(ee, 98); e0 = np.percentile(ee, 2)
        cz[i] = (z0 + z1) / 2; rz[i] = (z1 - z0) / 2
        free = tt > .30 * k                                               # 아래팔은 몸통에서 떨어져 있다: 안팎을 다 잰다
        re[i] = (e1 - e0) / 2 if free else rz[i]; ce[i] = (e1 + e0) / 2 if free else e1 - rz[i]
    ok = ~np.isnan(ce)
    f = lambda a: gaussian_filter1d(np.interp(ts, ts[ok], a[ok]), 2.0, mode="nearest")
    return ts, f(ce), f(re), f(cz), f(rz)


def target(ts, re, rz, L, k, fem):
    """어깨 → 손목으로 차츰 가는 반지름. 옷 두께는 손님마다: 위팔·아래팔에서 잰 굵기의 가운데"""
    r = (re + rz) / 2; up = np.median(r[(ts > .05 * k) & (ts < .26 * k)]); lo = np.median(r[(ts > .34 * k) & (ts < .50 * k)])
    base = float(np.clip(up, .036 if fem else .041, .056))
    R = base * np.interp(ts / L, [0., .10, .30, .525, .80, 1.], [1.00, 1.00, .95, .82, .66, .56])
    return np.where(ts > .62 * L, np.minimum(R, r * 1.10), R), base      # 소매 끝은 잰 것보다 넓히지 않는다 (손이 소매 속에 떠 보인다)


def fix(D, fid, log=print):
    M = Model(f"{D}/{fid}.bytes"); P = M.P.copy(); J = dict(M.J); names = M.names; bi = {n: i for i, n in enumerate(names)}; W = M.W.copy()
    H = P[:, 1].max(); k = H / 1.74; x0 = J["Chest"][0]; fem = H < 1.66
    op = np.degrees(np.arctan2(abs((J["Hand_R"] - J["UpperArm_R"])[0]), -(J["Hand_R"] - J["UpperArm_R"])[1]))
    if op < REST + 2: log(fid, "arms: 이미 내린 팔 (%.1f도), 건너뜀" % op); return
    hand = W[:, bi["Hand_L"]] + W[:, bi["Hand_R"]]
    Q = P.copy(); newW = W.copy(); info = []
    for s in "LR":
        S, u, n, L, sd = frame(J, s, x0); idx = [bi[a + s] for a in ARM]; aw = W[:, idx].sum(1); hs = W[:, bi["Hand_" + s]]
        ts, ce, re, cz, rz = profile(P, aw, hs, S, u, n, L, k); R, base = target(ts, re, rz, L, k, fem)
        t = (P - S) @ u; e = (P - S) @ n; zc = S[2] + t * u[2]; z = P[:, 2] - zc
        side = sd * (P[:, 0] - x0) > .02
        # ---- 2) 팔인 정도: 축에서 팔 굵기 안. 겨드랑이 위(어깨)는 바깥쪽만
        Ce, Re, Cz, Rz, Rt = (np.interp(t, ts, a) for a in (ce, re, cz, rz, R))
        rho = np.hypot((e - Ce) / np.maximum(Re, .02), (z - Cz) / np.maximum(Rz, .02))            # 지금 단면에서 1 이 팔의 겉
        ring = 1 - sm(rho, 1.12, 1.55)
        outer = sm(e - Ce, -1.0 * Re, -.25 * Re); pit = sm(t, PIT * k - .035, PIT * k + .025)
        arm = side * sm(t, -.07 * k, .04 * k) * ring * (outer + (1 - outer) * pit) * (t < L * 1.25)
        arm = np.maximum(arm, aw * sm(t, .06 * k, .12 * k) * (aw > .5))                          # 팔이던 면(넓은 소매 끝·장갑)은 팔에서 떼지 않는다
        arm = np.maximum(arm, (hs > .02) * 1.)
        arm = np.clip(smooth(M.F, arm, 4, None, .5), 0, 1); arm = np.where(hs > .02, np.maximum(arm, aw), arm)
        # ---- 1) 굵기: 단면을 축 가운데의 원(반지름 R)으로
        g = arm * sm(t, .015 * k, .07 * k) * (1 - sm(hs, .02, .3))
        ne = (e - Ce) * (Rt / np.maximum(Re, .02)); nz = (z - Cz) * (Rt / np.maximum(Rz, .02))
        Q += (g * (ne - e))[:, None] * n[None]; Q[:, 2] += g * (nz - z)
        # ---- 가중치를 다시 나눈다: 팔 몫은 위팔/아래팔(팔꿈치에서), 나머지는 원래 몸통 뼈의 비율로
        el = sm(t / L, .455, .595); keep = hs > .02                                              # 손은 그대로 (손가락 뼈가 Hand 가 첫째인 정점에 달린다)
        other = newW.copy(); other[:, idx] = 0; osum = other.sum(1)
        need = (osum < 1e-4) & (arm < .999) & ~keep                                              # 팔뿐이던 정점이 몸통도 따라야 한다: 가까운 몸통 정점의 비율
        if need.any():
            src = np.where((osum > .9))[0]; _, ii = cKDTree(P[src]).query(P[need], k=4); other[need] = W[src[ii]].mean(1); other[:, idx] = 0; osum = other.sum(1)
        other = other / np.maximum(osum, 1e-6)[:, None]
        nw = other * (1 - arm)[:, None]; nw[:, bi["UpperArm_" + s]] = arm * (1 - el); nw[:, bi["LowerArm_" + s]] = arm * el
        newW = np.where(keep[:, None], newW, nw)
        info.append("%s r %.1f>%.1f" % (s, np.median((re + rz) / 2) * 100, base * 100))
    # ---- 3) 팔을 내린 모양으로 굽는다 (새 가중치로, 어깨 관절에서 앞뒤 축으로)
    for s in "LR":
        S, u, n, L, sd = frame(J, s, x0); a = -np.radians(op - REST) * sd; c_, s_ = np.cos(a), np.sin(a)
        Rm = np.array([[c_, -s_, 0], [s_, c_, 0], [0, 0, 1.]]); aw = newW[:, [bi[a_ + s] for a_ in ARM]].sum(1)
        Q += aw[:, None] * ((Q - S) @ Rm.T + S - Q)
        for b in ("LowerArm_", "Hand_"): J[b + s] = (J[b + s] - S) @ Rm.T + S
    # 겨드랑이 둘레를 조금 고른다 (접힌 면)
    mv = np.clip(smooth(M.F, ((newW - W).__abs__().sum(1) > .2).astype(float), 3), 0, 1) * (hand < .02); Q = smooth(M.F, Q, 2, mv * .5)
    save(M, Q, newW, J)
    log(fid, "arms: open %.1f>%.1f  %s  moved max %.1fcm" % (op, REST, "  ".join(info), np.linalg.norm(Q - P, axis=1).max() * 100))


def save(M, Q, W, J):
    """정점·노멀(Model.save) 다음에 가중치와 뼈 자리를 쓴다"""
    M.save(Q); raw = bytearray(open(M.path, "rb").read()); nv, nt, nb, ns = struct.unpack_from("<iiii", raw, 4)
    Wf = W[M.inv]; order = np.argsort(-Wf, axis=1)[:, :4]; w4 = np.take_along_axis(Wf, order, 1); w4 = w4 / np.maximum(w4.sum(1, keepdims=True), 1e-9)
    order = np.where(w4 > 0, order, order[:, :1])
    o = 20 + nv * 32; raw[o:o + nv * 4] = order.astype(np.uint8).tobytes(); raw[o + nv * 4:o + nv * 20] = w4.astype("<f4").tobytes()
    o = 20 + nv * 52 + nt * 12
    for _ in range(nb):
        l = raw[o]; name = raw[o + 1:o + 1 + l].decode(); o += 1 + l
        struct.pack_into("<3f", raw, o + 4, *J[name]); o += 16
    open(M.path, "wb").write(bytes(raw))


if __name__ == "__main__":
    for f in sys.argv[2:]: fix(sys.argv[1], f)
