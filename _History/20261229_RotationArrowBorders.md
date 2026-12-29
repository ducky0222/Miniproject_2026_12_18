# 회전 화살표 삼각형 테두리(단독 / 반반 분할) 방향 표시 전환 계획

- 작성일: 2026-12-29
- 대상 씬: `Assets/Scenes/TestScene_JW.unity`
- 승인 조건:
  - 기존 `'G'`/`'N'` 글자 마커 제거 → 회전 화살표 버튼 외곽 삼각형 테두리로 방향 표시.
  - 1번 A안: 테두리 외곽/내곽에 얇은 어두운 윤곽선 포함(인스펙터 조절 가능).
  - 색상: Goal = 주황, NPC = 하얀색(`Color.white`).
  - 동시 방향: Goal과 NPC가 같은 방향일 때 삼각형 중앙 축 기준으로 반반 분할 표시(왼쪽 반 Goal, 오른쪽 반 NPC + 중앙 구분선).
  - 뒷면(정반대편 면): 기존과 동일하게 가장 가까운 방향 테두리에 `_oppositeAlpha`(기본 `0.45`) 적용.

## 변경 범위
1. `Assets/Scripts/Map/CubePreviewController.cs`: 기존 `_rotationButtons`를 씬 수정 없이 `CubeEdge(North/East/South/West)`로 안전하게 조회하는 `internal Button GetRotationButton(CubeEdge screen)` 추가.
2. `Assets/Scripts/Map/AdjacentObjectDisplay.cs` (기존 GUID 유지):
   - 월드 공간 `'G'`/`'N'` 마커 제거.
   - 각 회전 버튼과 같은 Canvas 부모(`RotationButton`, `siblingIndex = 0`)에 `raycastTarget = false`인 UI `Image` 테두리 오버레이(`GoalBorder`, `NpcBorder`, `SplitSeam`) 생성.
   - `72 × 48` 삼각형 외곽을 균일 두께로 감싸는 2x 슈퍼샘플링 SDF 중공 삼각형 테두리 스프라이트 생성(내곽/외곽 어두운 윤곽선 포함, 커스텀 `_borderSprite` 지정 가능).
   - 단독 시 `fillAmount = 1f`, 동시 방향 시 `Image.Type.Filled(Horizontal)`로 왼쪽 반 Goal(`0.5f`) + 오른쪽 반 NPC(`0.5f`) + 중앙 구분선 표시.
   - 각 대상의 `IsOpposite` 여부에 따라 독립적으로 `_oppositeAlpha` 적용.
3. `Assets/Scripts/Map/AdjacentDisplayChecks.cs`: 새 삼각형 테두리(단독 전체, 동시 반반 분할, 뒷면 반투명, 회전 중 숨김, 재활성 복구) 검증으로 갱신.
