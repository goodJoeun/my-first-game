# 신분증 사진에 안경을 씌운다 (12-16, 사용자: "신분증 너무 어색한데 / 안경 쓴 부분이").
# 사진에 안경이 없는데 사건에서 안경을 쓴 손님(f_23)은 게임이 사진 위에 네모 테를 선으로 그렸다(덧그린 선처럼 보였다).
# 대신 3D 손님과 같은 치수의 가는 금속 둥근 테를 사진처럼 그려 둔다: 렌즈 가로 4.4cm·세로 3.6cm·테 1.8mm (StoreWorld.Faces AddGlassesFrame).
#   테: 어두운 금속 + 위쪽 가장자리 반사, 피부에 지는 부드러운 그림자, 렌즈: 근시 렌즈라 속이 조금 작아 보이고 가장자리 고리와 옅은 반사,
#   코걸이·코받침, 경첩에서 귀 윗뿌리까지 다리(옆머리 밑으로 들어간다).
# 4배로 그려 줄이고(테두리가 부드럽게), 눈·눈썹은 원본 그대로다.
# 처음엔 RealVisXL 인페인트로 그리려 했으나 안경은 안 생기고 눈매만 바뀌었다(8분/장). 그래서 직접 그린다.
# 결과: Faces/<얼굴>_glasses.png, faces.json 에 같은 눈 자리로 한 줄(glasses: true). 게임은 안경 쓴 손님에게 이 사진을 먼저 쓴다(IdPhoto).
# 사용: python addglasses.py f_23 [--out 미리보기.png]   (--out 이 없으면 게임에 넣는다)
import argparse, json, os
import numpy as np, cv2
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
GAME = os.path.normpath(os.path.join(HERE, "..", ".."))
FACES = os.path.join(GAME, "Assets", "Resources", "Faces")
IPD_MM = 63.0          # 눈동자 사이 (사진의 눈 사이 거리를 이 길이로 본다)
EARS = {"f_23": ((101, 241), (347, 241))}   # 다리가 옆머리 밑으로 들어가는 곳 (사진 픽셀, 손님 오른쪽·왼쪽 귀 윗뿌리)

ap = argparse.ArgumentParser()
ap.add_argument("face")
ap.add_argument("--out", default="")
a = ap.parse_args()

spots = json.load(open(os.path.join(FACES, "faces.json"), encoding="utf-8"))
spot = next(f for f in spots["faces"] if f["id"] == a.face)
src = np.asarray(Image.open(os.path.join(FACES, a.face + ".png")).convert("RGB")).astype(np.float32) / 255
H, W = src.shape[:2]
K = 4                                                     # 4배로 그린다
R = np.array(spot["right_eye"]) * [W, H]; L = np.array(spot["left_eye"]) * [W, H]   # 사진의 왼쪽이 손님의 오른쪽 눈
mm = np.linalg.norm(L - R) / IPD_MM                       # 사진 픽셀 / mm
big = cv2.resize(src, (W * K, H * K), interpolation=cv2.INTER_CUBIC)
yy, xx = np.mgrid[0:H * K, 0:W * K].astype(np.float32) / K   # 사진 픽셀 좌표 (4배 칸의 가운데)
xx += .5 / K; yy += .5 / K

RX, RY, WIRE = 22 * mm, 18 * mm, 1.5 * mm
lenses = []
for e, side in ((R, -1), (L, 1)):                        # side: 얼굴 바깥쪽 x 방향
    c = e + [side * 1.5 * mm, 2.0 * mm]                   # 렌즈 가운데: 눈동자보다 조금 바깥·아래
    lenses.append((c, side))


def ell_dist(c):
    """타원 테까지의 거리(사진 픽셀, 안쪽 음수)에 가까운 값과 둘레 각도"""
    dx, dy = (xx - c[0]) / RX, (yy - c[1]) / RY
    r = np.sqrt(dx * dx + dy * dy) + 1e-6
    k = np.sqrt((dx / r * RX) ** 2 + (dy / r * RY) ** 2)   # 그 방향의 반지름(픽셀)
    return (r - 1) * k, np.arctan2(dy, dx)


def seg_dist(p, q):
    p, q = np.array(p, np.float32), np.array(q, np.float32); d = q - p
    t = np.clip(((xx - p[0]) * d[0] + (yy - p[1]) * d[1]) / max(d @ d, 1e-6), 0, 1)
    return np.hypot(xx - (p[0] + d[0] * t), yy - (p[1] + d[1] * t)), t


def cover(dist, half):
    """굵기 half*2 선의 덮임 (4배 칸이라 한 칸 폭으로 부드럽게)"""
    return np.clip(half - dist + .5 / K, 0, 1 / K) * K


lum = lambda x: x @ np.array([.3, .59, .11], np.float32)
img = big.copy()

# 1) 렌즈: 속이 조금 작게 보인다(근시 -3D 쯤, 3%) + 가장자리 고리 + 옅은 반사
for c, side in lenses:
    dist, ang = ell_dist(c)
    inside = dist < -WIRE / 2
    s = 1.03
    mx = ((xx - c[0]) * s + c[0]) * K - .5; my = ((yy - c[1]) * s + c[1]) * K - .5
    warped = cv2.remap(big, mx.astype(np.float32), my.astype(np.float32), cv2.INTER_LINEAR, borderMode=cv2.BORDER_REFLECT)
    w = np.clip((-dist - WIRE / 2) / (1.2 * mm), 0, 1)[..., None]          # 테 바로 안쪽은 원본으로 이어지게
    img = np.where(inside[..., None], img * (1 - w) + warped * w, img)
    edge = np.exp(-((dist + WIRE / 2 + .9 * mm) / (.55 * mm)) ** 2) * inside  # 렌즈 두께가 보이는 가장자리 고리
    img = img * (1 - .10 * edge[..., None]) + .10 * edge[..., None] * np.array([.82, .86, .9], np.float32)
    # 반사: 위 바깥쪽에서 비스듬히 지나는 옅은 띠 (스튜디오 조명)
    u = ((xx - c[0]) * .55 * side - (yy - c[1]) * .85) / RX
    glare = np.exp(-((u - .55) / .16) ** 2) * inside * np.clip(-dist / (2 * mm), 0, 1)
    img = img + .055 * glare[..., None]

# 2) 테·코걸이·다리가 피부에 지는 그림자 (빛이 위 앞에서: 아래로 2.2mm, 부드럽게)
def frame_cover(half):
    cov = np.zeros(xx.shape, np.float32)
    for c, side in lenses:
        dist, ang = ell_dist(c)
        cov = np.maximum(cov, cover(np.abs(dist), half))
    return cov

def bridge_and_arms(half):
    cov = np.zeros(xx.shape, np.float32)
    (cr, _), (cl, _) = lenses
    a0 = cr + [RX * .93, -RY * .38]; a1 = cl + [-RX * .93, -RY * .38]
    mid = (a0 + a1) / 2 + [0, -1.6 * mm]                                      # 위로 조금 휜 코걸이
    for p, q in ((a0, mid), (mid, a1)):
        cov = np.maximum(cov, cover(seg_dist(p, q)[0], half))
    for (c, side), ear in zip(lenses, EARS[a.face]):
        hinge = c + [side * RX * .99, -RY * .30]
        end = hinge + [side * 2.5 * mm, -.3 * mm]                              # 경첩 덩어리
        cov = np.maximum(cov, cover(seg_dist(hinge, end)[0], half * 1.35))
        dist, t = seg_dist(end, ear)
        fade = np.clip((1 - t) / .18, 0, 1)                                    # 귀 쪽 끝은 옆머리 밑으로
        cov = np.maximum(cov, cover(dist, half * (.85 - .3 * t)) * fade * (.9 - .25 * t))   # 멀어지며 가늘고 옅게
    for c, side in lenses:                                                    # 코받침: 테 안쪽 아래 코 옆의 작은 투명 판
        pad = c + [-side * RX * .78, RY * .28]
        d = np.hypot((xx - pad[0]) / (1.3 * mm), (yy - pad[1]) / (2.6 * mm))
        cov = np.maximum(cov, .35 * np.clip(1.2 - d, 0, 1))
    return cov

shape = np.maximum(frame_cover(WIRE / 2), bridge_and_arms(WIRE / 2))
off = int(round(3.6 * mm * K))
shadow = np.zeros_like(shape); shadow[off:] = shape[:-off]
shadow = cv2.GaussianBlur(shadow, (0, 0), 1.9 * mm * K)
img = img * (1 - .30 * np.clip(shadow * 2.4, 0, 1)[..., None])

# 3) 금속테: 짙은 쇳빛. 둥근 테의 위쪽 둘레는 위 조명을 받아 밝은 회색으로, 아래쪽은 볼에서 되비쳐 조금 밝게, 위 양쪽에 작은 반짝임
metal = np.array([.085, .08, .08], np.float32)
tint = np.zeros(xx.shape + (3,), np.float32) + metal
for c, side in lenses:
    dist, ang = ell_dist(c)
    near = np.abs(dist) < WIRE * 2
    up = np.clip(-np.sin(ang), 0, 1) ** 2.2                                   # 위쪽 둘레 (y 가 아래로 커서 -sin)
    lo = np.clip(np.sin(ang), 0, 1) ** 3 * .35
    across = np.clip(1 - np.abs(dist + WIRE * .15) / (WIRE * .5), 0, 1)       # 선의 위쪽 가운데가 가장 밝다
    lit = (up * .55 + lo * .25) * across
    for a0 in (-2.2, -0.95):                                                  # 위 바깥·위 안쪽 반짝임
        g = np.exp(-((ang - a0) / .10) ** 2) * across
        lit = np.maximum(lit, g * .85)
    tint[near] = (metal + (np.array([.78, .78, .80], np.float32) - metal) * lit[..., None])[near]
soft = cv2.GaussianBlur(shape, (0, 0), .35 * K)                               # 사진처럼 가장자리가 조금 무르다
img = img * (1 - soft[..., None]) + tint * soft[..., None]

out = cv2.resize(np.clip(img, 0, 1), (W, H), interpolation=cv2.INTER_AREA)
res = Image.fromarray((out * 255 + .5).astype(np.uint8))
if a.out:
    res.save(a.out); print("preview", a.out)
else:
    vid = a.face + "_glasses"
    res.save(os.path.join(FACES, vid + ".png"))
    spots["faces"] = [f for f in spots["faces"] if f["id"] != vid]
    i = next(k for k, f in enumerate(spots["faces"]) if f["id"] == a.face)
    spots["faces"].insert(i + 1, {"id": vid, "right_eye": spot["right_eye"], "left_eye": spot["left_eye"], "glasses": True})
    json.dump(spots, open(os.path.join(FACES, "faces.json"), "w", encoding="utf-8", newline="\r\n"), ensure_ascii=False, indent=1)
    open(os.path.join(FACES, "faces.json"), "a", encoding="utf-8", newline="\r\n").write("\n")   # 원래 파일처럼 끝 줄바꿈
    print("wrote", vid)
