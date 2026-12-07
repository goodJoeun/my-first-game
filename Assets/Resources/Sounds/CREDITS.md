# 소리 출처

모두 CC0(퍼블릭 도메인) 실제 녹음이다. `Tools/portraits/sounds.py` 가 걸음을 하나씩 잘라 잡음을 줄이고 묶음을 만들었다. 원본 WAV 는 저장소에 없다 (D:\sdgen\sounds).

- Internet Archive, Red Library: Footsteps 1 (archive.org/details/Red_Library_Footsteps_1, CC0 1.0): R10-05, 09, 19, 21, 22, 23, 25, 26
- BigSoundBank (bigsoundbank.com, 각 페이지에 "CC0 (public domain)" 표기): 0032, 0063, 0166, 0179, 0268, 0373, 0514, 0680, 1157, 1158, 1318, 1319, 1417, 2079, 2118, 2119, 3023, 3527

## 발소리 묶음 (`step_{묶음}_1~6`) — 고르는 규칙은 `StoreWorld.StepRole`

| 묶음 | 누구 | 원본 |
|---|---|---|
| office | 직장인 구두 (박 대리, 회색 정장 …) | 가죽 구두 |
| drunk | 만취 손님 (구두 + 발을 끄는 소리) | 타일 구두 + 슬리퍼 |
| elder / cane | 노인 구두 / 우산 지팡이를 짚는 노인 (`cane_*` 가 두 걸음에 한 번) | 느린 걸음 |
| nurse | 윤 간호사 (부드러운 간호화) | 가벼운 걸음 |
| driver | 최 기사님 | 가벼운 걸음 (낮게) |
| student / college / sport / heavy / casual / mother | 학생 / 대학생 / 운동복 / 덩치 큰 손님 / 평상복 / 아이 엄마 | 운동화·가벼운 걸음 |
| heels / heels2 | 하이힐 (30대 중반 이상 / 젊은 손님) | 타일 하이힐 / 힐 |
| hiker / labor / courier / rider / rubber | 등산화 / 작업화 / 택배 기사 / 배달 기사(비옷 스침) / 장화 | 부츠 |
| slipper / shuffle | 슬리퍼 / 할머니 고무신 | 슬리퍼 |

위장한 괴물은 같은 NPC 라 같은 소리가 난다. 소리가 없는 것은 `no_footsteps` 뿐이다 (R08).

걸음 조각에 음높이가 계속 남는 것(구두 밑창의 삑 소리, 마루의 웅 소리)은 사람 목소리처럼 들려서 `sounds.py` 의 `tonal` 이 빼고 다음 조각을 쓴다 (2026-12-04, 만취 손님 발소리 사이에 '에' 하는 소리가 섞이던 것).

## 매장

chime(문 종) ring·payphone_ring(전화벨) alarm(비상벨) beep(바코드) fridge_hum·fridge_door(냉장고) neon_buzz(형광등) vent(환풍기) outside_ambience(밤거리)

## 공포 소리 녹음본 (PLAN_STEAM 3-4, 2026-12-07)

합성음 대신 쓰는 녹음본이다. `StoreWorld.Recorded(이름)` 이 이 폴더에서 같은 이름을 찾고, 없으면 합성한다. 사용자가 `Tools/portraits/sound_pick.py` 의 비교 페이지에서 듣고 골랐다. `sound_pick.py` 가 40Hz 밑을 빼고, 앞뒤 조용한 곳을 자르고, 크기를 그 합성음(소리 나는 부분의 평균)에 맞췄다. 후보 목록은 `D:\sdgen\sounds\work\candidates.json`, 원본은 `D:\sdgen\sounds\cand`.

| 파일 | 원본 (BigSoundBank, CC0) | 쓴 부분 |
|---|---|---|
| breath.wav | #2195 숨소리 (flac) | 30.2~33.0초: 가장 거친 숨 한 번 |
| glass_knock.wav | #0319 유리 두드림 (mp3) | 전체 (빠르게 여러 번) |
| lunge_shriek.wav | #2460 펀치 (flac) | 전체. 24비트 범위를 넘는 표본 2개가 있어 libFLAC 가 읽지 못해 따로 풀고 ±1 로 잘랐다 |
