# NPC 이펙트 추가 승인 계획

TestScene_JW에서 Npc 본체의 Burst 또는 방향별 Fade 이후 Ghost를 0.8초간 한 번 재생하고 배치를 복구한다. 기존 Action 값은 보존하고 Ghost에 8을 할당한다.
Npc 프리팹에 Effect 자식 하나와 전용 Animator, SpriteRenderer를 둔다. 본체보다 한 단계 앞에 표시하며 Restart와 Spawn은 1초, Victory와 Win은 2초로 동기화한다. 신규 클립의 반복을 해제하고 Victory만 반복한다.
기존 입장과 복구, 클리어 시점을 유지한다. 초기화 및 풀 반환 시 이펙트를 정리하고 방향별 동작, 사망, 재시작, 승리와 회귀 동작을 검증한다. 다른 씬은 열거나 수정하지 않는다.
