# 승인된 관찰 및 NPC 시작 구현 계획

1. Unity 연결과 콘솔 상태를 기록한다.
2. 현재 씬과 변경 소스를 백업하고 해시를 확인한다.
3. 테스트용 Space 시작과 중복 GUI를 제거한다.
4. 활성 인게임 StartButton에 RequestNpcStart를 연결한다.
5. CubeTransition의 공통 면 연출을 분리한다.
6. CubePreviewController에서 실제 맵 상태와 관찰 상태를 분리한다.
7. 네 방향 관찰과 Space 최단 경로 복귀를 구현한다.
8. 이동, NPC 실행, 관찰이 겹치지 않도록 한다.
9. 네 버튼을 Inspector에서 연결하고 사용 가능 상태를 반영한다.
10. 컴파일, 24개 방향 복귀, Play Mode 입력과 기존 이동을 검증한다.
11. 변경 파일을 검토하고 History에 기록한다.
