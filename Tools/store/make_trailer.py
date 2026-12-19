# 상점 영상 (Steam 미리보기, 12-09 · 12-19 현재 버전으로 다시): 봇 녹화(-botrec)를 잘라 이어 붙이고 자막·끝 화면·소리를 얹어 mp4 로.
#
# 쓰는 법: python Tools/store/make_trailer.py ko|en [--shots D:/sdgen/shots] [--work D:/sdgen/trailer] [--no-encode]
#   1) 봇 녹화 (STORE_PAGE.md 10절 '다시 만들기'): D:/sdgen/shots/rec_*/rec/ 에 프레임 JPG(c=카메라만, u=화면 그대로),
#      index.txt(F 프레임 / M <프레임> <봇이 찍은 이름> / A 소리 길이), audio.raw(float32 48kHz 2채널)
#   2) 이 스크립트: EDL 차례대로 프레임을 만들어 <work>/<lang>/f000000.jpg + audio.raw
#   3) Unity 인코더(D:/sdgen/encproj, Assets/Editor/TrailerEncode.cs) 가 H.264 + AAC mp4 로 → Docs/store/trailer/trailer_<lang>.mp4
# 파이썬은 D:/sdgen/.venv/Scripts/python.exe -I -X utf8 (Pillow·numpy)
import argparse
import os
import shutil
import subprocess
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
FONTS = os.path.join(ROOT, "Assets", "Resources", "Fonts")
SERIF = os.path.join(FONTS, "NotoSerifKR.ttf")
SANS_B = os.path.join(FONTS, "NotoSansKR-Bold.ttf")
LOGO = os.path.join(ROOT, "Docs", "store", "capsule", "library_logo_{lang}.png")
OUT = os.path.join(ROOT, "Docs", "store", "trailer")
UNITY = r"C:\Program Files\Unity\Hub\Editor\6000.6.5f1\Editor\Unity.exe"
ENCPROJ = "D:/sdgen/encproj"

W, H, FPS, RATE, CH = 1920, 1080, 30, 48000, 2
SPF = RATE // FPS   # 한 프레임의 소리 (1600)

# 자막 (언어마다). 화면 아래 가운데, 천천히 나타났다 사라진다.
CAPTIONS = {
    "night":  {"ko": "새벽 3시, 편의점 야간 근무.", "en": "3 AM. The night shift."},
    "human":  {"ko": "손님이 모두 사람인 것은 아니다.", "en": "Not every customer is human."},
    "judge":  {"ko": "단서를 보고, 판단하라.", "en": "Read the signs. Make the call."},
    "rules":  {"ko": "수칙을 지켜라.", "en": "Follow the rules."},
    "patrol": {"ko": "매장을 돌며, 달라진 것을 찾아라.", "en": "Patrol the store. Find what's wrong."},
    "creep":  {"ko": "눈을 떼면, 그것이 다가온다.", "en": "Look away, and it comes closer."},
    "mimic":  {"ko": "그리고 무언가가, 나를 흉내 낸다.", "en": "And something is learning to be you."},
}
END = {
    "tag":  {"ko": "일곱 번의 밤. 살아서 퇴근하라.", "en": "Seven nights. Clock out alive."},
    "wish": {"ko": "Steam 에서 찜하기", "en": "Wishlist on Steam"},
}

# EDL: 한 줄 = 녹화 폴더({lang} 은 언어), 프레임 종류(c/u), 시작, 끝, 옵션.
#   시작·끝 = (봇이 찍은 이름[#몇 번째|$ 마지막], 그 자리에서 몇 초)
#   zoom=(처음 배율, 끝 배율, 가운데 x, 가운데 y)  fin/fout=검은 화면에서/으로 프레임 수  cap=(자막, 클립 안 시작 초, 끝 초)
#   gain=소리 배수  still=한 프레임을 몇 초 멈춘 채  black_after=끝에 검은 화면 초(hit=False 면 '쿵' 없이)
#   표시 이름 끝 * = 그 이름으로 시작하는 표시 모두 (프레임 차례)
EDL = [
    # 0~6초: 길 건너에서 본 매장. 불이 꺼졌다 켜지면 유리 안에 누가 서 있다 (소리 없이도 읽히게 제목 없이 시작)
    dict(src="r19_fear", kind="c", a=("fear_store_lit", -0.45), b=("fear_store_back", 0.0), zoom=(1.0, 1.10, 0.5, 0.52), fin=18, cap=("night", 2.6, 6.0)),
    # 1일차 그림자 없는 여자가 걸어 들어온다 (계산대, 글 없이)
    dict(src="r19_counter_{lang}", kind="c", a=("rc_arrived", -5.6), b=("rc_arrived", -0.2), zoom=(1.0, 1.06, 0.5, 0.45), cap=("human", 0.8, 5.2)),
    # 계산대 화면: 관찰·대화·계산/거절/비상벨
    dict(src="r19_counter_{lang}", kind="u", a=("rc_talk", -0.9), b=("rc_talk", 1.4), cap=("judge", 0.25, 2.3), capbox=True),
    # 비상벨 → 정체 드러내기(crack): 고개가 뚜둑 꺾이고, 암전 속 흰 눈, 계산대에 걸쳐 얼굴 → 검은 화면 (비명은 게임 소리에 있다)
    #   rc_choose 바로 뒤 카메라가 손님 쪽으로 홱 도는 2프레임은 빼고 시작
    dict(src="r19_counter_{lang}", kind="c", a=("rc_choose", 0.13), b=("rc_reveal03", -0.13), black_after=0.5, hit=False),
    # 수칙 노트 (4일차까지 쌓인 수칙 쪽). 봇이 0.2초만 띄워서 한 장면을 멈춘 채(still 초) 왼쪽 위 '비상벨 — 그림자'로 천천히 당긴다
    dict(src="r19_ui_{lang}", kind="u", a=("ui_notes_d4", -0.07), still=2.6, zoom=(1.0, 1.22, 0.32, 0.3), cap=("rules", 0.25, 2.6), capbox=True),
    # 순찰: 통로 끝에 선 사람 → 바깥, 손전등에 비친 쓰러진 사람 (12-19 녹화는 쏟아지는 물건이 화면 밖이라 뺐다)
    dict(src="r19_fear", kind="c", a=("fear_flicker_before", -0.45), b=("fear_flicker_before", 0.1), zoom=(1.0, 1.04, 0.5, 0.5), cap=("patrol", 0.2, 2.5)),
    dict(src="r19_fear", kind="c", a=("fear_lying_far", 0.07), b=("fear_lying_rise", 0.07), zoom=(1.0, 1.12, 0.45, 0.5)),
    # 다가오는 것 (12-15): 돌아보면 먼 통로에 검은 사람 → 잡무(내 손) → 돌아보니 바로 앞 얼굴과 손 → 검은 화면
    #   봇 표시 이름에 거리(d056)·차례(catch02)가 붙어 녹화마다 다를 수 있어 앞부분(*)으로 찾는다
    dict(src="r19_jump_{lang}", kind="c", a=("creeper_d2_look00*", -1.63), b=("creeper_d2_look00*", 0.0), zoom=(1.0, 1.15, 0.56, 0.5), cap=("creep", 0.4, 3.6)),
    dict(src="r19_jump_{lang}", kind="c", a=("creeper_d2_look00*", 0.9), b=("creeper_d2_look00*", 3.0)),
    dict(src="r19_jump_{lang}", kind="c", a=("creeper_d2_catch*", -0.03), b=("creeper_d2_catch*$", 0.03), black_after=0.4),
    # 나를 흉내 내는 것: 계산대의 나 → 유리를 덮은 내 얼굴 전단 → 유리에 손가락 글씨
    #   계산대의 나: 출입문 쪽에서 본 계산대. 불이 꺼졌다 켜지는 한순간 초록 조끼의 내가 서 있다 (멀어서 크게 당긴다)
    dict(src="r19_sp_{lang}", kind="c", a=("D4_counter_me_flicker", -0.35), b=("D4_counter_me_flicker$", -1.2), zoom=(1.7, 1.85, 0.5, 0.45), cap=("mimic", 0.3, 7.8)),
    #   워크인에서 돌아오니 매장 유리를 덮은 내 얼굴 실종 전단 (멀리 → 가까이)
    dict(src="r19_walkin_{lang}", kind="c", a=("D6_posters_door", 0.17), b=("D6_posters_close", 0.45), zoom=(1.0, 1.05, 0.5, 0.45)),
    #   김 서린 유리에 손가락 글씨 ('왜 나갔어' 아래에 '들어와'), 끼익 소리 → 안에서 쾅, 쾅
    dict(src="r19_sp_{lang}", kind="c", a=("D4_out_glass_writing_L2_live#5", -0.2), b=("D4_out_glass_writing_L2_live#14", 0.25), zoom=(1.9, 2.1, 0.47, 0.45)),
    # 끝으로 갈수록 빠르게: 굳은 몸(12-16) — 몸이 저절로 돌아가고, 다시 앞을 보면 흰 눈의 검은 사람 → 고개가 떨어졌다 얼굴이 바로 앞
    #   시간은 freeze_behind 를 건 때(t0000)부터. 몸이 돌아가는 시간이 녹화마다 달라(돌 각도) 언어마다 따로:
    #   로그의 freeze_return 초 + 0.6 ~ + 4.4 (ko 12.5초, en 11.2초)
    dict(src="r19_jump_{lang}", kind="c", a={"ko": ("freeze_behind_2_t0000", 13.1), "en": ("freeze_behind_2_t0000", 11.8)},
         b={"ko": ("freeze_behind_2_t0000", 16.9), "en": ("freeze_behind_2_t0000", 15.6)}),
    # 가장 큰 놀람: 길 건너 사람이 달려와 바로 앞에서 → 검은 화면
    dict(src="r19_fear", kind="c", a=("fear_runner_run", -0.6), b=("runner_catch_black", -0.05), gain=1.0, black_after=0.7),
]

ENDCARD_SEC = 5.0


def parse_index(rec):
    marks, have, cuts = {}, set(), []
    first_spf, counts = None, {}
    for line in open(os.path.join(rec, "index.txt"), encoding="utf8"):
        p = line.split()
        if not p:
            continue
        if p[0] == "M":
            marks.setdefault(p[2], []).append(int(p[1]))
        elif p[0] == "F":
            have.add(int(p[1]))
        elif p[0] == "S":
            cuts.append(int(p[1]))
        elif p[0] == "A":
            if p[1].startswith("samplesPerFrame="):
                first_spf = int(p[1].split("=")[1])
            else:
                counts[int(p[1])] = int(p[2].split("=")[1])
    return marks, have, first_spf, counts, cuts


class Rec:
    cache = {}

    @classmethod
    def get(cls, path):
        if path not in cls.cache:
            cls.cache[path] = Rec(path)
        return cls.cache[path]

    def __init__(self, folder):
        self.dir = os.path.join(folder, "rec")
        self.marks, self.have, spf0, counts, self.cuts = parse_index(self.dir)
        last = max(self.have) if self.have else 0
        # 프레임 k(1부터)의 소리 시작 자리: 첫 프레임은 spf0, 나머지는 A 줄에 적힌 길이 (없으면 spf0)
        n = np.zeros(last + 2, dtype=np.int64)
        for k in range(1, last + 1):
            n[k] = spf0 if k == 1 else counts.get(k, spf0)
        self.off = np.concatenate([[0], np.cumsum(n[1:])])   # off[k-1] = 프레임 k 의 시작
        self.audio = np.fromfile(os.path.join(self.dir, "audio.raw"), dtype=np.float32).reshape(-1, CH)

    def frame_of(self, ref):
        name, sec = ref
        k = 0
        if name.endswith("$"):
            name, k = name[:-1], -1
        elif "#" in name:
            name, kk = name.split("#")
            k = int(kk)
        if name.endswith("*"):   # 앞부분이 같은 표시 모두 (봇이 이름에 거리·차례를 붙여 녹화마다 이름이 조금 다를 때)
            frames = sorted(f for m, fs in self.marks.items() if m.startswith(name[:-1]) for f in fs)
        else:
            frames = self.marks.get(name)
        if not frames:
            raise SystemExit("%s: 표시 '%s' 없음 (있는 것: %s)" % (self.dir, name, ", ".join(sorted(self.marks))[:600]))
        return frames[k] + int(round(sec * FPS))

    def samples(self, f0, n):
        s = self.off[f0 - 1]
        a = self.audio[s:s + n * SPF]
        if len(a) < n * SPF:
            a = np.concatenate([a, np.zeros((n * SPF - len(a), CH), np.float32)])
        return a.copy()


_font_cache = {}


def font(path, size):
    k = (path, size)
    if k not in _font_cache:
        _font_cache[k] = ImageFont.truetype(path, size)
    return _font_cache[k]


def text_layer(text, size, path, spacing=0.0, glow=True):
    """글자 한 줄을 RGBA 그림으로 (그림자처럼 번진 검은 테두리를 깔아 밝은 화면에서도 읽히게)."""
    f = font(path, size)
    widths = [f.getlength(ch) for ch in text]
    total = int(sum(widths) + spacing * size * (len(text) - 1)) + 4
    asc, desc = f.getmetrics()
    pad = int(size * 0.8)
    im = Image.new("RGBA", (total + pad * 2, asc + desc + pad * 2), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    x = pad
    for ch, w in zip(text, widths):
        d.text((x, pad), ch, font=f, fill=(236, 240, 236, 255))
        x += w + spacing * size
    if glow:
        a = im.split()[3]
        sh = a.filter(ImageFilter.GaussianBlur(size * 0.22)).point(lambda v: min(255, int(v * 1.6)))
        back = Image.new("RGBA", im.size, (0, 0, 0, 0))
        back.putalpha(sh)
        im = Image.alpha_composite(back, im)
    return im


def caption_layer(key, lang, box=False):
    t = CAPTIONS[key][lang]
    im = text_layer(t, 46 if lang == "ko" else 48, SERIF, spacing=0.06 if lang == "ko" else 0.04)
    if box:   # 밝은 종이·대화창 위: 반투명 검은 띠를 깐다
        size = 46
        back = Image.new("RGBA", im.size, (0, 0, 0, 0))
        ImageDraw.Draw(back).rounded_rectangle((int(size * 0.35), int(size * 0.55), im.size[0] - int(size * 0.35), im.size[1] - int(size * 0.45)), radius=int(size * 0.3), fill=(8, 10, 12, 175))
        im = Image.alpha_composite(back.filter(ImageFilter.GaussianBlur(3)), im)
    return im


def paste_alpha(base, layer, xy, alpha):
    if alpha <= 0:
        return base
    l = layer
    if alpha < 1:
        l = layer.copy()
        l.putalpha(l.split()[3].point(lambda v: int(v * alpha)))
    base.paste(l, xy, l)
    return base


def zoomed(im, z, cx, cy):
    if abs(z - 1.0) < 1e-4:
        return im if im.size == (W, H) else im.resize((W, H), Image.LANCZOS)
    sw, sh = im.size
    w, h = sw / z, sh / z
    x0 = min(max(0.0, cx * sw - w / 2), sw - w)
    y0 = min(max(0.0, cy * sh - h / 2), sh - h)
    return im.resize((W, H), Image.LANCZOS, box=(x0, y0, x0 + w, y0 + h))


def smooth(t):
    t = min(max(t, 0.0), 1.0)
    return t * t * (3 - 2 * t)


def fade_audio(a, fin, fout):
    n = len(a)
    if fin > 0:
        k = min(n, fin)
        a[:k] *= np.linspace(0, 1, k, dtype=np.float32)[:, None]
    if fout > 0:
        k = min(n, fout)
        a[n - k:] *= np.linspace(1, 0, k, dtype=np.float32)[:, None]
    return a


def drone(n, seed=7):
    """낮게 깔리는 소리 (55Hz 와 82Hz, 천천히 흔들림 + 걸러 낸 잡음). 게임 소리 밑에 아주 작게."""
    t = np.arange(n) / RATE
    rng = np.random.default_rng(seed)
    lfo = 0.6 + 0.4 * np.sin(2 * np.pi * 0.11 * t)
    s = 0.55 * np.sin(2 * np.pi * 55 * t) + 0.35 * np.sin(2 * np.pi * 82.4 * t + 0.7) + 0.12 * np.sin(2 * np.pi * 110.3 * t)
    noise = rng.standard_normal(n).astype(np.float64)
    k = 600
    noise = np.convolve(noise, np.ones(k) / k, mode="same") * 6
    m = (s * lfo + noise * 0.5) * 0.02
    return np.stack([m, m], 1).astype(np.float32)


def hit(sec=2.4):
    """검은 화면·끝 화면의 낮은 '쿵' (80Hz→32Hz 로 내려가며 사라진다)."""
    n = int(sec * RATE)
    t = np.arange(n) / RATE
    f = 32 + 48 * np.exp(-t * 3.0)
    ph = 2 * np.pi * np.cumsum(f) / RATE
    env = np.exp(-t * 2.2) * (1 - np.exp(-t * 400))
    rng = np.random.default_rng(3)
    nz = np.convolve(rng.standard_normal(n), np.ones(40) / 40, mode="same") * np.exp(-t * 14) * 0.5
    s = (np.sin(ph) * env + nz) * 0.55
    return np.stack([s, s], 1).astype(np.float32)


def endcard_frames(lang, n):
    logo = Image.open(LOGO.format(lang=lang)).convert("RGBA")
    lw = 860
    logo = logo.resize((lw, int(logo.size[1] * lw / logo.size[0])), Image.LANCZOS)
    tag = text_layer(END["tag"][lang], 40 if lang == "ko" else 42, SERIF, spacing=0.05)
    wish = text_layer(END["wish"][lang], 34 if lang == "ko" else 36, SANS_B, spacing=0.08 if lang == "en" else 0.04)
    ly = 150
    for i in range(n):
        t = i / FPS
        im = Image.new("RGB", (W, H), (0, 0, 0))
        a_logo = smooth(t / 1.2)
        a_tag = smooth((t - 1.0) / 0.8)
        a_wish = smooth((t - 1.8) / 0.8)
        fade_out = smooth((n / FPS - t) / 0.5)
        paste_alpha(im, logo, ((W - logo.size[0]) // 2, ly), a_logo * fade_out)
        y = ly + logo.size[1] + 20
        paste_alpha(im, tag, ((W - tag.size[0]) // 2, y), a_tag * fade_out)
        paste_alpha(im, wish, ((W - wish.size[0]) // 2, y + tag.size[1] - 6), a_wish * fade_out)
        yield im


def build(lang, shots, work):
    out = os.path.join(work, lang)
    if os.path.isdir(out):
        shutil.rmtree(out)
    os.makedirs(out)
    idx = 0
    audio = []
    hits = []   # (출력 프레임, 소리)
    caps = {}

    def emit(im):
        nonlocal idx
        im.save(os.path.join(out, "f%06d.jpg" % idx), quality=95, subsampling=0)
        idx += 1

    for ci, c in enumerate(EDL):
        rec = Rec.get(os.path.join(shots, c["src"].format(lang=lang)))
        ca, cb = [c[k][lang] if isinstance(c.get(k), dict) else c.get(k) for k in ("a", "b")]   # 언어마다 다른 구간 {"ko": …, "en": …}
        f0 = rec.frame_of(ca)
        still = c.get("still")
        if still:   # 한 장면을 멈춘 채 (소리는 그 뒤로 이어서)
            if f0 not in rec.have:
                f0 = min(rec.have, key=lambda k: abs(k - f0))
            n = int(round(still * FPS))
            f1 = f0 + n - 1
        else:
            f1 = rec.frame_of(cb)
            missing = [k for k in range(f0, f1 + 1) if k not in rec.have]
            if missing:
                raise SystemExit("클립 %d (%s %s~%s): 프레임 %d개 없음 (처음 %d)" % (ci, c["src"], ca, cb, len(missing), missing[0]))
            n = f1 - f0 + 1
            # 봇이 카메라를 옮긴 자리(S k: k+1 프레임부터 새 장면)가 클립 안에 있으면 알린다 (일부러 이어 붙인 컷이 아니면 a·b 를 고친다)
            inside = [k for k in rec.cuts if f0 <= k < f1]
            if inside:
                print("  ! 클립 %d 안에 장면 끊김 %s" % (ci, inside))
        z0, z1, cx, cy = c.get("zoom", (1.0, 1.0, 0.5, 0.5))
        fin, fout = c.get("fin", 0), c.get("fout", 0)
        cap = c.get("cap")
        layer = None
        if cap:
            ck = (cap[0], bool(c.get("capbox")))
            if ck not in caps:
                caps[ck] = caption_layer(cap[0], lang, ck[1])
            layer = caps[ck]
        start_idx = idx
        for i in range(n):
            im = Image.open(os.path.join(rec.dir, "%s%06d.jpg" % (c["kind"], f0 if still else f0 + i))).convert("RGB")
            u = i / max(1, n - 1)
            im = zoomed(im, z0 + (z1 - z0) * smooth(u), cx, cy)
            k = 1.0
            if fin and i < fin:
                k = smooth(i / fin)
            if fout and i >= n - fout:
                k = min(k, smooth((n - 1 - i) / fout))
            if k < 1.0:
                im = Image.fromarray((np.asarray(im, np.float32) * k).astype(np.uint8))
            if layer is not None:
                t = i / FPS
                a = smooth((t - cap[1]) / 0.45) * smooth((cap[2] - t) / 0.45)
                paste_alpha(im, layer, ((W - layer.size[0]) // 2, H - 150 - layer.size[1] // 2), a)
            emit(im)
        a = rec.samples(f0, n) * c.get("gain", 1.0)
        a = fade_audio(a, max(240, fin * SPF), max(240, fout * SPF))
        audio.append(a)
        print("클립 %2d %-18s %s %6d~%6d  %4.1f초  → 출력 %d~%d" % (ci, c["src"].format(lang=lang), c["kind"], f0, f1, n / FPS, start_idx, idx - 1))
        # 자막이 다음 클립까지 이어지면 (cap 끝 초가 클립보다 길면) 다음 클립들에 나머지를 넘긴다
        if cap and cap[2] > n / FPS:
            rest = (cap[0], cap[1] - n / FPS, cap[2] - n / FPS)
            for nxt in EDL[ci + 1:]:
                if nxt.get("cap"):
                    break
                nxt["cap"] = rest
                break
        if c.get("black_after"):
            nb = int(c["black_after"] * FPS)
            if c.get("hit", True):   # 게임 소리에 이미 비명·쾅이 있으면 hit=False
                hits.append((idx, hit()))
            for _ in range(nb):
                emit(Image.new("RGB", (W, H), (0, 0, 0)))
            audio.append(np.zeros((nb * SPF, CH), np.float32))

    # 끝 화면
    ne = int(ENDCARD_SEC * FPS)
    hits.append((idx + 2, hit(3.2) * 0.8))
    for im in endcard_frames(lang, ne):
        emit(im)
    audio.append(np.zeros((ne * SPF, CH), np.float32))

    mix = np.concatenate(audio)
    assert len(mix) == idx * SPF, (len(mix), idx * SPF)
    bed = drone(len(mix))
    bed = fade_audio(bed, RATE * 2, RATE * 2)
    mix = mix + bed
    for at, h in hits:
        s = at * SPF
        e = min(len(mix), s + len(h))
        mix[s:e] += h[:e - s]
    # 평균을 -18dBFS 로 올리고, 0.6 을 넘는 꼭대기는 부드럽게 눌러(tanh) -1dBFS 아래로
    peak = float(np.max(np.abs(mix))) or 1.0
    rms = float(np.sqrt(np.mean(mix ** 2)))
    g = 10 ** (-18 / 20) / max(rms, 1e-6)
    x = mix.astype(np.float64) * g
    t = 0.6
    ax = np.abs(x)
    over = ax > t
    x[over] = np.sign(x[over]) * (t + (1 - t) * np.tanh((ax[over] - t) / (1 - t)))
    x *= 0.89 / max(float(np.max(np.abs(x))), 0.89)
    mix = x.astype(np.float32)
    mix.tofile(os.path.join(out, "audio.raw"))
    print("프레임 %d (%.1f초), 소리 원래 꼭대기 %.2f 평균 %.1fdB → 배율 %.2f, 뒤 평균 %.1fdB" % (idx, idx / FPS, peak, 20 * np.log10(max(rms, 1e-9)), g, 20 * np.log10(float(np.sqrt(np.mean(mix ** 2))))))
    return out, idx


def encode(frames_dir, mp4):
    os.makedirs(os.path.dirname(mp4), exist_ok=True)
    log = os.path.join(ENCPROJ, "enc_%s.log" % os.path.splitext(os.path.basename(mp4))[0])
    for attempt in range(2):   # 12-09: 편집기가 인코딩과 무관한 서비스 스레드(BuildReportRestService)에서 가끔 죽는다 → 한 번 더
        r = subprocess.run([UNITY, "-batchmode", "-nographics", "-projectPath", ENCPROJ, "-executeMethod", "TrailerEncode.Run",
                            "-encin", frames_dir, "-encout", mp4, "-encbitrate", "12000000", "-logFile", log])
        done = [l for l in open(log, encoding="utf8", errors="replace") if "ENCODE-" in l]
        print("인코더 exit %d %s" % (r.returncode, done[-1].strip() if done else "(로그에 결과 없음: %s)" % log))
        if r.returncode == 0:
            return True
    return False


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("lang", choices=["ko", "en"])
    ap.add_argument("--shots", default="D:/sdgen/shots")
    ap.add_argument("--work", default="D:/sdgen/trailer")
    ap.add_argument("--no-encode", action="store_true")
    a = ap.parse_args()
    frames, n = build(a.lang, a.shots, a.work)
    if not a.no_encode:
        if not encode(frames, os.path.join(OUT, "trailer_%s.mp4" % a.lang).replace("\\", "/")):
            sys.exit(1)


if __name__ == "__main__":
    main()
