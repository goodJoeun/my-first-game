# 소리 평가 고침 (12-19): 사용자가 소리 들어 보기 페이지(Tools/soundboard)에서 '바꿈'으로 고른 넷을 CC0 녹음으로 바꾼다.
#   parcel_knock(너무 전자음), box_thud(너무 전자음), can_roll, payphone_ring(합성 기계식 벨)
#   + 메모로 '전자음 같음'이라 한 셋: box_knock, box_tick, stay_pour(그냥 물 흐르는 소리만)
# 사용: python sound_build_1219.py   → Assets/Resources/Sounds/<이름>.wav
#
# 원본: D:/sdgen/sounds/dl1219/ (저장소에 없다)
#   fs_<번호>.mp3  = Freesound 미리 듣기 hq.mp3 (cdn.freesound.org/previews/...), 각 페이지 "Creative Commons 0"
#   bsb_<번호>.ogg = BigSoundBank 미리 듣기 OGG (bigsoundbank.com/UPLOAD/ogg/<번호>.ogg), "CC0 (public domain)"
# 손질은 sound_build_1210.py 와 같다: 구간 자르기, 40Hz 밑 빼기, 앞뒤 자르기·페이드, 되풀이 이음, 크기를 지금 소리에 맞추기.
# 크기 기준: 합성음은 Tools/soundboard/synth/index.tsv(SoundDump), payphone_ring 은 지금 녹음본.
import os, sys
import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from sound_pick import load, trim, fade, match, save, active_rms_db, R
from sound_build_1210 import filt, loop_join

SRC = "D:/sdgen/sounds/dl1219/"
OUT = "D:/game/Assets/Resources/Sounds/"
NOW = "D:/game/Tools/soundboard/synth/index.tsv"

# 이름: (원본, 시작초, 끝초, 손질, 출처 글)   손질: lp/hp(Hz), fout=끝 페이드(초), loop=되풀이 이음(초), period=벨 주기 맞춤
RECIPES = {
    "parcel_knock": ("fs_364932.mp3", 1.08, 1.40, dict(fout=0.08),
                     "Freesound #364932 hit-tap-strike-cardboard-box-13-times (newagesoup): 골판지 상자를 손가락으로 한 번 톡"),
    "box_thud":     ("fs_491094.mp3", 6.55, 7.08, dict(fout=0.12),
                     "Freesound #491094 Cardboard Box Table (FlirtFM): 상자를 내려놓는 툭"),
    "can_roll":     ("fs_461692.mp3", 13.0, 15.6, dict(loop=0.25),
                     "Freesound #461692 Rolling Can (leonelmail): 캔이 바닥을 구르는 2.35초, 끝 0.25초를 앞에 겹쳐 되풀이"),
    "payphone_ring": ("bsb_3364.ogg", 0.0, 6.0, dict(period=True),
                      "BigSoundBank #3364 Telephone booth ringtone #1: 실제 공중전화의 기계식 벨 한 번 + 쉼 (5초 고리)"),
    "box_knock":    ("fs_465450.mp3", 6.45, 7.42, dict(lp=2800, fout=0.10),
                     "Freesound #465450 foley_Cardboard Box Hit (ittou): 골판지를 손으로 툭 툭 툭 세 번, 상자 속에서 나는 듯 고음을 깎음"),
    "box_tick":     ("fs_452621.mp3", 17.08, 17.38, dict(fout=0.06),
                     "Freesound #452621 finger tap table counter wood various (kyles): 손끝으로 나무 계산대를 한 번 톡"),
    "stay_pour":    ("fs_634133.mp3", 1.75, 4.35, dict(fin=0.08, fout=0.30, notrim=True),
                     "Freesound #634133 Pouring Boiling Water into Cup (Erbsland-Music): 뜨거운 물이 컵에 졸졸 흐르는 2.6초"),
}


def rms_now(name):
    if name == "payphone_ring":
        return -14.2   # 12-12 합성 녹음본(payphone_ring.py)의 크기. 새 파일로 덮였으니 숫자로 둔다
    for line in open(NOW, encoding="utf-8").read().splitlines()[1:]:
        c = line.split("\t")
        if c[0] == name: return float(c[3])
    raise KeyError(name)


def onsets(x, thr_db=-30):
    F = 64
    fr = np.array([np.sqrt(np.mean(x[i:i + F] ** 2)) for i in range(0, len(x) - F, F)])
    on = fr >= fr.max() * 10 ** (thr_db / 20)
    return [i * F for i in range(1, len(on)) if on[i] and not on[i - 1]]


def build(name, rec):
    src, a, b, op, _ = rec
    x = load(SRC + src)
    if op.get("period"):
        # 울림 두 번의 시작을 찾아 그 사이 한 고리를 그대로 (되풀이하면 다음 울림이 제때 온다)
        seg = x[:int(12 * R)]
        on = onsets(seg)
        p0 = on[0]; p1 = next(o for o in on if o - p0 > 2 * R)
        st = max(0, p0 - int(0.01 * R))
        y = filt(x[st:st + (p1 - p0)], None, 40)
        y = fade(y, 0.003, 0.003)
        print("  payphone 고리 %.3f초 (울림 %.2f초에서 다시)" % ((p1 - p0) / R, p1 / R))
    else:
        y = filt(x[int(a * R):int(b * R)], op.get("lp"), op.get("hp") or 40)
        if op.get("loop"):
            y = loop_join(y, op["loop"])
        else:
            y = fade(y if op.get("notrim") else trim(y), op.get("fin", 0.004), op.get("fout", 0.03))
    want = rms_now(name)
    return match(y, want), want


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    for name, rec in RECIPES.items():
        if len(sys.argv) > 1 and name not in sys.argv[1:]: continue
        x, want = build(name, rec)
        save(OUT + name + ".wav", x)
        print("%-14s %.2fs rms %.1f (목표 %.1f) peak %.2f  %s" % (name, len(x) / R, active_rms_db(x), want, np.abs(x).max(), rec[4]))


if __name__ == "__main__":
    main()
