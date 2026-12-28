# NPC N-05 등장·재등장 애니메이션(Restart) 연결 계획

## 1. 목표 및 승인된 규칙

- 기획서 `5-3-3 > 4. NPC 리소스 > N-05 (등장 및 재등장 애니메이션)` 구현.
- `Assets/animation/NPC1/Restart/`의 4방향 클립(`Revive_D.anim`, `Restart_L.anim`, `Restart_R.anim`, `Restart_U.anim`)을 `NPC.controller`에 연결(`m_LoopTime: 0`, `Action == 6 && Direction == 0~3`, `RestartSpeed` Float 파라미터).
- 기본 재생 시간 `_restartDuration = 1.0초`(Inspector 조절 가능, 원본 2.0초 클립을 `RestartSpeed`로 보정).
- 재생 조건:
  - 게임(스테이지) 최초 시작: **재생 (O)**
  - NPC 사망(함정·고립·5회 반복) 후 자동 복구(`GameAction.Recovered`): **재생 (O)**
  - 유저 수동 재시작 버튼/`T`(`GameAction.Restart`), 유저 직접 초기화 버튼/`R`/다시하기(`RestartStage`), 뒤로가기(`UndoStep`): **미재생 (X)**
- **등장 연출 중 조작 차단**: `IsNpcRestarting == true` 동안 플레이어 이동·밀기, NPC 시작, Undo, 수동 화면 전환을 모두 차단하고, 연출 완료 후 자동으로 `Idle`로 복귀하면서 조작을 허용. (NPC가 비활성 면에 있는 경우에는 소프트락 방지를 위해 즉시 `Idle` 유지.)

## 2. 수정 대상

- `Assets/animation/NPC1/NPC.controller` 및 4개 `Restart` `.anim` 클립
- `Assets/Scripts/Objects/Npc.cs`
- `Assets/Scripts/Map/PlayableCubemap.cs`, `PlayableCubemap.Actions.cs`, `PlayableCubemap.Npc.cs`, `PlayableCubeMap.Interactions.cs`
- `Assets/Scripts/Objects/NpcAnimationChecks.cs`, `Assets/Scripts/Map/NpcChecks.cs`, `GameplayChecks.cs`, `GameStateIntegrationChecks.cs`

## 3. 검증 계획

- 원본 14개 파일 백업 및 SHA-256 일치 확인.
- Unity 컴파일 및 Console 오류 0건 확인.
- EditMode NUnit 16/16 및 `TestScene_JW` PlayMode 내장 검증 6종(`NpcAnimationChecks` 클립 25개 + 4방향 Restart 검증, `GameStateIntegrationChecks` 시작·사망복구 재생·조작차단 및 수동재시작·초기화·Undo 미재생 검증 포함) 전부 통과 확인.
