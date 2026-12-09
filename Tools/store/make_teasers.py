# 데모 끝 화면의 예고 그림 셋 (PLAN_RELEASE 3-4, 12-09).
# 봇이 찍은 글 없는 화면(-botclean, 기본 D:/sdgen/shots)에서 잘라 Assets/Resources/Demo/teaser_1..3.jpg (960x540) 로.
# 쓰는 법: python Tools/store/make_teasers.py [shots 폴더]
# 원본은 7일 투어(STORE_PAGE.md '다시 만들기' 3번의 st_tour). 글이 없는 장면만 골라 언어마다 따로 둘 필요가 없다.
import glob
import os
import sys

from PIL import Image, ImageEnhance

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(ROOT, "Assets", "Resources", "Demo")
W, H = 960, 540

# (번호, 원본, 가운데 (0~1), 자를 너비 (원본 너비에 대한 비), 밝기)
TEASERS = [
    # '4일차부터 · 신고는 기록만 남는다': 바깥 순찰, 골목 쓰레기봉투 사이에 누워 있는 사람
    (1, "st_tour/*_D4_notice_out_lying_figure_clean.jpg", (0.485, 0.50), 0.62, 1.25),
    # '5일차 · 경찰이 찾아온다': 계산대 앞의 경찰
    (2, "st_tour/*_D5_D5_P1_police_clean.jpg", (0.5, 0.47), 0.75, 1.0),
    # '7일차 · 마지막 밤, 마지막 손님': 계산대 앞에 돌아온 점장 (진짜인지는 말하지 않는다)
    (3, "st_tour/*_D7_D7_F2_manager_fake_clean.jpg", (0.5, 0.40), 0.38, 0.8),
]


def crop(im, center, frac):
    w = im.size[0] * frac
    h = w * H / W
    cx, cy = center[0] * im.size[0], center[1] * im.size[1]
    x0 = min(max(0, cx - w / 2), im.size[0] - w)
    y0 = min(max(0, cy - h / 2), im.size[1] - h)
    return im.crop((int(x0), int(y0), int(x0 + w), int(y0 + h)))


def main():
    shots = sys.argv[1] if len(sys.argv) > 1 else "D:/sdgen/shots"
    os.makedirs(OUT, exist_ok=True)
    for n, src, center, frac, bright in TEASERS:
        found = sorted(glob.glob(os.path.join(shots, src)))
        if len(found) != 1:
            raise SystemExit("teaser_%d: %d files for %s" % (n, len(found), src))
        im = crop(Image.open(found[0]).convert("RGB"), center, frac).resize((W, H), Image.LANCZOS)
        if bright != 1.0:
            im = ImageEnhance.Brightness(im).enhance(bright)
        dst = os.path.join(OUT, "teaser_%d.jpg" % n)
        im.save(dst, quality=90, subsampling=0, optimize=True)
        print("teaser_%d <- %s" % (n, os.path.relpath(found[0], shots).replace("\\", "/")))


if __name__ == "__main__":
    main()
