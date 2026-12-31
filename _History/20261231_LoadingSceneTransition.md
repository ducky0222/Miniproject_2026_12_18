[STATUS_HEADER]

RULE_LOADED: [YES]

CURRENT_PHASE: [EXECUTE]

USER_APPROVAL: [GRANTED]

BACKUP_STATUS: [N/A]

# LoadingScene 비동기 전환 및 원형 비네트 입장 연출 승인 계획 (2026-12-31)

## 확정 요구사항
1. **도착 씬 입장 연출 (A안)**: `DontDestroyOnLoad` 최상위 오버레이 Canvas(`sortingOrder = 9999`) + 프로시저럴 원형 비네트 텍스처로 로딩 완료 직전 짧은 암전 → 도착 씬 활성화 → 중앙부터 동그랗게 밝아지며 가장자리 어둠이 서서히 걷히는 연출(`Time.unscaledDeltaTime`).
2. **기초 로딩 시간 인스펙터 조절**: `LoadingSceneController`의 `_minLoadingSeconds`(기본 `0.45f`), `_sliderSmoothSpeed`(`4.0f`), `_fadeOutDuration`(`0.15f`), `_fadeInDuration`(`0.45f`).
3. **랜덤 배경 3종**: `Assets/Resources/Background/`의 `Day.png`, `Sunset.png`, `Night.png`를 `LoadingScene`의 `BG` Image에 랜덤 적용(직전 배경과 연속 중복 방지 옵션 포함).
4. **LoadingScene UI 배치**:
   - 기존 Unity 기본 `Slider` (`Loading`)를 화면 아래쪽 중앙(`anchoredPosition = (0, -340)`, `sizeDelta = (800, 32)`)으로 배치, `interactable = false`.
   - 화면 중앙 위쪽(`anchoredPosition = (0, +140)`)에 `"LOADING"` `TextMeshProUGUI` 추가 (`Assets/Fonts/NotoSansKR-SemiBold SDF.asset`, 볼드 흰색 + 어두운 외곽선/그림자).
5. **싱글톤 상속**: `SceneTransitionManager`는 `Utilities.SingletonDontDestroy<SceneTransitionManager>`를 상속해 구현.
6. **Build Settings 및 기존 전환부 일원화**:
   - `ProjectSettings/EditorBuildSettings.asset`에 `Assets/Scenes/MainStream/LoadingScene.unity` 등록.
   - `TitleSceneController.cs`, `StageSelectUIController.cs`, `PlayPausePopupUI.cs`, `StageClearResultUI.cs`의 `SceneManager.LoadScene`을 `SceneTransitionManager.TryLoad`로 통일 (기존 `SceneLoader` 테스트 훅 유지).

## 검증 계획
- `LoadingScene` Game View 캡처로 배치 및 가독성 확인.
- `Assets/Scripts/Managers/Editor/LoadingTransitionTests.cs` PlayMode 통합 테스트 및 기존 회귀 테스트(`TitleSceneIntegrationTests`, `StageSelectUITests`, `PlayScenePopupTests`, `PlaySceneClearTests`) 통과 확인.
