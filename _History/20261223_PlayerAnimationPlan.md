# 플레이어 애니메이션 승인안

Player.controller에 Action, Direction 정수 파라미터와 Idle, Walk, Push 네 방향 상태 12개를 구성한다. 초기 상태는 Idle_D이며 같은 상태로 재진입하지 않는다. 원본 스프라이트를 사용하고 Turn은 제외한다.

Player.cs에서 이동 성공 여부, 화면 방향과 BoxTarget에 맞춰 애니메이션을 제어한다. 키를 놓아도 한 칸 이동을 마치고 마지막 방향을 유지한다. 연속 이동과 면 전환 중 재생을 유지하고 재시작하면 초기화한다.

Walk_R 후반 키를 확인하고 Player 프리팹과 TestScene_JW의 Player에 연결한다. 후속 요청에 따라 Idle, Walk, Push 하위 개별 컨트롤러 12개를 모두 보존한다. 다른 씬은 열거나 변경하지 않는다.

이동, 밀기, 차단, 정지, 면 전환, 재시작과 참조 상태를 검증한다.
