# 플레이어 막힘(못 미는 상황) Push → Knockback 튕김 연출 승인본

1. 연출 구조: Player1.controller 수정 없이 기존 PlayerAction.Push(2)와 PlayerAction.Knockback(4, KnockbackSpeed)을 2단계로 조합한다.
   - 1단계(밀기 시도, 기본 0.10초): Push 애니메이션 + 입력 방향으로 _blockedBumpDistance(기본 0.14 타일)까지 EaseOut 전진.
   - 2단계(튕김 반동, 기본 0.14초): 같은 시선 유지 Knockback 애니메이션(KnockbackSpeed 자동 배속) + 제자리(0)를 지나 -_blockedRecoilOvershoot(기본 0.04 타일)까지 반동 후 0으로 복귀 -> Idle.
2. 키 홀드 처리(A안): 같은 방향키를 계속 누르고 있으면 1회만 재생 후 Idle 대기하며, 키를 떼었다 다시 누르거나 다른 방향을 입력할 때 다시 재생한다.
3. 앞칸 오브젝트 미세 흔들림(2번 포함): 같은 면 앞칸에 점유 오브젝트가 있으면 진행 방향으로 _blockedTargetShakeDistance(기본 0.04 타일, 0으로 비활성화 가능)만큼 짧게 떨린 뒤 정확히 원래 로컬 좌표로 복원한다.
4. 안전성: 다른 방향 입력·일시정지·초기화·Undo·NPC 시작 시 연출을 즉시 취소하고 원래 좌표로 스냅한다. PlayerTrapFeedback 부유 높이와 그림자를 유지하며 InteractionBoard 및 Undo 기록은 변경하지 않는다.
5. 수정 대상: Player.cs, Movement2D.cs, PlayableCubemap.cs 및 테스트 파일. 씬과 애니메이터 컨트롤러는 수정하지 않는다.
