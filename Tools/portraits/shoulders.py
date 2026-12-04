# 어깨선을 기준 윤곽으로 당겨 맞춘다 (heads.py 가 부른다).
#   사진에서 만든 몸은 어깨 관절 위에 살이 거의 없어 목에서 팔까지 한 줄로 흘러내린다 (기울기 30~50도).
#   앞에서 본 윤곽을 '목 옆 → 비탈(약 20도) → 관절을 중심으로 한 둥근 어깨 끝 → 팔의 바깥선'으로 옮긴다.
#   앞에서 본 평면(x, y)의 매끄러운 변형이라 앞·뒤 면과 어깨에 얹힌 머리카락·모자가 함께 움직이고, 목·머리·팔 아래쪽은 그대로다.
import numpy as np
from scipy.ndimage import gaussian_filter1d


def sm(x, lo, hi):
    t = np.clip((x - lo) / (hi - lo), 0, 1); return t * t * (3 - 2 * t)


def lift(P, J, chin_y, x0, hw, vw, bi, nh, amt):
    """어깨뼈대를 통째로 올리는 높이(정점마다). heads.py 가 면을 따라 부드럽게 한 뒤 더한다.
    사진에서 만든 몸은 팔꿈치·턱 높이는 사람과 같은데 어깨 관절만 턱 밑 15cm 에 있다 (사람 12cm 쯤, 위팔이 3cm 짧다).
    그래서 어깨가 처지고 목이 길게 드러난다. 관절 높이(어깨 끝·겨드랑이까지)를 amt 만큼, 아래로는 가슴 한가운데까지 줄여 가며,
    목 쪽으로는 1/3 쯤만 (승모근), 팔은 팔꿈치에서 0 이 되게 올린다. 목·머리·아래팔·손은 그대로"""
    y = P[:, 1] - chin_y; a = np.abs(P[:, 0] - x0)
    jy = (J["UpperArm_L"][1] + J["UpperArm_R"][1]) / 2 - chin_y
    neck = (1 - sm(a, nh * .95, nh * 1.30)) * sm(y, -.11, -.07)                       # 목 기둥
    Lt = amt * (.30 + .70 * sm(a, nh * 1.15, .15)) * sm(y, jy - .17, jy - .01) * (1 - neck) * (1 - sm(hw, .30, .70))
    wU = np.zeros(len(P)); wA = np.zeros(len(P)); La = np.zeros(len(P))
    for n_ in ("L", "R"):
        S, E = J["UpperArm_" + n_], J["LowerArm_" + n_]; u = vw[:, bi["UpperArm_" + n_]]
        wU += u; wA += u + vw[:, bi["LowerArm_" + n_]] + vw[:, bi["Hand_" + n_]]
        d = E - S; t = np.clip(((P - S) @ d) / (d @ d), 0, 1); La += u * amt * (1 - t)
    return Lt * (1 - np.clip(wA, 0, 1)) + La


def back(P, chin_y, ax, cz, hw, handw, armw, nh, log=None):
    """옆에서 본 목덜미 → 등. 사진에서 만든 몸은 옷깃 윗면이 목 뒤에서 선반처럼 4~5cm 튀어나와
    목덜미 바로 밑에서 등이 툭 꺾인다. 사람은 목덜미에서 등 윗부분(어깨뼈 높이)까지 10cm 쯤에 걸쳐 S 자로 부드럽게 나온다.
    목 축 뒤쪽의 깊이를 높이마다 그 곡선까지 줄인다 (z 만 옮긴다. 목 둘레 안쪽·머리·팔·손은 그대로)"""
    Q = P.copy(); y = P[:, 1] - chin_y; dx = P[:, 0] - ax[0]; dz = P[:, 2] - cz(P[:, 1]); b = -dz
    th = np.degrees(np.arctan2(np.abs(dx), dz))
    body = (hw < .45) & (handw < .1) & (armw < .5) & (dz < 0)
    y0, y1 = -.035, -.165                                                            # 목덜미 아래 끝, 등 윗부분
    q = (hw > .3) & (np.abs(y - y0 - .006) < .006) & (np.abs(dx) < .025) & (dz < 0)
    N0 = float(np.percentile(b[q], 90)) if q.sum() > 5 else nh                       # 목덜미의 깊이
    ys = np.arange(y1 - .02, y0 + .0051, .005); Bc = np.full(len(ys), np.nan)
    for i, yy in enumerate(ys):
        m = body & (np.abs(y - yy) < .004) & (np.abs(dx) < .05)
        if m.sum() > 3: Bc[i] = np.percentile(b[m], 97)
    ok = ~np.isnan(Bc)
    if ok.sum() < 6:
        if log is not None: log.append("back -")
        return Q
    Bc = gaussian_filter1d(np.interp(ys, ys[ok], Bc[ok]), 1.0, mode="nearest"); Bl = float(np.interp(y1, ys, Bc))
    t = np.clip((y0 - ys) / (y0 - y1), 0, 1); T = N0 + max(Bl - N0, 0) * sm(t, 0, 1) ** .7
    g = np.where(Bc > T, np.clip((T - N0) / np.maximum(Bc - N0, 1e-4), .30, 1), 1.)
    gv = np.interp(y, ys, g, left=1., right=g[-1])
    w = (1 - sm(hw, .30, .50)) * sm(th, 100, 135) * (handw < .1) * (1 - sm(armw, .3, .7)) * (1 - sm(y, y0 - .004, y0 + .010))
    nb = np.where(b > N0, N0 + (b - N0) * gv, b)
    Q[:, 2] += (b - nb) * w * (dz < 0)
    if log is not None: log.append("back N %.3f B %.3f mv %.3f" % (N0, Bl, np.abs(Q[:, 2] - P[:, 2]).max()))
    return Q


def warp(P, J, chin_y, x0, hw, handw, armw, fem, nh, log=None, neck_x=None):
    """P: 정점, J: 뼈 자리, hw: 머리+목 가중치, armw: 팔 가중치. 옮긴 정점을 돌려준다"""
    Q = P.copy(); P0 = P; info = []
    # 한 번에 크게 옮기면 면이 접힌다: 네 번에 나누어, 그때마다 윤곽을 다시 잰다
    for sd, n_, gain in [(sd, n_, g) for g in (.6, .8, 1., 1.) for sd, n_ in ((-1, "L"), (1, "R"))]:
        P = Q.copy()
        S = J["UpperArm_" + n_]
        if sd * (S[0] - x0) < 0: n_ = "RL"["LR".index(n_)]; S = J["UpperArm_" + n_]
        d3 = J["LowerArm_" + n_] - S; rest = np.arctan2(abs(d3[0]), -d3[1])                    # 기준 자세에서 팔이 벌어진 각도
        a = sd * (P[:, 0] - x0); y = P[:, 1] - chin_y; ja, jy = sd * (S[0] - x0), S[1] - chin_y
        body = (hw < .4) & (handw < .1) & (a > .03)
        # 팔의 굵기와 바깥선: 관절 아래 16~26cm (어깨 바로 밑은 가늘게 졸려 있고 관절이 겉면에 붙어 있다)
        dv = np.array([np.sin(rest), -np.cos(rest)]); nv = np.array([np.cos(rest), np.sin(rest)]); ra_, ry_ = a - ja, y - jy; t = ra_ * dv[0] + ry_ * dv[1]; e = ra_ * nv[0] + ry_ * nv[1]
        m = body & (armw > .85) & (t > .16) & (t < .26); lo_, hi_ = (np.percentile(e[m], 3), np.percentile(e[m], 97)) if m.sum() > 30 else (-.05, .05)
        r = float(np.clip((hi_ - lo_) / 2 * 1.04, *((.043, .058) if fem else (.049, .066)))); E = max(hi_, r - .010)
        # 어깨 끝의 둥글기는 팔보다 크게(각지지 않게), 높이는 관절 위 3.5~4.7cm 로 (팔 굵기만큼 올리면 어깨 패드처럼 솟는다). 중심을 팔을 따라 내려 팔의 바깥선에는 그대로 닿는다
        r_cap = r * 1.25; top = .65 * r + .004; C = np.array([ja, jy]) + nv * (E - r_cap) + dv * max((nv[1] * (E - r_cap) + r_cap - top) / np.cos(rest), 0); r = r_cap
        Nn = np.array([nh * 1.28 + sd * ((x0 if neck_x is None else neck_x) - x0), -.052 if fem else -.048])                # 목의 축은 가슴 한가운데에서 1cm 넘게 비껴 있기도 하다
        v = C - Nn; th = np.arctan2(-v[1], v[0]) - np.arcsin(min(r_cap / np.hypot(*v), .95)); th = float(np.clip(th, np.radians(16), np.radians(26)))      # 비탈의 기울기
        ca, cy_ = a - C[0], y - C[1]; rho = np.hypot(ca, cy_); phi = np.degrees(np.arctan2(ca, cy_))                     # 0 위, 90 바깥
        src, dst = [], []
        # 비탈: 목 옆에서 관절 위까지 (세로로 옮긴다)
        xs = np.arange(Nn[0] - .012, C[0], .008); ev = np.full(len(xs), np.nan)
        for i, xx in enumerate(xs):
            q = body & (np.abs(a - xx) < .006) & (y < -.015) & (y > jy - .02)
            if q.sum() > 3: ev[i] = y[q].max()
        ok = ~np.isnan(ev)
        if ok.sum() < 5: continue
        ev = np.interp(xs, xs[ok], ev[ok]); ev = gaussian_filter1d(ev, 1.0, mode="nearest"); tgt = C[1] + r_cap / np.cos(th) + np.tan(th) * (C[0] - xs)
        dy = tgt - ev; dy = np.where(dy > 0, dy, np.maximum(dy * .5, -.012)); dy = np.clip(dy, -.012, .034) * sm(xs, Nn[0] - .010, Nn[0] + .045) * gain
        for xx, e_, d_ in zip(xs, ev, dy): src.append([xx, e_]); dst.append([xx, e_ + d_])
        # 어깨 끝: 관절을 중심으로 둥글게, 그 아래는 팔의 바깥선으로 (중심에서 바깥으로 옮긴다)
        thd = np.degrees(th); out = 90 - np.degrees(rest); fs = np.arange(0, 141, 7.); er = np.full(len(fs), np.nan)
        for i, f in enumerate(fs):
            q = body & (np.abs(phi - f) < 5) & (rho < .17) & (a > C[0] - .01)
            if q.sum() > 0: er[i] = np.percentile(rho[q], 99)
        ok = ~np.isnan(er)
        if ok.sum() >= 5:
            er = np.interp(fs, fs[ok], er[ok]); er = gaussian_filter1d(er, .8, mode="nearest")
            tr = np.where(fs < thd, r_cap / np.cos(np.radians(fs - thd)), np.where(fs < out, r_cap + (r - r_cap) * sm(fs, thd, out), r / np.cos(np.radians(np.minimum(fs - out, 60)))))
            dr = tr - er; dr = np.where(dr > 0, dr, np.maximum(dr * .5, -.012)); dr = np.clip(dr, -.012, .034) * (1 - sm(fs, 108, 140)) * gain
            for f, e_, d_ in zip(fs[1:], er[1:], dr[1:]):
                u = np.array([np.sin(np.radians(f)), np.cos(np.radians(f))]); src.append(C + u * e_); dst.append(C + u * (e_ + d_))
        src, dst = np.array(src), np.array(dst); mv = np.linalg.norm(dst - src, axis=1).max()
        # 윤곽의 옮김을 둘레로 부드럽게 퍼뜨린다 (가까운 윤곽점들의 가중 평균. 윤곽에서 멀어지면 0 으로)
        z = (a > Nn[0] - .03) & (y < 0) & (y > jy - .32) & (a < C[0] + .26); pz = np.stack([a[z], y[z]], 1); d2 = ((pz[:, None, :] - src[None]) ** 2).sum(2); w = np.exp(-d2 / (2 * .028 ** 2)) + 1e-12
        D = (w[:, :, None] * (dst - src)[None]).sum(1) / w.sum(1, keepdims=True) * np.exp(-d2.min(1) / (2 * .055 ** 2))[:, None]
        D *= (sm(a[z], Nn[0] - .028, Nn[0] - .010) * (1 - sm(y[z], -.030, -.018)) * (1 - sm(handw[z], .05, .3)))[:, None]
        Q[z, 0] += sd * D[:, 0]; Q[z, 1] += D[:, 1]
        if gain == 1. and len(info) < 2: info.append("%s r %.3f th %.0f" % (n_, r, np.degrees(th)))
    if log is not None: log.append(" ".join(info) + " mv %.3f" % np.linalg.norm(Q - P0, axis=1).max())
    return Q
