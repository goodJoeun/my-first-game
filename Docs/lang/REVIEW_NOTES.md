# 초벌 번역 감수 메모 (12-08)

영어 초벌은 2,557개를 조각 9개로 나눠 옮긴 뒤 `Assets/Resources/Lang/en.json` 하나로 합쳤습니다. 아래는 조각마다 옮긴 사람이 남긴 메모입니다.
합칠 때 이미 정한 것(Ring Up, Day N: …, Feet:, back lot, Night Rules, 발급처 주소, 학교장 열쇠, 경찰 단추 대문자)은 `GLOSSARY.md` 끝의 '합치며 정한 것'에 있습니다.
감수에서 볼 것: 말맛(유리 글씨, 경찰 문답, 하은·R06 존댓말/반말 섞임), 아래 '원문 어긋남', 글자 수에 매인 곳(유리 글씨, 도구 단추 줄, 교통카드 칩).

## 조각별 메모

## 조각 1 (2일차 이벤트)
- '새벽 순찰' → night patrol. `UI/GameController.Screens.cs:1049` 이름표와 맞춘다.
- '발신번호: 표시되지 않음' → Caller ID: none. 점장 메모 'a call that doesn't show a number', 정산 'the call with no number'. R03 과 맞춘다.
- D2_E2_breath 의 '당신 이름' → 'someone says your name' (2인칭 그대로).
- 대리기사 → designated driver / driver. 영어권에 낯설 수 있다 (감수에서 볼 것).
- 반품 손님(D2_N53)의 송장 → shipping label (매장 입고 송장 invoice 와 구분).
- 핫팩 → hand warmer. `RunRules.GiftName` 의 선물 이름과 맞춘다.
- 박 대리 스스로는 'It's me, Park!' (이름표·리플레이는 Mr. Park).
- 원문 어긋남: D2_N36 끈(후드 주머니 / 리플레이는 가방), D2_N25 집에 간다면서 '회사 가서' 도시락.
- 말장난: 흡혈귀 송곳니 발음 → 혀짤배기(Jutht), 고시원 → tiny exam-prep room, 트로트 → an old trot song, 과잠 → varsity jacket, 고등학생 배지 → pin.
- 김칫국물 → kimchi juice (대사·단서·리플레이 같게).

## 조각 3 (6·7일차 이벤트)
- R06(존댓말·반말 섞임): 반말이 새는 곳은 'kid'·줄임말·짧은 명령, 존댓말은 줄이지 않은 말. 진짜 점장 문자에는 'kid' 가 없다 → 단서. R06 번역과 맞출 것.
- 이름표: 'Day 6 — Start of Shift' / 'Day 6 — Settlement' 꼴. 다른 조각과 맞출 것.
- 단서 머리말: Floor:, Sound:, Clock:, CCTV:, Register:, Speech:(대화).
- '(점장 번호)' → (Manager's number), '(점장)' → (Manager). 날마다 같게 (단서).
- 하은 리플레이가 3일차 인수인계 말('Seriously, follow the rulebook to the letter.')을 인용 → 조각 6 과 같은 글로.
- 말장난: '하나씩' → One of each / wasn't just one. 좀비 '살았다' → Back from the dead. / My friend lives. / …Guess my friend dies tomorrow.
- 리플레이의 닮은 것: The thing with Ha-eun's face / the manager's face / (윤 간호사) was not her.
- 발소리 footsteps, 발자국 footprints, 거꾸로 난 자국 'ran backward, like someone walking out', 시계 'the wall clock's second hand ... stopped at 12' → R05·R08 과 맞출 것.
- 윤 간호사 손난로 대사의 '그때 그 메모' → that note (5일차 경찰이 보여 주는 메모 앱).
- 알바님 → our part-timer, 카드를 댄다 → (Taps a card).

## 조각 2 (3일차 이벤트)
- 대리기사 → designated driver (조각 1 과 같다). 우리택배 → Woori Parcel.
- 송장의 음료/라면/유제품/생활용품 → 소문자 drinks / ramyeon / dairy / household goods.
- 수칙 낱말 가정 (조각 6 과 맞출 것): R04 'old money, no longer in use'·'No matching serial numbers', R05 'the footprints point backward, like someone walking out', R00B 판매 기준 'the cutoff'.
- 로또 흡연자 돼지꿈 → 'That's good luck.' 를 덧붙였다 (유일하게 더한 정보).
- 김장 → making kimchi, 한 포기 → a head of it. 칼퇴 → out on the dot (가짜 박 대리의 되풀이 유지).
- 선배 → senior(s) / the upperclassmen. 벨(지문) → the alarm, 전화 이벤트에선 the ringing. 리플레이는 비인칭 ('The rules called for the panic button.').

## 조각 5 (1일차, 손님 정보, 엔딩, 출퇴근길, 이상현상)
- 메아리 손님 대답이 질문을 그대로 되풀이: 'Do you always come in at this hour?' → 조각 7 의 `GameController.Talk.cs` AskQuestions[2] 와 똑같아야 한다. 'Where are you coming from?'·'Is it raining out?' 도 가정했다.
- 존댓말·반말 섞임 → 'Been out with a buddy. …I have been out. With a friend.' (R06 과 맞출 것).
- 단서 머리말: Feet:, Clothes:, Sound: (조각 3 은 Floor:/Sound:/Clock:/CCTV:/Register:/Speech:) → 합칠 때 하나로.
- 엔딩 제목: Suspended, Takeover, Fired, The Other End of the Line, Manager, Regulars, Happy Ending, Just a Part-Timer.
- 택배 손님 송장 → label. 출입증(윤 간호사) → hospital badge. 기사 자격증 → driver's license.
- 전단 → flyer(s). 실종 전단이면 missing posters 가 나을 수도.
- 이름표: 고시생 Test-Prep Student, 폐지 줍는 할머니 Old Woman Collecting Cardboard, 밤새 운 배달기사 Rider Who Cried All Night (줄일 수 있다).
- '네.' 는 소리 없는 손님과 점장 답장 둘이 같이 쓴다 → Yes.
- 엄마 문자·내 답장은 끝 문장부호 없음. 11월 1일 → Nov 1.

## 조각 4 (4·5일차 이벤트)
- 존댓말/반말 → polite speech / casual speech (R06 과 맞출 것). 섞는 닮은 것(D4_N09): sir·please 옆에 'Ring this up.'·'Quit staring.'·'Thanks, pal.' 리플레이는 첫 말 'Good evening, sir. Ring this up.' 사람(취객·할머니는 늘 반말, 고시생은 늘 존댓말)은 한 말투.
- 단서 머리말: 발밑 Feet:, 대화 Speech:, 결제 Payment:, 신분증 ID:, CCTV:.
- 와인: 담배 종류(cigarettes[19])와 같은 열쇠라 'Wine' (대문자). 상품 와인도 Wine 으로 보인다.
- '○○지구대' → 12-20 부터 '새벽시장 지구대' → Dawn Market Police Box (경찰 강태준이 밝힌 이름과 맞춤).
- 되풀이 닮은 것(D4_N10): 'Must be rough, working this late at night.' 를 모든 칸에 똑같이.
- D5_E5 '당신 목소리' → 'My own voice comes through the receiver' (1인칭). 2인칭이 맞으면 되돌린다.
- 핫바 말장난 → '…A fish cake bar's supposed to be hot.'
- 할아버지(D5_N64) 옛말투 → 'if you please', 'Much obliged', 'That it is'.
- 이름표: 'Day 4: Start of Shift' / 'Day 4: Settlement', 경찰 Police. (조각 3 은 'Day 6 — Start of Shift') → 합칠 때 하나로.
- 수칙 제6조 → 'That's Rule 6.' 포스트잇 → sticky note. 수레 → hand truck.

## 조각 6 (수칙·잡무)
- R10~R13 점검 항목은 첫 두 칸 띄어쓰기로 '항목 | 평소' 가 나뉜다 → 두 칸 띄어쓰기를 그대로 두었다.
- R06 → 'polite and casual speech'.
- 인수인계 지문의 선배·전 타임 알바 → 그냥 Ha-eun. R15 는 'the part-timer on the shift before'. 원문 어긋남: 하은은 저녁 타임(D6_F1_haeun.json)인데 글의 다른 곳은 day-shift 로 읽힌다 → 이름 표의 '전 타임 알바' 설명을 고칠 것.
- 신입이지? → 'You're the newbie, right?' (주인공 성별을 정하지 않으려고 new guy 를 피했다) → 이름 표의 new guy 를 빼야 한다.
- 택배 잡무 송장 → label / tracking numbers. 물류 입고는 invoice.
- 뒷마당 → backyard (back lot 이 더 자연스러울 수 있다, World 글과 맞출 것). 워크인 칸 너머 → beyond the shelves / beyond the empty slots.
- 이상 없음 → all clear, 순찰 보고 'Patrol done. All clear.' (UI 의 '이상 없음 보고'와 맞출 것).
- R15 의 '내 급여' → my pay (노트가 주인공의 메모처럼 읽힌다). '급여 −' → pay −.
- 점장 문자의 일부러 둔 메아리: 1일차 'Almost there.' ↔ 7일차 'Almost there. I'm at the door.' / 5일차 'Some things are coming in.' ↔ 'Thanks. Coming in.' / 'Just let me go.' ↔ 'Behind you.'
- 마지막 밤 → Final Night. 잡무 진행 글은 1인칭 현재('I mop the floor…'), F 동사는 1~3 낱말.

## 조각 7 (Core 코드 글)
- 경찰 문답(Police.cs): 날 낱말 뒤에 붙는 '이에요.'/'예요.' → '.', '이요?'/'요?' → '?'. 날 낱말(Rel())은 소문자라 문장 가운데에 오게 했다. 남은 것: 대답 단추 '{0} (Day {1})' 가 'last night (Day 4)' 로 소문자 시작 → 코드에서 첫 글자를 대문자로.
- 담배 '{0}갑' → '{0} pack' (복수 없음). 두 갑을 사는 이벤트 하나가 '2 pack' 으로 읽힌다.
- 윤 간호사 선물 이름: 핫팩 → 'a hand warmer', 따뜻한 캔커피 → 'a warm canned coffee' (마지막 메모 '{0}' 자리라 관사 포함).
- 택배 연출 송장 → shipping label (물류는 invoice). 조각 6 '송장 확인'과 맞출 것.
- **코드 문제**: `IdCards.Issuer` 가 주소 조각('서울특별시', '경기도', '노원구', '의정부', '시' 등)에 Lang.T 를 건다. LangCheck 가 모으지 못해 영어에서 발급처·도장에 한글이 남는다. 청장인 → Seal, {0}장인 → {0} Seal.
- 이상 없음 → all clear. '매장으로'/'계산대로' → back inside / back to the counter ('이상 없음 — {0}' → 'All clear — back inside').
- 증정 → Free, 주민등록증 → ID Card, 충전 / 교통카드 충전 / 교통카드 충전하기 → Top up / Transit card top-up / Top up transit card. 서술의 경찰 → the officer.
- 옛 오백원권 일련번호 가나다라마바 → Ga/Na/Da/Ra/Ma/Ba. 이름은 로마자 표기법 그대로(Hyeon-u, U-jin, Yun-hui).
- 정산·영수증 수량 'x{0}'. 폐기 상품 날짜 '10/{1}/{0}  23:00' ('까지' 뺐다: 옆 칸이 유통기한).
- 닮은 것의 섞인 대답 → 'From outside, yeah. …Yes. From outside.'

## 조각 8 (UI·3D 글)
- '계산해 주기' 단추 이름을 'Ring Up' 으로 가정 ('③ When done, press “Ring Up”…', 'Ring Up (cigarettes first)' …) → 조각 7 과 맞출 것.
- **코드 문제**: '{0}장' 이 인수인계 지폐 장수(HandoverScreen.cs:239)와 학생증 발급 '교장'(Screens.cs:931) 둘에 쓰인다 → '{0}' 로 두었다. 학생증 발급처는 학교 이름을 첫 띄어쓰기에서 자른다(Screens.cs:931) → 영어 학교 이름이 첫 낱말만 나온다. 열쇠를 나누거나 코드를 고칠 것.
- 엔딩 장면 노트 이름표(StoreWorld.Endings.cs) 0.13m 에 'Night Shift Rules' 는 넘친다 → 'Night Rules' 등.
- 유리 글씨(StoreWorld.SetPiece.cs:40-42, :507): 한 글자씩 써지는 횟수와 그림 이름이 글자 수를 따른다 → 영어 'Come in'·'Not yet' 7자. 그림도 한국어. (그림 속 글씨 작업에서 함께)
- 도구 단추 줄(Screens.cs:720)이 단추가 거의 다 보일 때 1280 폭을 넘을 수 있다 (한국어도 끝에 가깝다).
- 교통카드 충전 칩 '+1k / +5k / +10k' (RegisterScreen.cs:143-147, 칩이 글 폭이라 '+₩10,000' 이면 마지막 칩이 밀린다).
- 조금 줄어드는 글: 'Tuna Mayo Triangle Kimbap ₩1,500'(ChoreScreen.cs:105), 'MGR\nCHECKED' 도장(Screens.cs:1361), 'SCHOOL'/'SEAL'(Screens.cs:936), 술·담배 나이 스티커(Screens.cs:959), 'Esc to close'(PhoneScreen.cs:79).
- 자리 낱말은 소문자('the left aisle', ', counter end', 'the ceiling above {0}'): 정산 영수증에서 '— ' 뒤에 이어 붙는다. 조준점 밑 이름표는 대문자 시작.
- 배드 엔딩 → Bad Ending. 계속 → Continue (일시정지·집 화면 같이), 넘기기 → Advance.
