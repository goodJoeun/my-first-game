# signs.png (Assets/Art/Products) 의 빈 띠와 담배 갑 그림을 덧그린다. products.py 가 atlas 를 다시 만든 뒤에 돌린다.
#   python signs_extra.py <Assets/Art/Products>
#   1538~1660 담배 갑 16종 (경고 그림 자리·상표 띠) / 1664~1740 담배 진열장 머리 광고판 / 1744~1791 계산대 작은 표지 4칸
import sys, os, numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
from PIL import Image, ImageDraw
from products import font, text

CC = [(200, 30, 40), (225, 90, 30), (235, 160, 20), (150, 60, 120), (60, 110, 70), (30, 110, 190), (20, 140, 110), (90, 60, 40), (60, 140, 210), (190, 140, 30), (30, 120, 70), (70, 130, 60), (70, 170, 210), (210, 80, 40), (60, 64, 72), (18, 120, 120)]
NAMES = ["새벽", "은하", "솔", "한강", "백야", "파랑", "숲", "밤", "하늘", "금빛", "청", "들", "빙", "노을", "먹", "물결"]

if __name__ == "__main__":
    p = os.path.join(sys.argv[1], "signs.png"); sg = Image.open(p).convert("RGB"); d = ImageDraw.Draw(sg); r = np.random.default_rng(7)
    d.rectangle((0, 1536, 1023, 1791), fill=(255, 255, 255))
    for k in range(16):                      # 담배 갑: 위 1/3 은 경고 그림(어두운 사진 자리)과 검은 경고 띠
        x = k * 64; c = CC[(k * 5) % 16]; light = k % 3 == 1; body = tuple(int(v * .25 + 255 * .75) for v in c) if light else c; ink = c if light else (255, 255, 255)
        d.rectangle((x + 2, 1538, x + 61, 1660), fill=body)
        d.rectangle((x + 2, 1538, x + 61, 1576), fill=(26, 24, 24)); d.rectangle((x + 5, 1541, x + 30, 1573), fill=tuple(int(v) for v in r.integers(70, 130, 3))); d.ellipse((x + 10, 1546, x + 25, 1566), fill=tuple(int(v) for v in r.integers(120, 180, 3)))
        for j in range(3): d.line((x + 34, 1547 + j * 9, x + 57, 1547 + j * 9), fill=(235, 235, 230), width=3)
        d.rectangle((x + 2, 1577, x + 61, 1582), fill=(245, 205, 40) if k % 4 == 0 else ink)
        text(d, (x + 32, 1612), NAMES[k], font(22, "x"), ink, body, 0)
        if k % 2: d.ellipse((x + 22, 1632, x + 41, 1651), outline=ink, width=3)
        else: d.rectangle((x + 14, 1638, x + 49, 1643), fill=ink)
    # 진열장 머리 광고판 (1024x76): 지어낸 상표 광고 넷, 가운데 '담배', 판매 금지 문구
    y0 = 1664; d.rectangle((0, y0, 1023, y0 + 76), fill=(18, 26, 44))
    for i, (nm, c) in enumerate([("새벽 SLIM", (60, 140, 210)), ("한강 GOLD", (190, 140, 30)), ("백야 ICE", (70, 170, 210)), ("솔 ORIGINAL", (30, 120, 70))]):
        x = [8, 212, 610, 814][i]; d.rectangle((x, y0 + 6, x + 196, y0 + 70), fill=tuple(int(v * .55) for v in c)); d.rectangle((x, y0 + 6, x + 196, y0 + 14), fill=c); text(d, (x + 98, y0 + 42), nm, font(30, "x"), (255, 255, 255), (0, 0, 0), 0)
    d.rectangle((416, y0 + 6, 602, y0 + 70), fill=(250, 250, 246)); text(d, (509, y0 + 30), "담 배", font(34), (30, 34, 44), (255, 255, 255), 0); text(d, (509, y0 + 58), "19세 미만 판매 금지", font(15, "r"), (190, 30, 40), (255, 255, 255), 0)
    # 계산대 작은 표지 (256x48 네 칸): 라이터 / 모금함 / 봉투 / 교통카드
    y1 = 1744
    for i, (t, bg, fg) in enumerate([("라이터 500원", (250, 214, 40), (200, 20, 30)), ("사랑의 동전 모금함", (200, 30, 40), (255, 255, 255)), ("봉투 20원", (255, 255, 255), (30, 34, 44)), ("교통카드 충전", (24, 120, 90), (255, 255, 255))]):
        d.rectangle((i * 256, y1, i * 256 + 255, y1 + 47), fill=bg); text(d, (i * 256 + 128, y1 + 23), t, font(24), fg, bg, 0)
    sg.save(p); print("signs extra", sg.size)
