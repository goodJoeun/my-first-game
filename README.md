# 새벽 3시 편의점

> 야간 알바 7일 — 사람이 아닌 것을 가려내세요

한국 편의점에서 야간 아르바이트를 하는 주인공이 7일 밤 동안 손님을 받으며, 손님 중에 섞인 **사람이 아닌 것(닮은 것)** 을 수칙과 단서로 가려내는 판별 호러 게임입니다.

현재는 **7일 회차를 끝까지 플레이할 수 있는 프로토타입**입니다. 7일차 정산 뒤 9개 엔딩 가운데 하나가 나옵니다. 3D 매장은 기본 도형으로 만들어져 있고, UI는 IMGUI(`OnGUI`)로 그립니다. 아트가 준비되면 해당 부분만 교체할 수 있게 구성했습니다.

## 개발 환경

| 항목 | 내용 |
| --- | --- |
| 엔진 | Unity 6 (`6000.6.5f1`) |
| 언어 | C# |
| 데이터 | JSON (`JsonUtility`) |
| 렌더링 | URP 17.6 (선형 색 공간, Forward+, 후처리) |
| 메인 씬 | `Assets/Scenes/Main.unity` |

## 실행 방법

1. Unity Hub에서 이 폴더를 프로젝트로 추가합니다. 에디터 버전은 `6000.6.5f1`을 사용합니다.
2. `Assets/Scenes/Main.unity`를 열고 Play를 누릅니다.
3. 씬이 없거나 다시 만들고 싶으면 메뉴에서 **Tools > Build Main Scene**을 실행합니다.

> `Library/` 폴더는 저장소에 포함되지 않습니다. 처음 열 때 Unity가 다시 생성하므로 시간이 조금 걸릴 수 있습니다.

## 게임 흐름

하루는 **브리핑 → 근무(시간대별 손님/이벤트) → 정산** 순서로 진행됩니다.

1. **브리핑**: 점장 메모, 라디오, 나레이션이 나옵니다. 오른쪽 위의 **[수칙 노트]** 를 읽어야 근무를 시작할 수 있습니다.
2. **근무**: 손님이 계산대 앞에 도착하면 관찰 패널에 외형, 구매 품목, 결제 수단, CCTV 정보가 표시됩니다.
   - 손님이 계산 중에 하는 말은 자동으로 나오고, 대화창을 스크롤해 그 손님이 한 말을 모두 다시 볼 수 있습니다. `신분증 요청`을 누르면 신분증 카드가 떠서 생년월일과 사진을 직접 확인합니다. 담배를 사는 손님에게는 `담배 꺼내기`로 진열장에서 원하는 담배를 찾아 건네야 계산할 수 있습니다.
   - 신분증을 요청하면 관찰 패널에 신분증 내용이 나옵니다.
   - 전에 온 적 있는 단골에게는 `지난번에 뭐 사셨죠?`로 진짜인지 확인할 수 있고, 윤 간호사에게는 친절 행동(예: `따뜻한 캔커피 건네기`)을 할 수 있습니다. 둘 다 최종 선택이 아닙니다.
   - 오래 바라보면(약 3초) 숨은 단서가 보이고, 10초쯤 지나면 추가 대사나 연출(형광등 깜빡임 등)이 나옵니다. 손님마다 때가 조금씩 다릅니다.
   - 최종 선택: `계산해 주기` / `거절하고 내보내기` / `비상벨 누르기` (전화 이벤트는 `전화 받기` / `무시하기`)
   - **새벽 순찰** (2~7일차, 하루 한 번): 계산대를 떠나 W/A/S/D와 마우스 오른쪽 드래그로 매장을 걷고, 평소와 다른 곳을 바라보며 `E`로 신고합니다. 조준점 아래에 겨눈 물체 이름이 나옵니다. 놓치면 위험도 +1, 멀쩡한 곳을 신고하면 급여 −2,000원입니다.
3. **정산**: 기본 급여와 선택에 따른 증감, 잘못 판단한 손님의 **CCTV 리플레이**, 점장 문자, 단골 근황을 보여 줍니다. 퇴근하면 자동 저장됩니다.

**위험도**가 10에 닿으면 근무 중 배드 엔딩(게임 오버)이 나오고, 그날을 처음부터 다시 시작할 수 있습니다.

틀린 판단은 화면으로 돌아옵니다. 괴물에게 계산해 주면 나가다 멈춰 돌아보고 다음 날 매장 통로에 서 있으며, 벨 없이 돌려보낸 괴물은 다음 날 유리문 밖에 와서 문을 열어 달라고 합니다. 7일차 마지막에는 점장이 직접 오는데, 진짜인지는 수칙으로 가려야 합니다.

7일차 정산을 마치면 우선순위대로 엔딩 하나가 정해집니다: 영업 정지 → 괴물 점령 → 해고 → 수화기 너머 → 숨겨진 로맨스 → 점장 → 단골 → 해피 → 평범한 알바. 자세한 조건과 회차 규칙은 [`Docs/RULES.md`](Docs/RULES.md)에 있습니다.

### 1일차 구성

1일차는 튜토리얼이라 손님 6명과 전화는 정해져 있습니다. 첫 손님(박 대리)과 마지막 손님(그림자 없는 여자)은 늘 같고, 가운데 순서는 회차마다 섞입니다. 아래 표는 기본 순서입니다.

| 시간 | 이벤트 |
| --- | --- |
| 00:20 | 박 대리 (`D1_01_park`) |
| 00:50 | 손님 (`D1_02_student`, 미성년자) |
| 01:30 | 윤 간호사 (`D1_03_yoon`) |
| 02:40 | 전화 (`D1_E1_call`) |
| 03:00 | 손님 (`D1_04_drunk`, 함정) |
| 04:30 | 최 기사님 (`D1_05_choi`) |
| 05:10 | 손님 (`D1_06_shadow`, 닮은 것) |

예전 1일차 일반 손님(`D1_N01_coffee`, `D1_N02_ramyun`, `D1_N03_parcel`)은 2일차부터 일반 NPC의 대사 변형으로 나옵니다.

### 2~7일차

매일 손님 6명, 전화 1통, 순찰 1번이 무작위 순서로 나옵니다. 새로 시작할 때 `RunPlanner`가 7일치 배치를 한 번에 정해 저장 파일에 넣습니다. 나오는 NPC도, 각 NPC의 대사 변형도 무작위이고, 회차 최소 등장(괴물 4, 미성년자 2, 수상한 전화 2, 윤 간호사 4, 박 대리 2, 최 기사님 2, 5일차부터 CCTV에 비치지 않는 괴물 1), 난이도 표, 위장 단골 규칙을 지킵니다. 매일 수칙이 하나씩 늘어납니다(R02~R09).

1일차 수칙

- 미성년자에게 술·담배를 팔지 말 것.
- 형광등 아래에서 그림자가 없는 손님에게는 아무것도 팔지 말고, 비상벨을 누를 것.
- (숨은 수칙) 문이 열릴 때 차임 소리가 나지 않는 손님은 사람이 아니다.

## 폴더 구조

```
Assets/
├─ Art/Materials/        매장 머티리얼 (기본 도형용)
├─ Editor/
│  ├─ SceneBuilder.cs    기본 도형으로 3D 매장 씬 생성
│  ├─ DataCheck.cs       JSON 데이터 검증
│  └─ Snapshot.cs        계산대 시점 PNG 캡처
├─ Resources/Data/
│  ├─ days/              날짜별 구성 (슬롯, 난이도, 브리핑/정산 ID)
│  ├─ events/            손님(NPC 대사 변형)·전화·브리핑·정산 데이터
│  ├─ npcs/              NPC 정의 (단골·미성년자·함정·일반·닮은 것)
│  ├─ endings/           엔딩 9개
│  ├─ anomalies/         순찰 이상현상 13종
│  ├─ cigarettes/        담배 진열장 상표 40종 (가상의 이름)
│  ├─ (Characters/)      손님 모델 프리팹 (선택, 아래 '실제 사람 모델로 바꾸기')
│  └─ rules/             수칙
├─ Scenes/Main.unity
Docs/RULES.md            7일 회차 규칙 (합의한 규칙 전체)
└─ Scripts/
   ├─ Core/
   │  ├─ GameController.cs  하루 흐름, 판정, UI
   │  ├─ DataRepository.cs  JSON 로드 + 세이브 파일
   │  ├─ Models.cs          데이터 스키마
   │  ├─ RunPlanner.cs      7일 회차 손님 배치 + 규칙 검사
   │  └─ RunRules.cs        회차 규칙 값, 엔딩 판정, 누적값 갱신(RunTracker)
   └─ World/
      ├─ StoreWorld.cs      3D 연출 (입장/퇴장, 조명, 그림자, 소리, CCTV)
      ├─ StoreWorld.Aftermath.cs  오판의 결과 연출 (돌아보는 괴물, 문밖·통로에 선 것, 배드 엔딩 장면)
      ├─ StoreWorld.Patrol.cs  순찰: 매장 걷기, 이상현상 연출, 조준 보조, 신고 판정
      ├─ StoreLayout.cs     매장 배치 (가로 12m × 깊이 12m: 벽 진열대, 곤돌라 두 줄, 냉장고, 껌·사탕 진열대, 온수기, 냉동고, 창고 문, CCTV)
      └─ CounterCamera.cs   계산대 시점 카메라
```

## 콘텐츠 추가하기

새 날짜나 손님은 **JSON 파일을 추가하는 것만으로** 늘릴 수 있습니다. 코드를 고칠 필요는 없습니다.

- **이벤트** (`Resources/Data/events/*.json`): ID 규칙은 `D{날}_{순번}_{이름}`입니다.
  - `type`: `normal` / `regular` / `trap` / `mimic` / `disguise` / `event` / `briefing` / `settle` / `finale`(그 날 모든 슬롯 뒤의 마지막 손님, 날짜 JSON의 `finale` 후보 중 하나)
  - `npc`: 이 대사 변형의 주인 NPC (`Data/npcs`). 2~7일차 무작위 배치는 이 값으로 NPC를 묶습니다. NPC마다 변형이 3개 이상 있어야 합니다.
  - `trap` / `minor` / `suspicious`: 함정 손님 / 미성년자 / 받으면 안 되는 전화. `items[].restricted`는 술·담배입니다.
  - `kindness`: 친절 행동 버튼 (윤 간호사). `dialogue.ask_last`: 위장 단골이 `지난번에 뭐 사셨죠?`에 하는 오답 (진짜 단골은 비워 두면 실제 지난 구매로 대답합니다).
  - `condition.day` / `condition.day_max`: 무작위 배치에서 이 변형이 나올 수 있는 날
  - 플래그에 `{day}`를 쓰면 그 날 번호로 바뀝니다 (예: `D{day}_police_called`).
  - `truth`: `human` / `mimic` / `none`. 정산 리플레이의 정답 판정에 쓰입니다.
  - `clues[].visibility`: 1(숨은 단서, 3초 응시 후 표시) ~ 3(아주 분명)
  - `outcomes.{sell,refuse,alarm,answer,ignore}`: 급여·위험도 증감, 플래그, 다음 날 후속 이벤트
  - `appearance.fx`: 3D 연출 플래그 (`no_shadow`, `no_door_chime`, `no_cctv`, `no_footprints`, `reversed_footprints`(위장 단골만), `no_footsteps`, `clock_stop`, `light_sway`, `phone_ring`)
  - `appearance.steps`: 발소리 (`plain` 운동화, `shoes` 구두, `heels` 하이힐, `boots` 작업화·장화, `slippers` 슬리퍼)
  - `appearance.sex` / `age` / `marks` / `glasses`: 신분증 사진과 3D 얼굴. `marks`는 점·흉터(`mole_left_cheek`, `scar_right_brow` 등, 좌우는 손님 기준)
  - `card`: 신분증. 비우면 외형으로 정상 신분증을 만들고, 단서는 여기에 넣습니다(`birth`에 없는 날짜, `marks`에 다른 점 위치, `type: 학생증`). `no_id: true`면 신분증을 보여 주지 않습니다.
- **날짜** (`Resources/Data/days/dayN.json`): 시간대별 슬롯을 정합니다. `fixed`는 특정 이벤트를 고정하고, `pool: "customer"` / `pool: "phone"`은 회차 배치에서 손님·전화를 꺼냅니다. 그 밖의 `pool`과 `tags`는 조건에 맞는 이벤트 중 하나를 무작위로 고릅니다. `difficulty`의 `mimics`/`mimics_max`, `traps`/`traps_max`는 범위, `clue_visibility`는 그 날 단서 표시의 상한입니다.
- **수칙** (`Resources/Data/rules/*.json`): `day` 이후부터 수칙 노트에 표시됩니다. 노트에는 요약(`title` 짧은 제목, `act` 할 일 — alarm/refuse/nosale/ignore/patrol/note, `points` 짧은 항목들)이 할 일별로 묶여 나오고, `text`(원문)는 화면에 나오지 않습니다. `hidden: true`인 수칙은 노트에 나오지 않습니다.

데이터를 추가한 뒤에는 **Tools > Check Data**로 스키마와 손님 수를 확인하세요. 회차 배치 2,000개를 만들어 규칙 위반과 엔딩 도달 가능성도 같이 검사합니다.

## 렌더링 (URP)

URP(Universal Render Pipeline)로 그립니다. 설정 파일은 `Assets/Art/Rendering/`에 있습니다.

- `URP_Asset`: 그림자 거리 25m, 추가 조명(계산대 형광등) 그림자와 부드러운 그림자 켬, HDR, MSAA 4x
- `URP_Renderer`: Forward+ (조명 개수 제한 없음)
- `NightShift_Volume`: 후처리. ACES 톤매핑, 형광등 번짐(Bloom), 차갑고 약간 초록빛인 화이트밸런스, 비네트, 필름 노이즈. 분위기를 바꾸려면 이 파일의 값을 고치면 됩니다.

색 공간은 선형(Linear)입니다. URP는 빛이 거리 제곱으로 줄어서, `SceneBuilder`의 조명 세기에 URP 보정값(`UrpSpotScale`, `UrpPointScale`)을 곱합니다. 매장을 다시 만들려면 **Tools > Setup URP (Rebuild Scene)**를 실행합니다.

## 실제 사람 모델로 바꾸기

손님은 기본 도형으로 만들어지지만, 모델 프리팹을 넣으면 코드 수정 없이 그 모델로 바뀝니다.

1. 사람 모델을 준비합니다. 스캔 인물 에셋(Renderpeople 등)이나 MakeHuman으로 만든 모델에 Mixamo로 뼈대와 `Idle`·`Walk` 동작을 붙이면 됩니다. 상업적 사용 조건을 확인하세요.
2. Unity로 가져와 Rig를 **Humanoid**로 설정합니다. 발이 원점, 앞이 +z, 키 약 1.7m가 기준입니다. 단위가 잘못된 모델(100배 등)은 실행할 때 1.7m로 맞춥니다.
3. Animator Controller에 **float 파라미터 `Speed`**를 만들고 `Speed > 0.1`이면 `Walk`, 아니면 `Idle`로 전환합니다. 게임이 걸을 때 이동 속도(m/s, 비상벨에 도망칠 때는 3.2), 서 있을 때 0을 넣습니다. 위치는 게임이 직접 옮기므로 루트 모션은 쓰지 않습니다.
4. 프리팹을 `Assets/Resources/Characters/`에 넣습니다. 이름으로 누구의 모델인지 정합니다.
   - **이벤트 ID** (`D2_N31_yoon_blood.prefab`): 그 대사 변형에만 씁니다.
   - **NPC ID** (`park.prefab`): 그 NPC의 모든 변형에 씁니다. 이벤트 ID 모델이 없을 때 씁니다.
   - **`clerk.prefab`**: CCTV에 비치는 점원(나)입니다. 없으면 `clerk.bytes`(편의점 조끼를 입은 알바생 3D 모델)를 씁니다.

| NPC ID | 넣는 방법 |
| --- | --- |
| `park`, `yoon`, `choi` | NPC ID 하나로 넣습니다. 위장 단골도 이 모델을 써야 진짜와 똑같이 보입니다. **위장 이벤트 ID로 따로 만들지 마세요.** |
| `student`, `highschooler`, `drunk`, `halloween`, `rider`, `hiker`, `collegian`, `parcel`, `gosi`, `grandma`, `smoker` | 변형마다 같은 사람이면 NPC ID, 옷차림이 많이 다르면 이벤트 ID로 넣습니다. |
| `shadow`, `idcard`, `salt`, `echo`, `cctv`, `silent` (괴물) | 변형마다 다른 사람이므로 **이벤트 ID**로 넣습니다. |

그림자 없음, CCTV에 안 비침, 발자국, 발소리 같은 연출은 모델에도 그대로 적용됩니다. 모델이 없는 손님은 기본 도형으로 나옵니다.

## 에디터 도구

| 메뉴 | 배치 모드 | 설명 |
| --- | --- | --- |
| Tools > Build Main Scene | `-executeMethod SceneBuilder.Build` | 3D 매장 씬 생성 |
| Tools > Check Data | `-executeMethod DataCheck.Run` | JSON 데이터 검증 + 회차 시뮬레이션 |
| Tools > Check Runs | `-executeMethod DataCheck.Runs` | 회차 시뮬레이션만 |
| Tools > Setup URP (Rebuild Scene) | `-executeMethod RenderSetup.Run` | URP 설정 적용, 매장 씬 다시 만들기, 계산대 시점 캡처 |
| (배치 모드 전용) | `-executeMethod PatrolCheck.Run` (`-quit` 없이) | 순찰 검사: 이상현상 화면 캡처와 신고 판정 확인 |
| Tools > Snapshot Counter View | `-executeMethod Snapshot.Run` | 계산대 시점 캡처 (그래픽 장치 필요) |

## 저장

진행 상황은 `Application.persistentDataPath/save.json`에 저장됩니다. 하루를 시작할 때와 퇴근할 때 자동으로 저장되고, 타이틀 화면의 **이어하기**로 불러올 수 있습니다.

## 진행 상황

- [x] 1일차 데이터 (이벤트 12개, 수칙 3개)
- [x] 하루 흐름: 브리핑 → 근무 → 정산 → 저장
- [x] 기본 도형 3D 매장과 연출 (그림자, 차임, CCTV와 CCTV 속 점원, 형광등, 발자국, 신발별 발소리, 벽시계)
- [x] 위험도와 배드 엔딩
- [x] 2~7일차 콘텐츠 (NPC 20명, 손님 대사 변형 78개, 전화 11개, 수칙 R02~R09)
- [x] 무작위 회차 배치와 위장 단골, 윤 간호사 호감도
- [x] 엔딩 9개 (우선순위 판정)
- [ ] 아트, 사운드, 정식 UI
