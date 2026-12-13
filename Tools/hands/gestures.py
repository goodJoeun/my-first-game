# 손짓: 펜 쥐기, 손가락 하나로 누르기. 값은 FirstPersonHands.cs 의 Pen·Point 와 같다.
import numpy as np, handrig as hr, posetest as pt, sys
from scipy.optimize import minimize
def make(fl, opp, sp=None): return hr.pose(fl, sp or {}, opp=opp)
def pad(T, n, s=.70, r=None):
    """손끝 마디의 바닥 (mm)"""
    i = [x[0] for x in hr.FR].index(n); d, dor, side = hr.AXIS[n]; F = hr.FR[i]; p = hr.JOINT[n][2] + d * F[5][2] * s - dor * ((7.6 * F[6]) if n != "Thumb" else 9.0); return (T[hr.BI[n + "3"]] @ np.r_[p, 1])[:3]
def axis(T, n, s=.7): d = hr.AXIS[n][0]; return (T[hr.BI[n + "3"]] @ np.r_[hr.JOINT[n][2] + d * hr.FR[[x[0] for x in hr.FR].index(n)][5][2] * s, 1])[:3]
PEN = {"Index": (54, 42, 10), "Middle": (64, 54, 18), "Ring": (70, 66, 30), "Little": (68, 64, 34)}
POINT = {"Index": (16, 12, 4), "Middle": (58, 74, 40), "Ring": (64, 80, 44), "Little": (66, 80, 44), "Thumb": (6, 26, 34)}
if __name__ == "__main__":
    def cost(x):
        T = make({**PEN, "Thumb": (x[1], x[2], x[3])}, x[0]); a, b = pad(T, "Index"), pad(T, "Thumb"); return (np.linalg.norm(a - b) - 8.0) ** 2 + .004 * ((x[1] - 10) ** 2 + (x[2] - 20) ** 2 + (x[3] - 10) ** 2) + .01 * (x[0] - 35) ** 2
    r = min((minimize(cost, (o, 5, 25, 25), method="Nelder-Mead", options=dict(maxiter=4000)) for o in (20, 35, 50)), key=lambda q: q.fun); x = r.x; print("thumb", np.round(x, 1), "cost", round(r.fun, 2))
    T = make({**PEN, "Thumb": tuple(x[1:])}, x[0]); a, b = pad(T, "Index"), pad(T, "Thumb"); mid = (a + b) / 2; web = np.array([33.0, 74.0, 4.0]); print("grip", np.round(mid, 1), "gap", round(np.linalg.norm(a - b), 1), "dir", np.round((mid - web) / np.linalg.norm(mid - web), 3))
    pt.show("D:/sdgen/hand/gest.jpg", [T, make(POINT, 26)], ("엄지 쪽", "바닥", "손끝", "1인칭"), 480)
