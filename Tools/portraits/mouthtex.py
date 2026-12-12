# 입 둘레 정면 그림 (<id>_mouth.jpg)과 입 자리(mouths.json)를 굽는다. 12-12 비상벨 '웃는' 손님 (StoreWorld.AlarmReveal.cs RevealGrin).
#
# 얼굴 텍스처 지도는 입 둘레에서도 여러 조각으로 나뉘어 있어(조각마다 UV 가 따로 논다), 셰이더가 UV 를 밀어 입술을 늘일 수 없다.
# 그래서 모델 공간 정면(x 가로, y 세로)으로 입 둘레를 한 장 굽는다. 셰이더(NightCharacter.shader)는 처음 자세의 자리(TEXCOORD1)로
# 이 그림을 찾아 읽으면서 입꼬리를 귀 쪽으로 당기고 아랫입술·턱을 내려 벌어진 틈에 입속과 이를 그린다. 웃지 않을 때(_Grin 0)는 읽지 않는다.
#
# 입 높이: 눈 가운데에서 0.058~0.095k 아래 가운데 띠(|x|<0.012k)에서 가로 평균이 가장 어두운 줄 (입술 사이 선). k = 키/1.7.
# 그림 칸: 입 가운데에서 x ±RX·k, y +UP·k ~ -DN·k. 셰이더의 _MouthRect 와 같아야 한다 (CharacterModels.SkinMaterial 이 json 에서 읽어 넣는다).
#
# 사용: python mouthtex.py            (Assets/Resources/Characters 의 모든 얼굴)
#       python mouthtex.py f_43 f_30  (몇 개만, 검사 그림 mouth_sheet.png 도)
import sys, os, glob, json, numpy as np
from PIL import Image, ImageDraw
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
from chr_io import Chr

D = os.path.normpath(os.path.join(HERE, "../../Assets/Resources/Characters"))
RX, UP, DN = 0.085, 0.060, 0.090        # 그림 칸 (k 단위)
W, H = 256, 224                         # 픽셀


def lip_line(img, R, x0, y0):
    """정면 그림 img(칸 왼쪽 위 = (x0, y0), 1px = R)에서 입술 사이 선의 y (k 단위, 눈 가운데 기준)"""
    lum = img @ np.array([0.3, 0.55, 0.15])
    best, by = 9.0, -0.07
    vals = []
    for yy in np.arange(-0.095, -0.056, 0.0005):
        r = int((y0 - yy) / R); c0, c1 = int((-0.012 - x0) / R), int((0.012 - x0) / R)
        v = lum[r, c0:c1]; v = v[v > 0]
        vals.append((yy, v.mean() if len(v) > 10 else 9.0))
    vals = np.array(vals); sm = np.convolve(vals[:, 1], np.ones(3) / 3, "same")
    i = int(np.argmin(sm[1:-1])) + 1
    return float(vals[i, 0])


def front(c, tex, mid, k, x0, x1, y0, y1, w, h):
    """모델 공간 정면 그림: 칸 [x0,x1]×[y1,y0] (k 단위, 눈 가운데 기준)을 w×h 로. 가장 앞(z 큰) 면의 색과 z"""
    P = (c.P - mid) / k; UV = c.UV; F = c.F
    TH, TW, _ = tex.shape
    img = np.zeros((h, w, 3)); zb = np.full((h, w), -9.0)
    sx, sy = w / (x1 - x0), h / (y0 - y1)
    tri = P[F]
    nz = np.cross(tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0])[:, 2]
    keep = (tri[:, :, 0].max(1) > x0) & (tri[:, :, 0].min(1) < x1) & (tri[:, :, 1].max(1) > y1) & (tri[:, :, 1].min(1) < y0) & (tri[:, :, 2].max(1) > -0.06)
    for f in np.where(keep)[0]:
        a = tri[f]; uv = UV[F[f]]
        px = (a[:, 0] - x0) * sx; py = (y0 - a[:, 1]) * sy
        xa, xb = int(max(0, np.floor(px.min()))), int(min(w - 1, np.ceil(px.max())))
        ya, yb = int(max(0, np.floor(py.min()))), int(min(h - 1, np.ceil(py.max())))
        if xa > xb or ya > yb: continue
        gx, gy = np.meshgrid(np.arange(xa, xb + 1) + 0.5, np.arange(ya, yb + 1) + 0.5)
        d = (py[1] - py[2]) * (px[0] - px[2]) + (px[2] - px[1]) * (py[0] - py[2])
        if abs(d) < 1e-9: continue
        l0 = ((py[1] - py[2]) * (gx - px[2]) + (px[2] - px[1]) * (gy - py[2])) / d
        l1 = ((py[2] - py[0]) * (gx - px[2]) + (px[0] - px[2]) * (gy - py[2])) / d
        l2 = 1 - l0 - l1
        ins = (l0 >= -1e-4) & (l1 >= -1e-4) & (l2 >= -1e-4)
        if not ins.any(): continue
        z = l0 * a[0, 2] + l1 * a[1, 2] + l2 * a[2, 2]
        u = l0 * uv[0, 0] + l1 * uv[1, 0] + l2 * uv[2, 0]
        v = l0 * uv[0, 1] + l1 * uv[1, 1] + l2 * uv[2, 1]
        yy, xx = np.nonzero(ins)
        X, Y = xx + xa, yy + ya
        zz = z[ins]
        front_ = zz > zb[Y, X]
        X, Y, zz = X[front_], Y[front_], zz[front_]
        uu, vv = u[ins][front_], v[ins][front_]
        # 겹선형으로 읽는다
        fx = np.clip(uu * TW - 0.5, 0, TW - 1.001); fy = np.clip((1 - vv) * TH - 0.5, 0, TH - 1.001)
        ix, iy = fx.astype(int), fy.astype(int); ax, ay = (fx - ix)[:, None], (fy - iy)[:, None]
        col = (tex[iy, ix] * (1 - ax) * (1 - ay) + tex[iy, ix + 1] * ax * (1 - ay) + tex[iy + 1, ix] * (1 - ax) * ay + tex[iy + 1, ix + 1] * ax * ay)
        zb[Y, X] = zz; img[Y, X] = col
    # 얼굴 밖(목 그늘·빈 곳)은 가까운 색으로 채운다 (셰이더는 칸 가장자리에서 원래 그림으로 돌아가므로 보이지 않는다)
    empty = zb < -8
    if empty.any():
        from scipy import ndimage
        idx = ndimage.distance_transform_edt(empty, return_distances=False, return_indices=True)
        img = img[idx[0], idx[1]]
    return img


def bake(name):
    c = Chr(f"{D}/{name}.bytes")
    if "eye_left" not in c.spots: return None
    mid = (c.spots["eye_left"] + c.spots["eye_right"]) / 2
    k = c.P[:, 1].max() / 1.7
    tex = np.asarray(Image.open(f"{D}/{name}_tex.jpg").convert("RGB")).astype(float) / 255
    # 1) 입 높이: 넓은 정면 그림에서
    R = 0.0005
    wide = front(c, tex, mid, k, -0.08, 0.08, 0.04, -0.14, int(0.16 / R), int(0.18 / R))
    lip = lip_line(wide, R, -0.08, 0.04)
    # 2) 입 둘레 그림 (입 가운데 기준 칸)
    img = front(c, tex, mid, k, -RX, RX, lip + UP, lip - DN, W, H)
    # 입술 앞면 깊이 (가운데 |x|<0.01, 입 높이 ±3mm 의 가장 앞)
    P = (c.P - mid) / k
    sel = (np.abs(P[:, 0]) < 0.012) & (np.abs(P[:, 1] - lip) < 0.006)
    z = float(P[sel, 2].max()) if sel.any() else 0.02
    Image.fromarray((np.clip(img, 0, 1) * 255).astype(np.uint8)).save(f"{D}/{name}_mouth.jpg", quality=92)
    m = mid + np.array([0.0, lip * k, z * k])
    return dict(id=name, mouth=[round(float(v), 5) for v in m], k=round(float(k), 5), lip=round(lip, 4))


if __name__ == "__main__":
    names = sys.argv[1:] or sorted(os.path.basename(f)[:-6] for f in glob.glob(D + "/*.bytes"))
    path = f"{D}/mouths.json"
    rows = {r["id"]: r for r in json.load(open(path))["mouths"]} if os.path.exists(path) else {}
    for n in names:
        r = bake(n)
        if r is None: print(n, "no eyes"); continue
        rows[n] = r
        print(n, "lip %+.4f k %.3f" % (r["lip"], r["k"]))
    json.dump({"rect": [RX, UP, DN], "mouths": [rows[k] for k in sorted(rows)]}, open(path, "w"), indent=1)
    # 검사 그림
    tiles = []
    for n in names:
        im = Image.open(f"{D}/{n}_mouth.jpg").copy(); d = ImageDraw.Draw(im)
        y = int(UP / (UP + DN) * H); d.line([(0, y), (W, y)], fill=(0, 255, 0)); d.text((3, 3), n, fill=(255, 255, 0))
        tiles.append(im)
    cols = 8; rows_ = (len(tiles) + cols - 1) // cols
    sheet = Image.new("RGB", (W * cols, H * rows_))
    for i, t in enumerate(tiles): sheet.paste(t, ((i % cols) * W, (i // cols) * H))
    sheet.save(os.path.join(HERE, "mouth_sheet.png"))
