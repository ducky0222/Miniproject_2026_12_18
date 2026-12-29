# 깃발(Goal) 상시 렌더링 및 오브젝트 겹침 반투명 처리 계획

- 작성일: 2026-12-29
- 대상 씬: `Assets/Scenes/TestScene_JW.unity`
- 승인 조건:
  - 1번 A안: 겹칠 때 깃발을 앞쪽 레이어(`sortingOrder`)로 올려 반투명 표시
  - 2번 1안: NPC가 깃발에 도착해 클리어(`Celebrate`)한 순간에도 겹침 반투명 유지(`Celebrate` 강조색 + 반투명)

## 1. 문제 원인
- `PlayableCubemap`이 칸당 하나의 `_objects[150]` 슬롯만 사용하고 `DefinitionFor(p, goal)`이 `p == Empty`일 때만 `Goal`을 반환해, 원소·장애물이 깃발 칸에 올라오면 깃발이 즉시 풀에 반환됨.
- 플레이어가 깃발 칸에 진입해도 불투명도(`alpha=1`)가 유지되며, 원소가 올라간 깃발에 NPC가 도착하면 `_objects[pos]`가 원소 인스턴스라 `Goal.Celebrate()`가 호출되지 않음.

## 2. 구현 계획
1. **깃발 전용 인스턴스 배열 분리 (`_goals`)**
   - `PlayableCubemap`에 `_goals = new MapObject[StageData.CellCount]` 추가.
   - `DefinitionFor(InteractionPiece p)`는 점유물(`Cells[i]`)만 매핑하고, `Goals[i]`는 `_goals[i]`로 독립 대여·유지·반환.
2. **겹침 감지 및 앞쪽 레이어 반투명 처리**
   - `PlayableCubemap`에 인스펙터 조절 필드 `_goalOverlapAlpha`(기본 `0.35f`) 추가.
   - `Goal` 컴포넌트에 `SetOverlapped(bool overlapped, float alpha)`와 기본 색상/정렬 순서 보존 로직 추가.
   - 겹침 판정 대상: `Cells[i] != Empty`, 배치 플레이어(`_run == null && state.Player == i`), 관찰자(`_run != null && _observerIndex == i`), NPC(`_run != null && _run.Position == i`).
   - 겹칠 때 `sortingOrder = 4`(바닥 `-1`, 오브젝트 `0`, 밀기 `1`, 플레이어 `2`, NPC `3` 위) 및 `alpha = _goalOverlapAlpha` 적용, 겹침 해제 시 원본 `sortingOrder`/`alpha` 복구.
   - `Goal.Celebrate()` 시 강조색을 적용하되 현재 겹침 알파를 유지.
3. **면 전환·일시정지·클리어 연동**
   - `CubeTransition`에 깃발 렌더러 슬롯(`_goals`)을 추가해 회전 시 정립 유지 및 페이드가 현재 겹침 알파를 보존하며 동작하도록 연동.
   - `PlayableCubemap.State.cs` `FreezeActors()`에 `_goals` 애니메이터 포함.
   - `PlayableCubemap.Npc.cs` `Focus()`에서 `_goals` 회전 초기화, `CompleteClearIfNeeded()`에서 `_goals[_run.Position]`으로 `Celebrate()` 호출.
4. **검증 및 회귀 테스트**
   - `InteractionChecks.cs`, `InteractionVisualChecks.cs`의 `Goal` 검증을 `_goals` 기준으로 정합화하고 겹침 유지·반투명·복구·클리어 강조 검증 추가.
   - Unity 컴파일, EditMode NUnit 테스트 및 PlayMode 전체 검증 수행.
