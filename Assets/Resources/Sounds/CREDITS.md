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

payphone_ring 은 12-12 에 다시 만들었다 (`Tools/portraits/payphone_ring.py`, 합성): 쇠 상자 속 기계식 벨 — 망치가 두 쇠 종을 1초에 20번 번갈아 때리는 소리. 예전 것은 전자식 집 전화 벨(440+480Hz 떨림)이었다.
12-19 에 실제 녹음으로 바꿨다 (아래 "소리 평가 고침").

## 공포 소리 녹음본 (PLAN_STEAM 3-4, 2026-12-07)

합성음 대신 쓰는 녹음본이다. `StoreWorld.Recorded(이름)` 이 이 폴더에서 같은 이름을 찾고, 없으면 합성한다. 사용자가 `Tools/portraits/sound_pick.py` 의 비교 페이지에서 듣고 골랐다. `sound_pick.py` 가 40Hz 밑을 빼고, 앞뒤 조용한 곳을 자르고, 크기를 그 합성음(소리 나는 부분의 평균)에 맞췄다. 후보 목록은 `D:\sdgen\sounds\work\candidates.json`, 원본은 `D:\sdgen\sounds\cand`.

| 파일 | 원본 (BigSoundBank, CC0) | 쓴 부분 |
|---|---|---|
| breath.wav | #2195 숨소리 (flac) | 30.2~33.0초: 가장 거친 숨 한 번 |
| glass_knock.wav | #0319 유리 두드림 (mp3) | 전체 (빠르게 여러 번) |
| lunge_shriek.wav | #2460 펀치 (flac) | 전체. 24비트 범위를 넘는 표본 2개가 있어 libFLAC 가 읽지 못해 따로 풀고 ±1 로 잘랐다 |

## 공포 소리 녹음본 2차 (2026-12-10)

1차의 남은 넷과 2차 열둘을 BigSoundBank(bigsoundbank.com, 각 페이지에 "CC0 (public domain)" 표기) 녹음으로 바꿨다. 사용자가 내려받기를 허락했고(12-10), 고르기는 Claude 가 소리 모양(크기 곡선·스펙트로그램)을 보고 했다. 원본은 `D:\sdgen\sounds\dl1210\<번호>.ogg`(사이트의 미리 듣기 OGG), 손질은 `Tools/portraits/sound_build_1210.py` 가 한다: 구간 자르기, 40Hz 밑 빼기, 천장·문 너머 소리는 낮은 통과 필터, 크기를 그 합성음(소리 나는 부분의 평균)에 맞추기. 들어 보고 비교하는 페이지는 `D:\sdgen\sounds\pick1210\pick_all.html`.

Unity 가져오기 설정의 Normalize 는 끈다(`.meta` 의 `normalize: 0`). 켜 두면 가장 큰 값을 1로 올려 맞춘 크기보다 최대 3dB 커진다.

| 파일 | 원본 (BigSoundBank, CC0) | 쓴 부분·손질 |
|---|---|---|
| door_knock.wav | #0095 Door Knock | 7.2~8.6초: 세 번 두드림 |
| door_knock1.wav | #0095 Door Knock | 9.5~10.1초: 마지막 한 번 |
| glass_slam.wav | #0198 Striking at a Glass Door + #2455 Body fall #4 | 유리 타격 한 번(6.9초쯤)에 몸이 부딪는 낮은 쿵(260Hz 밑)을 겹침 |
| stalker_catch.wav | #2453 Body Fall #2 | 0.1~1.3초: 옷이 쓸리며 몸이 부딪는 소리 |
| ballast_buzz.wav | #0086 Electric Transformer #2 | 0.2~2.45초, 끝 0.25초를 앞에 겹쳐 이음매 없이 되풀이 |
| tube_tink.wav | #2143 Flashing light bulb #1 | 전구가 켜지는 '틱' |
| nail_scratch.wav | #2220 Defrost #2 | 0.15~1.3초: 빠르게 긁기, 7kHz 위를 줄임 |
| nail_scrape.wav | #2219 Defrost #1 | 0.3~1.0초: 한 번 길게 긁기 |
| glass_squeak.wav | #0689 Cleaning glass | 1.66~2.15초: 유리에 손이 끼익 미끄러지는 소리 |
| bone_crack.wav | #1408 Bones cracking #2 | 뚜둑 |
| shutter_rattle.wav | #2470 Manual roller shutter, opening out. #1 | 5.0~6.45초 |
| ceiling_drag.wav | #0773 Metal filing cabinet | 무거운 서랍을 끌고 쿵, 700Hz 위를 빼 위층에서 들리게 |
| ceiling_thud.wav | #2452 Body Fall #1 | 쿵 — 쿵, 320Hz 위를 빼 위층에서 들리게 |
| tag_door_thud.wav | #1501 Door Slamming #4 | 900Hz 위를 빼 문 너머로 |
| phone_buzz.wav | #1036 Mobile vibrator in a pocket | 진동 한 번(1.2초) |
| desk_bell.wav | #2530 Counter bell #2 | 땡, 2.2초에서 잦아들게 |

합성음 그대로 둔 것: `cctv_static`(녹음한 백색 잡음과 다르지 않다), `tag_slide`·`parcel_knock`·`paper_slap`(맞는 CC0 녹음을 못 찾았다), 3차 일상 소리.

## 소리 평가 고침 (2026-12-19)

사용자가 소리 들어 보기 페이지(`Tools/soundboard`)에서 '바꿈'으로 고른 소리다. 손질은 `Tools/portraits/sound_build_1219.py`(구간 자르기, 40Hz 밑 빼기, 크기를 예전 소리에 맞추기), 원본은 `D:\sdgen\sounds\dl1219`(저장소에 없다). Freesound 는 누구나 받을 수 있는 미리 듣기(hq.mp3)를 썼다. 모두 각 페이지에 CC0 로 적혀 있다(12-19 확인).

| 파일 | 원본 (CC0) | 쓴 부분·손질 |
|---|---|---|
| parcel_knock.wav | Freesound #364932 hit-tap-strike-cardboard-box-13-times, newagesoup | 1.08~1.40초: 골판지 상자를 한 번 톡 (예전 합성음은 너무 전자음 같았다) |
| box_thud.wav | Freesound #491094 Cardboard Box Table, FlirtFM | 6.55~7.08초: 상자를 내려놓는 툭 (예전 합성음은 너무 전자음 같았다) |
| can_roll.wav | Freesound #461692 Rolling Can, leonelmail | 13.0~15.6초, 끝 0.25초를 앞에 겹쳐 되풀이 |
| payphone_ring.wav | BigSoundBank #3364 Telephone booth ringtone #1 | 실제 공중전화(프랑스 Murbach)의 기계식 벨 한 번 + 쉼, 5초 고리로 되풀이 |
| box_knock.wav | Freesound #465450 foley_Cardboard Box Hit, ittou | 6.45~7.42초: 골판지를 손으로 툭 툭 툭 세 번, 2.8kHz 위를 깎아 상자 속에서 나는 듯 (예전 합성음은 전자음 같았다) |
| box_tick.wav | Freesound #452621 finger tap table counter wood various, kyles | 17.08~17.38초: 손끝으로 나무 계산대를 한 번 톡 (예전 합성음은 전자음 같았다) |
| stay_pour.wav | Freesound #634133 Pouring Boiling Water into Cup, Erbsland-Music | 1.75~4.35초: 뜨거운 물이 컵에 흐르는 소리만 (예전 합성음은 전자음 섞인 졸졸이었다) |

뺀 소리: `jump_hit`(놀라는 순간의 쿵, "TV 예능 효과음 같다"), `giggle`(비상벨 괴물 등의 웃음 숨, "사람 웃음 같지 않다"). 놀라는 순간엔 배경 소리를 잠깐 죽이는 정적만 남겼다.

## 밤의 배경 소리 (PLAN_RELEASE 6-1, 2026-12-11)

합성 드론(`StoreWorld.Music.cs` `SynthMood`) 대신 쓰는 CC0 음원이다. `bgm_<분위기>` 파일이 있으면 그것이 돌고, 지우면 합성 드론으로 돌아간다. 사용자가 "추천하는 걸로 받아서 넣어주세요"(12-11)라고 해, 고르기는 Claude 가 스펙트로그램·크기 곡선을 보고 했다(귀로 듣지 않았다): 꾸준한 드론과 느린 화음만 고르고, 두드림·으르렁·딸깍처럼 게임의 단서나 놀람과 헷갈릴 소리가 든 곡은 뺐다. 손질은 `Tools/portraits/music_build_1211.py`, 원본은 `D:\sdgen\sounds\music1211`(저장소에 없다).

각 페이지에 CC0(퍼블릭 도메인)로 적혀 있다(12-11 확인). Freesound 둘은 원본을 받으려면 로그인이 필요해 누구나 받을 수 있는 미리 듣기(hq.ogg)를 썼다.

| 파일 | 밤 | 원본 (CC0) | 쓴 부분·손질 |
|---|---|---|---|
| bgm_empty_store.ogg | 1일차 | OpenGameArt "The World Fell Silent" 묶음의 Outpost (되풀이판), Tsorthan Grove — opengameart.org/content/the-world-fell-silent | 전체 123초 |
| bgm_missing_news.ogg | 2일차 | OpenGameArt "The World Fell Silent" (되풀이판), Tsorthan Grove — 같은 페이지 | 앞 102초(뒤쪽의 부딪는 소리는 뺐다), 끝 5초를 처음에 겹침 |
| bgm_uneasy.ogg | 3일차 | OpenGameArt "Ambience Pack 1 -- Sci Fi Horror" 의 The Surreal Truth, Joth — opengameart.org/content/ambience-pack-1-sci-fi-horror | 끝의 빈 4초를 빼고 3초 겹침 |
| bgm_tense.ogg | 4·5일차 | OpenGameArt "Horror Loop", TinyWorlds — opengameart.org/content/horror-loop | 전체 183초, 90Hz 밑을 빼고 끝 4초를 처음에 겹침 (12-12 에 바꿈: 예전 Freesound #457046 은 1초마다 쿵쿵거려 거슬렸다) |
| bgm_blackout.ogg | 6일차 | Freesound #512510 Horror Drone Ambience, shelbyshark — freesound.org/people/shelbyshark/sounds/512510 | 30~150초, 5초 겹침, 부드럽게 눌러 배음을 더함, 12-16 에 150~1600Hz 배음을 더 섞고 70Hz 밑을 덜어 냄(작은 스피커에서 안 들렸다) |
| bgm_last_night.ogg | 7일차 | OpenGameArt "Ambient Horror Track 01", CleytonKauffman — opengameart.org/content/ambient-horror-track-01 | 앞의 빈 구간을 빼고 3초 겹침 |

크기: 평균은 합성 드론(-11dB)을 넘지 않고, A 가중으로는 합성 드론(-32dB)보다 6dB 까지만 크게 맞췄다(가운데 음역이 많은 곡이 단서 소리를 가리지 않게). `.meta` 는 `normalize: 0`, 압축한 채 메모리에(`loadType: 1`). 밤마다의 볼륨은 `StoreWorld.Music.cs` 의 `MoodVolume` 그대로다.
