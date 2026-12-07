# 공포 소리 녹음본 후보 → 들어 보고 고르는 페이지 (PLAN_STEAM 3-4, 12-07)
# 사용: python sound_pick.py [D:/sdgen/sounds/pick/candidates.json]
#
# candidates.json:
#   { "breath": [ { "file": "D:/sdgen/sounds/cand/breath/bsb_2195.flac", "start": 1.2, "end": 4.0,
#                   "src": "BigSoundBank #2195 Man Breathing", "license": "CC0" }, ... ], ... }
#   start·end(초)는 없어도 된다. 앞뒤의 조용한 부분은 저절로 자른다.
#
# 하는 일 (후보마다):
#   - 모노·44.1kHz, 40Hz 밑 웅웅거림 빼기, 앞뒤 조용한 곳 자르기, 짧은 페이드
#   - 크기를 지금 합성본과 같게: 소리 나는 부분만의 평균 크기(SoundDump.ActiveRmsDb 와 같은 셈)를
#     D:/sdgen/sounds/now/index.tsv 의 rms_db 에 맞춘다. 가장 큰 값이 0.97 을 넘으면 부드럽게 누르고 다시 맞춘다.
#   - pick/<이름>_a.wav·_b·_c 와 지금 소리 pick/<이름>_now.wav, 그리고 pick/index.html (재생 단추와 고르는 칸)
# 고른 것은 Resources/Sounds/<이름>.wav 로 넣고 Resources/Sounds/CREDITS.md 에 출처를 적는다 (StoreWorld.Recorded 가 찾는다).
import os, sys, json, shutil, html
import numpy as np
from scipy.io import wavfile
from scipy.signal import butter, sosfilt, resample_poly
from math import gcd

R = 44100
NOW = "D:/sdgen/sounds/now/"
PICK = "D:/sdgen/sounds/pick/"


def load(path):
    """wav 는 scipy 로, flac·mp3·ogg 는 soundfile(libsndfile) 로 읽는다"""
    if path.lower().endswith(".wav"):
        r, x = wavfile.read(path)
        x = x.astype(np.float64) / (np.iinfo(x.dtype).max if np.issubdtype(x.dtype, np.integer) else 1)
    else:
        import io, soundfile  # pip install soundfile (flac·mp3)
        # 경로로 열면 Windows 의 libsndfile 이 flac 에서 psf_fseek 실패를 낸다 → 메모리에서 읽는다.
        # 24비트 범위를 넘는 표본이 든 flac(BigSoundBank 2460)은 libFLAC 1.4 가 'lost sync' 로 거부한다 → wav 로 풀어 넘긴다.
        x, r = soundfile.read(io.BytesIO(open(path, "rb").read()), dtype="float64")
    if x.ndim > 1: x = x.mean(1)
    x = np.clip(x, -1, 1)
    if r != R: g = gcd(r, R); x = resample_poly(x, R // g, r // g)
    return x - x.mean()


def active_rms_db(x):
    """소리 나는 부분만의 평균 크기 (SoundDump.ActiveRmsDb 와 같다: 1024 샘플 마디, 가장 큰 마디보다 30dB 작은 마디는 뺀다)"""
    F = 1024
    fr = np.array([np.sqrt(np.mean(x[i:i + F] ** 2)) for i in range(0, len(x), F)])
    if len(fr) == 0 or fr.max() <= 0: return -120.0
    act = fr[fr >= fr.max() * 0.0316]
    return 20 * np.log10(max(1e-6, np.sqrt(np.mean(act ** 2))))


def trim(x, db=-45, pad=0.02):
    """앞뒤로 가장 큰 마디보다 db 만큼 작은 곳을 자른다"""
    F = 512
    fr = np.array([np.sqrt(np.mean(x[i:i + F] ** 2)) for i in range(0, len(x), F)])
    on = np.where(fr >= fr.max() * 10 ** (db / 20))[0]
    if len(on) == 0: return x
    a = max(0, on[0] * F - int(pad * R)); b = min(len(x), (on[-1] + 1) * F + int(pad * R))
    return x[a:b]


def fade(x, fin=0.005, fout=0.03):
    n1 = min(len(x), int(fin * R)); n2 = min(len(x), int(fout * R))
    x = x.copy(); x[:n1] *= np.linspace(0, 1, n1); x[len(x) - n2:] *= np.linspace(1, 0, n2)
    return x


def match(x, want_db):
    """평균 크기를 맞추고, 가장 큰 값이 넘치면 tanh 로 누른 뒤 다시 맞춘다"""
    for _ in range(4):
        x = x * 10 ** ((want_db - active_rms_db(x)) / 20)
        pk = np.abs(x).max()
        if pk <= 0.97: break
        x = np.tanh(x / 0.97) * 0.97
    return x


def save(path, x):
    wavfile.write(path, R, (np.clip(x, -1, 1) * 32767).astype(np.int16))


def table():
    t = {}
    with open(NOW + "index.tsv", encoding="utf-8") as f:
        head = f.readline().rstrip("\n").split("\t")
        for line in f:
            v = dict(zip(head, line.rstrip("\n").split("\t")))
            t[v["name"]] = v
    return t


def main():
    cands = json.load(open(sys.argv[1] if len(sys.argv) > 1 else PICK + "candidates.json", encoding="utf-8"))
    now = table()
    os.makedirs(PICK, exist_ok=True)
    hp = butter(2, 40, "hp", fs=R, output="sos")
    rows = []
    for name, lst in cands.items():
        if name not in now: print("모르는 이름", name); continue
        want = float(now[name]["rms_db"])
        shutil.copy(NOW + name + ".wav", PICK + name + "_now.wav")
        got = []
        for k, c in enumerate(lst[:3]):
            x = load(c["file"])
            s = int(c.get("start", 0) * R); e = int(c["end"] * R) if c.get("end") else len(x)
            x = fade(trim(sosfilt(hp, x[s:e])))
            x = match(x, want)
            letter = "abc"[k]
            save(PICK + name + "_" + letter + ".wav", x)
            got.append((letter, c, len(x) / R, active_rms_db(x), np.abs(x).max()))
            print(name, letter, "%.2fs" % (len(x) / R), "rms %.1f (목표 %.1f)" % (active_rms_db(x), want), "peak %.2f" % np.abs(x).max(), c.get("src", ""))
        rows.append((name, now[name], got))
    write_html(rows)
    print("→", PICK + "index.html")


def write_html(rows):
    h = ['<!doctype html><meta charset="utf-8"><title>공포 소리 고르기</title>',
         '<style>body{font:15px "Malgun Gothic",sans-serif;background:#141416;color:#ddd;margin:24px}'
         'table{border-collapse:collapse}td,th{border-bottom:1px solid #333;padding:8px 10px;vertical-align:top}'
         'th{text-align:left;color:#aaa}.n{font-weight:bold;font-size:17px}.s{color:#888;font-size:12px}'
         'audio{width:230px;display:block}textarea{width:520px;height:160px;background:#222;color:#eee}</style>',
         '<h2>공포 소리 고르기 (PLAN_STEAM 3-4)</h2>',
         '<p>소리마다 지금 소리와 후보를 들어 보고 하나를 고르세요. 크기는 지금 소리에 맞췄습니다(소리 나는 부분의 평균). '
         '다 고르면 아래 칸의 글을 복사해 Claude 에게 주세요.</p><table><tr><th>이름 · 쓰는 곳</th><th>지금 (합성)</th>'
         '<th>a</th><th>b</th><th>c</th><th>다 별로</th></tr>']
    for name, info, got in rows:
        used = html.escape(info.get("used_at", ""))
        h.append('<tr><td><div class="n">%s</div><div class="s">%s<br>%s초 · %s dB</div></td>' % (name, used, info["seconds"], info["rms_db"]))
        h.append('<td><audio controls preload="none" src="%s_now.wav"></audio><label><input type="radio" name="%s" value="now" checked> 지금 그대로</label></td>' % (name, name))
        for letter in "abc":
            g = [x for x in got if x[0] == letter]
            if not g: h.append("<td></td>"); continue
            _, c, sec, rms, pk = g[0]
            h.append('<td><audio controls preload="none" src="%s_%s.wav"></audio><label><input type="radio" name="%s" value="%s"> %s</label>'
                     '<div class="s">%s<br>%s · %.1f초</div></td>' % (name, letter, name, letter, letter, html.escape(c.get("src", "")), html.escape(c.get("license", "")), sec))
        h.append('<td><label><input type="radio" name="%s" value="none"> 다 별로</label></td></tr>' % name)
    h.append('</table><p><textarea id="out" readonly></textarea></p>'
             '<script>function upd(){var o=[];document.querySelectorAll("input[type=radio]:checked").forEach(function(r){o.push(r.name+"="+r.value)});'
             'document.getElementById("out").value=o.join("\\n")}document.querySelectorAll("input[type=radio]").forEach(function(r){r.onchange=upd});upd()</script>')
    open(PICK + "index.html", "w", encoding="utf-8").write("\n".join(h))


if __name__ == "__main__":
    main()
