# 동작 중 버튼 비활성 색 깜빡임 제거 및 일시정지·팝업 시 색 유지 계획

- 작성일: 2026-12-29
- 대상 씬: `Assets/Scenes/TestScene_JW.unity`
- 승인 조건:
  - B안: 짧은 동작 중 잠금(걸음, 방향 전환, 면 회전, 상호작용 웨이브, NPC 등장) 때문에 버튼 색이 깜빡이지 않도록 UI 표시용 상태와 실행 입력 가드를 분리하고, 진짜 불가 상태(이력 0 `뒤로가기`, 배치 중 `재시작`, NPC 실행/실패/클리어 중 `NPC 시작` 등)만 비활성 색 유지.
  - 일시정지(`PlacementPaused`)와 팝업(`_dialogOpen`) 중에는 뒤에 어두운 배경이 깔릴 예정이므로 버튼 색을 유지(실제 입력은 기존 가드로 차단).

## 변경 범위
1. `Assets/Scripts/Map/PlayableCubemap.cs`, `PlayableCubemap.Npc.cs`, `PlayableCubemap.Actions.cs`:
   - `CanDisplayRotateView`, `CanDisplayStartNpc`, `CanDisplayUndo` 추가(동작 중 일시 잠금 및 일시정지/팝업에 의한 불필요한 색 변화 제외).
2. `Assets/Scripts/Map/CubePreviewController.cs`:
   - `LateUpdate()`에서 `_startButton.interactable`, `_rotationButtons[i].interactable`에 표시용 프로퍼티 적용(클릭 콜백의 `CanStartNpc` / `CanRotate` 입력 가드는 그대로 유지).
3. `Assets/Scripts/UI/InGameUIController.cs`:
   - `LateUpdate()`에서 `_undo.interactable` 및 `_undoLabel.color`에 `CanDisplayUndo` 적용.
   - `RefreshState()`에서 `GameState.PlacementPaused` 중에도 `_reset`·`_hint` 색을 유지하고 클릭 시 `GameStateManager` 가드로 안전 차단.
4. `Assets/Scripts/Map/GameStateIntegrationChecks.cs`: 변경된 UI 표시 정책과 일치하도록 검증 정합화.
