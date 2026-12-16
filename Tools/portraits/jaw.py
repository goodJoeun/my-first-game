# 아래턱을 머리 뼈에 붙인다 (뼈 가중치).
#   사진에서 만든 손님은 머리·목 가중치를 높이로만 섞어서(make_npc.py) 입 아래 20~45mm(턱)가 대부분 목에 붙어 있었다
#   (경찰: 입 아래 20~30mm 머리 0.36, 30~40mm 0.15). 고개를 돌리면(ProceduralWalk.Look: 목 40%, 머리 60%) 입까지는 머리를 따라
#   돌고 턱은 목에 남아 아래 얼굴이 비틀렸고, 뒤쪽 옆에서 보면 입이 주둥이처럼 튀어나와 보였다
#   (12-16 사용자: "옆태가 너무 이상, 입이 너무 나와 있다. 경찰이 창고 쪽 볼 때 제일 어색").
#   턱선(턱끝 밑 Me → 턱 모서리 Go) 위·앞쪽은 머리 가중치 1, 턱선 아래 TAIL 까지 차츰 원래대로. 귀 뒤·목덜미는 그대로.
#   입 자리는 mouths.json (mouthtex.py), k = 키/1.7.
#   python jaw.py [id ...] [-n]    -n: 고치지 않고 바뀌는 양만. 여러 번 돌려도 같다 (원래보다 머리 쪽으로만 올린다).
import os, sys, json, struct
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
from chr_io import Chr

D = os.path.normpath(os.path.join(HERE, "../../Assets/Resources/Characters"))
ME = (-.046, -.028)     # 턱끝 밑: 입 가운데에서 (아래, 뒤) k
GO_Y, GO_Z = -.010, .012   # 턱 모서리: 입 높이에서 .010k 아래, 머리 뼈보다 .012k 앞
TAIL, HEAD = .022, .006    # 턱선 아래 TAIL 에서 0, 위 HEAD 에서 1 (k). TAIL 10mm 는 고개를 돌리면 반대쪽 턱선이 꺾여 보였다
BACK0, BACK1 = -.050, -.015   # 머리 뼈 z 에서 이만큼(k) 뒤는 그대로 → 이만큼 뒤부터 다


def sm(x, a, b):
    t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)


def boost(c, m, k):
    names = [b[0] for b in c.bones]; ph = c.bones[names.index("Head")][2]
    me = np.array([m[1] + ME[0] * k, m[2] + ME[1] * k]); go = np.array([m[1] + GO_Y * k, ph[2] + GO_Z * k])
    d = (go - me) / np.linalg.norm(go - me)                     # (y, z) 턱선 방향 (뒤·위로)
    rel = np.stack([c.P[:, 1] - me[0], c.P[:, 2] - me[1]], 1)
    s = rel[:, 0] * d[1] - rel[:, 1] * d[0]                     # 턱선 위(얼굴 쪽) +
    if s[np.argmin(np.abs(c.P[:, 1] - m[1]) + np.abs(c.P[:, 2] - m[2]))] < 0: s = -s
    return sm(s, -TAIL * k, HEAD * k) * sm(c.P[:, 2], ph[2] + BACK0 * k, ph[2] + BACK1 * k)


def fix(fid, mouth, dry):
    path = f"{D}/{fid}.bytes"; c = Chr(path); names = [b[0] for b in c.bones]; hi = names.index("Head")
    m = np.array(mouth["mouth"]); k = mouth["k"]
    W = c.W; wh = W[:, hi]; b = boost(c, m, k)
    nh = np.maximum(wh, b)
    rest = W.copy(); rest[:, hi] = 0; rs = rest.sum(1, keepdims=True)
    W2 = np.where(rs > 1e-6, rest / np.maximum(rs, 1e-9), 0) * (1 - nh)[:, None]; W2[:, hi] = nh
    W2[(rs[:, 0] <= 1e-6), hi] = 1
    bi = np.argsort(-W2, 1)[:, :4]; bw = np.take_along_axis(W2, bi, 1); bw /= bw.sum(1, keepdims=True)
    # 입 아래 높이별 머리 가중치 (앞쪽 얼굴, 가운데 ±30mm)
    rows = []
    for b0 in (10, 20, 30, 40):
        sel = (np.abs(c.P[:, 0] - m[0]) < .03 * k) & (c.P[:, 1] < m[1] - (b0 - 10) / 1000 * k) & (c.P[:, 1] >= m[1] - b0 / 1000 * k) & (c.P[:, 2] > m[2] - .07 * k)
        if sel.any():
            Wn = np.zeros_like(W2); np.put_along_axis(Wn, bi, bw, 1)
            rows.append("%d-%dmm %.2f→%.2f" % (b0 - 10, b0, wh[sel].mean(), Wn[sel, hi].mean()))
    print("%-8s 바뀐 정점 %5d / %d  %s" % (fid, int((np.abs(nh - wh) > .01).sum()), len(wh), "  ".join(rows)))
    if dry: return
    raw = bytearray(open(path, "rb").read()); nv = struct.unpack_from("<i", raw, 4)[0]
    o = 20 + nv * (12 + 12 + 8)
    raw[o:o + nv * 4] = bi.astype(np.uint8).tobytes()
    raw[o + nv * 4:o + nv * 20] = bw.astype("<f4").tobytes()
    open(path, "wb").write(bytes(raw))


if __name__ == "__main__":
    mouths = {r["id"]: r for r in json.load(open(f"{D}/mouths.json"))["mouths"]}
    ids = [a for a in sys.argv[1:] if not a.startswith("-")] or sorted(f[:-6] for f in os.listdir(D) if f.endswith(".bytes"))
    for f in ids:
        if f not in mouths: print(f, "입 자리 없음 (mouthtex.py)"); continue
        fix(f, mouths[f], "-n" in sys.argv)
