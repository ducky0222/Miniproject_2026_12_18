# 4단계 승인본 (A안: SelectScene UI 제작)

1. 작업 범위: Assets/Scenes/MainStream/SelectScene.unity UI 구성 및 StageSelectModel / StageSelectUIController 구현. PlayScene 성공 결과창 UI는 후속 단계로 분리한다.
2. 폰트: Assets/Fonts/NotoSansKR-SemiBold SDF.asset(TextMeshPro)을 모든 신규 UI 텍스트에 적용한다. (추후 PlayScene UI 작업 시에도 기존 텍스트를 동일 TMP 폰트로 통일한다.)
3. 배경: PlayScene과 동일한 OrbitTwinkle.mp4 영상 배경(BackgroundVideoController + RenderTexture + RawImage)을 적용한다.
4. 탐색·표시 규칙:
   - 해금(Unlocked) 및 클리어(Cleared)된 스테이지만 표시한다. 미해금 스테이지와 잠금 아이콘, 환경설정 버튼·팝업은 제외한다.
   - 초기 선택: 신규(미클리어만 존재)면 STAGE-01, 저장된 클리어 기록이 있으면 아직 클리어하지 않은 최신 해금 스테이지(전체 클리어 시 STAGE-10)를 자동 선택한다.
   - 좌/우 이동: 첫/마지막 항목에서는 해당 방향 버튼을 비활성화(interactable = false)한다.
   - 표시 항목: 스테이지 번호(STAGE-XX), 스테이지명, 페이지 표시(예: 1 / N), 클리어 배지(Cleared일 때만 표시), 5단계용 중앙 맵 미리보기 프레임, 시작 버튼, 뒤로가기 버튼, 오류 안내 패널.
5. 검증: StageSelectModelTests(EditMode)와 StageSelectUITests(PlayMode)로 탐색·경계·클리어 배지·시작 요청 예약을 검증한다.
