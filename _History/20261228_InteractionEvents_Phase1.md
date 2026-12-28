# 승인된 맵 연출 리팩토링 1단계

기존 판정과 이동 규칙을 유지하며 InteractionBoard에 행동별 Events를 추가한다.
InteractionEventKind와 읽기 전용 InteractionEvent로 단계, 출발·대상 칸, 기존·유입·결과 종류, 방향을 기록한다.
최초 충돌, 원소 소모, 이동 가능 전환, 구멍 이동은 0단계에서 시작하고 확산마다 단계를 올린다.
같은 칸의 확산을 병합하고 CommitSources로 확정한 반응만 원래 순서대로 남긴다.
실패와 롤백을 포함한 EditMode 회귀 테스트를 작성한다. 컨트롤러 및 재생 구현은 후속 단계로 둔다.
