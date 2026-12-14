# 매장 브랜드 (12-13 개편, Docs/PLAN_STORE_REBRAND.md): 이름·색·글꼴·로고를 한 곳에서 정한다.
# 간판·구역 간판·포스기 화면·영수증·유리 포스터·명찰·실종 전단 그림 스크립트가 모두 이것을 쓴다.
#
# 이름은 실제 편의점 상표를 쓰지 않는다. CU 의 '두 글자 + U' 와 GS25 의 '글자 + 숫자' 꼴을 섞은 지어낸 이름이다.
#   NU24 (뉴이십사): N = Night(야간), 'nu' = new(뉴), 24 = 24시간. 지점 이름은 버스 정류장 '새벽시장 입구'에서 따왔다.
# 색도 실제 상표 색(CU 보라 #693B97·라임 #A5CF4C, GS25 하늘색)을 그대로 쓰지 않는다:
#   주색은 점원 조끼와 같은 초록, 보조색은 새벽 하늘 남보라. 흰 바탕 + 두 색 띠가 요즘 체인 편의점처럼 보이게 한다.
#
# 이름이나 색을 바꾸려면 여기만 고치고 그림 스크립트를 다시 돌린 뒤 GameController.StoreName·en.json 을 같이 고친다.
import os
from PIL import ImageFont

NAME = "NU24"                       # 로고 (영문 대문자)
LETTERS, NUMBER = "NU", "24"
BRANCH = "새벽시장점"
BRANCH_EN = "Dawn Market"
FULL = NAME + " " + BRANCH          # 영수증·포스기·인게임 StoreName 과 같은 글자
FULL_EN = NAME + " " + BRANCH_EN
SLOGAN = "가까이, 밤새도록"
SLOGAN_EN = "Close by, all night"

GREEN = (0, 150, 92)                # 주색: 점원 조끼 초록
GREEN_DARK = (0, 104, 66)
INDIGO = (62, 54, 156)              # 보조색: 새벽 하늘 남보라
INDIGO_DARK = (40, 34, 112)
MINT = (214, 240, 228)              # 옅은 초록 (구역 간판 아래 띠, 화면 바탕)
WHITE = (255, 255, 255)
PAPER = (247, 248, 246)
INK = (34, 38, 44)
GREY = (120, 126, 134)
LIGHT = (232, 235, 236)
PROMO_RED = (226, 30, 52)           # 1+1 행사 띠 (업계 공통: 빨강·노랑)
PROMO_YELLOW = (255, 212, 0)
PROMO_BLUE = (24, 104, 214)         # 2+1

HERE = os.path.dirname(os.path.abspath(__file__))
GAME = os.path.normpath(os.path.join(HERE, "..", ".."))
_FONTS = os.path.join(GAME, "Assets", "Resources", "Fonts")


def font(size, bold=True):
    # 윈도에서는 맑은 고딕(다른 그림과 같은 글꼴), 없으면 저장소의 Noto Sans KR (OFL)
    names = (["C:/Windows/Fonts/malgunbd.ttf", os.path.join(_FONTS, "NotoSansKR-Bold.ttf")] if bold
             else ["C:/Windows/Fonts/malgun.ttf", os.path.join(_FONTS, "NotoSansKR.ttf")])
    # 기본 배치(BASIC): raqm 으로 배치하면 Noto Sans KR 에서 영문 뒤의 숫자가 빠진다 ('NU24' → 'NU', 12-13 확인)
    for n in names:
        if os.path.exists(n):
            return ImageFont.truetype(n, int(size), layout_engine=ImageFont.Layout.BASIC)
    raise FileNotFoundError("글꼴이 없다: " + ", ".join(names))


def fit(d, s, width, size, bold=True):
    # 폭에 들어가는 가장 큰 글꼴
    while size > 8 and d.textlength(s, font=font(size, bold)) > width:
        size -= 1
    return font(size, bold)


def _logo_metrics(h):
    # h = 대문자 높이(px). 글꼴 크기는 대문자 높이에서 거꾸로 구한다. 획을 덧그려 간판 글자처럼 굵게.
    probe = font(200)
    box = _probe().textbbox((0, 0), "N", font=probe, anchor="ls")
    size = 200 * h / max(1, box[3] - box[1])
    f = font(size)
    stroke = max(1, int(round(h * 0.07)))
    track = -h * 0.02
    widths = [_probe().textlength(c, font=f) + stroke * 2 for c in LETTERS]
    return f, stroke, track, widths


def logo_width(h):
    f, stroke, track, widths = _logo_metrics(h)
    return sum(widths) + track * (len(widths) - 1) + h * 0.14 + h * 1.12


def logo(d, x, cy, h, letters=GREEN, badge=INDIGO, on=WHITE):
    """왼쪽 끝 x, 가운데 높이 cy, 대문자 높이 h 로 로고를 그린다. 그린 폭을 돌려준다.
    굵은 'NU' + 남보라 둥근 사각형 속 '24'."""
    f, stroke, track, widths = _logo_metrics(h)
    at = x
    for c, w in zip(LETTERS, widths):
        d.text((at + stroke, cy + h / 2), c, font=f, fill=letters, anchor="ls", stroke_width=stroke, stroke_fill=letters)
        at += w + track
    bx0 = at - track + h * 0.14
    s = h * 1.12
    d.rounded_rectangle((bx0, cy - s / 2, bx0 + s, cy + s / 2), radius=s * 0.26, fill=badge)
    nf = font(s * 0.62)
    d.text((bx0 + s / 2, cy + s * 0.02), NUMBER, font=nf, fill=on, anchor="mm", stroke_width=max(1, int(s * 0.025)), stroke_fill=on)
    return bx0 + s - x


def logo_centered(d, cx, cy, h, **kw):
    w = logo_width(h)
    return logo(d, cx - w / 2, cy, h, **kw)


_p = None


def _probe():
    global _p
    if _p is None:
        from PIL import Image, ImageDraw
        _p = ImageDraw.Draw(Image.new("RGB", (8, 8)))
    return _p
