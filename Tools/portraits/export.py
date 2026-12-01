# 고른 사진(picks.json: {얼굴ID: 시드})을 게임용으로 잘라 줄이고, 눈 위치를 찾아 landmarks 를 적는다.
# 출력: <game>/Assets/Resources/Faces/{얼굴ID}.png (448x560), faces.json (눈 좌표, 0~1, 왼쪽 위 기준)
# 사용: python export.py D:/game [--debug 폴더]
import argparse, json, os
import cv2
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
W, H = 448, 560

ap = argparse.ArgumentParser()
ap.add_argument("game")
ap.add_argument("--debug")
ap.add_argument("--src", default=os.path.join(HERE, "out3"))
a = ap.parse_args()

picks = json.load(open(os.path.join(HERE, "picks.json"), encoding="utf-8"))
faces = json.load(open(os.path.join(HERE, "faces.json"), encoding="utf-8"))
manual = {}
mp = os.path.join(HERE, "manual_eyes.json")
if os.path.exists(mp): manual = json.load(open(mp, encoding="utf-8"))
dst = os.path.join(a.game, "Assets", "Resources", "Faces")
os.makedirs(dst, exist_ok=True)
if a.debug: os.makedirs(a.debug, exist_ok=True)

cdir = cv2.data.haarcascades
face_c = cv2.CascadeClassifier(cdir + "haarcascade_frontalface_default.xml")
eye_cs = [cv2.CascadeClassifier(cdir + n) for n in ("haarcascade_eye.xml", "haarcascade_eye_tree_eyeglasses.xml")]


def eyes_of(img):
    g = cv2.equalizeHist(cv2.cvtColor(img, cv2.COLOR_BGR2GRAY))
    fs = face_c.detectMultiScale(g, 1.1, 5, minSize=(200, 200))
    if len(fs) == 0: return None, None
    x, y, w, h = max(fs, key=lambda f: f[2] * f[3])
    top = g[y:y + int(h * 0.6), x:x + w]
    for ec in eye_cs:
        es = ec.detectMultiScale(top, 1.05, 6, minSize=(w // 10, w // 10))
        es = sorted(es, key=lambda e: -e[2] * e[3])[:4]
        left = [e for e in es if e[0] + e[2] / 2 < w / 2]
        right = [e for e in es if e[0] + e[2] / 2 >= w / 2]
        if left and right:
            c = lambda e: (x + e[0] + e[2] / 2, y + e[1] + e[3] / 2)
            return (c(left[0]), c(right[0])), (x, y, w, h)
    # 눈을 못 찾으면 얼굴 상자에서 어림 (정면 사진 평균)
    return ((x + w * 0.31, y + h * 0.40), (x + w * 0.69, y + h * 0.40)), (x, y, w, h)


# 모든 사진의 구도를 맞춘다: 두 눈을 수평으로, 눈 사이를 사진 폭의 EYE_D, 눈높이를 EYE_Y 에 둔다.
EYE_D, EYE_Y = 0.19, 0.43
out = {}
for fid, seed in picks.items():
    src = cv2.imread(os.path.join(a.src, f"{fid}_{seed}.png"))
    sh, sw = src.shape[:2]
    if fid in manual:   # 원본 사진 기준 0~1 좌표 [사진 왼쪽 눈, 사진 오른쪽 눈]
        (lx, ly), (rx, ry) = manual[fid]
        eyes, box = ((lx * sw, ly * sh), (rx * sw, ry * sh)), None
    else:
        eyes, box = eyes_of(src)
    (ax, ay), (bx, by) = eyes
    dx, dy = bx - ax, by - ay
    s = EYE_D * W / np.hypot(dx, dy)
    ang = np.arctan2(dy, dx)
    c, sn = np.cos(-ang) * s, np.sin(-ang) * s
    mx, my = (ax + bx) / 2, (ay + by) / 2
    # 원본 밖을 자르면 가장자리가 번진다: 원본 안에 들어올 만큼만 확대하고, 자를 자리를 원본 안으로 민다
    s = max(s, W / (sw - 4), H / (sh - 4))
    c, sn = np.cos(-ang) * s, np.sin(-ang) * s
    x0 = min(max(mx - (W / 2) / s, 2), sw - 2 - W / s)
    y0 = min(max(my - (EYE_Y * H) / s, 2), sh - 2 - H / s)
    ex, ey = (mx - x0) * s, (my - y0) * s
    M = np.array([[c, -sn, ex - (c * mx - sn * my)], [sn, c, ey - (sn * mx + c * my)]])
    img = cv2.warpAffine(src, M, (W, H), flags=cv2.INTER_AREA, borderMode=cv2.BORDER_REPLICATE)
    eyes = tuple(tuple(M @ np.array([p[0], p[1], 1.0])) for p in eyes)
    if box is not None:
        x0, y0 = M @ np.array([box[0], box[1], 1.0]); box = (int(x0), int(y0), int(box[2] * s), int(box[3] * s))
    cv2.imwrite(os.path.join(dst, fid + ".png"), img)
    # 사진의 왼쪽 눈 = 손님의 오른쪽 눈
    (ax, ay), (bx, by) = eyes
    out[fid] = {"right_eye": [round(float(ax) / W, 4), round(float(ay) / H, 4)], "left_eye": [round(float(bx) / W, 4), round(float(by) / H, 4)],
                "glasses": "eyeglasses" in faces.get(fid, "")}   # 사진에 이미 안경이 있으면 게임이 덧그리지 않는다
    if a.debug:
        d = img.copy()
        for p in eyes: cv2.circle(d, (int(p[0]), int(p[1])), 6, (0, 0, 255), 2)
        if box is not None: cv2.rectangle(d, (box[0], box[1]), (box[0] + box[2], box[1] + box[3]), (0, 255, 0), 1)
        cv2.putText(d, fid, (8, 28), cv2.FONT_HERSHEY_SIMPLEX, 0.9, (0, 0, 0), 2)
        cv2.imwrite(os.path.join(a.debug, fid + ".png"), d)
    print(fid, out[fid])

with open(os.path.join(dst, "faces.json"), "w", encoding="utf-8") as f:
    json.dump({"faces": [dict(id=k, **v) for k, v in out.items()]}, f, indent=1)
