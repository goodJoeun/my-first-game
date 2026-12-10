# 공포 소리 녹음본 2차 (12-10): 합성음 1차 남은 넷 + 2차 열둘을 BigSoundBank CC0 녹음으로 바꾼다.
# 사용: python sound_build_1210.py            → Assets/Resources/Sounds/<이름>.wav 와 비교 페이지 D:/sdgen/sounds/pick1210/
#       python sound_build_1210.py --dry      → 비교 페이지만 (게임 폴더는 그대로)
#
# 원본: D:/sdgen/sounds/dl1210/<번호>.ogg (bigsoundbank.com/UPLOAD/ogg/<번호>.ogg, 각 페이지에 "CC0 (public domain)")
# 하는 일 (sound_pick.py 와 같은 손질 + 소리마다 필요한 것):
#   - 구간 자르기, 40Hz 밑 빼기, (천장·벽 너머 소리는) 낮은 통과 필터, 앞뒤 조용한 곳 자르기, 짧은 페이드
#   - 겹치기(유리를 몸으로 치는 소리 = 유리 타격 + 몸이 부딪는 낮은 쿵)
#   - 되풀이 소리(형광등 안정기)는 끝을 앞에 겹쳐 이음매 없이
#   - 크기를 지금 합성본과 같게 (D:/sdgen/sounds/now/index.tsv 의 rms_db, 소리 나는 부분의 평균)
import os, sys, shutil
import numpy as np
from scipy.signal import butter, sosfilt

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from sound_pick import load, trim, fade, match, save, table, active_rms_db, page, R, NOW

SRC = "D:/sdgen/sounds/dl1210/"
OUT = "D:/game/Assets/Resources/Sounds/"
PICK = "D:/sdgen/sounds/pick1210/"

# 이름: (원본, 시작초, 끝초, 손질, 출처 글)
#   손질: lp=낮은 통과(Hz), hp=높은 통과(Hz), fout=끝 페이드(초), loop=되풀이 이음, mix=[(원본, 시작, 끝, 겹칠 때(초), 배율, lp)]
RECIPES = {
    # 1차
    "door_knock":    ("0095", 7.22, 8.55, dict(fout=0.12), "#0095 Door Knock: 세 번 두드림(7.3초쯤)"),
    "door_knock1":   ("0095", 9.48, 10.05, dict(fout=0.1), "#0095 Door Knock: 마지막 한 번(9.6초쯤)"),
    "glass_slam":    ("0198", 6.84, 7.95, dict(fout=0.25, mix=[("2455", 0.12, 0.75, 0.0, 0.8, 260)]),
                      "#0198 Striking at a Glass Door 한 번(6.9초쯤) + #2455 Body fall #4 의 낮은 쿵(260Hz 밑)"),
    "stalker_catch": ("2453", 0.08, 1.30, dict(fout=0.2), "#2453 Body Fall #2: 옷이 쓸리며 몸이 부딪는 소리"),
    # 2차
    "ballast_buzz":  ("0086", 0.20, 2.45, dict(loop=0.25), "#0086 Electric Transformer #2: 지지직거리는 변압기(2.2초, 이음매 없이 되풀이)"),
    "tube_tink":     ("2143", 0.03, 0.45, dict(fout=0.15), "#2143 Flashing light bulb #1: 전구가 켜지는 '틱'"),
    "nail_scratch":  ("2220", 0.15, 1.30, dict(lp=7000, fout=0.08), "#2220 Defrost #2: 긁개로 빠르게 긁기 (7kHz 위를 줄여 골판지 안쪽처럼)"),
    "nail_scrape":   ("2219", 0.30, 1.00, dict(fout=0.1), "#2219 Defrost #1: 유리를 긁개로 한 번 길게 긁기"),
    "glass_squeak":  ("0689", 1.66, 2.15, dict(fout=0.06), "#0689 Cleaning glass: 유리에 손이 끼익 미끄러지는 소리 한 번"),
    "bone_crack":    ("1408", 0.20, 0.80, dict(fout=0.1), "#1408 Bones cracking #2: 뚜둑"),
    "shutter_rattle": ("2470", 5.00, 6.45, dict(fout=0.25), "#2470 Manual roller shutter: 철 셔터가 덜컹거리는 1.4초"),
    "ceiling_drag":  ("0773", 0.12, 1.95, dict(lp=700, fout=0.25), "#0773 Metal filing cabinet: 무거운 서랍을 끌고 쿵 (700Hz 위를 빼 위층에서 들리게)"),
    "ceiling_thud":  ("2452", 0.05, 1.30, dict(lp=320, fout=0.2), "#2452 Body Fall #1: 쿵 — 쿵 (320Hz 위를 빼 위층에서 들리게)"),
    "tag_door_thud": ("1501", 0.12, 0.70, dict(lp=900, fout=0.12), "#1501 Door Slamming #4: 문이 쾅 (900Hz 위를 빼 문 너머로)"),
    "phone_buzz":    ("1036", 0.12, 1.32, dict(fout=0.05), "#1036 Mobile vibrator in a pocket: 주머니 속 진동 한 번"),
    "desk_bell":     ("2530", 0.12, 2.30, dict(fout=0.5), "#2530 Counter bell #2: 땡 (2.2초에서 잦아들게)"),
}


def seg(id_, a, b):
    x = load(SRC + id_ + ".ogg")
    return x[int(a * R):int(b * R)]


def filt(x, lp=None, hp=None):
    if hp: x = sosfilt(butter(2, hp, "hp", fs=R, output="sos"), x)
    if lp: x = sosfilt(butter(4, lp, "lp", fs=R, output="sos"), x)
    return x


def loop_join(x, xf):
    """끝 xf 초를 앞 xf 초에 겹쳐(같은 힘 페이드) 되풀이해도 이음매가 안 들리게. 길이는 xf 만큼 준다."""
    n = int(xf * R)
    a = np.sqrt(np.linspace(0, 1, n))
    head = x[:n] * a + x[len(x) - n:] * a[::-1]
    return np.concatenate([head, x[n:len(x) - n]])


def build(name, rec, want):
    id_, a, b, op, _ = rec
    x = filt(seg(id_, a, b), op.get("lp"), op.get("hp") or 40)
    for (mid, ma, mb, at, g, mlp) in op.get("mix", []):
        y = filt(seg(mid, ma, mb), mlp, 40)
        # 두 소리의 가장 큰 곳을 맞춘다 (at 초만큼 뒤로)
        px, py = int(np.argmax(np.abs(x[:int(0.2 * R)]))), int(np.argmax(np.abs(y)))
        off = px - py + int(at * R)
        if off < 0: x = np.concatenate([np.zeros(-off), x]); off = 0
        if off + len(y) > len(x): x = np.concatenate([x, np.zeros(off + len(y) - len(x))])
        y = y / (np.abs(y).max() + 1e-9) * np.abs(x).max() * g
        x[off:off + len(y)] += y
    if op.get("loop"):
        x = loop_join(x, op["loop"])
    else:
        x = fade(trim(x), 0.004, op.get("fout", 0.03))
    return match(x, want)


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    dry = "--dry" in sys.argv
    now = table()
    os.makedirs(PICK, exist_ok=True)
    rows = []
    for name, rec in RECIPES.items():
        want = float(now[name]["rms_db"])
        x = build(name, rec, want)
        save(PICK + name + "_a.wav", x)
        shutil.copy(NOW + name + ".wav", PICK + name + "_now.wav")
        if not dry: save(OUT + name + ".wav", x)
        print("%-15s %.2fs rms %.1f (목표 %.1f) peak %.2f  %s" % (name, len(x) / R, active_rms_db(x), want, np.abs(x).max(), rec[4]))
        rows.append((name, now[name], [("a", {"src": "BigSoundBank " + rec[4], "license": "CC0"}, len(x) / R, active_rms_db(x), np.abs(x).max())]))
    import sound_pick
    sound_pick.PICK = PICK
    sound_pick.write_html(rows)


if __name__ == "__main__":
    main()
