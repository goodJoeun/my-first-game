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


USE = {   # 사람이 읽는 쓰는 곳 (index.tsv 의 used_at 은 코드 위치라서)
    "breath": "등 뒤 숨소리 · 잡히는 장면 · 바깥 순찰 · 호출벨 흔적 · 유리 안쪽의 나 (8곳)",
    "lunge_shriek": "바깥에서 달려오던 사람이 멈칫한 뒤 덮칠 때",
    "glass_slam": "정면 유리를 손바닥으로 치는 것",
    "glass_knock": "정면 유리 두드림 · 유리 글씨 · 내 얼굴 전단",
    "door_knock": "창고 문 두드림",
    "door_knock1": "얼음 두드림 (짧은 한 번)",
    "stalker_catch": "형체에게 잡힐 때 (매장 · 바깥)",
}


def write_html(rows):
    page(rows, PICK + "index.html", lambda f: f)
    # 파일 하나로 (소리를 data: 로 넣는다) — 다른 기기·앱의 옆 창에서도 들을 수 있게
    import base64
    page(rows, PICK + "pick_all.html", lambda f: "data:audio/wav;base64," + base64.b64encode(open(PICK + f, "rb").read()).decode())
    print("→", PICK + "pick_all.html")


def page(rows, out, src):
    """소리마다 칸 하나: 지금 소리와 후보 a·b·c 를 듣고 고른다. 고른 것은 아래 글 칸에 'breath=b' 처럼 모인다"""
    h = ['<!doctype html><html lang="ko"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">'
         '<title>공포 소리 고르기</title>',
         '<style>body{font:15px/1.5 "Malgun Gothic","Apple SD Gothic Neo",sans-serif;background:#141416;color:#ddd;margin:0;padding:20px;max-width:760px}'
         'h1{font-size:21px;margin:0 0 6px}p{margin:6px 0;color:#bbb}.card{background:#1c1c20;border:1px solid #2c2c32;border-radius:10px;padding:14px 16px;margin:14px 0}'
         '.n{font-weight:bold;font-size:17px;color:#eee}.u{color:#999;font-size:13px;margin-bottom:8px}'
         '.o{display:flex;align-items:center;gap:12px;padding:7px 8px;border-radius:8px;cursor:pointer;flex-wrap:wrap}.o:hover{background:#25252b}'
         '.o input{width:18px;height:18px;accent-color:#d9a441}.o b{min-width:92px}.o audio{height:34px;width:260px;max-width:100%}'
         '.s{color:#888;font-size:12px;flex-basis:100%;margin-left:30px}.o.sel{background:#2a2618;outline:1px solid #6b5420}'
         'textarea{width:100%;box-sizing:border-box;height:110px;background:#222;color:#eee;border:1px solid #444;border-radius:8px;padding:8px;font:14px monospace}'
         'button{background:#d9a441;color:#141416;border:0;border-radius:8px;padding:9px 18px;font-weight:bold;font-size:15px;cursor:pointer;margin-top:8px}</style>',
         '<h1>공포 소리 고르기</h1>',
         '<p>소리마다 <b>지금 소리</b>와 <b>후보</b>를 들어 보고 하나를 고르세요. 후보의 크기는 지금 소리에 맞췄습니다.</p>'
         '<p>마음에 드는 후보가 없으면 \'지금 그대로\'를 두세요. 다 고르면 맨 아래 <b>복사</b>를 눌러 Claude 에게 붙여 주세요.</p>']
    for name, info, got in rows:
        h.append('<div class="card"><div class="n">%s</div><div class="u">%s</div>' % (name, html.escape(USE.get(name, info.get("used_at", "")))))
        h.append('<label class="o"><input type="radio" name="%s" value="now" checked><b>지금 그대로</b><audio controls preload="none" src="%s"></audio>'
                 '<span class="s">지금 게임의 합성 소리 · %s초</span></label>' % (name, src(name + "_now.wav"), info["seconds"]))
        for letter, c, sec, rms, pk in got:
            h.append('<label class="o"><input type="radio" name="%s" value="%s"><b>후보 %s</b><audio controls preload="none" src="%s"></audio>'
                     '<span class="s">%s · %s · %.1f초</span></label>' % (name, letter, letter, src("%s_%s.wav" % (name, letter)), html.escape(c.get("src", "")), html.escape(c.get("license", "")), sec))
        h.append('</div>')
    h.append('<div class="card"><div class="n">고른 것</div><textarea id="out" readonly></textarea>'
             '<button id="cp">복사</button> <span id="msg" class="u"></span></div>'
             '<script>var R=document.querySelectorAll("input[type=radio]");function upd(){var o=[];'
             'R.forEach(function(r){r.parentNode.classList.toggle("sel",r.checked);if(r.checked)o.push(r.name+"="+r.value)});'
             'document.getElementById("out").value=o.join("\\n")}R.forEach(function(r){r.onchange=upd});'
             'document.querySelectorAll("audio").forEach(function(a){a.onplay=function(){document.querySelectorAll("audio").forEach(function(b){if(b!==a)b.pause()})}});'
             'document.getElementById("cp").onclick=function(){var t=document.getElementById("out");t.select();var ok=false;'
             'try{ok=document.execCommand("copy")}catch(e){}if(navigator.clipboard)navigator.clipboard.writeText(t.value).then(function(){ok=true},function(){});'
             'document.getElementById("msg").textContent=ok||navigator.clipboard?"복사했습니다. Claude 에게 붙여 주세요.":"글을 직접 골라 복사해 주세요."};upd()</script></html>')
    open(out, "w", encoding="utf-8").write("\n".join(h))


if __name__ == "__main__":
    main()
