# 퇴근길·집 화면의 배경 사진 (UI/GameController.HomeScreen.cs, 12-16 평가: "집 장면이 글과 휴대폰뿐").
# anomaly_art.py 의 그리기(RealVisXL)를 그대로 쓴다. 원본은 D:/sdgen/home/, 고른 것(PICKS)은 Assets/Resources/Home/*.jpg 로.
#   python home_art.py gen [이름 ...]     그리기 (이미 있으면 건너뜀)
#   python home_art.py export             PICKS 로 내보내기 (1280x720, 가장자리·아래를 조금 어둡게: 글과 휴대폰이 얹힌다)
import os, sys
import numpy as np
from PIL import Image
import anomaly_art as A

A.RAW = os.path.join(A.SD, "home")
OUT = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "Resources", "Home")

ART = {
    # 1·3일차 퇴근길: 해 뜨기 전 동네 길, 버스 정류장 쪽
    "home_road": dict(w=1344, h=768, seeds=[301, 302, 303, 304],
        p="realistic photo, empty Korean residential street at dawn blue hour, low-rise buildings, a bus stop, wet asphalt, streetlights still on, cold blue sky, no people",
        p2="quiet early morning, power lines, parked scooter, muted colors, high iso noise, candid photo",
        neg="people, person, pedestrian, headlights, sunset, orange sky, readable text, cartoon"),
    # 4·6일차 발소리가 따라오는 날: 돌아본 골목 (아무도 없다)
    "home_back": dict(w=1344, h=768, seeds=[311, 312, 313, 314],
        p="realistic photo looking back down a narrow empty Korean alley at dawn, one streetlight far away, deep shadows between buildings, nobody there",
        p2="eerie stillness, cold blue light, wet pavement, high iso noise, candid photo, muted colors",
        neg="people, person, pedestrian, silhouette, ghost, car, sunset, orange sky, readable text, cartoon"),
    # 2일차 원룸: 스탠드 불, 벽 달력, 블라인드 너머 새벽빛
    "home_room": dict(w=1344, h=768, seeds=[321, 322, 323, 324],
        p="realistic photo of a small cramped Korean studio apartment at dawn, single bed, desk lamp on, wall calendar, pale blue light through window blinds",
        p2="lived in, laundry on a chair, warm lamp light mixed with cold dawn light, muted colors, candid photo, high iso noise",
        neg="people, person, luxury, hotel, spacious, bright daylight, readable text, cartoon"),
    # 5일차 현관: 안에서 본 잠긴 철문, 문 밑의 가는 빛
    "home_door": dict(w=1344, h=768, seeds=[331, 332, 333, 334],
        p="realistic photo of an apartment front door seen from inside a dark small entryway, metal door with door chain and peephole, thin line of light under the door",
        p2="shoes on the floor, dark and quiet, dim warm lamp from the side, high iso noise, candid photo, muted colors",
        neg="people, person, open door, bright, luxury, readable text, cartoon"),
    # 1차: 골목에 사람이 걸었고(유럽 돌길), 현관은 구두만, 길은 미국 교외, 방엔 남자가 앉았다. 긍정 글에 'no people·nobody' 를 쓰면 사람이 나온다.
    "home_road2": dict(w=1344, h=768, seeds=[341, 342, 343, 344],
        p="dawn photo of a narrow street in a Seoul residential neighborhood, red brick multi-family villas, tangled power lines, parked cars, a bus stop, blue hour sky",
        p2="empty wet asphalt, streetlights still on, blurred hangul signs, muted colors, high iso noise, candid photo",
        neg="man, woman, pedestrian, american suburb, lawn, wooden houses, sunset, orange sky, readable text, cartoon"),
    "home_back2": dict(w=1344, h=768, seeds=[351, 352, 353, 354],
        p="photo of an empty narrow alley between red brick villas in Seoul at dawn, gas pipes on the walls, one streetlight, parked scooters, view down the alley",
        p2="cold blue light, wet concrete, eerie stillness, muted colors, high iso noise, candid photo",
        neg="man, woman, figure, silhouette, walking, cobblestone, europe, sunset, readable text, cartoon"),
    "home_room2": dict(w=1344, h=768, seeds=[361, 362, 363, 364],
        p="interior photo of an empty tiny Korean one-room apartment, single bed against the wall, small desk with a lamp on, wall calendar, window blinds, blue dawn light",
        p2="cramped, laundry rack, warm lamp light and cold dawn light, muted colors, high iso noise, candid photo",
        neg="man, woman, person, sitting, hotel, luxury, spacious, readable text, cartoon"),
    "home_door2": dict(w=1344, h=768, seeds=[371, 372, 373, 374],
        p="photo of a gray metal apartment front door with a digital door lock, seen from inside a dark narrow entryway, door chain, shoe rack, thin line of light under the door",
        p2="dark and tense, dim warm light from the side, muted colors, high iso noise, candid photo",
        neg="man, woman, person, close-up of shoes, carpet, open door, bright, readable text, cartoon"),
    # 2차: 길(342·344)은 됐다. 골목은 지하 복도, 현관엔 여자, 방은 옷걸이가 나왔다. 무엇이 있는지만 짧게
    "home_back3": dict(w=1344, h=768, seeds=[381, 382, 383, 384],
        p="photo, narrow residential alley in Seoul at dawn, red brick walls, gas meters and pipes, a parked motorbike, concrete ground, a streetlight",
        p2="cold blue light, wet, quiet, muted colors, high iso noise",
        neg="man, woman, person, figure, silhouette, underground, corridor, tunnel, cobblestone, readable text, cartoon"),
    "home_door3": dict(w=1344, h=768, seeds=[391, 392, 393, 394],
        p="photo of a closed gray steel front door with a digital keypad lock, small Korean apartment entrance at night, shoe rack, light under the door",
        p2="dark, quiet, dim warm light, muted colors, high iso noise",
        neg="woman, man, face, person, portrait, open door, readable text, cartoon"),
    "home_room3": dict(w=1344, h=768, seeds=[401, 402, 403, 404],
        p="photo of a small Korean studio apartment room at dawn, single bed with rumpled blanket, desk with lamp turned on, calendar on the wall, window blinds",
        p2="cramped, warm lamp light and cold blue dawn light, muted colors, high iso noise",
        neg="clothes rack, closet, wardrobe, hangers, person, woman, man, hotel, readable text, cartoon"),
}

# 3차: 골목·방은 됐다. 현관은 끝내 안 나왔다(키패드·글자·여자) → 2차의 어두운 아파트 복도(home_back2_351)를
# 문 안에서 본 도어스코프 속 모습으로 (동그란 어안, 나머지는 어둠): 발소리가 멈춘 문밖에 아무도 없다.
PICKS = {
    "home_road": "home_road2_344",   # 1·3일차 퇴근길
    "home_back": "home_back3_383",   # 4·6일차 발소리가 따라오는 길 (돌아본 길)
    "home_room": "home_room3_402",   # 2일차 원룸
    "home_door": "home_back2_351",   # 5일차 현관: 도어스코프 (peephole)
}


def peephole(im):
    # 어안: 동그라미 가운데는 크게, 가장자리로 갈수록 그림의 바깥까지 눌러 담는다. 동그라미 밖은 검다
    a = np.asarray(im).astype(np.float32) / 255.0
    h, w = a.shape[:2]
    cx, cy, R = w * 0.5, h * 0.48, h * 0.4
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    dx, dy = (xx - cx) / R, (yy - cy) / R
    r = np.maximum(np.sqrt(dx * dx + dy * dy), 1e-4)
    f = np.tan(np.clip(r, 0, 1) * 1.05) / np.tan(1.05)   # 0~1, 가장자리에서 빨리 커진다
    reach = 0.42 * w                                       # 동그라미 끝이 닿는 그림 속 거리 (가운데에서)
    sx = np.clip(cx + dx / r * f * reach, 0, w - 1).astype(np.int32)
    sy = np.clip(h * 0.5 + dy / r * f * reach, 0, h - 1).astype(np.int32)
    out = a[sy, sx]
    edge = np.clip((1.0 - r) / 0.12, 0, 1) ** 1.4          # 렌즈 테두리
    out = out * (edge * np.clip(1.1 - 0.5 * r * r, 0, 1))[..., None]
    return Image.fromarray((np.clip(out, 0, 1) * 255).astype(np.uint8))


def export():
    os.makedirs(OUT, exist_ok=True)
    for name, src in PICKS.items():
        im = Image.open(os.path.join(A.RAW, src + ".png")).convert("RGB").resize((1280, 731), Image.LANCZOS).crop((0, 5, 1280, 725))
        if name == "home_door":
            im = peephole(im)
        a = np.asarray(im).astype(np.float32) / 255.0
        h, w = a.shape[:2]
        yy, xx = np.mgrid[0:h, 0:w]
        r = np.sqrt(((xx - w / 2) / (w * 0.62)) ** 2 + ((yy - h * 0.45) / (h * 0.75)) ** 2)
        a *= np.clip(1.15 - 0.55 * r ** 2, 0.35, 1)[..., None]   # 가장자리 어둡게
        Image.fromarray((np.clip(a, 0, 1) * 255).astype(np.uint8)).save(os.path.join(OUT, name + ".jpg"), quality=88)
        print("exported", name)


if __name__ == "__main__":
    A.ART.update(ART)
    cmd = sys.argv[1] if len(sys.argv) > 1 else "gen"
    if cmd == "gen":
        A.gen(sys.argv[2:] or list(ART))
    else:
        export()
