# 리팩토링 점검 (12-11)

코드는 바꾸지 않고 읽기만 했습니다. 줄 번호는 12-11 main(4132aa5) 기준입니다.

## 한눈에

| 항목 | 지금 |
| --- | --- |
| 게임 코드 | Scripts 32.6k줄 (World 19.8k · Core 7.8k · UI 4.8k), Editor 7.6k줄, Tools 파이썬 약 8k줄 |
| 가장 큰 덩어리 | `partial class StoreWorld` 58개 파일, `partial class GameController` 35개 파일 |
| 빌드 크기 | 674.8MB (build93.log). 그 가운데 그림이 400MB(77%) |
| 캐릭터 한 벌 | 빌드의 약 300MB: 겉 그림 108 + 노멀 맵 108 + 마스크 27 + 메시 58 |
| 저장소 | .git 990MB. 묶이지 않은 객체가 652MB |

결론부터 말씀드리면:

- **코드 줄 수는 크게 줄지 않습니다.** 지울 것과 겹친 것을 다 정리해도 C# 약 1.2k줄, 파이썬 약 1k줄입니다. 전체의 3~4% 정도입니다.
- **효과가 큰 것은 두 가지입니다.**
  - 구조: 거대한 두 partial 클래스에서 따로 사는 부분 몇 개를 떼어 냅니다.
  - 빌드 크기: 캐릭터 그림 설정, 얼굴 사진 압축, 글꼴 줄이기로 100MB 넘게 줄일 수 있습니다.

## 먼저 알아 둘 위험 두 가지

1. **바깥 봇이 이름으로 접근합니다.**
   - `D:\sdgen\playproj\Assets\Scripts\PlayBot.cs`(5,082줄)는 GameController와 StoreWorld의 private 필드·메서드를 문자열 이름으로 534번 찾습니다.
   - 그래서 이름을 바꾸거나 다른 클래스로 옮기면 컴파일 오류 없이 봇만 조용히 깨집니다.
   - 이미 없는 `dayPay`·`homePay` 도 아직 찾고 있습니다(PlayBot.cs:838).
   - 떼어 낼 때는 StoreWorld에 같은 이름의 전달 멤버를 남기거나, PlayBot을 함께 고쳐야 합니다.
2. **랜덤 호출 순서가 바뀌면 안 됩니다.**
   - 섞기(shuffle)는 5곳에 따로 있습니다(RunPlanner.cs:306, RunRules.cs:456, Police.cs:307, Scares.cs:197, GameController.cs:820). 하나로 합칠 때 각 자리의 난수원과 호출 순서를 그대로 지켜야, 시드가 같은 회차가 같게 나옵니다.
   - 확인은 DataCheck의 2,000 시드 실행으로 합니다.
   - `StableHash` 두 개(Banknotes.cs:113, IdCards.cs:179)는 공식이 다릅니다. 합치면 지폐 번호와 신분증이 바뀌므로 합치지 않습니다.

## 1. 지우기만 하면 되는 것 (위험 거의 없음)

**C# 안 쓰는 코드** (저장소와 PlayBot 둘 다 grep 해서 확인)

- 아무도 부르지 않는 메서드:
  - `Lang.NameOf` (Lang.cs:76)
  - `TrayCount` (GameController.Handover.cs:62)
  - 인자가 하나인 `ForceSetPiece` (GameController.SetPiece.cs:434)
  - `ErrandWalking` (StoreWorld.Errand.cs:27)
  - `ClockText` (StoreWorld.Pos.cs:58)
  - `CounterCamera.Pitch` (:29)
  - `ProceduralWalk.ExtraIn` (Hands:188)
  - `DropAll` (Hands:353-365)
- 쓰기만 하고 읽지 않는 필드:
  - `GameState.yoon_gift_day` (Models.cs:539). 로맨스를 지울 때 남은 것입니다.
  - `shadowMeAim` (ShadowMe:28)
  - `sfTarget` (Storage:325)
- `Won`의 `signed` 인자 (GameController.cs:789): true로 부르는 곳이 없습니다.
- 정산 영수증의 "합계" 줄과 빨간 음수 그리기 (Screens.cs:1267-1276): 급여를 뺀 뒤로는 그릴 일이 없습니다.
- 캐릭터가 아직 프리팹이던 때의 코드: `CharacterTools.cs`(36줄)와 `StoreWorld.MakeFaceSpots`(Faces.cs:189-215). 지금 캐릭터는 `.bytes` 파일이고, `FaceAnchor`는 실행 중에 만듭니다(CharacterModels.cs:159).
- 빈 폴더: `Scripts/Clues`, `Scripts/Customers`, `Scripts/Rules`, `Art/Backgrounds`, `Art/Customers`, `Art/UI`, `Audio`, `Prefabs`
- 에디터 코드에서 하는 일이 없는 줄:
  - StoreShapes.cs:303-304 `bottom`
  - StoreGoods.cs:639: 이미 지운 콜라이더를 또 지웁니다.
  - SceneBuilder.cs:263-264: 재질을 또 넣습니다.
  - StoreStreet.cs:76: 위치를 또 정합니다.

**JSON 필드 가운데 코드가 읽지 않는 것** (Models.cs)

| 필드 | 들어 있는 파일 |
| --- | --- |
| `Appearance.outfit` (:20) | 91개 |
| `Replay.focus` (:287) | 91개 |
| `EventData.placeholder` (:317) | 7개 |
| `DayData.new_rules` (:398) | 7개 |
| `NpcData.facts` (:425) | 4개. 한국어라 번역 거리로도 잡힙니다 |
| `EndingData.priority` (:435) | 8개. 실제 엔딩 순서는 RunRules.cs:612-625 에 고정되어 있습니다 |
| `Outcome.followup` (:255) | 없음 |

**파이썬과 생성물**

- 첫 세대 캐릭터 파이프라인: `make3d.py`(471줄), `gen_body.py`, 그리고 이 둘만 쓰는 `body_template.png`, `picks_body.json`
  - 아무 데서도 참조하지 않습니다.
  - 지금 다시 만드는 순서는 CREDITS.md:11 의 `gen_npc → cache_recon → body_eyes → build_npc` 입니다.
- `contact_sheet.jpg`(452KB): 아무 데서도 참조하지 않습니다.
- `Tools/lang/wrap_strings.py`(359줄): 12-07에 한 번 돌린 변환입니다. 지금은 LangCheck가 같은 것을 확인합니다.
- 저장소에 들어간 numba 캐시: `Tools/portraits/__pycache__/npr._ras-2.*` 3개
- `.gitignore`에 `__pycache__/` 가 없습니다.

**남겨 둘 것**

- `MakeMixer.cs`, `sound_build_1210.py`: 어떻게 만들었는지 남긴 기록입니다(Mix.cs:4, Sounds/CREDITS.md).
- 팔·목 등 메시 패치 스크립트: 캐릭터를 다시 만들 때 필요합니다.

## 2. 겹친 코드를 도우미 하나로 (줄 수 효과)

### StoreWorld (약 450줄)

| 무엇 | 몇 번 | 어디 | 바꿀 것 |
| --- | --- | --- | --- |
| 보이는지 판정 (화면 안 + 가리는 것 없음) | 13가지 이상. RaycastAll 반복 8번 | CounterPiece:81, OutsideFear:302, SetPieceMore:57, Watchers:173, Scares:228, SetPiece:434, Stalker:58·77, Storage:389, WalkIn:137, ShadowMe:114 … | `OnScreen(cam,p,margin)` + `LineClear(from,to,ignore)` (RaycastNonAlloc) |
| CCTV 유령 띄우기·치우기 | 5번 | BellTrace:64, CounterPiece:158·206·270, Scares:185 | `CctvGhost` 한 쌍 |
| 모니터를 보았나 | 3번 | CounterPiece:189, SetPieceMore:76, BellTrace:77 | `MonitorLooked(maxAngle)` |
| 불 꺼짐 앞부분 (지직·깜빡·끔) | 4번 | SetPiece:97·157, CounterPiece:361, Frights:176 | `FlickerOut(above, sec)` |
| 켜졌다 꺼지며 드러내기 | 5번 | SetPiece:128·178·372, Frights:283, CounterPiece:417 | `StrobeReveal(...)` |
| 손님 나가는 걸음 | 6번 | StoreWorld.cs:919, Senior:50, Queue:208, Police:67, Aftermath:155, Delivery:366 | `WalkExit(c, speed, prints)` |
| 그림자 없는 쿼드 | 9번 | Endings:296·323·332·343, Police:96, Pos:22, PatrolLead:39, Props:283, Commute:628, RiskSigns:197·255 | 이미 있는 `Card`(OutsideFear:105)를 씁니다 |
| 출근길·바깥 순찰·심부름 걷기 | 안개 저장, 발소리 박자, 걷기 시작 | Commute:77·173, Outside:91, Patrol:325, Errand:98 | 공용 걷기 도우미 |
| 작은 것 | | `Flat`=`FlatDistance`, `PlaceY`=`GroundAt`, 같은 색 11번 | 하나로 |

### GameController·Core·UI (약 220줄)

- 위험도 올리기 `state.risk = Mathf.Clamp(state.risk + X, 0, RiskLimit)`
  - 10번 있습니다.
  - `AddRisk(n)` 하나로 바꿉니다.
- 위험도 한도 → 정전 → 배드 엔딩
  - 2번 있습니다(GameController.cs:561, :579). 한쪽만 `world`가 null인지 확인합니다.
  - `TryBadEnding()` 하나로 바꿉니다.
- DataRepository
  - "폴더 읽기 → 확인 → 넣기"를 9번 되풀이합니다(:25-78).
  - `Translate`·`CollectText`도 같은 13개 목록을 다시 적습니다.
  - 표 하나로 세 곳을 돌리면, 새 데이터 종류를 번역에서 빠뜨릴 수 없습니다.
- 명령줄 인자 읽기
  - 10곳 넘게 따로 읽습니다.
  - 같은 함수가 GameSettings.cs:48 과 BuildGame.cs:84 에 똑같이 있습니다.
  - `CmdArgs.Has/Get` 하나로 바꿉니다.
- "HH:MM + 분" 시계 계산
  - 3번 있습니다.
  - 자정을 넘길지가 다르므로 인자로 받습니다.
- RunPlanner
  - 날짜 창(`day`/`day_max`) 확인 3번 → `Condition.Allows(d)`
  - `Max(x, x_max)` 9번 → `Difficulty` 속성
  - 단골 셋 따로 세기 → 몫 표
- IMGUI 화면(`Ui` 툴킷은 이미 잘 되어 있습니다):
  - 휴대폰 틀: 5번 (Phone, Home, Endings, SetPiece:386·424)
  - `GUI.color` 투명도 손으로 바꾸고 되돌리기: 18번 → `using (Ui.Alpha(a))`
  - 끝 화면 제목+가운데 버튼: 4종 (`W / 2 - 160` 6번)
  - 종이 한 장 그리기: 5번
  - 대사 넘기기: 클릭과 키에 두 번 적혀 있습니다(Screens.cs:134-148, :179-196).

### 에디터 (약 260줄, 게임 크기에는 영향 없음)

- 상자·쿼드 만들기
  - SceneBuilder의 `Box`와 `Prim`(280-312)은 한 줄도 다르지 않습니다.
  - 그림자 없는 쿼드는 에디터에 6번, 실행 코드에 9번 있습니다.
  - 런타임 `Prims` 하나로 에디터와 게임이 함께 씁니다. `StoreWorld.Part`는 얇게 감싼 채로 둡니다.
- 텍스처 재질: 10번. 묶음 만들기 `new GameObject(..).transform` + `SetParent`: 43번
- 순찰 종류 목록이 4곳에 따로 있습니다
  - 게임 GameController.SetPiece.cs:71 과 DataCheck·FearCheck에 있습니다.
  - RunRules로 옮기면 검사와 게임이 늘 같습니다.
- 확인 도구
  - PNG로 찍기 4번, `repo.Load()` 7번
  - DataCheck는 문제가 있어도 0으로 끝납니다. `Finish(tag, problems)`로 실패 코드를 돌려주게 합니다.

### 파이썬 (약 80줄)

- CHR1 파일 읽기 7번, 쓰기 4번 → `chr_io.py`에 모읍니다. 한 명으로 바이트가 같은지 확인합니다.
- 다듬기(smoothing) 함수 4쌍, `height_of` 2개, 긴 머리 목록 6개
  - 긴 머리 목록 가운데 hairgrow는 f_36(모자)을 뺐습니다. 일부러 뺀 것인지 확인해야 합니다.
- `D:/game` 경로를 박아 둔 스크립트가 8개입니다.

## 3. 따로 떼어 낼 것 (모듈화)

**StoreWorld에서**

| 무엇 | 크기 | 엮임 |
| --- | --- | --- |
| **소리 합성 → `SynthClips`** | `static AudioClip` 함수 47개, 22개 파일에 919줄, 정적 필드 63개 | 인스턴스 상태를 쓰지 않습니다. 기계적으로 옮기면 됩니다. 딕셔너리 캐시로 약 150줄이 줄어듭니다 |
| 버스·차 → `VehicleBuilder` | Bus 395 + Car 117 + `BuildCar` | `storeRoot`·`Part`·재질 함수만 씁니다. 흩어진 재질 함수(LitBase, ArtLit, Bus*, Flat)도 `WorldMats`로 모읍니다 |
| 음악 → MonoBehaviour | 281줄, 멤버 30개 | 바깥 상태 4개만 읽습니다 |
| 위험도 체감(RiskSigns+Watchers) | 683줄, 멤버 약 76개 | 조명 상태를 읽습니다. 봇 때문에 전달 멤버를 남깁니다 |
| 잡무 도구(ChoreTools) | 460줄 | 입구 4개를 Chores만 부릅니다 |

OutsideFear(812줄)는 엮인 곳이 27개라 뒤로 미룹니다. 그 안의 공용 도우미(`Card`, `Art*`, `FindBone`)만 먼저 빼낼 수 있습니다.

**GameController에서**

| 무엇 | 크기 | 엮임 |
| --- | --- | --- |
| **수칙 노트** | Screens.cs:1303-1708, 약 405줄, 필드 11개, 메서드 약 20개 | `repo.Rules`·`state.day`·인수인계 상태만 읽습니다. 첫 번째로 떼기 좋습니다 |
| 돈통 인수인계 | Handover 128 + HandoverScreen 264 | 필드 약 8개 |
| 담배 진열장 | 약 90줄, 필드 6개 | `log`·`state.day`·`world.ShowCigarettes` |
| 메신저·휴대폰 | 354줄 | `phoneOpen`·`phase`·`current` |

- 계산대 패널 bool 6개(`rackOpen`, `cardOpen`, `billsOpen`, `talkOpen`, `reqOpen`, `transitOpen`)
  - 지금은 서로 겹치지 않게 손으로 맞춥니다.
  - enum 하나로 바꿀 수 있습니다. 다만 봇이 이 이름들을 읽으므로 함께 고쳐야 합니다.
- Core 폴더에 IMGUI 그리기 코드가 섞여 있습니다: SetPiece.cs:376·414, Threat.cs:252-330, Police.cs:419.

## 4. 실행 중 낭비

**확인한 것**

- **녹음본이 있는 소리도 먼저 합성합니다**
  - `MakeClip`(Scares.cs:722)은 호출하는 쪽이 샘플 버퍼를 다 만든 뒤에야 녹음본이 있는지 봅니다.
  - 20개 가운데 13개는 Resources/Sounds에 녹음본이 있습니다. 그래서 그 연출이 처음 나올 때마다 버릴 계산으로 잠깐 멈춥니다.
  - 합성 함수 맨 앞에서 `Recorded(name)`를 먼저 보면 됩니다.
- 매 프레임 메모리를 새로 잡는 곳
  - `UpdateChoreAim`: 매 프레임 `new ChoreSpot`과 `new List` (Chores.cs:154)
  - `UpdateStalkerDim`: `new List` (StalkerDim:91)
  - `StalkerSeen`·`SeenThroughFridge`: 매 프레임 `RaycastAll`
- 매 프레임 `GetComponentInChildren`: Commute:273, Senior:88
- 실행 중에 만든 재질·메시를 풀지 않습니다
  - `BuildBus`는 출근길마다, 그리고 어두운 버스 연출마다 새로 만듭니다.
  - `CarScare`도 연출마다 재질과 메시를 새로 만듭니다.
  - `RoundMesh.ToMesh`는 `DontSave`라 내려가지 않습니다.
  - 장면을 다시 읽지 않으므로 하루하루 쌓입니다. 양은 크지 않습니다.

**그럴 것 같은 것**

- 발소리와 놀람 소리(`PlayFoot`, `ScareSound` 116곳)는 매번 AudioSource가 달린 GameObject를 만들고 지웁니다. 작은 풀(pool)을 두면 됩니다.
- 깜빡임 중에는 매 프레임 `SetLights`를 부릅니다. 0.5를 넘나들 때마다 라이트맵을 통째로 바꿉니다(StoreWorld.cs:1323, :1359).

## 5. 빌드·저장소 무게 (코드 밖이지만 효과가 가장 큼)

- 캐릭터 그림 (40명 + 점장·경찰 등)
  - 겉 그림(`_tex`)과 노멀 맵(`_nrm`)이 둘 다 2048×1024 BC7이고, 장마다 2.7MB입니다.
  - 노멀 맵을 1024로 내리면 108MB가 27MB가 되어 **약 81MB가 줄어듭니다.**
  - 겉 그림도 손님용(f_*)만 1024로 내리면 약 80MB가 더 줄어듭니다. 다만 계산대 앞 얼굴이 흐려질 수 있어 화면 비교가 필요합니다.
- 얼굴 사진 (`Resources/Faces`, 42장)
  - 압축하지 않은 채(textureCompression 0) 빌드에 28.7MB로 들어갑니다.
  - 신분증에서 픽셀을 읽어서 Readable이 켜져 있으므로, 압축 형식은 확인한 뒤 고릅니다.
- 글꼴 25.6MB
  - NotoSerifKR 13.6MB, NotoSansKR 6MB, NotoSansKR-Bold 6MB입니다.
  - 쓰는 글자(완성형 2,350자 + 영문 + 데이터에 나오는 글자)만 남기면 각각 1~2MB가 됩니다.
  - `Tools/fonts/instance.py`에 subset 단계를 붙이면 됩니다.
- 캐릭터 메시 `.bytes` 58MB: 위치·노멀을 half로 줄이면 절반쯤 됩니다. 형식이 바뀌므로 나중에 할 일입니다.
- `BuildGame.cs:50` `BuildOptions.None`: LZ4HC로 바꾸면 설치 크기가 조금 줄어듭니다. Steam은 내려받을 때 따로 압축합니다.
- 저장소 무게
  - 생성 메시 `StoreGoods.asset`·`StoreBoxes.asset`(YAML 15~20MB)이 장면을 다시 지을 때마다 다시 커밋됩니다. 역사에 각각 133MB와 111MB가 쌓였습니다.
  - `git gc`를 하면 묶이지 않은 652MB가 줄어듭니다.
  - 아직 커밋하지 않은 `Docs/store/trailer`(108MB)는 커밋하지 않거나 LFS로 넣습니다. git-lfs는 깔려 있지만 쓰지 않고 있습니다.

## 그 밖에

- README가 옛 내용입니다: 급여 −2,000원, 숨겨진 로맨스, 엔딩 9개.
- 엔딩 휴대폰의 "새벽은행 … 급여가 입금되었습니다" 카드(EndingsScreen.cs:166)는 12-09 급여를 뺄 때 일부러 남긴 이야기 장면입니다(금액 없음). 그대로 둡니다.
- 급여 감점을 아직 지금 규칙처럼 적은 주석이 있습니다: Delivery.cs:5·8, Models.cs:73, Threat.cs:15, RunRules.cs:546, StoreWorld.Chores.cs:4, StoreWorld.Errand.cs:9, DataCheck.cs:251·1252.
- `RunPlanner.Check`(877-982)의 개발용 로그 32개가 `Lang.F`로 감싸여 있어서 번역 대상에 들어갑니다.

## 권하는 순서

1. **지우기**(1장)와 README·주석 정리. 위험이 거의 없습니다. 확인은 DataCheck와 컴파일로 합니다.
2. **소리 합성 떼어 내기 + 녹음본 먼저 보기.** StoreWorld에서 919줄이 나가고, 처음 놀랄 때의 멈춤이 사라집니다. 확인은 SoundDump로 합니다.
3. **보이는지 판정·CCTV 유령·불 꺼짐 도우미.** 확인은 FearCheck·PatrolCheck와 봇 fear 모드로 합니다. PlayBot도 같이 고칩니다.
4. **GameController 작은 도우미**(AddRisk·TryBadEnding·CmdArgs)와 **수칙 노트 떼어 내기.**
5. **빌드 무게.** 노멀 맵 1024, 얼굴 압축, 글꼴 줄이기 순서로 합니다. 하나씩 바꾸고 계산대·신분증 화면을 이전과 비교합니다.
6. 에디터 BuildKit과 파이썬 chr_io. 게임 크기와는 상관없고 정리 효과만 있습니다. 장면을 다시 지은 뒤 Main.unity를 비교합니다.

## 결과 (12-11 밤, 권하는 순서대로 한 것)

| 커밋 | 한 일 | 확인 |
| --- | --- | --- |
| 695eb0b | 지우기(1장), README·급여 주석 정리 | 컴파일, DataCheck 문제 0 |
| ebad9f1 | 소리 합성 → `SynthClips`, 녹음본이 있으면 합성하지 않음 | SoundDump 46개 중 45개 바이트 같음(`shutter_rattle`은 원래 실행마다 다름), DataCheck 0 |
| e09c58d | `OnScreen`·`LineClear`(RaycastNonAlloc)·CCTV 유령·`FlickerOut`·`WalkOut`·`FlatQuad`, 버스·차 재질과 메시를 차와 함께 지움, 매 프레임 할당 4곳, `Flattened`(멈춘 연출 안의 깜빡임도 멈춤) | 봇 setpiece·commute·fear·scare·queue 예외 없음 (scare `out_can`·`breath` ok=False 는 12-10 에도 같음) |
| 2ec327b | `AddRisk`·`TryBadEnding`·`ClockShift`·`CmdArgs`, DataRepository 목록 한 번, `Condition.InDays`·`Difficulty.*Max`, 수칙 노트 → `UI/GameController.Notes.cs` | DataCheck 0, LangCheck missing 0 unused 0 |
| 1f5bb79 | 노멀 맵 1024, 신분증 얼굴 사진 BC7, 글꼴 줄이기(`Tools/fonts/subset.py`), LangCheck 에 글꼴에 없는 글자 | 봇 빌드 679→569MB. 같은 시드 계산대 화면 차이 없음, 얼굴 사진 평균 오차 0.44/255, 남긴 글자는 글리프 바이트까지 같음, LangCheck `font=0/3` |
| eb38a06 | `RunRules.PatrolKinds`(게임·DataCheck·FearCheck), DataCheck 는 문제가 있으면 1 로 끝남 | FearCheck FEAR 123줄 같음, DataCheck 0 |
| c66f05c | SceneBuilder `Box` = `Prim`(정육면체) | 컴파일 |

- 전체 확인(c66f05c 뒤): 컴파일, DataCheck 문제 0, LangCheck missing 0·font 0/3, PatrolCheck checked=312 failed=0, FearCheck 같음, 봇 tour 7일 끝까지(엔딩, 위험도 0, 예외 0, LANGMISS 0, 화면 296장, 4일차 오인 신고 되풀이는 "이미 기록했다").
- 줄 수: 스크립트 32,612 → 32,398줄, StoreWorld 17,642 → 16,498줄(SynthClips 로 919줄 나감), 에디터 7,619 → 7,586줄. 예상대로 줄 수보다 빌드 무게 효과가 큽니다.
- 글꼴: 26.8MB → 15.1MB. 한글 음절 11,172자는 다 남겼습니다(대사를 고쳐도 다시 할 일이 없게). 새 한자·가나·드문 기호를 쓰면 LangCheck 가 `font missing` 을 알립니다. 그때는 `subset.py` 머리말대로 원본에서 다시 만듭니다.

하지 않은 것과 까닭:

- StrobeReveal 5곳·걷기 도우미·Frights 의 FlickerScare 변형: 조명 함수·소리·자리가 곳마다 달라 묶으면 인자만 늘어납니다.
- RunPlanner 단골 몫 표: 단골마다 규칙이 다르고, 묶다가 회차 무작위 순서가 바뀔 수 있습니다.
- 출근길 `InView` 는 시야 원뿔 판정이라 `OnScreen` 과 다릅니다. SetPieceMore:182·SetPieceOutside:135 는 화면 여백이 비대칭이라 그대로 둡니다.
- 수칙 노트는 다른 클래스가 아니라 같은 GameController 의 다른 파일로 옮겼습니다. PlayBot 이 `notes*` 필드를 이름으로 40곳 넘게 읽고 써서, 필드를 옮기면 봇이 오류 없이 멈춥니다.
- IMGUI 도우미(휴대폰 틀·`Ui.Alpha`·끝 화면·종이·대사 넘기기): 모양이 곳마다 조금씩 달라 화면 비교가 필요하고, 같은 시각 다른 세션이 대화창·UI 를 고치고 있어 미뤘습니다.
- 에디터 쿼드·텍스처 재질·묶음 만들기: 자리마다 충돌체·그림자·좌표계가 달라 효과가 작고, 다른 세션이 SceneBuilder·StoreExtras·StoreDevices 를 고치는 중이었습니다.
- 파이썬 chr_io: 읽는 쪽은 이미 `chr_io.Chr` 가 있고 새 도구는 그것을 씁니다. 남은 것은 파일을 제자리에서 고치는 도구(arms·neck·hairgrow·relief)와 캐릭터를 처음부터 만드는 도구(make_npc·build_npc·heads)인데, 바이트가 같은지 보려면 캐릭터 만들기를 통째로 다시 돌려야 해서 미뤘습니다.
- 손님 겉 그림(`_tex`) 1024(약 80MB 더): 계산대 얼굴이 흐려질 수 있어 하지 않았습니다. 글꼴을 KS X 1001 한글 2,350자만 남기면 약 11MB 더 줄지만 대사를 고칠 때마다 다시 해야 합니다.
- 메시 half, `git gc`, `Docs/store/trailer` LFS: 하지 않았습니다.
- 알려진 것: 휴대폰 화면의 `LTE ▮▮▮` 의 ▮ 는 원래 Noto 에 없습니다(윈도에서는 OS 글꼴로, Steam Deck 에서는 네모로 보일 수 있습니다). 글꼴을 줄이기 전부터 그랬습니다.
