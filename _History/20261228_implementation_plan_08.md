# SYS-02 / SYS-06 / SYS-07 / SYS-08 상태 연동 정합화 계획 (안 A)

## 1. 목표

`TestScene_JW` 단독 기준으로 기획서 4장(SYS-02, SYS-06, SYS-07, SYS-08)과 어긋나는 4개 상태 연동 항목을 정합화한다. (관찰 중 면 이동 및 `RequestResume()`의 즉시 전환 구조는 안 A에 따라 유지하여 기존 회귀 검증과 100% 호환을 유지한다.)

## 2. 수정 대상

- `Assets/Scripts/Map/PlayableCubemap.cs`
- `Assets/Scripts/Map/PlayableCubemap.Actions.cs`
- `Assets/Scripts/Map/PlayableCubemap.Npc.cs`
- `Assets/Scripts/Map/PlayableCubemap.State.cs`
- `Assets/Scripts/Map/CubePreviewController.cs`
- `Assets/Scripts/Map/GameStateIntegrationChecks.cs`

## 3. 상세 설계

1. **플레이어 반투명 전환 시점 정합화 (SYS-02.3, SYS-05.7, SYS-06.5~8)**:
   - `StartNpc()`에서는 플레이어 외형을 일반(`_playerColor`, `alpha = 1.0`)으로 유지.
   - `RequestPause()`가 `NpcRunning → Observing` 전환 시 `_observer.color`에 `_observerAlpha` 적용.
   - `RequestResume()`(`Observing → NpcRunning`)에서는 관찰 종료 위치와 반투명 상태 유지.
   - `EndRun()`(실패 복구·수동 재시작·초기화) 시 `_playerColor`로 복원.
2. **화면 전환(회전) 중 뒤로가기(`Undo`) 차단 (SYS-07.8, SYS-08.9)**:
   - `CubePreviewController.IsRotating` (`_state is State.Rotating or State.Restoring`) 공개.
   - `PlayableCubemap.CanUndo`에 `!_viewTransitioning && (!_preview || !_preview.IsRotating)` 조건 추가.
   - 회전 중에는 `Z`/버튼 차단, 정지 상태의 다른 면 확인(`Previewing`) 중에는 Undo 허용 및 복구 플레이어 면 복귀.
3. **`NpcRunning` 및 `Observing` 중 수동 화면 전환 + `Space` 플레이어 면 복귀 (SYS-08.5~6, SYS-06.6, SYS-06.11)**:
   - `CubePreviewController`의 회전 허용 조건을 `_map.CanRotateView`(`Placement`, `Observing`, `NpcRunning`)로 확장.
   - `Observing`: 기준면은 `(CubeBoard.FaceOf(_observerIndex), _observerOrientation)`. 수동 미리보기 중에는 `Observe()` 이동 차단, `Space`는 관찰자 위치 면으로 최단 경로 복귀.
   - `NpcRunning`: 수동 확인 중에도 `TickNpc()`가 백그라운드에서 계속 진행하되 `_transition`을 점유하지 않고 논리 면/방향과 인접면 표시만 갱신. 수동 회전 완료 또는 NPC 도착 시 `CurrentFace == _displayFace`이면 현재 화면 방향을 NPC 방향에 동기화하고 자동 추적을 재개(`AdoptCurrentView`). `Space`는 플레이어 위치 면으로 최단 경로 전환(이미 해당 면이면 무동작).
4. **경계 상태 보호**:
   - 수동 확인 중 NPC 실패(`Failure`)·성공(`Cleared`) 시 미리보기를 정리하고 NPC 면으로 포커스.
   - 수동 확인 중 `RequestPause()` / `RequestResume()` / `RestoreRun()` / `RestartStage()` 시 미리보기 정리 및 `_observerOrientation` 보존.

## 4. 검증 계획

- 원본 6개 파일 백업 및 SHA-256 일치 확인.
- Unity 컴파일 및 Console 오류 0건 확인.
- EditMode NUnit 전체 테스트 통과 (15/15).
- `TestScene_JW` PlayMode 내장 검증 6종(보강된 `GameStateIntegrationChecks` 포함) 전부 통과 확인.
- 사용자가 `TestScene_JW`에서 직접 눈으로 검증할 수 있는 단계별 수동 테스트 안내 제공.
