# 실종 전단의 영어판 (PLAN_RELEASE 4-4, 12-09). 게임이 영어일 때 Lang.Res 가 <이름>_en 을 쓴다.
# 사진은 한국어 전단(posters.py 결과)에서 그대로 오려 붙인다 (얼굴 사진 폴더가 없어도 된다). 종이·얼룩·접힌 자국은 posters.py 와 같은 씨앗으로 같게.
# 글은 en.json·Docs/lang/GLOSSARY.md 의 이름과 같다 (NU24, Dawn Market, Yoon Seo-yeon, Seo Ha-eun).
# 사용: D:/sdgen/.venv/Scripts/python.exe Tools/story/posters_en.py   (게임 폴더에서)
#   → Assets/Resources/Posters/missing_0_en.png …, missing_senior_en.png, missing_yoon_3_en.png …, missing_me_4_en.png …
import os
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "Resources", "Posters")
W, H = 512, 724
import sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "store"))
import brand
F = lambda size, bold=False: brand.font(size, bold)
PX, PY, PW, PH = (W - 236) // 2, 116, 236, 282          # posters.py 의 사진 자리

# posters.py 의 PEOPLE·SENIOR·YOON·ME 를 옮긴 것: (파일, 씨앗, 이름, 성별·나이, 실종 일시, 장소, 인상착의)
PEOPLE = [
    ("missing_0", 100, "Jung Min-su", "M, 34", "Sep 28, around 2 AM", "Near the bus stop at the Dawn Market entrance", "175 cm, navy suit, black briefcase"),
    ("missing_1", 101, "Lee Su-jin", "F, 27", "Oct 6, around 1 AM", "Near the bus stop at the Dawn Market entrance", "163 cm, long wavy hair, black shoulder bag"),
    ("missing_2", 102, "Oh Jeong-ho", "M, 52", "Oct 13, around 4 AM", "Dawn Market alley", "168 cm, brown quilted vest, gray trousers"),
    ("missing_3", 103, "Kim Yu-na", "F, 19", "Oct 19, around 3 AM", "Crosswalk outside NU24", "158 cm, light-blue hoodie, white sneakers"),
    ("missing_4", 104, "Han Dong-uk", "M, 41", "Oct 26, around 2 AM", "NU24 (during the night shift)", "172 cm, green store vest, white shirt, gray trousers"),
    ("missing_senior", 200, "Seo Ha-eun", "F, 23", "Oct 29, around midnight", "NU24 (never made it home after her shift)", "160 cm, green vest, white shirt, black trousers"),
]
PEOPLE += [("missing_yoon_%d" % d, 300 + d, "Yoon Seo-yeon", "F, 29", "Early hours of Oct %d" % (26 + d), "NU24 (never went back to the hospital after stopping by)", "162 cm, light-blue hospital jacket, hospital ID badge") for d in (3, 4)]
PEOPLE += [("missing_me_%d" % d, 400 + d, None, "M, 24", ("Early hours of Oct %d" % (26 + d)) if d <= 5 else ("Early hours of Nov %d" % (d - 5)), "NU24 (during the night shift)", "176 cm, green store vest, white shirt, navy trousers, name tag") for d in (4, 5, 6, 7)]


def paper(rng):
    p = np.full((H, W), 238, np.float32) + rng.normal(0, 3.5, (H, W))
    yy, xx = np.mgrid[0:H, 0:W]
    p -= 10 * np.exp(-((xx - W * rng.uniform(0.2, 0.8)) ** 2) / 9000) * (yy > H * 0.5)   # 빗물 얼룩
    p -= 7 * (np.abs(yy - H * 0.5) < 1.5)                                                # 접힌 자국
    return Image.fromarray(np.clip(p, 0, 255).astype(np.uint8)).convert("RGB")


def fit(d, text, bold, size, width):
    while size > 10 and d.textlength(text, font=F(size, bold)) > width:
        size -= 1
    return F(size, bold)


def wrap(d, text, font, width):
    lines, cur = [], ""
    for word in text.split(" "):
        test = (cur + " " + word).strip()
        if d.textlength(test, font=font) > width and cur:
            lines.append(cur); cur = word
        else:
            cur = test
    lines.append(cur)
    return lines


def poster(name, seed, person, who, when, where, look):
    rng = np.random.default_rng(seed)
    im = paper(rng)
    d = ImageDraw.Draw(im)
    d.rectangle((14, 14, W - 15, H - 15), outline=(30, 30, 30), width=3)
    f = F(72, True)
    title = "MISSING"
    d.text(((W - d.textlength(title, font=f)) / 2, 22), title, font=f, fill=(185, 22, 20))
    d.rectangle((PX - 2, PY - 2, PX + PW + 1, PY + PH + 1), outline=(20, 20, 20), width=2)
    y = PY + PH + 22
    f1 = F(30, True)
    if person is None:
        # 이름 자리가 빗물에 번져 흘러내렸다 (읽을 수 없다). posters.py 와 같은 방법
        tail = "  (" + who + ")"
        bw, tw2 = d.textlength("Kim Seo-jin", font=f1), d.textlength(tail, font=f1)
        x0 = (W - bw - tw2) / 2
        layer = Image.new("L", (int(bw) + 40, 50), 0)
        ImageDraw.Draw(layer).text((20, 6), "Kim Seo-jin", font=f1, fill=255)
        a = np.asarray(layer, np.float32)
        keep = np.convolve(rng.uniform(0.9, 0.997, a.shape[1]), np.ones(5) / 5, "same")
        for k in range(70):
            a = np.maximum(a, np.vstack([np.zeros((1, a.shape[1]), np.float32), a[:-1]]) * keep)
        a = np.clip(a * 1.5, 0, 255)
        layer = Image.fromarray(a.astype(np.uint8)).filter(ImageFilter.GaussianBlur(3.6))   # 영문은 한글보다 잘 읽혀 더 번지게
        im.paste((22, 22, 28), (int(x0) - 20, y - 6), layer)
        d.text((x0 + bw, y), tail, font=f1, fill=(15, 15, 15))
    else:
        line = person + "  (" + who + ")"
        f1 = fit(d, line, True, 30, W - 60)
        d.text(((W - d.textlength(line, font=f1)) / 2, y), line, font=f1, fill=(15, 15, 15))
    y += 46
    f2 = F(19)
    for k, v in (("Last seen", when), ("Where", where), ("Wearing", look)):
        d.text((40, y), k, font=F(18, True), fill=(40, 40, 40))
        for ln in wrap(d, v, f2, W - 180):
            d.text((138, y - 2), ln, font=f2, fill=(20, 20, 20)); y += 25
        y += 4
    d.line((40, H - 92, W - 40, H - 92), fill=(185, 22, 20), width=3)
    foot = "Seen this person? Call 112 or your local police."
    ff = fit(d, foot, True, 19, W - 70)
    d.text(((W - d.textlength(foot, font=ff)) / 2, H - 78), foot, font=ff, fill=(20, 20, 20))
    fam = "Their family is waiting for them"
    d.text(((W - d.textlength(fam, font=F(17))) / 2, H - 48), fam, font=F(17), fill=(70, 70, 70))
    im = im.filter(ImageFilter.GaussianBlur(0.35))
    # 사진: 한국어 전단에서 (이미 흐리게 한 것이라 그 뒤에 붙인다)
    ko = Image.open(os.path.join(OUT, name + ".png")).convert("RGB")
    im.paste(ko.crop((PX, PY, PX + PW, PY + PH)), (PX, PY))
    path = os.path.join(OUT, name + "_en.png")
    im.save(path)
    return path


if __name__ == "__main__":
    # 인자로 "store" 를 주면 매장 이름이 든 전단만 (12-13 매장 이름을 바꿀 때)
    only_store = sys.argv[1:] == ["store"]
    for p in PEOPLE:
        if not only_store or brand.NAME in p[5]:
            print(poster(*p))
