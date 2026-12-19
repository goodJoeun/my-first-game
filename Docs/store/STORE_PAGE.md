# 상점 페이지 자료 (PLAN_RELEASE 5단계, 12-09 초안)

Steamworks 상점 페이지에 그대로 옮겨 적을 글과 그림 목록입니다. 글은 Claude 초안이고, **사용자가 읽고 고친 뒤 올립니다.** 영어 글은 원어민 감수(1-4) 때 같이 봐 주세요.

- 그림 파일: `Docs/store/capsule/`(캡슐·라이브러리), `Docs/store/screenshots/`(스크린샷), `Docs/store/icon/`(아이콘, 4-2).
- 그림을 다시 만드는 법: 맨 아래 '다시 만들기'.

---

## 1. 기본 정보

| 칸 | 값 |
| --- | --- |
| 이름 | 3 AM Convenience Store (한국어 상점: 새벽 3시 편의점) |
| 개발사·배급사 | Wee Hours Studio |
| 장르 (Steam 의 장르 칸) | Indie, Simulation (공포는 태그로) |
| 지원 언어 | 한국어·영어: 인터페이스 ✔, 자막 ✔, 음성 없음 (게임에 음성 대사가 없다) |
| 플랫폼 | Windows (64비트). Steam Deck 은 키보드·마우스 전용이라 7단계 전에는 '확인되지 않음' |
| 컨트롤러 | 없음 (키보드·마우스) |
| 플레이 시간 | 처음 하는 사람 1시간 20분 ~ 2시간 어림(사람 속도 봇 76분), 데모 약 30분 (`Docs/PACING.md`) |
| 업적 | 11개 (`Core/Achievements.cs`, API 이름 그대로 등록) |
| 클라우드 | Steam Auto-Cloud (`PLAN_RELEASE` 4-3 의 경로) |

---

## 2. 짧은 소개 (상점 위쪽, 300자 이내)

**한국어**

> 새벽 3시, 한국의 어느 편의점. 야간 근무 수칙이 이렇게 까다로운 데에는 까닭이 있다. 손님의 그림자와 신분증, CCTV를 살피고 매장과 바깥 골목을 순찰하며 일곱 밤을 버텨라. 손님이 모두 사람은 아니다. 그중 하나는 당신을 닮았다.

**English**

> It's 3 AM at a convenience store in Korea, and the night-shift rulebook is strict for a reason. Check every customer's shadow, ID and CCTV image, patrol the aisles and the dark alley outside, and survive seven nights. Not every customer is human. One of them looks just like you.

---

## 3. 이 게임에 대하여 (긴 소개)

**한국어**

> **편의점 야간 근무 수칙**
>
> 1. 형광등 아래에서 그림자가 없는 손님에게는 아무것도 팔지 말고, 비상벨을 누를 것.
> 2. 발신번호가 표시되지 않는 전화는 받지 말 것.
> 3. 계산대 앞에 서 있는데 CCTV 화면에 비치지 않는 손님에게는 비상벨을 누를 것.
>
> 당신은 새벽 편의점의 새 야간 알바입니다. 점장은 근무 수칙 노트 한 권과 문자 몇 통만 남기고 연락이 닿지 않습니다. 수칙은 밤마다 늘어나고, 단골들은 어딘가 조금씩 달라집니다.
>
> **손님을 판별하세요**
> 그림자, CCTV 모니터, 신분증, 말투, 산 물건. 단서는 늘 눈에 보이는 곳에 있습니다. 사람에게는 물건을 팔고, 사람이 아닌 것은 내보내거나 비상벨을 누르세요. 미성년자에게 술·담배를 팔아도 안 됩니다.
>
> **매장과 바깥을 순찰하세요**
> 손님이 없는 새벽에는 폐기·진열·청소를 하며 매장을 돌고, 사흘째부터는 어두운 골목까지 나갑니다. 어제와 다른 것을 찾아 신고하세요. 다만 유리창 안쪽에 서 있는 사람이 누구인지는 너무 오래 보지 마세요.
>
> **틀리면 배웁니다**
> 근무가 끝나면 정산 영수증과 CCTV 리플레이가 오늘 무엇을 놓쳤는지 보여 줍니다. 위험도가 끝까지 차면 그날 밤을 처음부터 다시 합니다.
>
> **일곱 밤, 여덟 엔딩**
> 손님, 전화, 순찰의 순서는 회차마다 달라집니다. 실종된 간호사, 정체를 알 수 없는 본사 전화, 그리고 마지막 밤에 오는 손님. 당신의 판단이 쌓여 여덟 엔딩 가운데 하나가 됩니다.
>
> - 한국 편의점의 새벽: 포스기, 삼각김밥, 택배, 담배 진열장, 단골 손님
> - 점프 스케어보다 '어딘가 이상한' 공포. 3일차부터 밤마다 다른 장면
> - 한 회차 1~2시간, 다시 할 때마다 달라지는 손님과 순서
> - 한국어·영어

**English**

> **Night Shift Rules**
>
> 1. Sell nothing to a customer who has no shadow under the fluorescent lights; press the panic button.
> 2. Do not answer calls with no caller ID.
> 3. Press the panic button for a customer who is standing at the counter but does not show on the CCTV screen.
>
> You're the new night clerk at a Korean convenience store. The manager left you a rulebook and a few text messages, and hasn't answered since. Every night the rulebook grows, and the regulars seem a little less like themselves.
>
> **Judge every customer**
> Shadows, the CCTV monitor, ID cards, the way they talk, what they buy. The clues are always in plain sight. Serve the humans. Turn away whatever isn't human, or hit the panic button. And never sell alcohol or cigarettes to minors.
>
> **Patrol the store and the street**
> In the quiet hours you work through chores and walk the aisles, and from the third night you step out into the dark alley. Find what has changed since yesterday and report it. Just don't stare too long at whoever is standing behind the glass.
>
> **Learn from your mistakes**
> At the end of each shift, the receipt and a CCTV replay show you what you missed. If the risk meter fills up, you start that night over.
>
> **Seven nights, eight endings**
> Customers, calls and patrols come in a different order every run. A missing nurse, calls from a head office no one can reach, and one last customer on the final night. Your choices add up to one of eight endings.
>
> - The small hours of a Korean convenience store: the POS, triangle kimbap, parcels, the cigarette wall, the regulars
> - Horror that feels wrong rather than loud, with a different scene every night from night three
> - A 1–2 hour run, with customers and events that change each time you play
> - Korean and English

수칙 세 줄은 게임 수칙 노트의 실제 문장(R01, R03 앞 문장, R07 앞 절)이고 영어는 `en.json` 번역 그대로입니다. 수칙 글을 고치면 여기도 같이 고칩니다(상점 글이 단서를 틀리게 가르치지 않게).

---

## 4. 태그 (Steam 태그 목록에서, 앞쪽이 무겁다)

1. Horror · 2. Psychological Horror · 3. Simulation · 4. Indie · 5. Singleplayer · 6. First-Person · 7. Atmospheric · 8. Mystery · 9. Investigation · 10. Multiple Endings · 11. Choices Matter · 12. Dark · 13. Short · 14. Story Rich · 15. Surreal · 16. Exploration · 17. Realistic · 18. 3D · 19. Detective · 20. Thriller

같은 소재의 작품들이 쓰는 태그와 겹치면 '이 게임을 좋아한 사람' 칸에 같이 뜬다. 페이지를 열기 전에 Steam 의 태그 고르기 화면에서 이름이 그대로 있는지 확인합니다.

---

## 5. 성인 내용 설문 (초안, 사용자가 답함)

| 질문 | 제안 | 까닭 |
| --- | --- | --- |
| 약간의 노출·성적 내용 | 아니요 | 없음 |
| 잦은 폭력·잔혹함 | 아니요 | 괴물이 달려들어 붙잡는 장면은 있지만 상처·피를 그림으로 보여 주지 않는다 |
| 성인 전용 성적 내용 | 아니요 | 없음 |
| 일반 성인 내용 | **예** | 공포, 실종 사건, 글로 묘사한 핏자국(옷에 묻은 피), 술·담배 판매와 취객 |

일반 성인 내용 설명 (상점에 보이는 글):

- 한국어: 공포 게임입니다. 갑자기 놀라게 하는 장면, 실종 사건, 글로 묘사한 핏자국이 나옵니다. 편의점에서 술·담배를 팔고 미성년자에게 팔지 않는 것이 게임의 규칙입니다.
- English: This is a horror game with jump scares, a missing-person storyline and blood described in text. As a convenience-store clerk you sell alcohol and cigarettes, and refusing to sell them to minors is one of the rules.

**광과민 경고** (12-17, 출시 전 최적화 점검에서 빠져 있던 것): 형광등 깜빡임(초당 7번 안팎)·정전·비상벨 연출에서 화면이 번쩍입니다. 게임 안에서는 제목 화면 오른쪽 아래와 처음 켤 때 밝기 맞추기 화면에 경고와 '번쩍임 줄이기' 단추가 있습니다. 상점의 '이 게임에 대하여' 끝이나 일반 성인 내용 설명 끝에 같은 글을 붙입니다:

- 한국어: 광과민성 경고: 깜빡이는 조명과 번쩍이는 화면이 나옵니다. 설정 › 화면 › 번쩍임 줄이기로 부드럽게 바꿀 수 있습니다.
- English: Photosensitivity warning: this game contains flickering lights and flashing images. You can soften them in Settings › Display › Reduce Flashing.

---

## 6. AI 사용 고지 (초안, 사용자가 확인)

Steam 의 'AI 생성 콘텐츠' 설문에 적을 글입니다. **미리 만든 것(Pre-Generated)** 만 있고, 게임 중에 새로 만드는 것(Live-Generated)은 없습니다.

- 한국어: 손님·인물 얼굴과 신분증 사진, 3D 인물 형상, 상품 포장 그림, 일부 공포 연출 그림은 AI 이미지 생성 모델(RealVisXL, TripoSR)로 미리 만든 뒤 다듬었습니다. 게임의 글과 영어 번역, 코드는 AI(Claude)의 도움을 받아 쓰고 개발자가 고쳤습니다. 게임을 하는 동안 AI 로 새로 만드는 것은 없습니다.
- English: Customer and character faces, ID photos, 3D character shapes, product packaging art and some horror scene images were pre-generated with AI image models (RealVisXL, TripoSR) and then edited. The game's text, its English translation and its code were written with the help of an AI assistant (Claude) and edited by the developer. Nothing is generated by AI while you play.

**사용자가 정할 것**: 게임 안 크레딧의 'AI 사용 안내'는 지금 그림만 적는다. 상점 고지에 글·번역·코드를 적기로 하면 게임 안 크레딧도 같게 고친다(번역 두 줄). Steam 설문의 지금 문구가 코드 도움까지 적게 하는지는 제출할 때 설문 화면에서 확인합니다.

---

## 7. 시스템 요구 사항 (초안, 4-5 뒤 확정)

| | 최소 | 권장 |
| --- | --- | --- |
| 운영체제 | Windows 10 64비트 | Windows 10/11 64비트 |
| 프로세서 | (4-5 에서 잼) | (4-5 에서 잼) |
| 메모리 | 8 GB RAM (어림) | 16 GB RAM |
| 그래픽 | DirectX 11 (내장 그래픽 노트북에서 '낮음' 품질 확인 뒤 적음) | (4-5 에서 잼) |
| 저장 공간 | 1 GB (출시 빌드 약 400 MB, 12-17 LZ4HC 압축) | 1 GB |

---

## 8. 그래픽 자료 (Steamworks 규격, 12-09 확인)

| 자료 | 크기 | 들어갈 것 | 파일 |
| --- | --- | --- | --- |
| Header Capsule | 920×430 | 게임 그림 + 로고만 | `capsule/header_capsule_*.jpg` |
| Small Capsule | 462×174 | 로고가 거의 가득 | `capsule/small_capsule_*.jpg` |
| Main Capsule | 1232×706 | 게임 그림 + 로고만 | `capsule/main_capsule_*.jpg` |
| Vertical Capsule | 748×896 | 게임 그림 + 로고만 | `capsule/vertical_capsule_*.jpg` |
| Page Background (선택) | 1438×810 | 분위기만 | `capsule/page_background.jpg` |
| Library Capsule | 600×900 | 로고(+부제) 말고 글 없음 | `capsule/library_capsule_*.jpg` |
| Library Header | 920×430 | 제목 말고 글 없음 | `capsule/library_header_*.jpg` |
| Library Hero | 3840×1240 PNG | **글 없음**, 가운데 860×380 안에 중요한 것 | `capsule/library_hero.png` |
| Library Logo | 너비 1280 또는 높이 720, PNG 투명 | 로고만 | `capsule/library_logo_*.png` |
| Shortcut Icon | 256×256 ICO | 로고·그림 | `icon/shortcut_icon.ico` |
| App Icon | 184×184 JPG | | `icon/community_icon_184.jpg` |
| Client Icon | 16·32 ICO | | `icon/client_icon.ico` |
| 스크린샷 | 1920×1080 이상, 5장 이상 | 게임 화면만(설명 글·수상·콘셉트 그림 안 됨), 4장 이상은 모든 연령 | `screenshots/` |

- 캡슐에 넣으면 안 되는 것: 리뷰 점수, 수상, 할인, '찜하세요' 같은 말, 다른 게임. 모든 캡슐은 PG-13 그림.
- `_en`·`_ko`: 기본(영어)과 한국어 상점용. Steamworks 에서 언어마다 따로 올릴 수 있다.

---

## 9. 스크린샷 (게임 화면, 봇 `-botclean`)

`screenshots/ko/`, `screenshots/en/` 에 1920×1080 열 장씩(같은 차례). Steam 은 앞 네 장이 검색·찜 목록에 먼저 보이므로 **판별(사람이 아닌 손님) → 바깥의 무서움 → 규칙 → 나를 흉내 내는 것** 차례로 두었습니다. 글·단추가 있는 장면은 언어마다 따로 찍었고, 글 없는 장면(-botclean)은 두 언어가 같은 그림입니다. 간판·매장 안내문은 분위기라 영어판에서도 한국어 그대로입니다(RULES 언어 항목).

| # | 파일 | 장면 | 글 | 원본 |
| --- | --- | --- | --- | --- |
| 1 | `01_shadowless` | 1일차 마지막 손님(그림자 없는 손님. 발밑은 대화창에 가려 이 한 장에는 안 보인다). 관찰 칸 '비가 오지 않는데 접힌 우산을 들고 있다', 계산·거절·비상벨 셋 중 고르기 | 계산대 화면 | 7일 투어(영어는 1일차만 다시) |
| 2 | `02_someone_inside` | 길 건너에서 본 새벽편의점. 매장 불이 꺼졌다 돌아오자 유리 안에 검은 사람이 서 있다 | 없음 | 바깥 놀람 4K |
| 3 | `03_rulebook` | 수칙 노트(4일차까지 쌓인 규칙 쪽) | 노트 | 화면 투어 |
| 4 | `04_my_face_posters` | 워크인 잡무에서 돌아오니 매장 유리를 빽빽하게 덮은 **내 얼굴** 실종 전단, 바닥에 발자국 | 없음(전단은 언어별) | 워크인 6일차, 영어 4K |
| 5 | `05_runner` | 바깥 골목, 횡단보도를 건너 달려온 사람이 바로 앞에서 고개를 꺾는다 | 없음 | 바깥 놀람 4K |
| 6 | `06_id_check` | 신분증 사진과 손님 얼굴(점 자리)을 맞춰 보는 계산대 | 계산대 화면 | 화면 투어 |
| 7 | `07_patrol_stalker` | 7일차 매장 순찰, 진열대 앞에 선 검은 사람(등 뒤의 형체) | 없음 | 7일 투어 |
| 8 | `08_glass_writing` | 바깥 순찰에서 다가가 본 김 서린 유리에 손가락 글씨 '왜 나갔어 / 들어와'('WHY DID YOU LEAVE / COME IN') | 없음(글씨는 언어별) | 연출 4K |
| 9 | `09_footprints` | 길 건너편에서 이어지다 끊긴 맨발 자국 | 없음 | 7일 투어 |
| 10 | `10_settlement` | 아침 정산 영수증(일당, 점장 문자, 단골 소식) | 정산 화면 | 화면 투어 |

- **계획에서 바꾼 것**: '비 오는 매장 바깥'은 게임에 비 날씨가 없어 '유리의 손가락 글씨'(8)로, 'CCTV 속 나'는 봇이 CCTV 화면을 768×576 으로만 찍어 Steam 최소 크기(1920×1080)를 못 넘어 빼고 '순찰의 검은 사람'(7)을 넣었습니다. '유리 안쪽의 나'(계산대의 나)는 불이 깜빡이는 한순간이라 글 없는 한 장에 잡히지 않아, 같은 '유리 안의 사람' 그림인 2번으로 대신했습니다.
- 모든 장면이 '모든 연령' 기준에서 벗어나지 않습니다(피·상처 없음). 5번이 가장 센 그림이라 앞 네 장에 두지 않았습니다.
- 4K 원본은 줄였고(Lanczos), 1080 원본은 그대로입니다. 모두 개발 빌드 표시 없는 출시형 봇 빌드.
- 3번(수칙 노트)은 12-09 아침에 세 쪽 노트(커밋 9e16ada)의 '수칙' 쪽으로 다시 찍었습니다(한국어 줄바꿈·영어 도장 글씨를 고친 뒤). 6·10번은 같은 화면이라 12-09 새벽 것을 그대로 둡니다(다시 찍은 영어 6번은 마지막 줄이 타자 도중이었다. 봇이 신분증 화면을 찍기 전에 글을 끝까지 보이게 고쳤다).
- **다시 찍을 것**: 12-09 에 게임에서 급여를 빼는 작업(다른 세션, 커밋 전)이 진행 중입니다. 그 작업이 커밋되면 HUD·영수증에 급여가 보이는 3번(노트 뒤 HUD)·6번(HUD)·10번(정산 영수증)을 화면 투어로 다시 찍고 `pick_shots.py`를 돌립니다. 10번의 설명('일당')도 같이 고칩니다.
- 7번은 한국어 회차의 글 없는 화면이라 왼쪽 유리에 붙은 작은 실종 전단이 한국어입니다(영어판 게임에서는 영어 전단). 영어 투어는 시드가 달라 7일차에 검은 사람이 나오지 않았습니다. 같은 회차를 다시 찍으려면 `-seed N`.

## 10. 영상 (30~60초, 장면 목록)

Steam 규격: 1920×1080, 30 또는 60fps, 5,000 Kbps 넘게, mp4(H.264 + AAC). 상점에서 스크린샷보다 앞에 나오고 소리 없이 저절로 재생되므로 **첫 5초가 소리 없이도 읽혀야** 합니다. 끝 화면의 '찜하기' 말은 영상에서는 됩니다(캡슐 그림에는 안 됨).

| 때 | 장면 | 어디서 (게임) | 보여 줄 것 |
| --- | --- | --- | --- |
| 0~5초 | 새벽 골목에서 본 매장, 불 켜진 유리 안에 누가 서 있다. 매장 불이 꺼졌다 켜지면 사람이 한 걸음 가까이 | 3일차~ 바깥 순찰 (`out_store_dark`) | 제목 없이 시작. 이 게임이 무엇인지 그림으로 |
| 5~10초 | 계산대 앞 여자. 진열대·물건은 그림자가 있는데 여자 발밑에만 없다 → 비상벨 | 1일차 마지막 손님 (05:10) | 판별: 단서는 눈에 보인다 |
| 10~14초 | 수칙 노트를 펼친다. "형광등 아래에서 그림자가 없는 손님에게는…" | Tab | 규칙을 지키는 게임 |
| 14~18초 | 신분증의 점 자리와 얼굴이 다르다 / CCTV 화면에 손님이 없다 | 2·5일차 손님 | 단서가 여러 가지 |
| 18~23초 | 매장 순찰: 물건이 쏟아진다, 형광등이 다 함께 깜빡인다 | 2일차~ 매장 순찰 | 순찰 |
| 23~27초 | 바코드 소리. 계산대를 보면 초록 조끼의 내가 서 있다 | 2일차 매장 순찰 (`counter_me`) | **나를 흉내 내는 것** |
| 27~30초 | 출입문 유리에 빽빽한 내 얼굴 실종 전단 | 4일차~ 워크인 잡무 뒤 | |
| 30~36초 | 바깥 골목, 횡단보도 건너편 사람이 달려온다 → 바로 앞에서 → 검은 화면 | 4일차~ 바깥 순찰 (달려오는 사람) | 가장 큰 놀람은 여기 한 번 |
| 36~40초 | 김 서린 유리에 손가락 글씨가 한 글자씩 써진다 ("들어와") | 바깥 순찰 (`out_glass_writing`) | 조용히 끝나는 무서움 |
| 40~45초 | 검은 바탕에 로고, '찜하기' / 'Wishlist on Steam' | | |

- **찍는 법 (권장)**: 게임을 직접 하면서 Windows 의 Xbox Game Bar(`Win+Alt+R`, 따로 받을 것 없음)로 1080p 60fps 를 녹화합니다. 소리까지 같이 녹음되고 마우스로 둘러보는 움직임이 사람답습니다. 한 회차를 하면서 장면이 나올 때마다 녹화해 두고, 같은 배치를 다시 하려면 일시정지 화면에 보이는 시드로 `-seed N` 명령줄을 씁니다(PLAN_RELEASE 3-8). 바깥 장면은 3일차부터, 달려오는 사람은 4일차부터입니다.
- **봇으로 찍기 (보조)**: 봇 `-botclean`은 글·단추 없는 한 장씩만 찍습니다. 연속 프레임 녹화(`Time.captureFramerate`)를 봇에 더하면 소리 없는 초안 영상을 만들 수 있지만, 상점 영상은 소리가 반이라 직접 녹화가 낫습니다.
- **편집**: 잘라 붙이기·자막·로고만 있으면 됩니다. 로고는 `capsule/library_logo_*.png`(투명).

### 10-1. 봇으로 만든 영상 (12-09, 12-19 현재 버전으로 다시)

`trailer/trailer_ko.mp4`, `trailer/trailer_en.mp4` — 1920×1080, 30fps, H.264 High 12Mbps + AAC 48kHz 스테레오, 약 45초(12-19 다가오는 것을 게임에서 빼며 그 장면도 뺌, 그 전 판은 `D:/sdgen/trailer/old1219_creeper/`). 게임 소리를 그대로 녹음했고(AudioRenderer), 밑에 낮은 드론과 검은 화면·끝 화면의 '쿵'을 얹었습니다. ffmpeg 없이 Unity 에 들어 있는 인코더(UnityEditor.Media.MediaEncoder)로 만듭니다. **저장소에 넣지 않았습니다**(파일이 큼). 상점에는 Steamworks '트레일러'에 언어마다 올립니다. 12-09 판은 `D:/sdgen/trailer/old1209/` 에 남겨 두었습니다.

| 때 | 장면 | 자막 (한 / 영) |
| --- | --- | --- |
| 0~6.5초 | 길 건너에서 본 매장, 불이 꺼졌다 켜지면 유리 안에 검은 사람 (천천히 다가간다) | 새벽 3시, 편의점 야간 근무. / 3 AM. The night shift. |
| 6.5~12초 | 1일차 그림자 없는 여자가 걸어 들어와 계산대 앞에 선다 | 손님이 모두 사람인 것은 아니다. / Not every customer is human. |
| 12~14초 | 계산대 화면(관찰·대화·계산/거절/비상벨) | 단서를 보고, 판단하라. / Read the signs. Make the call. |
| 14~18초 | 비상벨 → 정체 드러내기: 고개가 꺾이고, 암전 속 흰 눈, 계산대에 걸친 얼굴 → 검은 화면 | |
| 18~20초 | 수칙 노트(멈춘 그림, 천천히 당김) | 수칙을 지켜라. / Follow the rules. |
| 20~23초 | 순찰: 통로 끝에 선 사람 → 바깥, 손전등에 비친 쓰러진 사람 | 매장을 돌며, 달라진 것을 찾아라. / Patrol the store. Find what's wrong. |
| 23~31초 | 계산대의 나(깜빡이는 한순간) → 유리를 덮은 내 얼굴 전단 → 김 서린 유리에 '들어와'가 써지고 안에서 쾅, 쾅 | 그리고 무언가가, 나를 흉내 낸다. / And something is learning to be you. |
| 31~34.5초 | 굳은 몸: 몸이 저절로 돌아가고, 다시 앞을 보면 흰 눈의 검은 사람 → 고개를 꺾으며 바로 앞 | |
| 34.5~40초 | 길 건너 사람이 달려와 바로 앞에서 → 검은 화면 | |
| 40~45초 | 로고, '일곱 번의 밤. 살아서 퇴근하라.' / 'Seven nights. Clock out alive.', 'Steam 에서 찜하기' / 'Wishlist on Steam' | |

**다시 만들기** (봇 복사본 `D:/sdgen/playproj` 전용 `PlayRec.cs`·`-botmode reccounter`·`-botmode jump`(uneaseproj 의 PlayBot.Jump.cs 를 옮김), 출시형 봇 빌드 `D:/sdgen/recbuild`):

1. 녹화: `bash D:/sdgen/rec1219.sh` 가 아래를 차례로 돌립니다(약 40분). 하나씩은 `bash D:/sdgen/rec.sh <폴더> <봇 인자>` — `-botrec clean|ui|both`(카메라만 / 화면 그대로 / 둘 다)를 주면 게임 시간을 30fps 로 고정하고, 봇이 찍을 때마다 그 앞 6초·뒤 4초의 프레임과 소리를 `D:/sdgen/shots/<폴더>/rec/` 에 남깁니다. `-botrecgate cut` 은 처음 카메라를 옮길 때부터 녹화. 언어는 `-lang ko|en`, 폴더 이름 끝 `_ko`/`_en`.
   - `r19_fear`: `-botmode fear -botrec clean -botrecgate cut` (글 없음, 두 언어가 같이 씀)
   - `r19_counter_<언어>`: `-botmode reccounter -botrec both` (1일차 첫 손님을 그림자 없는 여자로 바꿔 세우고 비상벨 → 회차 첫 정체 드러내기는 crack. 다른 모양은 `-botrecreveal eyes|slide`)
   - `r19_jump_<언어>`: `-botmode jump -botjump "freeze:2" -botrec clean -botrecgate cut` (12-19: playproj 를 다른 세션이 쓰고 있어 uneaseproj 출시형 빌드 `D:/sdgen/recbuild2` 로 `rec2.sh` 로 찍음)
   - `r19_sp_<언어>`: `-botmode setpiece -botsetpiece "4=counter_me@clean;4=out_glass_writing#2;5=out_glass_writing#1" -botrec clean -botrecgate cut`
   - `r19_walkin_<언어>`: `-botmode chore -botdirect 1 -botchores "6=walkin:posters" -botrec clean -botrecgate cut`
   - `r19_ui_<언어>`: `-botmode ui -botdays 1 -botrec ui`
2. 편집·인코딩: `python Tools/store/make_trailer.py ko` (그리고 `en`). 장면 차례·구간·자막은 스크립트 안 `EDL`·`CAPTIONS`. 구간은 봇이 찍은 이름(index.txt 의 M 줄) 기준 초로 적고, 이름에 거리·차례가 붙어 녹화마다 다른 것은 `이름*`(앞부분)로 찾습니다. 프레임은 `D:/sdgen/trailer/<언어>/`, mp4 는 Unity 인코더 프로젝트 `D:/sdgen/encproj`(`Assets/Editor/TrailerEncode.cs`)가 만듭니다. 회차 시드가 매번 달라 다시 녹화하면 바깥·순찰 장면의 배치가 달라질 수 있으니, 다시 녹화한 뒤에는 프레임을 훑어보고 구간을 맞춥니다(12-19: 쏟아지는 물건이 화면 밖이라 순찰 장면을 바꿈, 바깥 매장 끝에 다른 각도가 섞여 끝을 당김).

---

## 다시 만들기

봇 빌드는 `D:/sdgen/playproj`(저장소 밖, PlayBot)에서 `PlayBuild.Run -buildrelease`(개발 빌드 표시 없음)로 만든다. 모든 봇 명령 앞에 `-screen-fullscreen 0 -screen-width 1920 -screen-height 1080`, 영어는 `-lang en`을 붙인다. 같은 시드·날이면 같은 장면이 나온다.

1. **캡슐 원본 (4K, 글 없음)**: `playtest_bot.exe -botmode fear -botclean -botcleansize 3840x2160 -botdir D:/sdgen/shots/st_fear4k -botsec 900`
2. **캡슐 만들기**: `python Tools/store/make_capsules.py D:/sdgen/shots/st_fear4k/013_fear_store_someone_1_clean.jpg 0.435` → `capsule/` 전부(두 번째 값은 가운데 사람의 가로 자리, 0~1). 로고만 바꿀 때는 `Tools/store/logo.py`.
3. **스크린샷 원본**:
   - 7일 투어(그림자 없는 손님·순찰의 검은 사람·발자국): `-botmode tour -botclean -botdir .../st_tour -botsec 3600`. 영어 1번은 같은 명령에 `-lang en -botdir .../st_d1_en`(1일차 손님 화면만 쓴다). 투어 봇은 손님 화면을 찍기 전에 대사를 다 쓴 상태로 만든다(영어는 글이 길어 도착 2.5초 뒤에 아직 쓰는 중이었다). 회차 시드가 매번 달라 순찰 내용은 다시 찍을 때마다 다르다.
   - 화면 투어(수칙 노트·신분증·대화·정산): `-botmode ui -botdays 1 -botdir .../st_ui_ko -botsec 600` (영어 `st_ui_en`)
   - 바깥 놀람(매장 안의 누군가·달려오는 사람): 1번의 `st_fear4k`
   - 워크인 유리의 내 얼굴 전단: `-botmode chore -botdirect 1 -botchores "6=walkin:posters" -botclean -botcleansize 3840x2160 -botdir .../st44_walkin_en -botsec 600` (한국어는 1080 `st_walkin`)
   - 유리의 손가락 글씨: `-botmode setpiece -botsetpiece "4=out_glass_writing#2;5=out_glass_writing#1" -botclean -botcleansize 3840x2160 -botdir .../st44_glass_ko -botsec 600` (영어 `st44_glass_en`)
4. **스크린샷 고르기**: `python Tools/store/pick_shots.py D:/sdgen/shots` → `screenshots/ko/`, `screenshots/en/`(1920×1080, 4K 는 줄임). 어느 파일을 쓰는지는 스크립트 안 `SHOTS`.
5. **그림 속 글씨 영어판 (4-4)**: `python Tools/story/posters_en.py`(실종 전단 12장), `python Tools/story/glass_writing.py --en`(유리 글씨 16장). 한국어 원본은 각각 `posters.py`, `glass_writing.py`.
6. **아이콘**: `python Tools/icon/make_icon.py` (4-2).

파이썬은 `D:/sdgen/.venv/Scripts/python.exe -I -X utf8`(Pillow·numpy).
