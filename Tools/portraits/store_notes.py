# 매장에 붙여 둔 종이 (Assets/Art/Textures/store_notes.png, 2048×1536, 4열 4행, 한 칸 512×384). StoreDevices.Note 의 cell 번호 순서.
# 게임 규칙·단서와 헷갈리는 말은 쓰지 않는다 (모두 흔한 안내문). 5번 칸은 영수증(포스기가 잘라 쓴다).
# 사용: python store_notes.py <출력 png> [칸 번호 ...]   칸 번호를 주면 있는 그림에서 그 칸만 다시 그린다 (낡은 무늬 씨앗은 그대로)
# 매장 이름은 Tools/store/brand.py (12-13 개편). 윈도 글꼴이 없으면 저장소의 Noto Sans KR 을 쓴다.
import os, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter
from scipy.ndimage import gaussian_filter

S = 2; CW, CH = 512, 384; rng = np.random.default_rng(8)
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "store"))
import brand
F = lambda n, s: brand.font(s * S, n == B); B, R = "malgunbd.ttf", "malgun.ttf"
ONLY = {int(a) for a in sys.argv[2:]} or None
out = Image.open(sys.argv[1]).convert("RGB") if ONLY else Image.new("RGB", (CW * 4, CH * 4))


def cell(i, bg, lines, frame=None, tape=True, age=1.0):
    im = Image.new("RGB", (CW * S, CH * S), bg); d = ImageDraw.Draw(im)
    if frame: d.rectangle([14 * S, 14 * S, (CW - 14) * S, (CH - 14) * S], outline=frame, width=5 * S)
    for y, s, f, sz, c in lines: d.text((CW * S / 2, y * S), s, font=F(f, sz), fill=c, anchor="mm")
    a = np.asarray(im.resize((CW, CH), Image.LANCZOS)).astype(float)
    # 낡음: 누런 얼룩, 손때, 접힌 자국
    n = gaussian_filter(rng.normal(size=(CH, CW)), 42); n = (n - n.min()) / (np.ptp(n) + 1e-9); yy, xx = np.mgrid[0:CH, 0:CW]; edge = np.minimum(np.minimum(xx, CW - xx) / 90, np.minimum(yy, CH - yy) / 90).clip(0, 1); t = (n * .55 + (1 - edge) * .55).clip(0, 1)[..., None] * age; a = a * (1 - t * np.array([.05, .10, .22]))
    for _ in range(2):
        k = rng.integers(60, CW - 60); line = np.exp(-((xx - k - (yy - CH / 2) * rng.normal(0, .06)) / 1.6) ** 2); a -= (line * 9 * age)[..., None]
    if tape:
        for cx in (70, CW - 70): m = (np.abs(xx - cx + (yy - 14) * .1) < 44) & (yy < 30); a[m] = a[m] * .80 + np.array([214, 206, 168]) * .20
    if ONLY is None or i in ONLY: out.paste(Image.fromarray(a.clip(0, 255).astype(np.uint8)), (i % 4 * CW, i // 4 * CH))


K = (38, 40, 46); RED = (178, 34, 30); BLUE = (28, 60, 140); W = (244, 242, 234); Y = (248, 226, 120); P = (246, 190, 196); G = (188, 224, 178)
cell(0, Y, [(120, "거스름돈", B, 70, K), (215, "다시 확인!!", B, 62, RED), (305, "- 점장", R, 40, K)], tape=False)
cell(1, W, [(90, "영수증 필요하시면", B, 46, K), (170, "말씀해 주세요", B, 46, K), (275, "감사합니다", R, 42, BLUE)], (120, 124, 130))
cell(2, W, [(80, "카드·간편결제", B, 58, BLUE), (170, "가능합니다", B, 58, BLUE), (280, "봉투 100원", B, 52, K)], BLUE)
cell(3, P, [(110, "CCTV 녹화중", B, 62, RED), (210, "24시간", B, 66, K), (300, "점주 백", R, 38, K)], tape=False)
cell(4, W, [(192, " ", R, 30, K)], tape=False)
# 5: 영수증 (세로로 긴 글줄)
cell(5, (250, 250, 247), [(34, brand.FULL, B, 34, K), (66, "2026-12-02  02:41", R, 24, K), (92, "--------------------------------", R, 24, K), (124, "캔커피            1     1,500", R, 25, K), (156, "삼각김밥          2     2,400", R, 25, K), (188, "--------------------------------", R, 24, K), (222, "합계                     3,900", B, 28, K), (258, "카드승인        감사합니다", R, 24, K), (300, "||||| || ||| |||| || |||||", B, 40, K)], tape=False, age=.3)
cell(6, W, [(120, "일반 쓰레기", B, 70, K), (240, "컵라면 국물 X", B, 52, RED)], K)
cell(7, W, [(90, "뜨거운 물 주의", B, 60, RED), (190, "사용 후", R, 48, K), (270, "자리를 정리해 주세요", R, 44, K)], RED)
cell(8, (36, 84, 160), [(192, "당기세요", B, 112, (250, 250, 250))], tape=False, age=.6)
cell(9, (250, 240, 200), [(100, "1 + 1", B, 120, RED), (230, "오늘의 행사", B, 60, K), (310, "~12/31", R, 40, K)])
cell(10, W, [(90, "문을 꼭", B, 70, K), (190, "닫아 주세요", B, 70, K), (300, "냉기가 빠져나가요", R, 40, BLUE)], BLUE)
cell(11, G, [(110, "얼음컵 · 커피", B, 64, K), (220, "1,500원", B, 84, RED)])
cell(12, W, [(50, "12월 근무표", B, 48, K)] + [(105 + k * 44, t, R, 32, K) for k, t in enumerate(["월  오전 김  오후 이  야간 -", "화  오전 김  오후 박  야간 -", "수  오전 이  오후 박  야간 -", "목  오전 김  오후 이  야간 -", "금  오전 박  오후 이  야간 -", "※ 교대 10분 전 도착"])], (90, 92, 98))
cell(13, Y, [(70, "마감 체크", B, 54, K), (140, "□ 냉장고 온도", R, 42, K), (200, "□ 유통기한", R, 42, K), (260, "□ 쓰레기 / 청소", R, 42, K), (325, "□ 시재 맞추기", R, 42, K)], tape=False)
cell(14, W, [(90, "청소년에게", B, 56, K), (170, "술 · 담배를", B, 64, RED), (250, "판매하지 않습니다", B, 56, K)], RED)
cell(15, G, [(130, "재활용", B, 90, K), (250, "캔 · 페트 · 병", B, 56, K)], K)
out.save(sys.argv[1], optimize=True)
print("ok")
