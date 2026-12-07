# 김 서린 유리에 손가락으로 쓴 글씨 (공포 연출 out_glass_writing, StoreWorld.SetPiece.cs). 12-07
# 출입문 옆 유리 안쪽에 붙는다: 김(뿌연 막)은 불투명하고, 손가락이 지나간 자리는 닦여서 맑고, 글자 아래로 물방울이 흘러내린다.
# 밖에서 읽히게 쓴 것이라 그림은 그대로(뒤집지 않고) 그린다. 게임에서는 판을 바깥쪽으로 돌려 붙인다.
#   D:/sdgen/.venv/Scripts/python.exe Tools/story/glass_writing.py  → Assets/Resources/Anomaly/glass_writing_0.png, _1.png
import os, random
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter

W, H = 1024, 512
OUT = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "Resources", "Anomaly")
FONT = "C:/Windows/Fonts/malgunsl.ttf"   # 가는 글꼴을 굵게 불려 손가락 굵기를 고르게 만든다
TEXTS = ["들어오지 마", "왜 나갔어"]       # 4·5일차 / 6·7일차


def smooth_noise(rng, w, h, scale):
    g = rng.uniform(0, 1, (h // scale + 2, w // scale + 2)).astype(np.float32)
    img = Image.fromarray((g * 255).astype(np.uint8)).resize((w, h), Image.BICUBIC)
    return np.asarray(img, np.float32) / 255.0


def fog_mask(rng):
    # 가운데가 짙고 가장자리가 들쭉날쭉한 김
    y, x = np.mgrid[0:H, 0:W].astype(np.float32)
    e = ((x - W / 2) / (W * 0.47)) ** 2 + ((y - H * 0.5) / (H * 0.5)) ** 2
    n = smooth_noise(rng, W, H, 64) * 0.55 + smooth_noise(rng, W, H, 16) * 0.25
    m = np.clip((1.15 - e - n * 0.6) * 2.2, 0, 1)
    m = np.asarray(Image.fromarray((m * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(14)), np.float32) / 255.0
    grain = smooth_noise(rng, W, H, 3) * 0.18 + smooth_noise(rng, W, H, 9) * 0.14
    return np.clip(m * (0.58 + grain), 0, 0.78)


def strokes(rng, text):
    # 글자마다 조금씩 기울고 오르내린다. 오른쪽으로 갈수록 처진다 (손으로 쓴 줄)
    layer = Image.new("L", (W, H), 0)
    d = ImageDraw.Draw(layer)
    font = ImageFont.truetype(FONT, 150)
    widths = [d.textlength(ch, font=font) if ch != " " else 55 for ch in text]
    x = (W - sum(widths) * 0.98) / 2
    bottoms = []
    for ch, w in zip(text, widths):
        if ch == " ":
            x += w
            continue
        g = Image.new("L", (240, 240), 0)
        f = ImageFont.truetype(FONT, int(150 * rng.uniform(0.9, 1.08)))
        ImageDraw.Draw(g).text((120, 120), ch, font=f, fill=255, anchor="mm")
        g = g.rotate(rng.uniform(-6, 6), resample=Image.BICUBIC)
        cy = H * 0.46 + rng.uniform(-14, 14) + (x / W) * 26
        layer.paste(255, (int(x + w / 2 - 120), int(cy - 120)), g)
        bottoms.append((x + w / 2, cy + 62))
        x += w * 0.98
    # 손가락 끝은 둥글다: 불린 뒤 흐리게 해서 문턱으로 자르면 획 끝·모서리가 둥글어진다
    a = np.asarray(layer.filter(ImageFilter.MaxFilter(5)).filter(ImageFilter.GaussianBlur(3)), np.float32) / 255.0
    a = np.clip((a - 0.3) * 4.0, 0, 1)
    a = np.asarray(Image.fromarray((a * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.6)), np.float32) / 255.0
    return a, bottoms


def drips(rng, bottoms, clear):
    # 닦인 자리 아래로 물이 흘러내린 줄 (맑다) + 끝에 맺힌 방울
    rim = np.zeros((H, W), np.float32)
    lay = Image.new("L", (W, H), 0)
    d = ImageDraw.Draw(lay)
    for (bx, by) in bottoms:
        for _ in range(rng.randint(1, 3)):
            x0 = bx + rng.uniform(-48, 48)
            col = clear[:, int(np.clip(x0, 0, W - 1))]
            ys = np.nonzero(col > 0.5)[0]
            if len(ys) == 0:
                continue
            y0 = float(ys.max()) - 3
            length = rng.uniform(25, 150)
            w = rng.uniform(3.5, 6.5)
            pts = []
            xx = x0
            for k in range(int(length)):
                xx += rng.uniform(-0.35, 0.35)
                pts.append((xx, y0 + k))
            d.line(pts, fill=255, width=int(w))
            r = w * rng.uniform(0.9, 1.4)
            d.ellipse((xx - r, y0 + length - r, xx + r, y0 + length + r * 1.3), fill=255)
    a = np.asarray(lay.filter(ImageFilter.GaussianBlur(1.2)), np.float32) / 255.0
    return a


def make(i, text):
    rng = random.Random(700 + i)
    nrng = np.random.default_rng(700 + i)
    fog = fog_mask(nrng)
    clear, bottoms = strokes(rng, text)
    run = drips(rng, bottoms, clear)
    wiped = np.clip(clear + run, 0, 1)
    # 닦인 자리 가장자리에 밀린 물기: 조금 더 짙다
    edge = np.asarray(Image.fromarray((wiped * 255).astype(np.uint8)).filter(ImageFilter.MaxFilter(7)).filter(ImageFilter.GaussianBlur(3)), np.float32) / 255.0
    rimk = np.clip(edge - wiped, 0, 1)
    alpha = np.clip(fog * (1 - wiped * 0.93) + rimk * 0.16 * (fog > 0.05), 0, 1)
    shade = 1.0 - rimk * 0.12
    rgb = np.stack([212 * shade, 218 * shade, 224 * shade], -1)
    img = np.concatenate([rgb, alpha[..., None] * 255], -1).astype(np.uint8)
    path = os.path.join(OUT, f"glass_writing_{i}.png")
    Image.fromarray(img, "RGBA").save(path)
    print(path)


if __name__ == "__main__":
    for i, t in enumerate(TEXTS):
        make(i, t)
