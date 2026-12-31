# 이동 가능 장애물 → 상호작용 가능 원소 역방향 상호작용 적용 계획

- 작성일: 2026-12-29
- 대상 씬: `Assets/Scenes/TestScene_JW.unity`
- 승인 조건:
  - 장애물로 원소를 밀어 이동시키는 것은 계속 차단하되, **상호작용 가능한 원소**라면 이동시켜 상호작용을 적용.
  - 1번: 이미 이동 가능한 장애물은 바람(`Wind`) 원소와 상호작용 불가(차단).
  - 2번: `이동 가능 Ice/Tree → Water` 확산 시 물 칸으로 진입한 중심 장애물만 `Mobile = true` 유지, 새로 좌우/앞뒤에 생성된 장애물은 `Mobile = false`.

## 변경 범위
1. `Assets/Scripts/Map/InteractionBoard.cs`: `Result()` 반응표는 중복 없이 유지하고 `React()`에서 `IsObstacle(piece) && IsItem(target)` 분기 추가 (`target == Wind` 차단, `Result(target, piece)` 조회, `ConsumeItem` 이벤트 기록, `result == piece` 확산 시 중심 `Mobile = true` 유지 + `Spread` / `ResolveWaves`).
2. `Assets/Scripts/Map/InteractionVisualResolver.cs`: `Rock → Grass` 파괴(`Break`) 매핑(`hit.BeforePiece == Grass`) 및 Wave 0 역방향 `Ice/Tree → Water` 중심 칸의 중복 `Grow` 방지(`hit.Wave == 0 && hit.SourcePiece == hit.AfterPiece`).
3. `Assets/Tests/Editor/InteractionChainTests.cs`, `InteractionEventTests.cs`, `InteractionVisualResolverTests.cs`: 역방향 6종 성공, `Wind` 및 비상호작용 원소 차단, 중심 `Mobile` 유지/신규 `Mobile=false`, 넉백, 이벤트 및 연출 매핑 검증 추가.
