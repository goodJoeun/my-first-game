# 김 서린 유리에 손가락으로 쓴 글씨 (공포 연출 out_glass_writing, StoreWorld.SetPiece.cs). 12-07
# 출입문 옆 유리 안쪽에 붙는다: 김(뿌연 막)은 불투명하고, 손가락이 지나간 자리는 닦여서 맑고, 글자 아래로 물방울이 흘러내린다.
# 밖에서 읽히게 쓴 것이라 그림은 그대로(뒤집지 않고) 그린다. 게임에서는 판을 바깥쪽으로 돌려 붙인다.
# 단계마다(PLAN_STEAM 2-2) 윗줄은 처음부터 있고, 아랫줄은 보는 앞에서 한 글자씩 써진다: glass_writing_{단계-1}_{아랫줄 글자 수}.png
# 윗줄·김·물방울은 모든 장에서 같다 (아랫줄은 갓 써서 물방울이 아직 없다).
#   D:/sdgen/.venv/Scripts/python.exe Tools/story/glass_writing.py  → Assets/Resources/Anomaly/glass_writing_0_0.png …
#   ... glass_writing.py --en  → 영어판 glass_writing_{단계-1}_{k}_en.png (PLAN_RELEASE 4-4, 12-09). 게임은 Lang.Res 로 영어일 때 이것을 쓴다.
#     k 는 en.json 번역(Not yet / Come in)의 글자 수까지(띄어쓰기도 한 장: 게임이 번역 글자 수만큼 한 장씩 넘긴다). 대문자로 쓴다.
import os, random
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter

W, H = 1024, 512
OUT = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "Resources", "Anomaly")
FONT = "C:/Windows/Fonts/malgunsl.ttf"   # 가는 글꼴을 굵게 불려 손가락 굵기를 고르게 만든다
TEXTS = [("들어오지 마", "아직"), ("왜 나갔어", "들어와")]   # 단계 1 / 단계 2 (윗줄, 보는 앞에서 써지는 아랫줄)
TEXTS_EN = [("DON'T COME IN", "NOT YET"), ("WHY DID YOU LEAVE", "COME IN")]   # en.json: Don't come in / Not yet, Why did you leave / Come in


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


def fit_size(text, size, frac=0.76):
    # 줄이 유리 너비를 넘지 않게 (영어는 글자가 많다)
    d = ImageDraw.Draw(Image.new("L", (8, 8)))
    font = ImageFont.truetype(FONT, size)
    w = sum(d.textlength(ch, font=font) if ch != " " else size * 0.37 for ch in text) * 0.98
    return size if w <= W * frac else int(size * W * frac / w)


def letters(rng, text, size, cy0):
    # 글자마다 조금씩 기울고 오르내린다. 오른쪽으로 갈수록 처진다 (손으로 쓴 줄). 글자마다 정한 것을 먼저 다 뽑는다
    d = ImageDraw.Draw(Image.new("L", (8, 8)))
    font = ImageFont.truetype(FONT, size)
    widths = [d.textlength(ch, font=font) if ch != " " else size * 0.37 for ch in text]
    x = (W - sum(widths) * 0.98) / 2
    out = []
    for ch, w in zip(text, widths):
        if ch == " ":
            x += w
            continue
        out.append((ch, x + w / 2, cy0 + rng.uniform(-14, 14) + (x / W) * 26, int(size * rng.uniform(0.9, 1.08)), rng.uniform(-6, 6)))
        x += w * 0.98
    return out


def strokes(glyphs, size):
    layer = Image.new("L", (W, H), 0)
    bottoms = []
    box = int(size * 1.6)
    for ch, cx, cy, fs, rot in glyphs:
        g = Image.new("L", (box, box), 0)
        f = ImageFont.truetype(FONT, fs)
        ImageDraw.Draw(g).text((box // 2, box // 2), ch, font=f, fill=255, anchor="mm")
        g = g.rotate(rot, resample=Image.BICUBIC)
        layer.paste(255, (int(cx - box // 2), int(cy - box // 2)), g)
        bottoms.append((cx, cy + size * 0.41))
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
            length = min(rng.uniform(25, 150), H * 0.56 - y0)   # 아랫줄(보는 앞에서 써진다)에 닿기 전에 맺힌다
            if length < 12:
                continue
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


def make(i, top, low, suffix=""):
    rng = random.Random(700 + i)
    nrng = np.random.default_rng(700 + i)
    fog = fog_mask(nrng)
    ts = fit_size(top, 150)
    clear, bottoms = strokes(letters(rng, top, ts, H * 0.36), ts)
    run = drips(rng, bottoms, clear)
    ls = fit_size(low, 124)
    lows = letters(random.Random(900 + i), low, ls, H * 0.74)
    # 장 k = 아랫줄 앞 k 글자 (한국어는 띄어쓰기가 없어 글자 = 획 묶음. 영어는 띄어쓰기도 한 장)
    counts = [len(low[:k].replace(" ", "")) for k in range(len(low) + 1)]
    for k, n in enumerate(counts):
        fresh, _ = strokes(lows[:n], ls)
        wiped = np.clip(clear + run + fresh, 0, 1)
        # 닦인 자리 가장자리에 밀린 물기: 조금 더 짙다
        edge = np.asarray(Image.fromarray((wiped * 255).astype(np.uint8)).filter(ImageFilter.MaxFilter(7)).filter(ImageFilter.GaussianBlur(3)), np.float32) / 255.0
        rimk = np.clip(edge - wiped, 0, 1)
        # 닦인 자리에 남은 얇은 물막: 조금 어둡게 비친다. 뒤가 환한 곳(냉동고·형광등)에서도 획이 읽히게
        film = wiped * 0.3
        alpha = np.clip(fog * (1 - wiped * 0.93) + rimk * 0.16 * (fog > 0.05) + film, 0, 1)
        shade = (1.0 - rimk * 0.12) * (1 - np.clip(film / np.maximum(alpha, 1e-3), 0, 1) * 0.8)
        rgb = np.stack([212 * shade, 218 * shade, 224 * shade], -1)
        img = np.concatenate([rgb, alpha[..., None] * 255], -1).astype(np.uint8)
        path = os.path.join(OUT, f"glass_writing_{i}_{k}{suffix}.png")
        Image.fromarray(img, "RGBA").save(path)
        print(path)


if __name__ == "__main__":
    import sys
    en = "--en" in sys.argv
    for i, (top, low) in enumerate(TEXTS_EN if en else TEXTS):
        make(i, top, low, "_en" if en else "")
