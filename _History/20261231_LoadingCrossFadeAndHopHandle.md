[STATUS_HEADER]

RULE_LOADED: [YES]

CURRENT_PHASE: [EXECUTE]

USER_APPROVAL: [GRANTED]

BACKUP_STATUS: [N/A]

# LoadingScene 소프트 크로스페이드 & NPC Hop_R 슬라이더 핸들 승인 계획 (2026-12-31)

## 확정 요구사항
1. **도착 씬 전환 효과**: **소프트 크로스페이드 (Cross-Fade)**
   - 로딩 완료 시점의 `LoadingScene` 마지막 화면을 1프레임 캡처(`ScreenCapture.CaptureScreenshotAsTexture`)해 `DontDestroyOnLoad` 최상위 `RawImage` 오버레이에 유지한 뒤, 도착 씬이 활성화되면 암전 없이 서서히 투명해지며 도착 씬이 드러나도록 구현(완료/중단/파괴 시 캡처 텍스처 즉시 `Destroy`).
2. **슬라이더 `Handle` NPC(`Hop_R`) 바운스 연출**:
   - `Assets/Resources/NPC/NPC1/Hop_R/Side_00.png`를 기본 핸들 스프라이트로 설정.
   - 슬라이더가 증가하는 동안 `Side_00`~`Side_59` 60프레임을 `Time.unscaledDeltaTime`으로 순환 재생 + 제자리 수직 바운스(FPS, 바운스 높이/주파수 인스펙터 조절 가능), 완료 시 `Side_00` 및 기본 위치 복귀.
3. **슬라이더 `Height` 확대 및 시각 튜닝**:
   - `Loading` Slider의 `RectTransform` `Height`를 기존 `32`에서 `100` 이하의 잘 보이는 크기(예: `56~72`)로 확대하고 Game View 캡처로 확인하며 조정.
4. **기초 로딩 시간**: 기존 인스펙터 설정값 유지(사용자가 직접 조절).
