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
