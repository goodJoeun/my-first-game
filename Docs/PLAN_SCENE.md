# 매장·거리 물체 렌더링 점검과 개선 (12-09)

인물 말고 다른 물체. 현재 빌드에서 매장 안 14곳·바깥 12곳·잡무 장면을 찍어 보고 다섯 가지를 고쳤다.
사진은 `Docs/qa/env_1209/` (`*_before_after.jpg` 는 위가 전, 아래가 후). 확인 빌드 storebuild80.

## 한 것
1. **바닥·유리 반사**: 천장 형광등 확산판(Tube_)이 굽지 않는 물체라 반사 프로브에도 안 찍혀 바닥에 불빛이 비치지 않았다.
   `StoreLighting.MarkStatic` 에서 ReflectionProbeStatic 만 켜고 프로브 512, 바닥 매끈함 맵 알파 평균 .66→.83.
   유리 재질은 반사를 알파로 줄이지 않게(`_BlendModePreserveSpecular`), 앞 유리는 정면 반사 0.13. 유리 쪽은 눈에 띄는 차이가 거의 없다.
2. **담배 진열장·계산대**: 흰 뒤판·옆 틀·가격 띠·불 든 머리 광고판·LED 띠·약한 조명 둘(`StoreGoods.Cigarettes`).
   갑 그림 16종과 광고판·작은 표지는 `Tools/portraits/signs_extra.py` 가 signs.png 빈 띠(1536~1791)에 그린다 (products.py 뒤에 돌린다).
   계산대 위 라이터 상자(왼쪽 끝)·동전 모금함(오른쪽), 앞면 봉투 값·교통카드 표지(`StoreGoods.CounterSmall`). '낯선 물건' 이상현상 자리(x -0.95~0.42)는 피했다.
3. **앞 유리 스티커·창가 취식대**(`StoreFront`): 담배·19세·CCTV·카드·ATM 스티커(`Tools/story/front_stickers.py`). 지켜보는 것들이 문 오른쪽에도 서서 허리 아래와 맨 위 띠에만.
   취식대는 오른쪽 유리 안쪽 창살 사이(x 2.72~4.28), 의자 둘. 이름 Eat_* → 조준 이름표 '취식대'.
4. **거리**(`Assets/Editor/StoreStreet.cs`): 전봇대(변압기·전선), 실외기 7, 노란 가스 배관·계량기, 주차 금지 고깔 4, 맥주 상자 더미, 골목 어귀 상자·봉투. 이름 Street_*.
   도로 매끈함 .5→.85 는 화면에서 차이가 안 보인다 (바깥에 반사 프로브가 없다).
5. **차**(`StoreWorld.Car.cs`, 실행 중에 짓는다): 상자 둘 → 단면을 이어 만든 차체·유리 온실·지붕(`Loft`), 기울인 기둥, 문 틈.

## 남긴 것
- 출입문에 문짝이 없다(뚫린 자리). 손님 동선과 얽혀 있어 손대지 않았다.
- 원두커피 기계·호빵 찜기.
- 벽 생활감(콘센트·테이프 자국), 젖은 아스팔트 반사(바깥 반사 프로브가 필요).
- 배달 오토바이, 자판기.

## 장면을 다시 만들 때
에디터를 닫고 `Unity -batchmode -projectPath D:/game -executeMethod RenderSetup.Run -quit` (굽기 10초쯤). 재질·메타 파일이 많이 바뀐 것으로 나온다.
그 뒤 `git checkout -- Assets/Resources/Footprints/*.mat`. 플레이 복사본으로는 `bash D:/sdgen/syncplay.sh`, 빌드·촬영은 `bash D:/sdgen/envshot.sh <번호> <이름>`.

## 둘째 묶음 (12-09 밤, 확인 빌드 storebuild81)
`Assets/Editor/StoreExtras.cs` — 사진 `Docs/qa/env_1209/extras_before_after.jpg`.
- 매달린 행사 안내판 둘(양쪽 통로 위 2.42m, Promo_*): 계산대에서 시계와 창밖을 보는 시선은 가리지 않는다.
- 현금인출기(뒷벽 앞 x 3.0, Atm_*), 문 오른쪽 안 우산꽂이(Umbrella_*), 벽 걸레받이(Wall_Base).
- 옆 가게의 불 꺼진 간판 둘(ShopSign_*, 그림은 `Tools/story/shop_signs.py`).
- 차 바퀴 덮개를 각진 판에서 둥근 원판으로.
- SceneBuilder 가 장면을 지을 때마다 제품 이름을 한국어로 되돌리던 줄을 뺐다 (이름은 ReleaseIdentity).
- 우산꽂이는 촬영 지점에 안 잡혀 화면으로는 확인하지 못했다.
