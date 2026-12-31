# 수동 화면 회전으로 플레이어 면 복귀 시 즉시 재개 보완 계획 (선택지 1)

## 1. 목표

맵 배치(`Placement`) 및 관찰 모드(`Observing`)에서 화면 회전 버튼으로 다른 면을 확인하다가 다시 회전 버튼으로 플레이어가 위치한 면에 도달하면 `Space` 입력 없이 현재 표시 방향을 채택해 즉시 조작을 재개한다.

## 2. 수정 대상

- `Assets/Scripts/Map/PlayableCubemap.cs` (`AdoptPlayerView(CubeOrientation)` 추가)
- `Assets/Scripts/Map/CubePreviewController.cs` (`TickPreview()`에서 수동 회전 도착 면이 `ReturnTarget.Face`와 일치하면 `AdoptPlayerView` 호출 후 `State.Idle` 전환)
- `Assets/Scripts/Map/GameStateIntegrationChecks.cs` (단순 왕복 `Up→Down`, 3회 회전 90° 복귀 `Up→Right→Down`, 관찰 모드 `Up→Down` 복귀 검증 추가)

## 3. 검증 계획

- 원본 3개 파일 백업 및 SHA-256 검증.
- Unity 컴파일 및 Console 오류 0건 확인.
- EditMode NUnit 15/15 및 `TestScene_JW` PlayMode 내장 검증 6종 전체 통과 확인.
