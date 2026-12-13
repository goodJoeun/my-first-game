# 1인칭 내 손 (2026-12-13)

- 모두 직접 만들었다. 밖에서 받은 파일은 없다. 형상은 거리장(`Tools/hands/handshape.py`), 살갗은 계산으로 그린 그림 위에 RealVisXL V5.0 (SG161222, CreativeML OpenRAIL++-M) img2img 로 만든 여섯 쪽 사진을 되입힌 것이다. 실제 인물이 아닌 AI 생성물이다.
- 파일: `MyHands.bytes` (오른팔·소매 메시와 뼈 37개의 가중치, 손가락 관절 자리. 왼팔은 뒤집어 쓴다), `myhand_tex/nrm/msk.jpg`, `mysleeve_tex/nrm/msk.jpg`, `NightHands.shader`. `FirstPersonHands.cs` 가 읽는다.
- 다시 만들기: `D:/sdgen/.venv` 의 python 으로 `Tools/hands/make.py` (형상 → 살갗 → 사진 입히기 → 내보내기, 3분). 사진은 `handphoto.py back,palm,thumb,ulnar 0.48 21,22,23` 와 `handphoto.py armback,armpalm 0.42 31,32,33` 로 만들고 고른 번호는 `handmix.py` 의 PICK 에 있다.
- 확인: `posetest.py 그림.jpg 8,16,40,64` (굽힘마다 네 방향), 게임은 봇 `feed6`(봉투에 담기)와 `tour -tourchores`(잡무).
