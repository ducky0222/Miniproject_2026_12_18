[STATUS_HEADER]

RULE_LOADED: [YES]

CURRENT_PHASE: [EXECUTE]

USER_APPROVAL: [GRANTED]

BACKUP_STATUS: [N/A]

# NPC 방향 전환 버벅거림 해소 (A안) 승인 계획 (2026-12-31)

## 확정 요구사항
- **A안 적용**: 회전–이동 오버랩 + 즉시 Animator 동기화 + 스텝 초과 시간 이월
  1. `PlayableCubemap.Npc.cs`에 `_turnMoveStartRatio`(인스펙터 조절, `0~1`, 기본 `0.45f`) 추가:
     - 회전 애니메이션(`_npcTurnAnimRemaining`)이 진행되는 동안, 앞부분 `duration * _turnMoveStartRatio`만 제자리에서 돌고 나머지 후반부에는 다음 칸 이동과 회전 애니메이션을 자연스럽게 겹쳐(Overlap) 실행.
     - `_npcTurnAnimRemaining`이 `0`이 되면 즉시 `_actor.Walk()`로 전환.
  2. `Npc.cs`:
     - `BeginTurn()` 및 `Walk()` 전환 시 Animator 파라미터 반영 직후 `_animator.Update(0f)`로 1프레임 전이 지연 제거(비활성 상태 및 사망/승리 회전 안전 유지).
  3. 스텝 완료 시 초과 `delta` (`_npcTime - (walk + rotate)`)를 버리지 않고 다음 스텝/회전으로 이월해 프레임 단위 끊김 제거.
- **검증 범위**: 현재 열려 있는 `TestScene_JW`에서만 확인 + 기존 `NpcAnimationChecks` / `NpcChecks` 회귀 검증.
