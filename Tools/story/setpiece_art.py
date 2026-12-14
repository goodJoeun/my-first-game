# 공포 연출 2-3 (PLAN_STEAM, 12-07) 그림. StoreWorld.SetPieceMore.cs 가 쓴다.
#  - Anomaly/name_tag.png     창고 문 밑으로 밀려 나온 내 사원증 (tag_door): 초록 띠에 매장 로고(Tools/store/brand.py), 'STAFF', 내 사진, 이름 칸은 손톱으로 긁혀 있다.
#                             내 사진 파일이 없으면 있는 그림에서 위 초록 띠만 다시 그린다 (낡은 무늬는 같은 씨앗이라 그대로 이어진다, 12-13 개편).
#                             문 밑을 지나와 먼지가 묻고 모서리가 닳았다.
#  - Vehicles/bus_pane_person_0..2.png, bus_pane_me.png
#                             불 꺼진 버스 안 불이 한순간 켜질 때 왼쪽 창 한 칸마다 보이는 것 (out_bus): 불 켜진 실내, 창가 자리에 앉아
#                             이쪽(창 밖)을 보는 사람. 얼굴이 없다(손님·전단 얼굴과 닮지 않게). bus_pane_me 는 초록 조끼를 입은 나.
# 내 사진은 CCTV 속 나(clerk)의 신분증 사진 (워크인 '내 얼굴 전단'과 같은 것).
#   D:/sdgen/.venv/Scripts/python.exe Tools/story/setpiece_art.py [clerk 사진=D:/sdgen/out3/clerk_1.png]
import os, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter, ImageOps

ROOT = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "Resources")
ME = sys.argv[1] if len(sys.argv) > 1 else "D:/sdgen/out3/clerk_1.png"
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "store"))
import brand
F = lambda size, bold=False: brand.font(size, bold)
GREEN = (34, 139, 84)


def name_tag():
    W, H = 540, 860
    rng = np.random.default_rng(31)
    card = Image.new("RGB", (W, H), (244, 244, 240))
    d = ImageDraw.Draw(card)
    d.rectangle((0, 0, W, 170), fill=GREEN)
    d.ellipse((W / 2 - 34, 34, W / 2 + 34, 70), fill=(250, 250, 248))           # 목줄 구멍
    brand.logo_centered(d, W / 2, 118, 50, letters=(250, 250, 248), badge=brand.INDIGO)
    d.text((W / 2, 214), "STAFF", font=F(40, True), fill=GREEN, anchor="mm")
    # 사진: 머리와 어깨 (사진이 없으면 자리만: 띠만 고쳐 넣는다)
    patch = not os.path.exists(ME)
    me = Image.new("RGB", (400, 480), (120, 120, 120)) if patch else Image.open(ME).convert("RGB")
    w, h = me.size
    me = me.crop((int(w * 0.08), int(h * 0.02), int(w * 0.92), int(h * 0.92))).resize((300, 360), Image.LANCZOS)
    card.paste(me, ((W - 300) // 2, 250))
    d.rectangle(((W - 300) // 2 - 2, 248, (W + 300) // 2 + 1, 611), outline=(120, 120, 120), width=2)
    d.text((W / 2, 660), "야간 근무자", font=F(34), fill=(90, 90, 90), anchor="mm")
    # 이름 칸: 이름을 쓴 뒤 손톱으로 긁어 지웠다 (글자는 남지 않는다)
    d.line((110, 760, W - 110, 760), fill=(150, 150, 150), width=2)
    for k in range(3):   # 쓰여 있던 글자의 검은 부스러기만 남았다 (무엇이었는지는 모른다)
        x = W / 2 + (k - 1) * 58 + rng.uniform(-6, 6)
        d.rectangle((x - 20, 712 + rng.uniform(0, 8), x + 20, 748 + rng.uniform(0, 8)), fill=(32, 32, 32))
    scr = Image.new("L", (W, H), 0)
    sd = ImageDraw.Draw(scr)
    for i in range(34):
        x0 = rng.uniform(120, 200); x1 = rng.uniform(W - 200, W - 120)
        y0 = rng.uniform(690, 770); y1 = y0 + rng.uniform(-18, 18)
        sd.line((x0, y0, x1, y1), fill=255, width=int(rng.uniform(3, 7)))
    scr = scr.filter(ImageFilter.GaussianBlur(0.8))
    a = np.asarray(card, np.float32)
    s = np.asarray(scr, np.float32)[..., None] / 255.0
    torn = np.array([206, 200, 192], np.float32) + rng.normal(0, 10, a.shape)   # 긁혀 벗겨진 인쇄면 (거칠고 누렇다)
    a = a * (1 - s) + torn * s
    # 먼지·때: 문 밑을 지나왔다 (아래쪽과 가장자리가 더 더럽다)
    yy, xx = np.mgrid[0:H, 0:W]
    edge = np.minimum(np.minimum(xx, W - 1 - xx), np.minimum(yy, H - 1 - yy)).astype(np.float32)
    grime = np.clip(1 - edge / 60, 0, 1) * 0.35 + (yy / H) ** 3 * 0.25
    blot = np.asarray(Image.fromarray((rng.uniform(0, 1, (H // 24 + 2, W // 24 + 2)) * 255).astype(np.uint8)).resize((W, H), Image.BICUBIC), np.float32) / 255
    grime += np.clip(blot - 0.6, 0, 1) * 0.6
    a = a * (1 - grime[..., None] * 0.45) + np.array([70, 62, 55], np.float32) * grime[..., None] * 0.45
    a = np.clip(a + rng.normal(0, 3, a.shape), 0, 255)
    img = Image.fromarray(a.astype(np.uint8)).convert("RGBA")
    # 둥근 모서리
    m = Image.new("L", (W, H), 0)
    ImageDraw.Draw(m).rounded_rectangle((0, 0, W - 1, H - 1), radius=34, fill=255)
    img.putalpha(m)
    p = os.path.join(ROOT, "Anomaly", "name_tag.png")
    if patch:
        old = Image.open(p).convert("RGBA")
        old.paste(img.crop((0, 0, W, 176)), (0, 0))
        img = old
    img.save(p)
    print(p)


PW, PH = 360, 260   # 창 한 칸 (1.44 x 1.04 m 쯤)


def interior(rng):
    # 불 켜진 버스 안: 천장 등, 건너편 창(밤이라 검다), 의자 등받이
    y = np.linspace(0, 1, PH)[:, None]
    base = np.array([214, 196, 158], np.float32)
    a = np.ones((PH, PW, 3), np.float32) * base * (0.78 + 0.22 * (1 - y))[..., None]
    a[: int(PH * 0.1)] = [250, 244, 222]                                          # 천장 등 띠
    a[int(PH * 0.28): int(PH * 0.62), :] = a[int(PH * 0.28): int(PH * 0.62), :] * 0.25 + np.array([12, 14, 20]) * 0.75   # 건너편 창 (밤)
    for x in (int(PW * 0.06), int(PW * 0.94)):
        a[:, x - 5: x + 5] = [120, 118, 112]                                       # 창틀
    a += rng.normal(0, 3, a.shape)
    return a


def faceless(a, rng, cx, shade):
    # 천장 등이 위에서만 비춘다: 정수리·이마는 밝고 얼굴 아래는 그늘. 눈코입은 없고 눈자리만 꺼졌다
    base = Image.fromarray(np.clip(a, 0, 255).astype(np.uint8))
    fig = Image.new("RGBA", (PW, PH), (0, 0, 0, 0))
    d = ImageDraw.Draw(fig)
    coat = tuple(int(c * shade) for c in (34, 34, 40))
    d.rounded_rectangle((cx - 112, 188, cx + 112, PH + 40), radius=70, fill=coat + (255,))
    d.polygon([(cx - 112, 230), (cx - 40, 186), (cx + 40, 186), (cx + 112, 230)], fill=coat + (255,))
    d.rectangle((cx - 22, 150, cx + 22, 200), fill=tuple(int(c * shade) for c in (118, 104, 94)) + (255,))
    d.ellipse((cx - 44, 66, cx + 44, 184), fill=tuple(int(c * shade) for c in (166, 152, 140)) + (255,))
    hair = tuple(int(c * shade) for c in (20, 18, 18)) + (255,)
    d.ellipse((cx - 50, 50, cx + 50, 112), fill=hair)
    for k in range(9):   # 흐트러진 머리끝
        hx = cx - 46 + k * 11.5 + rng.uniform(-3, 3)
        d.polygon([(hx - 7, 92), (hx + 7, 92), (hx + rng.uniform(-3, 3), 92 + rng.uniform(8, 18))], fill=hair)
    for ex in (-17, 17):
        d.ellipse((cx + ex - 11, 128, cx + ex + 11, 142), fill=tuple(int(c * shade) for c in (84, 74, 68)) + (255,))
    fig = fig.filter(ImageFilter.GaussianBlur(1.6))
    f = np.asarray(fig, np.float32)
    yy = np.mgrid[0:PH, 0:PW][0].astype(np.float32)
    light = np.clip(1.25 - (yy - 60) / 150, 0.45, 1.25)[..., None]   # 위에서 비춘다
    f[..., :3] *= light
    fig = Image.fromarray(np.clip(f, 0, 255).astype(np.uint8), "RGBA")
    base.paste(fig, (0, 0), fig)
    d = ImageDraw.Draw(base)
    d.rectangle((0, PH - 46, PW, PH), fill=(62, 82, 70))                                               # 의자 등받이
    return base.filter(ImageFilter.GaussianBlur(0.9))


def me_pane(a):
    im = Image.fromarray(np.clip(a, 0, 255).astype(np.uint8))
    me = Image.open(ME).convert("RGB")
    w, h = me.size
    me = me.crop((int(w * 0.05), int(h * 0.0), int(w * 0.95), int(h * 0.98))).resize((206, 252), Image.LANCZOS)
    me = ImageOps.autocontrast(me, cutoff=1)
    # 배경(회색)을 빼고 사람만: 가장자리를 둥글게 흐린 타원
    m = Image.new("L", me.size, 0)
    # 배경은 고른 회색이다: 그 색에서 먼 곳이 사람
    px = np.asarray(me, np.float32)
    bg = np.median(np.concatenate([px[:30, :30].reshape(-1, 3), px[:30, -30:].reshape(-1, 3), px[120:150, :12].reshape(-1, 3), px[120:150, -12:].reshape(-1, 3)]), axis=0)
    dist = np.sqrt(((px - bg) ** 2).sum(-1))
    m = Image.fromarray((np.clip((dist - 36) * 8, 0, 255)).astype(np.uint8))
    m = m.filter(ImageFilter.MedianFilter(7)).filter(ImageFilter.MinFilter(3)).filter(ImageFilter.GaussianBlur(2))
    # 천장 등 아래라 위에서 누렇게 비친다
    me = Image.blend(me, Image.new("RGB", me.size, (226, 200, 150)), 0.14)
    im.paste(me, (PW // 2 - 103, 34), m)
    d = ImageDraw.Draw(im)
    d.rectangle((0, PH - 46, PW, PH), fill=(62, 82, 70))
    return im.filter(ImageFilter.GaussianBlur(0.9))


def bus_panes():
    for i in range(3):
        rng = np.random.default_rng(50 + i)
        im = faceless(interior(rng), rng, PW // 2 + int(rng.uniform(-40, 40)), rng.uniform(0.85, 1.05))
        p = os.path.join(ROOT, "Vehicles", f"bus_pane_person_{i}.png")
        im.save(p)
        print(p)
    im = me_pane(interior(np.random.default_rng(60)))
    p = os.path.join(ROOT, "Vehicles", "bus_pane_me.png")
    im.save(p)
    print(p)


if __name__ == "__main__":
    name_tag()
    bus_panes()
