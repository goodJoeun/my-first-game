import sys, numpy as np
sys.path.insert(0, "D:/game/Tools/portraits")
from chr_io import Chr
for fid in ["f_12", "f_16", "f_02", "f_22", "haeun"]:
    c = Chr("D:/game/Assets/Resources/Characters/%s.bytes" % fid); names = [b[0] for b in c.bones]; J = {b[0]: b[2] for b in c.bones}; W = c.W; P = c.P; bi = {n: i for i, n in enumerate(names)}
    s = "R"; Sx, E, Hd = J["UpperArm_R"], J["LowerArm_R"], J["Hand_R"]; d = Hd - Sx; L = np.linalg.norm(d); u = d / L
    sd = np.sign(Sx[0] - J["Chest"][0]); n = np.array([-u[1], u[0], 0.]); n *= np.sign(n[0] * sd)
    aw = W[:, bi["UpperArm_R"]] + W[:, bi["LowerArm_R"]] + W[:, bi["Hand_R"]]
    t = (P - Sx) @ u; e = (P - Sx) @ n
    near = (sd * (P[:, 0] - J["Chest"][0]) > .04) & (np.abs(P[:, 2] - Sx[2]) < .15)
    print(fid, "armLen %.1f  joint x from centre %.1f  chest half-width@joint-10cm" % (L * 100, sd * (Sx[0] - J["Chest"][0]) * 100))
    print("  t(cm)  outer(cm) inner(cm) centre  meanArmW(outer surf)  meanArmW(inner surf)")
    for tt in np.arange(-.06, L, .04):
        m = near & (np.abs(t - tt) < .012) & (e > -.10) & (e < .12) & (aw > .02)
        if m.sum() < 8: continue
        ee = e[m]; ww = aw[m]; o = ee > np.percentile(ee, 80); i_ = ee < np.percentile(ee, 20)
        ma = near & (np.abs(t - tt) < .012) & (aw > .9)
        ctr = (e[ma].max() + e[ma].min()) / 2 * 100 if ma.sum() > 8 else float("nan")
        print("  %5.1f  %6.1f %6.1f %6.1f   %.2f   %.2f" % (tt * 100, np.percentile(ee, 98) * 100, np.percentile(ee, 2) * 100, ctr, ww[o].mean(), ww[i_].mean()))
