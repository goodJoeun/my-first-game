# 3D 손님 (신분증 사진으로 만든 모델)

- 실제 인물이 아닌 AI 생성물이다. 사진: RealVisXL V5.0 (SG161222, CreativeML OpenRAIL++-M). 형상: TripoSR (Tripo AI · Stability AI, MIT).
- **머리와 몸을 따로** 만들어 부호거리장에서 하나의 이어진 면으로 합친다. 머리와 목은 신분증 사진의 원본(896×1120)에서, 몸은 팔을 벌린 자세(A 자)의 전신 사진에서 만든다. 팔·다리는 중심선을 곧게 펴고 길이를 키에 맞추며(7등신 안팎, 어깨~손목 0.329H), 손은 사진 대신 만든 손을 단다.
- 파일: `{얼굴ID}.bytes` (메시·뼈 17개(손목·발목 포함)·가중치·점/흉터 자리), `{얼굴ID}_tex.jpg` (왼쪽 절반 몸, 오른쪽 절반 머리).
  `CharacterModels.cs` 가 실행 중에 만들고, `ProceduralWalk.cs` 가 발을 바닥에 고정하는 역운동학으로 걷게 한다.
  `Resources/Characters/{이벤트ID|NPC ID}.prefab` 이 있으면 그것이 먼저다.
- 점·흉터·안경은 텍스처에 없다. 게임이 이벤트의 단서를 붙인다 (StoreWorld.Faces.cs). 안경이 그려진 얼굴(f_20, f_34)은 안경테를 덧씌우지 않는다.
- `clerk` 는 근무자(플레이어)다. 편의점 조끼·명찰을 단 알바생이며 CCTV 에만 비친다.
- `police` 는 5일차 경찰(2026-12-07)이다. 점장·하은처럼 `build_npc.py D:/sdgen/trial3 police` 로 만들고 `heads.py`·`maps.py` 는 `Tools/portraits` 것을 썼다 (sdgen 사본은 어깨 올림 c17dbec 전). reshape.py 는 쓰지 않았다. 견장의 은색 핀이 어깨에 회색 얼룩으로 남았다.
- 다시 만들기 (D:\sdgen, 사본은 `Tools/portraits`): `gen_npc.py` → `cache_recon.py` (TripoSR 결과를 한 번만 만든다) → `body_eyes.py` (몸 사진의 턱 자리) → `build_npc.py <game>`. GPU 8GB 에서는 한 번에 하나만 돌린다.
- 다듬기 순서: `build_npc.py` → `heads.py <원본> <출력>` → `reshape.py <출력> ...` → `maps.py <출력>`. reshape.py 는 다 만든 모델을 다른 손님들의 가운데값에 맞춘다:
  `jaw f_23 f_02 f_09 f_34 f_45 f_26` (턱끝에서 목까지 벽처럼 내려온 옆모습), `jaw f_43 f_05 f_07 f_27 f_33 f_39 haeun` (상자 같은 목), `torso f_43 f_05 f_07 f_27 f_33 f_39 haeun` (자루처럼 부푼 카디건·풍선 소매),
  `neck f_11 0.84 0.90` (갸름한 턱 아래 어른 목, 2026-12-06), `jaw f_07 f_24 f_33 haeun` 다음 `neck f_07 0.86 0.92` (긴 머리 아래 두꺼운 목, 2026-12-06),
  `fin f_31` (목 밑 앞쪽에 쐐기처럼 튀어나온 몸 조각, 2026-12-07).
  이 차례대로 돌린다: f_43 이 f_07 을 기준으로 쓰므로 f_07 은 f_43 다음에 고친다.
- 긴 머리 목 밑 조각 (2026-12-07, PLAN_STEAM 4-3): `heads.py` 의 `SHELF`(f_07·f_27·f_31·f_39·f_43)는 목 기둥 바깥의 턱 밑을 사진의 그늘로 되돌리고, 턱보다 아래의 머리카락 덩어리 끝을 머리카락 색으로 칠한다.
- 확인: `CharacterCheck.Run` → `Logs/characters.png`, `CharacterCheck.Gait` → `Logs/gait.png` (걷기·뛰기 한 주기, 발 미끄러짐).
