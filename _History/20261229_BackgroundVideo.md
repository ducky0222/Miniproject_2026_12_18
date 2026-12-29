# 배경 영상(OrbitTwinkle.mp4) VideoPlayer 적용 계획

- 작성일: 2026-12-29
- 대상 씬: `Assets/Scenes/TestScene_JW.unity`
- 승인 조건:
  - 1번 A안: `VideoPlayer` + `RenderTexture(1920×1080)` + `URP/Unlit` 머티리얼 + `z = +5` 월드 `Quad`.
  - 2번 A안: Unity `VideoClipImporter`의 `Transcode` 활성화(`H264`)로 색공간 대응(원본 MP4 유지).
  - 3번: 일시정지(`Pause`) 중에도 배경 영상은 계속 재생.

## 구현 계획
1. `Assets/Resources/Background/OrbitTwinkle.mp4`의 `VideoClipImporter`에 `Transcode` 활성화(`H264`, High).
2. `Assets/Resources/Background/` 아래 `BackgroundVideoRT.renderTexture`(`1920×1080`, Depth None) 및 `BackgroundVideoMat.mat`(`Universal Render Pipeline/Unlit`, `_BaseMap = BackgroundVideoRT`) 생성.
3. `Assets/Scripts/Objects/BackgroundVideoController.cs` (또는 `Assets/Scripts/Map/BackgroundVideoController.cs`) 신설:
   - `VideoPlayer` 설정(`PlayOnAwake`, `IsLooping`, `RenderTexture`, `AudioOutputMode = None`), `prepareCompleted` 시점에 `Quad` 활성화해 첫 프레임 검은 화면 방지(준비 전 기존 `Night_0` 정지 배경 유지).
   - 직교 카메라(`Camera.main`) 크기 및 화면 비율(`aspect`)에 맞춰 `Quad`를 Cover 모드로 자동 스케일링(`z = +5f`, 큐브 3D 회전 `z = 0~+2.5`와 격리).
   - `Time.timeScale` 및 게임 Pause와 무관하게 계속 재생.
4. `TestScene_JW.unity`의 `Background`에 연결·저장 후 PlayMode 검증 및 Game View 스크린샷으로 평상시·큐브 회전 중 정상 재생 확인.
