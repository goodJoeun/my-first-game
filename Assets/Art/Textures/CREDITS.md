# 텍스처 출처

모두 ambientCG (https://ambientcg.com) 의 CC0 재질이다 (출처 표기 의무 없음, 상업적 사용 가능). 1K-JPG 판.

| 폴더 | 원본 | 비고 |
|---|---|---|
| Floor_Porcelain | (직접 그림) | 매장 바닥 (12-13 개편, Docs/PLAN_STORE_REBRAND.md). Tools/store/floor_tiles.py 가 60cm 연회색 포세린 타일을 6x6 = 3.6m 로 그린다 (이음매 없이 반복, 줄눈은 오목한 노멀, 광택 바닥). 예전 Floor_Terrazzo 는 쓰지 않지만 남겨 둔다 |
| Floor_Terrazzo | Tiles043 | 8x8 타일 = 3.2m (40cm 타일). Color 는 대비를 30% 로 낮춤 (알갱이가 너무 진해 그림자 단서를 가렸다). MetalSmooth 알파 = 1 - 0.6 x 거칠기 (광택 바닥) |
| Ceiling_Tile | OfficeCeiling001 | 6x6 타일 = 3.6m (60cm 텍스 타일). MetalSmooth 알파 = 1 - 거칠기 |
| Wall_Plaster | PaintedPlaster017 | 2m 반복. MetalSmooth 알파 = 1 - 거칠기 |
| Road_Asphalt | Road012B | 바깥 도로 (갈라진 아스팔트) |
| Sidewalk_Block | (직접 그림) | 매장 앞 보도블록. Tools/story/paving.py 가 시멘트 블록(25×12.5cm)을 바구니 짜기로 그린다 (예전 PavingStones128 은 결이 흘러 마루처럼 보였다, PLAN_POLISH 4-4) |
| Concrete_Rough | Concrete044D | 골목·뒷마당 바닥과 담 |
| Brick_Old | Bricks097 | 옆 건물·건너편 건물 벽 |

Outside 폴더(유리 포스터·불 켜진 창 그림·매장 안 브랜드 띠 Brand_*)와 Sign 폴더(정면 간판·돌출 간판)는 Tools/story/outside_pics.py·store_sign.py 가 그린 것이다. 매장 이름·색은 Tools/store/brand.py 한 곳에 있다.

_Color 는 Color, _Normal 은 NormalGL, _AO 는 AmbientOcclusion 맵 그대로다. _MetalSmooth 는 Roughness 맵으로 만들었다 (URP Lit: 금속도 R = 0, 매끈함 A).
