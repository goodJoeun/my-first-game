# 매장 간판 그림 (Editor/OutsideBuilder.cs 가 쓴다). 12-13 개편: 요즘 체인 편의점처럼 흰 라이트박스에 로고, 아래 초록 띠, 위 남보라 선.
# 이름·색은 Tools/store/brand.py (NU24 새벽시장점). 영수증·포스기 화면·유리 포스터·명찰과 같은 이름이다.
#   Store_Sign.png   정면 간판 (2048x160). 간판 면은 12.2m x 0.72m 라 가로로 늘어난다: 16.9:1 로 그린 뒤 줄여서 넣는다.
#   Store_Blade.png  모서리에 튀어나온 돌출 간판 (512x512, 양면)
#   Brand_*.png      매장 안 벽 띠·계산대 앞판 (아래)
# 사용: python store_sign.py [game]
import os, sys
from PIL import Image, ImageDraw
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "store"))
import brand as B

game = sys.argv[1] if len(sys.argv) > 1 else B.GAME
out = os.path.join(game, "Assets", "Art", "Textures", "Sign")

# --- 정면 간판: 면 비율 그대로 그린 다음 2048x160 에 맞춘다 (화면에서는 원래 비율로 돌아온다)
FACE_W, FACE_H = 12.2, 0.72
H = 240
W = int(round(H * FACE_W / FACE_H))
im = Image.new("RGB", (W, H), B.PAPER)
d = ImageDraw.Draw(im)
top, band = 12, 44
d.rectangle((0, 0, W, top), fill=B.INDIGO)                          # 위 남보라 선
d.rectangle((0, H - band, W, H), fill=B.GREEN)                       # 아래 초록 띠
d.rectangle((0, H - band - 6, W, H - band), fill=B.MINT)
mid = (top + H - band - 6) / 2
# 로고: 출입문 위 가운데
B.logo_centered(d, W / 2, mid, 104)
# 왼쪽: 지점 이름, 오른쪽: 서비스 (택배·ATM·24시간)
d.text((360, mid), B.BRANCH, font=B.font(70), fill=B.INK, anchor="lm")
x = W - 360
for label in ["24시간", "택배", "ATM"][::-1]:
    f = B.font(52)
    w = d.textlength(label, font=f) + 54
    d.rounded_rectangle((x - w, mid - 42, x, mid + 42), radius=42, outline=B.GREEN, width=6)
    d.text((x - w / 2, mid + 2), label, font=f, fill=B.GREEN, anchor="mm")
    x -= w + 26
# 아래 띠의 작은 글씨 (띠 오른쪽)
d.text((W - 360, H - band / 2), B.SLOGAN, font=B.font(30, False), fill=B.WHITE, anchor="rm")
im.resize((2048, 160), Image.LANCZOS).save(os.path.join(out, "Store_Sign.png"))
print("sign ->", os.path.join(out, "Store_Sign.png"), (W, H))

# --- 돌출 간판 (정사각): 흰 판, 가운데 로고, 아래 초록 띠
S = 512
bl = Image.new("RGB", (S, S), B.PAPER)
d = ImageDraw.Draw(bl)
d.rectangle((0, 0, S, 22), fill=B.INDIGO)
d.rectangle((0, S - 120, S, S), fill=B.GREEN)
B.logo_centered(d, S / 2, (22 + S - 120) / 2, 120)
d.text((S / 2, S - 60), "24시간", font=B.font(58), fill=B.WHITE, anchor="mm")
bl.save(os.path.join(out, "Store_Blade.png"))
print("blade ->", os.path.join(out, "Store_Blade.png"))

# --- 매장 안 브랜드 판 (Editor/StoreBrand.cs 가 쓴다, Outside 폴더: StoreExtras.Pic 이 읽는 곳)
#   Brand_BandLeft.png   왼쪽 벽 진열대 위 띠 (8.0 x 0.46 m, 초록): 뒤(창고 쪽)에서 앞(유리 쪽)으로
#   Brand_BandRight.png  오른쪽 벽 냉장고 위 띠 (6.8 x 0.40 m, 남보라): 로고만. 바로 아래 냉장고 머리판에 같은 색 구역 간판이 있어 문구를 겹치지 않는다 (12-14)
#   Brand_Counter.png    계산대 손님 쪽 앞판 (3.2 x 0.84 m): 손님이 볼 때 왼쪽(+x)이 그림 왼쪽. 오른쪽 1/3 은 껌·사탕 진열대에 가린다
pics = os.path.join(game, "Assets", "Art", "Textures", "Outside")


def band(path, wm, hm, bg, segments, logo_at):
    hh = 240
    ww = int(round(hh * wm / hm))
    im = Image.new("RGB", (ww, hh), bg)
    d = ImageDraw.Draw(im)
    dark = tuple(int(v * 0.7) for v in bg)
    d.rectangle((0, hh - 16, ww, hh), fill=dark)
    d.rectangle((0, 0, ww, 6), fill=B.WHITE)
    for u, ko, en in segments:
        x = u * ww
        d.text((x, hh * 0.40), ko, font=B.font(hh * 0.40), fill=B.WHITE, anchor="mm")
        d.text((x, hh * 0.78), en, font=B.font(hh * 0.13), fill=B.MINT if bg == B.GREEN else (200, 196, 244), anchor="mm")
    for u in logo_at:
        w = B.logo_width(hh * 0.34)
        x = u * ww
        d.rounded_rectangle((x - w / 2 - 30, hh * 0.18, x + w / 2 + 30, hh * 0.76), radius=26, fill=B.WHITE)
        B.logo(d, x - w / 2, hh * 0.47, hh * 0.34)
    im.resize((2048, 128), Image.LANCZOS).save(os.path.join(pics, path))
    print("band ->", path, (ww, hh))


band("Brand_BandLeft.png", 8.0, 0.46, B.GREEN,
     [(0.095, "도시락 · 김밥", "FRESH FOOD"), (0.50, "라면 · 즉석식품", "RAMYEON · INSTANT FOOD")], [0.29, 0.85])
# 오른쪽 띠는 그림 왼쪽(u 0)이 유리 쪽(z 8.8), 오른쪽(u 1)이 계산대 쪽(z 2.0): u = (8.8 - z) / 6.8.
# 12-14 (사용자): 문구는 빼고 로고만. 아래 냉장고 문(StoreGoods.Fridge, 한 짝 1.1 m) 두 짝씩의 한가운데에 하나씩 둔다.
# (구역 이름은 바로 아래 냉장고 머리판의 Fridge_Sign 이 문마다 보여 준다: 남보라 띠 두 줄에 글자가 겹쳐 어수선했다)
band("Brand_BandRight.png", 6.8, 0.40, B.INDIGO, [], [0.18, 0.50, 0.82])

# 계산대 앞판
cw, ch = 2048, int(round(2048 * 0.84 / 3.2))
im = Image.new("RGB", (cw, ch), B.PAPER)
d = ImageDraw.Draw(im)
d.rectangle((0, ch - 92, cw, ch), fill=B.GREEN)
d.rectangle((0, ch - 100, cw, ch - 92), fill=B.INDIGO)
lx = 0.28 * cw
B.logo_centered(d, lx, ch * 0.36, 118)
d.text((lx, ch * 0.62), B.SLOGAN, font=B.font(40, False), fill=B.GREY, anchor="mm")
d.text((cw * 0.52, ch - 46), "카드 · 간편결제 · 교통카드 충전", font=B.font(38), fill=B.WHITE, anchor="mm")
im.save(os.path.join(pics, "Brand_Counter.png"))
print("counter ->", "Brand_Counter.png", (cw, ch))
