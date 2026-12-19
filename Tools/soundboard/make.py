# 소리 들어 보기 페이지 만들기 (12-19).
# 1) Unity 로 합성음을 꺼낸다 (에디터를 닫고):
#    Unity.exe -batchmode -nographics -projectPath D:/game -executeMethod SoundDump.Run -quit -dumpdir D:/game/Tools/soundboard/synth
# 2) python Tools/soundboard/make.py  →  Tools/soundboard/index.html (브라우저로 연다)
# 게임에서 실제로 나는 소리 = 녹음본(Assets/Resources/Sounds)이 있으면 녹음본, 없으면 합성본.
import html, json, os, re

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
HERE = os.path.join(ROOT, "Tools", "soundboard")
SOUNDS = os.path.join(ROOT, "Assets", "Resources", "Sounds")
REC_URL = "../../Assets/Resources/Sounds/"
SYN_URL = "synth/"

# 합성 함수 바로 위 주석을 설명으로
src = open(os.path.join(ROOT, "Assets", "Scripts", "World", "SynthClips.cs"), encoding="utf-8").read().splitlines()
desc = {}
for i, line in enumerate(src):
    m = re.search(r'Synth\("(\w+)"', line)
    if not m:
        continue
    j, cm = i - 1, []
    while j >= 0 and src[j].strip().startswith("//") and "-----" not in src[j]:
        cm.insert(0, src[j].strip()[2:].strip())
        j -= 1
    if cm:
        desc[m.group(1)] = cm[0]

desc.update({
    "goods_thud": "물건이 진열대·바닥에 떨어지는 쿵",
    "breaker_clunk": "두꺼비집(차단기)이 내려가는 철컥",
    "ceiling_thud": "위층 천장에서 쿵, 쿵",
    "door_knock": "문 두드림 (세 번)",
    "door_knock1": "문 두드림 (한 번)",
    "lid_thump": "냉동고·통 뚜껑 닫히는 툭",
    "parcel_knock": "택배 상자 두드림",
    "tag_door_thud": "창고 문 쿵",
    "vend_clunk": "자판기에서 캔이 떨어지는 덜컹",
    "box_thud": "상자 내려놓기",
    "box_knock": "상자 안에서 두드림 (세 번)",
    "box_tick": "상자 안의 작은 딸깍",
    "bag_rustle_0": "봉투 펼치기 (비닐 바스락)",
    "bag_rustle_1": "봉투에 물건 넣기 1",
    "bag_rustle_2": "봉투에 물건 넣기 2",
    "bag_rustle_3": "봉투 들어 올리기",
    "bus_engine": "버스 엔진 (출근길)",
    "alarm": "비상벨",
    "beep": "바코드 스캔 삑",
    "chime": "출입문 차임 (손님 들어옴)",
    "ring": "전화벨 (매장 전화)",
    "fridge_door": "냉장고 문 여닫기",
    "fridge_hum": "냉장고 웅웅 (배경, 되풀이)",
    "neon_buzz": "간판·형광등 지잉 (배경, 되풀이)",
    "vent": "환풍기 (배경, 되풀이)",
    "outside_ambience": "바깥 바람·거리 (배경, 되풀이)",
    "payphone_ring": "공중전화 벨 (기계식)",
})

TIER = {"1": "1차 · 공포 핵심", "2": "2차 · 놀람·연출", "3": "3차 · 일상", "x": "합성 전용 (녹음본 없음)"}
BGM_DESC = {
    "bgm_empty_store": "빈 매장 (평소)",
    "bgm_uneasy": "불안",
    "bgm_tense": "긴장",
    "bgm_blackout": "정전",
    "bgm_missing_news": "실종 뉴스",
    "bgm_last_night": "마지막 밤 (7일차)",
}
STEP_KO = {
    "casual": "평상복", "college": "대학생", "courier": "택배 기사", "driver": "운전기사", "drunk": "취객",
    "elder": "노인", "heavy": "덩치 큰 사람", "heels": "구두 (힐)", "heels2": "구두 (힐) 2", "hiker": "등산화",
    "labor": "작업화", "mother": "엄마", "nurse": "간호사", "office": "회사원 구두", "rider": "배달 기사",
    "rubber": "고무 밑창", "shuffle": "질질 끄는 걸음", "slipper": "슬리퍼", "sport": "운동화", "student": "학생",
}

files = sorted(os.listdir(SOUNDS))
rec = {}
for f in files:
    if f.endswith(".meta"):
        continue
    n, ext = os.path.splitext(f)
    if ext.lower() in (".wav", ".ogg", ".mp3"):
        rec[n] = f

synth = []
for line in open(os.path.join(HERE, "synth", "index.tsv"), encoding="utf-8").read().splitlines()[1:]:
    c = line.split("\t")
    synth.append({"name": c[0], "tier": c[1], "sec": c[2], "rms": c[3], "used": c[5] if len(c) > 5 else ""})
synth_names = {s["name"] for s in synth}

def item(name, text, src, alt=None, loop=False, kind="", used=""):
    return {"id": name, "text": text, "src": src, "alt": alt, "loop": loop, "kind": kind, "used": used}

sections = []
sections.append(("BGM", "음악 6곡 (되풀이 재생)", [
    item(n, BGM_DESC.get(n, ""), REC_URL + rec[n], loop=True, kind="녹음")
    for n in sorted(rec) if n.startswith("bgm_")]))

AMB = ["fridge_hum", "neon_buzz", "vent", "outside_ambience"]
STORE = ["chime", "beep", "ring", "payphone_ring", "alarm", "fridge_door"]
sections.append(("배경음", "매장 안·바깥에 늘 깔리는 소리 (되풀이 재생)", [
    item(n, desc.get(n, ""), REC_URL + rec[n], loop=True, kind="녹음") for n in AMB if n in rec]))
sections.append(("매장 소리", "손님·계산·전화", [
    item(n, desc.get(n, ""), REC_URL + rec[n], loop=False, kind="녹음") for n in STORE if n in rec]))

for t in ["1", "2", "3", "x"]:
    its = []
    for s in synth:
        if s["tier"] != t:
            continue
        n = s["name"]
        loop = n in ("ballast_buzz", "can_roll", "car_hum", "servo", "heartbeat", "microwave_hum", "cctv_static")
        if n in rec:
            its.append(item(n, desc.get(n, ""), REC_URL + rec[n], alt=SYN_URL + n + ".wav", loop=loop, kind="녹음", used=s["used"]))
        else:
            its.append(item(n, desc.get(n, ""), SYN_URL + n + ".wav", loop=loop, kind="합성", used=s["used"]))
    sections.append(("효과음 " + TIER[t], "", its))

# 발소리: 종류마다 6개
steps = {}
for n in rec:
    m = re.match(r"step_(\w+?)_(\d)$", n) or re.match(r"(cane)_(\d)$", n)
    if m:
        steps.setdefault(m.group(1), []).append(REC_URL + rec[n])
others = [n for n in rec if not n.startswith(("bgm_", "step_", "cane_")) and n not in AMB and n not in STORE and n not in synth_names]

data = {
    "sections": [{"title": a, "note": b, "items": c} for a, b, c in sections],
    "steps": [{"id": "step_" + k if k != "cane" else "cane", "text": STEP_KO.get(k, "지팡이" if k == "cane" else k),
               "srcs": sorted(v)} for k, v in sorted(steps.items())],
    "others": [item(n, "", REC_URL + rec[n], kind="녹음") for n in others],
}

page = open(os.path.join(HERE, "template.html"), encoding="utf-8").read().replace("/*DATA*/null", json.dumps(data, ensure_ascii=False))
open(os.path.join(HERE, "index.html"), "w", encoding="utf-8").write(page)
total = sum(len(s["items"]) for s in data["sections"]) + sum(len(s["srcs"]) for s in data["steps"]) + len(data["others"])
print("sounds:", total, " step kinds:", len(steps), " others:", others)
