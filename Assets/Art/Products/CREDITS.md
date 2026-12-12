# 편의점 상품 그림

- 상품 62종과 간판은 모두 **지어낸 상표**다 (실제 상표·포장을 쓰지 않는다).
- 포장의 음식 그림: RealVisXL V5.0 으로 생성 (CreativeML OpenRAIL++-M). 포장 디자인·글자: `Tools/portraits/products.py` (PIL, Windows 글꼴로 그린 그림).
- `products_atlas.jpg` 8×8 칸 (한 칸의 왼쪽 절반 = 앞면, 오른쪽 절반 = 뒷면, 62·63번 칸은 색 팔레트), `signs.png` 간판·가격표·담배·화면, `products.json` 상품 목록.
- 모양(봉지·컵·사발·캔·페트병·소주병·우유갑·삼각김밥·도시락·상자)과 진열은 `Assets/Editor/StoreGoods.cs` 가 만든다.
- 구성은 위키미디어 공용의 한국 편의점 사진을 보고 정했다 (참고만 하고 사진은 쓰지 않았다).
- 진열대 상품 말고 손님이 사 가는 17가지(굵은소금·고무장갑·진통제·밴드·파스·치즈·김치·두부·바나나·양초·성냥·라이터·립밤·와인·고양이 간식·담배·우산): `Resources/Goods/plain_goods.jpg` 한 장과 자리표 `plain_goods_map.json`. 만드는 법은 `Tools/portraits/plain_goods.py` (사진은 같은 RealVisXL, 글자·무늬는 PIL), 모양은 `Scripts/World/StoreWorld.PlainGoods.cs`. 상표는 모두 지어냈다 (12-12).
