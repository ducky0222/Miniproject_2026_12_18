# 인접면 투명 표시 제거 및 Goal('G') / NPC('N') 방향 마커 리팩토링 계획

- 작성일: 2026-12-29
- 대상 씬: `Assets/Scenes/TestScene_JW.unity`
- 승인 조건:
  - 1번 A안 + 뒷면 1안: Goal/NPC가 현재 화면에 보이지 않을 때 마커 표시, 정반대편 면(뒷면)은 타일 좌표 기준 가장 가까운 변에 반투명(`_oppositeAlpha`, 기본 `0.45`)으로 구분 표시
  - 2번 방안 A: 회전 화살표 버튼(`±450px`, 월드 `±2.8125`)과 같은 선상 양옆 고정 슬롯 페어링 (`N`은 상/하 변 왼쪽·좌/우 변 위쪽, `G`는 상/하 변 오른쪽·좌/우 변 아래쪽)
  - 3번 추천 스타일: 코드 생성 원형 배지(인스펙터 `_badgeSprite` 미지정 시 자동 생성) + `'G'` / `'N'` `TextMeshPro` 텍스트 (인스펙터에서 스프라이트·색상·크기·간격 조절 가능)

## 1. 변경 범위 (기존 GUID `1ea65619db56e0a478faa73efc19432c` 유지)
- `Assets/Scripts/Map/AdjacentObjectScanner.cs`: 20슬롯 전체 스캔 제거 → Goal / NPC 2개 대상의 현재 면 노출 여부, 화면 기준 방향(`North/East/South/West`), 뒷면 여부(`IsOpposite`) 계산.
- `Assets/Scripts/Map/AdjacentObjectObserver.cs`: 회전 중 숨김·중복 갱신 차단 구조 유지, 20칸 `Hit[]` 대신 `Goal` / `Npc` 마커 2개만 관리.
- `Assets/Scripts/Map/PlayableCubemap.Adjacent.cs`: `AdjacentSource()` 제거, `TryScanAdjacent()`가 Goal/NPC 마커 스냅샷을 채우도록 변경.
- `Assets/Scripts/Map/AdjacentObjectDisplay.cs`: 20개 `SpriteRenderer` 슬롯 제거 → `GoalMarker('G')` / `NpcMarker('N')` 2개만 생성·재사용, 방안 A + 뒷면 1안 레이아웃과 인스펙터 설정 제공.
- `Assets/Tests/Editor/AdjacentObjectScannerTests.cs`, `Assets/Scripts/Map/AdjacentObjectChecks.cs`, `Assets/Scripts/Map/AdjacentDisplayChecks.cs`: 새 마커 스펙에 맞춘 EditMode·PlayMode 검증으로 갱신.
