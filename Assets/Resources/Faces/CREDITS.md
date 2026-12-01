# 실사 얼굴 사진 (신분증 사진용)

- 실제 인물이 아닌 AI 생성 이미지다. 모델: RealVisXL V5.0 (SG161222, huggingface.co/SG161222/RealVisXL_V5.0), 라이선스 CreativeML OpenRAIL++-M.
  OpenRAIL++ 의 사용 제한 조항(실존 인물 사칭·기만 등 금지)을 지켜야 한다.
- 파일 이름은 이벤트의 `appearance.face` 와 같다. `{face}_{hair}.png` 는 신분증에 머리를 따로 적은 이벤트(`card.hair`)용.
- 사진에는 점·흉터를 넣지 않았다. 게임이 `faces.json` 의 눈 좌표로 신분증의 단서(card.marks)와 안경을 그려 넣는다 (IdPhoto.FromPortrait).
- 다시 만들기: 스크립트는 `Tools/portraits` (작업 폴더 D:\sdgen 에 모델 `RealVisXL/` 과 파이썬 가상환경 `.venv/` 가 있다).
  `gen.py 얼굴ID --seeds 2 --out 폴더`(프롬프트는 `faces.json`) → 고른 시드를 `picks.json` 에 적고 `export.py D:/game --src 폴더`.
  export 가 눈을 찾아 구도를 맞추고(눈 사이 = 폭의 19%, 눈높이 43%), 눈 좌표를 `faces.json` 에 적는다. 눈을 잘못 찾으면 `manual_eyes.json` 에 원본 기준 좌표를 적는다.
- 확인: Unity `-batchmode -nographics -executeMethod FaceCheck.Run -quit` → `Logs/faces.png` (손님 이벤트별 신분증 사진 모음).
