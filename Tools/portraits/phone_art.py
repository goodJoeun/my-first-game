# 계산대 전화기의 글자판 (Assets/Art/Textures/phone_labels.png, 512×512). StorePhone.cs 가 칸의 자리를 안다.
#   0~156   액정      168~296 숫자 단추 12개 (85×64, 6칸 두 줄)
#   300~351 기능 단추 4개 (128×51)  362~474 붙여 둔 비상 연락처 종이
# 사용: python phone_art.py <출력 png>
import sys
from PIL import Image, ImageDraw, ImageFont

S = 4
im = Image.new("RGBA", (512 * S, 512 * S), (0, 0, 0, 0)); d = ImageDraw.Draw(im)
F = lambda n, s: ImageFont.truetype("C:/Windows/Fonts/" + n, int(s * S))


def text(x, y, s, f, c): d.text((x * S, y * S), s, font=f, fill=c, anchor="mm")


# 액정: 연녹색 바탕에 짙은 글자
d.rectangle([0, 0, 512 * S, 156 * S], fill=(138, 156, 128, 255)); ink = (26, 34, 26, 255)
text(70, 30, "수신 대기", F("malgun.ttf", 26), ink); text(440, 30, "♪ ▮▮▮", F("seguisym.ttf", 24), ink)
text(256, 92, "내선 01", F("malgunbd.ttf", 60), ink)
d.line([14 * S, 136 * S, 498 * S, 136 * S], fill=ink, width=2 * S)
# 숫자 단추
sub = ["", "ABC", "DEF", "GHI", "JKL", "MNO", "PQRS", "TUV", "WXYZ", "", "OPER", ""]
for i, n in enumerate("123456789*0#"):
    x, y = i % 6 * 85 + 42, 168 + i // 6 * 64 + 32
    text(x, y - (8 if sub[i] else 0), n, F("arialbd.ttf", 40 if n != "*" else 52), (236, 238, 240, 255))
    if sub[i]: text(x, y + 21, sub[i], F("arialbd.ttf", 14), (205, 208, 212, 255))
for i, n in enumerate(["재다이얼", "보류", "스피커", "끊기"]): text(i * 128 + 64, 300 + 25, n, F("malgunbd.ttf", 27), (236, 238, 240, 255))
# 종이: 손으로 적은 연락처
d.rectangle([0, 362 * S, 512 * S, 474 * S], fill=(224, 214, 178, 255)); d.rectangle([0, 362 * S, 512 * S, 472 * S], outline=(188, 176, 138, 255), width=2 * S)
text(256, 392, "점장님 · 본사 · 112", F("malgunbd.ttf", 38), (40, 44, 70, 255)); text(256, 442, "친절하게 받고, 메모 남기기", F("malgun.ttf", 27), (120, 40, 36, 255))
im.resize((512, 512), Image.LANCZOS).save(sys.argv[1])
