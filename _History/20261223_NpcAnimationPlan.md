# NPC 애니메이션 승인 계획

1. 컨트롤러, 프리팹, 소스와 클립을 백업한다.
2. GUID를 유지해 Walk_B와 Turn_D_R 1을 각각 Walk_U와 Turn_R_D로 정리한다.
3. 90도 회전 8개만 단발 재생으로 바꾼다.
4. NPC.controller에 Action, Direction, PreviousDirection, TurnSpeed를 등록한다.
5. Idle 4개, Walk 4개, Turn 8개를 Any State로 연결한다.
6. Npc 프리팹에 Animator를 연결하고 루트 모션을 끈다.
7. Npc.cs에서 시선, 행동 및 회전 속도를 제어한다.
8. 0.15초 제자리 회전 이후 보간 이동을 시작한다.
9. 배치와 복구 시 최초 시선을 적용한다.
10. 큐브 면 이동 시 화면 진행 방향을 유지한다.
11. 사망과 도착 시 대기하고 기존 연출을 유지한다.
12. Animator, 이동 사례와 Player 및 일반 모드 회귀를 검증한다.
