[STATUS_HEADER]

RULE_LOADED: [YES]

CURRENT_PHASE: [EXECUTE]

USER_APPROVAL: [GRANTED]

BACKUP_STATUS: [N/A]

# PlayScene NPC 미표시(_baseColor 알파 0 오염) 수정 승인 계획 (2026-12-31)

## 원인
- 초기 비활성 면(Right 등)에 배치된 NPC는 첫 면 회전 시 `CubeTransition.RotateFaces()`에서 `Pose(_incoming, ..., visibility ≈ 0)`로 `SpriteRenderer.color.a = 0`이 먼저 적용된 직후 `_incoming.gameObject.SetActive(true)`가 호출되어 `Npc.Awake()`가 알파 `0`을 `_baseColor`로 영구 저장하는 버그.

## 수정 계획
1. `CubeTransition.cs`: `RotateFaces()`에서 `_incoming.gameObject.SetActive(true)`를 `Pose(_incoming, ...)`보다 먼저 호출해 비활성 면 오브젝트들이 원본 색상(`alpha = 1`) 상태에서 `Awake()`를 실행하도록 교정.
2. `Npc.cs`: `Awake()`와 `Begin()`에서 `_baseColor` 저장 시 알파 `1f`를 보장해 임시 페이드 색상이 원본 색상을 오염시키지 않도록 방어.

## 검증
- `PlayScene` PlayMode에서 `RotateRight()` 회전 완료 후 `Npc.color.a == 1f` 확인 및 Game View 캡처 시각 확인.
- `PlayScenePopupTests`, `NpcAnimationChecks` 회귀 검증 및 콘솔 오류 0건 확인.
