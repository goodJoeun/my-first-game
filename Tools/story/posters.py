# 출근길(PLAN_NEXT 5단계)의 실종 전단 그림을 만든다.
# 출력: <game>/Assets/Resources/Posters/missing_0..4.png, missing_senior.png (512x724, A 판 비율)
# 사진은 신분증 사진과 같은 방법(RealVisXL, Tools/portraits/gen.py)으로 만든 얼굴을 흑백 복사한 것이다.
#   전단 얼굴(p_1..p_5)은 손님 얼굴과 닮지 않게 따로 만든다: 손님이 실종자라고 오해하면 판별 단서가 생긴다.
#   하은(missing_senior)은 그의 신분증 사진(haeun)을 쓴다. 7일차에만 붙는다.
# 사용: python posters.py <game> <사진 폴더> [얼굴ID=시드 ...]
#   글꼴 주의 (12-19): 지금 전단은 Noto Sans KR 로 그렸다. 윈도에서 그냥 돌리면 brand.font 가 맑은 고딕을 골라 글씨가 달라진다.
#   같은 모양으로 다시 그리려면 brand.font 를 Noto 로 바꿔 돌리고(posters_en.py 도), 바꾸려던 전단만 남기고 나머지는 git checkout.
#   사진 폴더가 없으면 (예: "-") 있는 전단에서 사진을 오려 붙이고, 매장 이름(Tools/store/brand.py)이 든 전단만 다시 그린다 (12-13 개편).
import os, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter, ImageOps

game, src = sys.argv[1], sys.argv[2]
picks = dict(a.split("=") for a in sys.argv[3:])
out = os.path.join(game, "Assets", "Resources", "Posters")
os.makedirs(out, exist_ok=True)
W, H = 512, 724
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "store"))
import brand
F = lambda size, bold=False: brand.font(size, bold)
STORE = brand.NAME                  # 전단에 쓰는 매장 이름: 동네 사람이 부르듯 지점 이름 없이

# 사람마다: (사진 얼굴ID, 이름, 성별·나이, 실종 일시, 장소, 인상착의)
PEOPLE = [
    ("p_1", "정민수", "남, 34세", "9월 28일 새벽 2시경", "새벽시장 입구 정류장 부근", "키 175cm, 남색 정장, 검은 서류가방"),
    ("p_2", "이수진", "여, 27세", "10월 6일 새벽 1시경", "새벽시장 입구 정류장 부근", "키 163cm, 긴 웨이브 머리, 검은 숄더백"),   # 12-19: 트렌치코트는 괴물 손님(D2_N04)만 입어 판별 단서가 샜다
    ("p_3", "오정호", "남, 52세", "10월 13일 새벽 4시경", "새벽시장 골목", "키 168cm, 갈색 누빔 조끼, 회색 바지"),
    ("p_4", "김유나", "여, 19세", "10월 19일 새벽 3시경", f"{STORE} 앞 횡단보도", "키 158cm, 하늘색 후드티, 흰 운동화"),
    ("p_5", "한동욱", "남, 41세", "10월 26일 새벽 2시경", f"{STORE} (야간 근무 중)", "키 172cm, 초록 편의점 조끼, 흰 셔츠, 회색 바지"),   # 12-19: 전 야간 알바 (1일차 바로 전날 밤)
]
# 윤 간호사 (12-07, GameController.Police.cs): 5일차 경찰이 출입문 옆 유리에 붙인다 (7일차 출근길에도). 그녀의 신분증 사진(f_05)을 쓴다.
# 마지막으로 온 날(3·4일차)마다 실종 일시가 다르다: N일차 새벽은 10월 (26+N)일.
YOON = [(d, ("f_05", "윤서연", "여, 29세", f"10월 {26 + d}일 새벽", f"{STORE} (들른 뒤 귀가하지 않음)", "키 162cm, 하늘색 병원 근무복 점퍼, 병원 출입증")) for d in (3, 4)]
# 나 (12-07, 워크인 잡무 이상 변형 walkin_posters, StoreWorld.MyPosters.cs): 워크인에서 일하는 사이 출입문 양옆 유리에 안쪽을 보고 빽빽하게 붙는다.
# 사진은 CCTV 속 나(clerk)의 신분증 사진. 이름은 빗물에 번져 읽을 수 없고, 실종 일시는 그날 밤(N일차 새벽)이다.
ME = [(d, ("clerk", None, "남, 24세", (f"10월 {26 + d}일" if d <= 5 else f"11월 {d - 5}일") + " 새벽", f"{STORE} (야간 근무 중)", "키 176cm, 초록 편의점 조끼, 흰 셔츠, 남색 바지, 명찰")) for d in (4, 5, 6, 7)]
SENIOR = ("haeun", "서하은", "여, 23세", "10월 29일 0시경", f"{STORE} (교대하고 퇴근한 뒤 귀가하지 않음)", "키 160cm, 초록 조끼, 흰 셔츠, 검은 바지")


def photocopy(path, size):
    im = Image.open(path).convert("L")
    w, h = im.size
    im = im.crop((int(w * 0.14), int(h * 0.04), int(w * 0.86), int(h * 0.82)))   # 머리와 어깨
    im = ImageOps.autocontrast(im.resize(size, Image.LANCZOS), cutoff=3)
    a = np.asarray(im, np.float32) / 255.0
    a = np.clip((a - 0.5) * 1.45 + 0.52, 0, 1)                                     # 복사기처럼 대비가 세다
    rng = np.random.default_rng(len(path))
    a = np.clip(a + rng.normal(0, 0.05, a.shape), 0, 1)
    yy, xx = np.mgrid[0:a.shape[0], 0:a.shape[1]]
    dots = (np.sin(xx * 1.9) * np.sin(yy * 1.9) * 0.5 + 0.5) * 0.18                  # 망점
    a = np.clip(a - dots * (1 - a), 0, 1)
    return Image.fromarray((a * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(0.6))


def poster(person, photo_path, seed):
    fid, name, who, when, where, look = person
    rng = np.random.default_rng(seed)
    paper = np.full((H, W), 238, np.float32) + rng.normal(0, 3.5, (H, W))
    yy, xx = np.mgrid[0:H, 0:W]
    paper -= 10 * np.exp(-((xx - W * rng.uniform(0.2, 0.8)) ** 2) / 9000) * (yy > H * 0.5)   # 빗물 얼룩
    paper -= 7 * (np.abs(yy - H * 0.5) < 1.5)                                               # 접힌 자국
    im = Image.fromarray(np.clip(paper, 0, 255).astype(np.uint8)).convert("RGB")
    d = ImageDraw.Draw(im)
    d.rectangle((14, 14, W - 15, H - 15), outline=(30, 30, 30), width=3)
    title = "사람을 찾습니다"
    f = F(58, True)
    tw = d.textlength(title, font=f)
    d.text(((W - tw) / 2, 30), title, font=f, fill=(185, 22, 20))
    pw, ph = 236, 282
    px, py = (W - pw) // 2, 116
    if photo_path and os.path.exists(photo_path):
        im.paste(photocopy(photo_path, (pw, ph)).convert("RGB"), (px, py))
    else:
        d.rectangle((px, py, px + pw, py + ph), fill=(120, 120, 120))
    d.rectangle((px - 2, py - 2, px + pw + 1, py + ph + 1), outline=(20, 20, 20), width=2)
    y = py + ph + 22
    f1, f2 = F(30, True), F(21)
    if name is None:
        # 이름 자리가 빗물에 번져 흘러내렸다 (읽을 수 없다)
        blot, tail = "■■■", "  (" + who + ")"
        bw, tw2 = d.textlength(blot, font=f1), d.textlength(tail, font=f1)
        x0 = (W - bw - tw2) / 2
        layer = Image.new("L", (int(bw) + 40, 50), 0)   # 아랫줄(실종 일시)까지 흘러내리지 않게
        ImageDraw.Draw(layer).text((20, 6), "김서진", font=f1, fill=255)
        a = np.asarray(layer, np.float32)
        keep = np.convolve(rng.uniform(0.9, 0.997, a.shape[1]), np.ones(5) / 5, "same")   # 세로줄마다 흘러내리는 길이가 다르다
        for k in range(70):
            a = np.maximum(a, np.vstack([np.zeros((1, a.shape[1]), np.float32), a[:-1]]) * keep)
        a = np.clip(a * 1.5, 0, 255)
        layer = Image.fromarray(a.astype(np.uint8)).filter(ImageFilter.GaussianBlur(2.4))
        im.paste((22, 22, 28), (int(x0) - 20, y - 6), layer)
        d.text((x0 + bw, y), tail, font=f1, fill=(15, 15, 15))
    else:
        nw = d.textlength(name + "  (" + who + ")", font=f1)
        d.text(((W - nw) / 2, y), name + "  (" + who + ")", font=f1, fill=(15, 15, 15))
    y += 46
    for k, v in (("실종 일시", when), ("실종 장소", where), ("인상 착의", look)):
        d.text((40, y), k, font=F(19, True), fill=(40, 40, 40))
        lines, cur = [], ""
        for word in v.split(" "):
            test = (cur + " " + word).strip()
            if d.textlength(test, font=f2) > W - 180: lines.append(cur); cur = word
            else: cur = test
        lines.append(cur)
        for ln in lines:
            d.text((138, y - 2), ln, font=f2, fill=(20, 20, 20)); y += 27
        y += 4
    d.line((40, H - 92, W - 40, H - 92), fill=(185, 22, 20), width=3)
    foot = "보신 분은 112 또는 가까운 경찰서로 연락 바랍니다."
    ff = F(19, True)
    d.text(((W - d.textlength(foot, font=ff)) / 2, H - 78), foot, font=ff, fill=(20, 20, 20))
    fam = "가족이 애타게 기다리고 있습니다"
    d.text(((W - d.textlength(fam, font=F(17))) / 2, H - 48), fam, font=F(17), fill=(70, 70, 70))
    return im.filter(ImageFilter.GaussianBlur(0.35))


def photo(fid):
    seed = picks.get(fid)
    return os.path.join(src, f"{fid}_{seed}.png") if seed else None


REUSE = not os.path.isdir(src)
PX, PY, PW, PH = (W - 236) // 2, 116, 236, 282   # poster() 의 사진 자리


def make(person, seed, fname):
    path = os.path.join(out, fname)
    if not REUSE:
        poster(person, photo(person[0]), seed).save(path)
        return 1
    only = [x for x in os.environ.get("POSTERS", "").split(",") if x]   # 예: POSTERS=missing_1.png 이면 그 전단만 다시 그린다
    if (fname not in only) if only else (STORE not in person[4]):
        return 0
    old = Image.open(path).convert("RGB")
    im = poster(person, None, seed)
    im.paste(old.crop((PX, PY, PX + PW, PY + PH)), (PX, PY))   # 이미 흐리게 한 사진이라 다 그린 뒤에 붙인다
    im.save(path)
    return 1


n = sum(make(p, 100 + i, f"missing_{i}.png") for i, p in enumerate(PEOPLE))
n += make(SENIOR, 200, "missing_senior.png")
n += sum(make(p, 300 + d, f"missing_yoon_{d}.png") for d, p in YOON)
n += sum(make(p, 400 + d, f"missing_me_{d}.png") for d, p in ME)
print("posters", n, "->", out)


# 버스 정류장 표지판 (Editor/StoreBusStop.cs 가 쓴다): 파란 판, 버스 그림, 정류장 이름, 노선 번호
def bus_sign():
    w, h = 384, 512
    im = Image.new("RGB", (w, h), (24, 78, 160))
    d = ImageDraw.Draw(im)
    d.rounded_rectangle((10, 10, w - 11, h - 11), 26, outline=(235, 240, 248), width=6)
    cx, cy = w // 2, 120
    d.ellipse((cx - 78, cy - 78, cx + 78, cy + 78), fill=(245, 247, 250))
    # 버스 옆모습
    d.rounded_rectangle((cx - 52, cy - 34, cx + 52, cy + 26), 10, fill=(24, 78, 160))
    for k in range(4):
        d.rectangle((cx - 44 + k * 23, cy - 26, cx - 28 + k * 23, cy - 6), fill=(245, 247, 250))
    for x in (cx - 30, cx + 30):
        d.ellipse((x - 11, cy + 16, x + 11, cy + 38), fill=(24, 24, 28))
    name = "새벽시장 입구"
    f = F(50, True)
    d.text(((w - d.textlength(name, font=f)) / 2, 218), name, font=f, fill=(255, 255, 255))
    sub = "정류장 14-221"
    d.text(((w - d.textlength(sub, font=F(22))) / 2, 284), sub, font=F(22), fill=(200, 215, 238))
    d.rectangle((26, 330, w - 27, 470), fill=(245, 247, 250))
    for k, (no, col) in enumerate((("7412", (60, 160, 70)), ("1155", (60, 160, 70)), ("N62", (40, 50, 120)))):
        y = 340 + k * 43
        d.rounded_rectangle((44, y + 4, 104, y + 36), 6, fill=col)
        d.text((122, y), no, font=F(32, True), fill=(30, 30, 34))
    path = os.path.join(game, "Assets", "Art", "Textures", "Sign", "BusStop_Sign.png")
    im.save(path)
    print("sign ->", path)


if not REUSE:
    bus_sign()
