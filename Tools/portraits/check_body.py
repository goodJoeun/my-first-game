import sys, glob, os, numpy as np
sys.path.insert(0, "D:/game/Tools/portraits")
from chr_io import Chr
rows = []
for f in sorted(glob.glob("D:/game/Assets/Resources/Characters/*.bytes")):
    fid = os.path.basename(f)[:-6]
    try: c = Chr(f)
    except Exception as e: print(fid, "ERR", e); continue
    names = [b[0] for b in c.bones]; J = {b[0]: b[2] for b in c.bones}; W = c.W; P = c.P; H = P[:, 1].max()
    if "UpperArm_R" not in J: continue
    bi = {n: i for i, n in enumerate(names)}
    out = [fid, "%.2f" % H]
    bows = []; opens = []; blends = []; elb = []; rad = []
    for s in "LR":
        Sx, E, Hd = J["UpperArm_" + s], J["LowerArm_" + s], J["Hand_" + s]
        d = Hd - Sx; L = np.linalg.norm(d); u = d / L
        opens.append(np.degrees(np.arctan2(abs(d[0]), -d[1])))
        aw = W[:, bi["UpperArm_" + s]] + W[:, bi["LowerArm_" + s]] + W[:, bi["Hand_" + s]]
        t = (P - Sx) @ u
        side = np.sign(Sx[0] - J["Chest"][0])
        # outward normal in front plane
        nrm = np.array([-u[1], u[0], 0]) ; nrm *= np.sign(nrm[0] * side) if nrm[0] != 0 else 1
        e = (P - Sx) @ nrm
        cs = []; rs = []
        for tt in np.arange(.04, L * .9, .02):
            m = (aw > .9) & (np.abs(t - tt) < .01)
            if m.sum() > 8: cs.append((tt, (e[m].max() + e[m].min()) / 2)); rs.append((tt, (e[m].max() - e[m].min()) / 2))
        cs = np.array(cs); rs = np.array(rs)
        if len(cs) > 4:
            # bow = max deviation of centreline from straight chord between its ends
            chord = np.interp(cs[:, 0], [cs[0, 0], cs[-1, 0]], [cs[0, 1], cs[-1, 1]])
            dev = cs[:, 1] - chord; k = np.abs(dev).argmax(); bows.append(dev[k] * 100)
            rad.append((rs[:3, 1].mean() * 100, rs[:, 1].max() * 100, rs[-3:, 1].mean() * 100))
        # elbow joint offset from line shoulder-hand (bone chain kink), deg
        a1 = E - Sx; a2 = Hd - E; elb.append(np.degrees(np.arccos(np.clip(a1 @ a2 / np.linalg.norm(a1) / np.linalg.norm(a2), -1, 1))))
        # shoulder blend: arm weight .1 -> .9 span measured along arm axis among surface verts near shoulder
        m = (np.abs(t) < .25) & (np.abs((P - Sx)[:, 2]) < .12) & (side * (P[:, 0] - J["Chest"][0]) > .05)
        ts = t[m]; ws = aw[m]
        lo = np.percentile(ts[ws < .1], 95) if (ws < .1).any() else np.nan
        hi = np.percentile(ts[ws > .9], 5) if (ws > .9).any() else np.nan
        blends.append((hi - lo) * 100)
    # neck
    hw = W[:, bi["Head"]]; nw = W[:, bi["Neck"]]
    chin = c.spots.get("mole_chin"); eye = (c.spots["eye_left"] + c.spots["eye_right"]) / 2 if "eye_left" in c.spots else None
    sh_y = (J["UpperArm_L"][1] + J["UpperArm_R"][1]) / 2
    x0 = J["Neck"][0]
    def width(y):
        m = (np.abs(P[:, 1] - y) < .004) & (np.abs(P[:, 0] - x0) < .14) & ((hw + nw + W[:, bi["Chest"]]) > .5)
        return (P[m, 0].max() - P[m, 0].min()) * 100 if m.sum() > 6 else np.nan
    # chin height: lowest front point of high head weight near centre
    m = (hw > .6) & (np.abs(P[:, 0] - x0) < .02) & (P[:, 2] > J["Head"][2] + .03)
    chin_y = P[m, 1].min() if m.sum() else np.nan
    ys = np.arange(chin_y - .12, chin_y + .001, .004); ws = np.array([width(y) for y in ys])
    kmin = np.nanargmin(ws); neck_w = ws[kmin]; neck_min_y = ys[kmin]
    jaw_w = width(chin_y + .035)
    # collar top: where width first exceeds neck_w*1.35 going down from narrowest
    below = np.where((ys < neck_min_y) & (ws > neck_w * 1.35))[0]
    collar_y = ys[below.max()] if len(below) else np.nan
    out += ["open %4.1f/%4.1f" % tuple(opens), "bow %+4.1f/%+4.1f" % tuple(bows) if len(bows) == 2 else "bow -",
            "elbowKink %4.1f/%4.1f" % tuple(elb), "blend %4.1f/%4.1f" % tuple(blends),
            "r(sh,max,wr) %s" % " ".join("%.1f,%.1f,%.1f" % r for r in rad),
            "| chin-shJoint %4.1f" % ((chin_y - sh_y) * 100), "neckW %4.1f jawW %4.1f ratio %.2f" % (neck_w, jaw_w, neck_w / jaw_w),
            "neckLen(chin-collar) %4.1f" % ((chin_y - collar_y) * 100), "narrowest@chin-%.1f" % ((chin_y - neck_min_y) * 100),
            "NeckJ chin-%.1f HeadJ chin%+.1f" % ((chin_y - J["Neck"][1]) * 100, (J["Head"][1] - chin_y) * 100)]
    print("  ".join(out))
