# NPC 승리 애니메이션(NPC_Victory) 연결 계획

## 1. 목표 및 승인된 규칙

- `Assets/animation/NPC1/NPC_Victory_anim/NPC_Victory.anim`(48프레임, 원본 4.0초, `m_LoopTime: 1` 반복 유지)을 `NPC.controller`에 연결한다.
- 기존 사망 모션(`Burst`)과 동일한 하단 직각 회전 알고리즘(`Down` 즉시, `Left/Right` 1회 90° 회전, `Up` 오른쪽 거쳐 2회 90° 회전) 후 `Victory` 애니메이션을 반복 재생한다.
- `Npc._victoryDuration` 기본값을 `2.0초`(Inspector 조절 가능)로 설정하고 `VictorySpeed` Float 파라미터로 재생 속도를 보정한다.
- 기존 `PlayableCubemap.Npc.cs`의 임시 노란색 틴트를 제거해 원래 색상을 유지한다.

## 2. 수정 대상

- `Assets/animation/NPC1/NPC.controller` (`VictorySpeed` 파라미터, `Victory` 상태, `AnyState → Victory` 전이 `Action == 7`)
- `Assets/Scripts/Objects/Npc.cs` (`NpcAction.Victory = 7`, 공통 `TryTurnTowardDown`, `BeginVictory`, `AdvanceVictory`, `Update` 연동)
- `Assets/Scripts/Map/PlayableCubemap.Npc.cs` (`Cleared` 시 `_actor.BeginVictory()` 호출, 노란색 틴트 제거)
- `Assets/Scripts/Objects/NpcAnimationChecks.cs` (클립 수 25→26, 4방향 Victory 회전·반복·속도 검증), `Assets/Scripts/Map/NpcChecks.cs` (성공 시 `Turn → Victory` 검증)

## 3. 검증 계획

- 원본 5개 파일 백업 및 SHA-256 일치 확인.
- Unity 컴파일 및 Console 오류 0건 확인.
- EditMode NUnit 16/16 및 `TestScene_JW` PlayMode 내장 검증 6종 전체 통과 확인.
