# 매장 개편: 요즘 한국 체인 편의점처럼 (12-13)

사용자 요청: "게임 속 편의점 디자인이 한국의 요즘 편의점과 많이 다르다. CU·GS25 같은 요즘 편의점처럼 고쳐 달라. 브랜드 저작권이 있으니 이름만 절묘하게 바꾸고, 요즘 편의점 인테리어를 찾아보고 그 구조로 개편해 달라."

그림 전후 비교: `Docs/qa/rebrand_1213/textures_before_after.jpg`
(signs.png 칸은 실제 간판 면 비율로 그린 뒤 80px 높이에 맞춰 줄인 것이라 아틀라스에서는 납작해 보인다. 게임 안에서는 원래 비율로 늘어난다.)

**이 문서를 쓴 환경에는 Unity 가 없다.** 그림 파일은 다시 만들어 넣었고 C# 은 문법 검사(mcs --parse)까지만 했다.
장면을 다시 짓고 화면에서 확인하는 일은 아래 "장면 다시 만들기"를 따라 해야 한다.

## 1. 참고한 것

- 요즘 체인 편의점은 두 갈래다: 동네마다 같은 꼴인 **표준 매장**과, 라면·디저트처럼 한 가지를 크게 보여 주는 **랜드마크·특화 매장**
  ([ZDNet Korea, 2026-03](https://zdnet.co.kr/view/?no=20260324162019), [머니투데이, 2026-09](https://www.mt.co.kr/living/2026/09/12/2026091014482893890),
  [뉴데일리, 2025-07](https://biz.newdaily.co.kr/site/data/html/2025/07/30/2025073000083.html), [한국경제, 2026-02](https://www.hankyung.com/article/202602122211g)).
  게임 매장은 주택가 골목 새벽 매장이라 **표준 매장**을 따른다.
- 특화 매장도 브랜드 색을 매장 전체의 바탕 언어로 다시 쓴다 ([디지털데일리, CU 성수 디저트 파크](https://www.ddaily.co.kr/page/view/2026021216040729111)).
  → 간판·구역 표지·냉장고 머리·계산대·포스터를 두 가지 브랜드 색 하나의 꼴로 묶는다.
- 체인 색 체계: CU 는 보라(#693B97)와 연두(#A5CF4C) 두 색 ([CU 브랜드 룩북](https://www.oppadu.com/tools/design-systems-site/brand/cu.html)), GS25 는 파랑 계열.
  → 두 체인 어느 쪽 색도 그대로 쓰지 않고, **초록 + 남보라** 두 색으로 만든다.
- 즉석 라면 조리기·취식 공간이 한국 편의점의 상징이 됐다 ([문화체육관광부, Beyond the Corner Store](https://www.mcst.go.kr/english/useful/month202604.jsp)).
  게임 매장에는 이미 창가 취식대·온수기·전자레인지가 있다 (라면 조리기는 넣지 않았다, 5절).

검색으로는 특화·플래그십 매장 기사가 대부분이었다. 표준 매장의 겉모습(흰 곤돌라, 밝은 대형 타일 바닥, 통로를 따라 이어진 라인 조명,
브랜드 색 구역 간판, 브랜드 색 머리판을 단 음료 냉장고 벽, 흰 계산대에 붙은 브랜드 앞판, 흰 바탕 정면 간판과 돌출 간판)은
위 기사 사진들과 일반적인 표준 매장 모습을 바탕으로 정리한 것이다. 특정 체인의 도면이나 디자인 지침을 베낀 것은 아니다.

## 2. 이름: NU24 새벽시장점

- **NU24** (뉴24). U 로 끝나는 두 글자는 CU, "글자 + 숫자" 꼴은 GS25 를 떠올리게 하지만 어느 쪽과도 같지 않다.
  N 은 Night·New, 24 는 24시간. 전단·포스터처럼 짧게 부를 때는 "NU24".
- 지점 이름 **새벽시장점**: 매장 앞 버스 정류장 '새벽시장 입구'에서 왔다. 게임 제목 "새벽 3시 편의점"과도 이어진다.
- 로고: 굵은 초록 "NU" + 남보라 둥근 네모 안의 흰 "24". 표어 "가까이, 밤새도록".
- 색: 초록 (0,150,92)은 점원 조끼 색과 같다. 남보라 (62,54,156)는 CU 보라와 GS 파랑 사이. 행사표는 빨강(1+1)·파랑(2+1)·노랑.
- 이름·색·글꼴·로고 그리기는 **`Tools/store/brand.py` 한 곳**에 있다. 이름을 바꾸려면 여기 `NAME`·`LETTERS`·`NUMBER`·`BRANCH` 를 고치고
  아래 7절 스크립트를 다시 돌리고, 게임 글(`GameController.StoreName`, `Resources/Lang/en.json`)을 같이 고친다.
- 상표: 실제 상표와 헷갈리지 않게 지었지만 법률 검토를 한 것은 아니다. 출시 전에 특허정보검색서비스(KIPRIS)에서 "NU24" 를 한 번 찾아보는 것을 권한다.

## 3. 구조: 배치는 그대로, 겉모습을 바꾼다

게임 매장의 배치(`StoreLayout`)는 이미 요즘 표준 매장의 구조다: 출입문 옆 계산대와 그 뒤 담배 진열장, 한쪽 벽을 채운 유리문 음료 냉장고(뒤는 워크인),
가운데 낮은 곤돌라 두 줄, 맞은편 벽 진열대, 창가 취식대, 문 옆 ATM.
그리고 이 좌표에는 게임이 걸려 있다: 계산대 앞 손님 그림자 단서, 순찰 이상현상 자리, 손님 걸음 길, 잡무 위치, 봇 검사.
그래서 **좌표는 하나도 옮기지 않고** 재질·조명 기구·간판·그림만 바꿨다.

## 4. 바뀐 것

| 무엇 | 전 | 후 | 파일 |
|---|---|---|---|
| 바닥 | 40cm 테라조 | 60cm 연회색 포세린 타일, 3.6m 반복, 광택 | `SceneBuilder.cs`, `Tools/store/floor_tiles.py` → `Textures/Floor_Porcelain/` |
| 천장 등 | 가로로 놓인 사각 매입등 (1.3 x 0.34m) | 통로를 따라 길게 놓인 라인 LED (0.09 x 1.94m). 2.1m 간격이라 거의 이어진 줄로 보이고, 꺼진 등은 줄 속의 빈칸. 계산대 등은 계산대와 나란히 | `SceneBuilder.Fixture` |
| '꺼진 형광등' 신고 판정 | 1.6 x 0.6 고정 | 확산판 크기 + 0.3m (`TubeBox`). 긴 LED 끝을 겨눠도 맞는다 | `StoreWorld.Patrol.cs`, `StoreWorld.StalkerDim.cs` |
| 구역 간판 16칸 | 칸마다 다른 무지개색 | 진열대는 초록, 냉장고는 남보라, 담배는 먹색. 흰 글씨, 작은 영어, NU 표 | `Tools/store/brand_signs.py` → `Products/signs.png` |
| 가격표 | 노랑 행사표 | 흰 가격표에 초록 선, 행사표는 빨강 1+1·파랑 2+1 | 〃 |
| 포스 화면·행사판·온수 주의 | 어두운 화면, 노랑 판 | 밝은 화면에 매장 이름과 03:00, "이달의 행사 · NU24" | 〃 |
| 냉장고 위 간판 상자 | 짙은 회색 | 남보라 | `StoreGoods.cs` (`Fridge_Canopy` 재질) |
| 벽 브랜드 띠 (새로) | 없음 | 왼쪽 벽 진열대 위 초록 띠 "도시락·김밥 / 라면·즉석식품", 오른쪽 벽 냉장고 위 남보라 띠는 로고만 셋 (12-14: 바로 아래 냉장고 머리판의 구역 간판과 글자가 두 줄로 겹쳐 어수선해서 문구를 뺐다) | `StoreBrand.Inside`, `Tools/story/store_sign.py` |
| 계산대 | 짙은 회색 시트지, 회색 상판 | 흰 몸통, 밝은 회색 상판, 손님 쪽 브랜드 앞판 (로고·표어·결제 안내 띠) | `SceneBuilder.cs`, `StoreBrand.Inside` |
| 집기 | 약간 누런 흰색, 많이 닳음 | 더 흰 곤돌라(0.92), 집기·계산대의 닳음·때를 줄임 (밤 매장의 생활감은 데칼·손때로 남김) | `StoreGoods.cs`, `StoreExtras.cs`, `SceneBuilder.WornLooks` |
| 정면 간판 | "새벽편의점 24" | 흰 라이트박스, 위 남보라 선, 아래 초록 띠. 가운데 NU24 로고, 왼쪽 지점 이름, 오른쪽 24시간·택배·ATM, 띠에 표어. 틀은 흰 알루미늄 (`Sign_BodyStore`, 옆 가게 간판 틀은 그대로) | `OutsideBuilder.cs`, `store_sign.py` → `Sign/Store_Sign.png` |
| 돌출 간판 (새로) | 없음 | 정면 간판 오른쪽 위, 골목 쪽 양면 라이트박스 (`Sign_Blade_*`, 조준 이름표 '간판') | `StoreBrand.Blade`, `Sign/Store_Blade.png` |
| 유리 포스터 4장 | 옛 이름 | 행사·택배·알바 모집·24시간 영업을 브랜드 꼴로 | `Tools/story/outside_pics.py` |
| 이야기 소품 | "새벽편의점" | 인수인계 영수증(store_notes 5번 칸), 사원증 띠, 실종 전단(한·영)의 장소 글 | `store_notes.py`, `setpiece_art.py`, `posters.py`, `posters_en.py` |
| 게임 글 속 매장 이름 | 새벽편의점 24 / Dawn Mart 24 | NU24 새벽시장점 / NU24 Dawn Market (전화 화면·송장·근무 수칙 아래·입금 내역) | `GameController.StoreName`, `Lang/en.json`, `Docs/lang/` |

새 판(벽 띠·계산대 앞판·돌출 간판 면)은 굽지 않는 사각형이다. 상자로 만들면 `StoreLighting` 이 굽는 단계에서 UV 를 미터 단위로 바꿔 그림이 늘어난다.
이름은 기존 규칙을 따른다: `Wall_*` → 조준 이름표 '벽', `Counter_*` → '계산대', `Sign_*` → '간판'. 벽 띠는 머리 위 2.3m 너머라 걸음을 막지 않는다.
계산대 앞판은 앞면(z 0.503)이라 계산대 위 자리 계산에 끼지 않고, 결제 안내 종이·봉투 표지(z 0.5065)보다 안쪽이다.

## 5. 넣지 않은 것과 남긴 것

- **셀프 계산대, 즉석 라면 조리기**: 요즘 매장에 흔하지만, 놓을 자리가 손님 걸음 길이나 온수기·전자레인지 잡무(`clean.micro` 는 `Hotwater_Microwave` 를 쓴다)와 겹친다. 넣으려면 배치부터 다시 봐야 한다.
- **담배 진열장, 전자레인지 얼굴**: 이미 요즘 매장 모습이라 그대로 뒀다.
- **게임 아이콘** (`Tools/icon/make_icon.py`, 글자 '새벽편의점'), **스토어 페이지 그림·스크린샷** (`Docs/store/`): 그대로다. 장면을 다시 지은 뒤 새로 찍어야 한다.
- **옛 문서** (`PLAN_POLISH.md`, `qa/polish_1206/` 등)의 "새벽편의점 24" 는 그때의 기록이라 고치지 않았다.

## 6. 장면 다시 만들기 (Unity 가 있는 PC 에서)

1. 에디터를 닫고 `Unity -batchmode -projectPath D:/game -executeMethod RenderSetup.Run -quit`
   (에디터 안에서는 **Tools > Setup URP (Rebuild Scene)**). 재질·메타 파일이 많이 바뀐 것으로 나온다.
2. `git checkout -- Assets/Resources/Footprints/*.mat` (PLAN_SCENE 과 같다).
3. 화면에서 볼 것:
   - 길 건너(출근길)에서 정면 간판과 돌출 간판이 보이는지, 돌출 간판이 옆 건물이나 전봇대에 박히지 않는지.
   - 오른쪽 벽 띠가 냉장고 위 간판 상자 너머로 보이는지, 왼쪽 벽 띠가 비상구 표시등·창고 문을 가리지 않는지.
   - 계산대 앞판이 결제 안내 종이·봉투 표지와 깜빡이며 겹치지 않는지(z-fighting), 껌·사탕 진열대에 로고가 가리지 않는지.
   - **계산대 앞 손님 그림자 단서가 밝아진 바닥에서도 잘 보이는지** (판별 단서라 가장 중요). 바닥이 너무 밝거나 번들거리면
     `SceneBuilder` 의 `Mat("Floor", …)` 색과 `StoreSurfaces.Apply(floorMat, "Floor_Porcelain", 3.6f, 0.25f, 0.95f)` 값을 낮춘다.
   - 천장 라인 LED가 이어진 줄로 보이는지, 매달린 행사 안내판(z 5.45)이 두 LED 사이 빈틈(16cm)에 들어가 있는지.
4. 순찰 검사 `-executeMethod PatrolCheck.Run` (`-quit` 없이)으로 '꺼진 형광등' 이상현상의 화면과 신고 판정을 확인한다.

## 7. 그림 다시 만들기

모두 저장소 뿌리에서. 글꼴은 Windows 맑은 고딕이 있으면 그것을, 없으면 저장소의 `Assets/Resources/Fonts/NotoSansKR*.ttf` 를 쓴다.

| 그림 | 명령 | 비고 |
|---|---|---|
| 정면·돌출 간판, 벽 띠, 계산대 앞판 | `python Tools/story/store_sign.py` | |
| 상품 표지 signs.png | `python Tools/store/brand_signs.py` | 있는 그림에 덮어 그린다. 몇 번 돌려도 같다. 처음부터 만들 때 순서: `products.py atlas` → `signs_extra.py` → `brand_signs.py` |
| 바닥 타일 | `python Tools/store/floor_tiles.py` | |
| 유리 포스터 | `python Tools/story/outside_pics.py .` | 불 켜진 창 그림(`Window_*`)도 다시 그려진다. 바꾸지 않으려면 `git checkout -- Assets/Art/Textures/Outside/Window_*.png` |
| 인수인계 영수증 | `python Tools/portraits/store_notes.py Assets/Art/Textures/store_notes.png 5` | 5번 칸만 다시 그린다 |
| 사원증 | `python -c "import sys; sys.path.insert(0, 'Tools/story'); import setpiece_art; setpiece_art.name_tag()"` | 사원증만 만든다 (스크립트를 그냥 돌리면 버스 창 그림도 다시 만든다). 내 사진 파일이 없으면 위 띠만 다시 그린다 |
| 실종 전단 | `python Tools/story/posters.py . -` / `python Tools/story/posters_en.py store` | 사진 폴더가 없으면 있는 전단에서 사진을 잘라 매장 이름이 든 전단만 다시 만든다 |

## 8. 이 환경에서 확인한 것

- 그림: 만든 그림을 모두 열어 보았다 (전후 비교 그림). 바닥 타일은 이어 붙여 이음매가 없는 것을 확인했다.
  고친 스크립트는 바꾸려던 칸만 바뀌었는지 픽셀로 비교했다 (영수증 5번 칸, 사원증 위 띠, signs.png 의 담배 띠·전자레인지는 그대로).
- Pillow 의 raqm 배치가 Noto Sans KR 에서 영문 뒤 숫자를 빠뜨렸다("NU24" → "NU"). `brand.font` 는 기본 배치(`Layout.BASIC`)를 쓴다.
- C#: 고친 파일 전부 `mcs --parse` 통과. Unity API 참조는 같은 프로젝트의 쓰임(`StoreExtras.Pic`, `SceneBuilder.Mat/Box`, `StoreLayout`)과 맞춰 손으로 확인했다. 컴파일과 화면 확인은 Unity 에서 해야 한다.
- 새 파일의 .meta 는 비슷한 파일의 메타를 복사하고 guid 만 새로 만들었다 (`Floor_Porcelain/*`, `Brand_*.png`, `Store_Blade.png`, `StoreBrand.cs`).
