# SYS-04 장애물·함정 연쇄 반응 보완 계획

## 1. 배경 및 원인

- `STAGE-02` 후면(`B(3,3)` 불구덩이에 이동 가능한 나무 진입) 테스트에서 인접한 비이동 나무(`B(4,3)`)로 불구덩이가 연쇄 확산되지 않는 문제 확인.
- 원인: `Assets/Scripts/Map/InteractionBoard.cs`의 `ResolveWaves()`가 `if (old != Empty && !IsItem(old)) continue;`로 기존 원소(`Item`) 이외의 장애물·함정 대상 연쇄 반응을 모두 스킵함.
- 추가 보완 대상:
  - `(Obstacle, Trap)`과 `(Trap, Obstacle)` 양방향 `Result` 판정 누락
  - 연쇄 확산 전체 실패 시 `Mobile` 플래그 미복원 및 1단계 `success` 조기 확정 위험

## 2. 수정 대상

- `Assets/Scripts/Map/InteractionBoard.cs`
- `Assets/Tests/Editor/InteractionChainTests.cs` (신규 EditMode 단위 테스트)

## 3. 상세 설계

1. 공통 차단 대상: `Goals[tile]`, `Npc`, `Fixed`, `Blocked`, `Obstacle+Obstacle`, `Trap+Trap`은 스킵하여 기존 상태 유지.
2. `Empty`: `piece` 배치. 장애물이 `Player` 칸에 생성되면 `direction`으로 1칸 밀어냄(후방이 `Empty`/`Trap`이 아니면 해당 타일 실패).
3. `Item` (`old`): 기존과 동일하게 `Result(old, piece)` 적용. `Water + Ice/Tree`는 2방향 추가 생성 웨이브 등록, `Wind + Ice/Tree`는 `Mobile = true`.
4. `Obstacle` (`old` = `Ice/Tree/Rock`, `Mobile` 무관) + `Trap` (`piece` = `Puddle/Pit/Spikes`):
   - `Result(old, piece)` 판정.
   - 확산형(`Ice+Puddle`, `Tree+Pit`, `Rock+Spikes`): 중심을 `piece`로 바꾸고(`Mobile = false`) 4방향 추가 확산 웨이브 등록.
   - 변환/제거형(`Tree+Puddle→Grass`, `Rock+Puddle→Empty`, `Ice+Pit→Empty`, `Rock+Pit→Empty`, `Ice+Spikes→Water`, `Tree+Spikes→Grass`): 즉시 변환/제거(`Mobile = false`).
5. `Trap` (`old` = `Puddle/Pit/Spikes/Hole`) + `Obstacle` (`piece` = `Ice/Tree`):
   - `Hole` (`old == Hole`): 반대편 구멍(`CubeTopology.GetOppositeIndex(tile)`)이 `Hole`로 연결되어 있으면 양쪽 구멍을 제거하고 반대편에 `piece` 배치(`Mobile = false`). 반대편이 `Goals`이거나 `Player` 밀려남 불가 시 해당 타일 실패. 미연결 구멍이면 스킵.
   - 나머지 함정: `Result(piece, old)` 판정. 확산형(`Ice+Puddle`, `Tree+Pit`)은 중심 함정 유지 + 4방향 함정 확산 웨이브 등록, 변환/제거형은 즉시 변환/제거.
6. 다단계 연쇄 실패 롤백 및 안전장치:
   - `pending`에 `(OldPiece, OldMobile, ParentSource)` 저장.
   - 비확산 확정 타일이 1개 이상 성공했을 때만 부모 체인을 거슬러 확정하며, 루트(`-1`)까지 확정된 경우에만 `success = true`.
   - 자식 웨이브가 모두 실패한 연쇄 확산 노드는 `(OldPiece, OldMobile)`을 역순으로 완전 복원.
   - 웨이브 반복 상한(`StageData.CellCount`) 가드 적용.

## 4. 검증 계획

- 원본 백업 및 SHA-256 확인.
- Unity 컴파일 및 Console 오류 0건 확인.
- EditMode NUnit 전체 테스트 실행(기존 8개 + 신규 연쇄 테스트).
- `TestScene_JW` PlayMode 내장 검증 6종 및 `STAGE-02` 연쇄 반응/대표 해법(81회 입력) 클리어 검증.
