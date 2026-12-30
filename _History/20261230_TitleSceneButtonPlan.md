# TitleScene 버튼 UI 교체 계획 (승인본)

- 승인 일시: 2026-12-30
- 대상 씬: `Assets/Scenes/MainStream/TitleScene.unity`
- 사용 리소스: `Assets/Resources/Background/titleButton3.png` (기존 `Multiple` 슬라이스 3종 활용)
  - `titleButton3_0` (`857 × 238`): 게임시작 → `StartButton(ToStageSelectScene)`
  - `titleButton3_2` (`735 × 223`): 환경설정 → `OptionButton(CreatePopup)`
  - `titleButton3_3` (`635 × 220`): 게임종료 → `GameExit`
- 확정 작업 내용:
  1. 부모 `TitleMenu`의 중복 `Image`(`titleButton3_0`) 제거.
  2. 3개 버튼에 서브 스프라이트 할당, 순백 틴트, `preserveAspect = true`, 원본 비율 유지 축소 및 로고 아래 균형 배치.
  3. 3개 버튼 하위의 더미 `OptionText`(`Start`, `Option`, `Exit`) 완전 제거.
  4. `OptionButton(CreatePopup)`의 `OnClick` 이벤트를 `GameConfigPopupArea.SetActive(true)`에 복구 연결.
  5. 버튼 Hover/Pressed `ColorBlock` 피드백 정리.
