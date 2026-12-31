# 맵 배치 단계 오브젝트 호버 힌트 구현 계획 (승인본)

- 승인 일시: 2026-12-30
- 대상 프로젝트: `C:\UnityTeamProjects\Miniproject_2026_12_18` (`TestScene_JW`)
- 선택 사양:
  - 설명 문구 밀도: A안 (핵심 기능 1줄 + 주요 상호작용 요약 2~3줄)
  - 툴팁 표시 위치: 1안 (마우스 커서 옆 플로팅, 화면 경계 자동 반전·클램핑)
  - 플레이어 발밑 겹침: 표시 (플레이어 본체는 제외하되 발밑 함정·도착 지점은 표시)
  - 본문 오브젝트 색상 강조: 설명 본문에 등장하는 다른 오브젝트 명칭도 5개 분류 색상으로 자동 Rich Text 강조
  - UI 톤: 하얀색 NPC 이름 포함 5가지 분류 색상과 기본 본문 글자색이 모두 선명하고 튀지 않게 조화되는 차분한 딥톤 반투명 카드 + 은은한 밝은 테두리 + 상단 카테고리 악센트 바 (`ActionDialog` 계열, 인스펙터에서 모든 색상 수정 가능)

## 구현 구성
1. `Assets/Scripts/Data/MapObjectDefinition.cs`:
   - `_tooltipDescription`, `_mobileTooltipDescription` (`[TextArea]`) 필드 및 프로퍼티 추가.
   - `Assets/GameData/MapObjects/*.asset` 15종(플레이어 제외)에 기획서 기반 문구 등록.
2. `Assets/Scripts/Map/PlayableCubemap.cs`:
   - 읽기 전용 호버 조회 메서드 `TryGetHoverCell(Vector3 worldPos, out HoverInfo info)` 추가(배치 단계 `CanAcceptStep`일 때만 허용, 2D 콜라이더 없이 활성 면 역변환 그리드 판정, 깃발 겹침·이동 가능 여부 함께 반환).
3. `Assets/Scripts/UI/ObjectHoverTooltip.cs` (신설):
   - New Input System `Mouse.current` 추적 + `EventSystem.IsPointerOverGameObject()` UI 버튼 제외.
   - 같은 오브젝트 칸 위 `1.0초`(인스펙터 조절 가능) 체류 시 부드러운 페이드인 표시, 이탈·이동·회전·팝업·상태 전환 시 즉시 숨김.
   - 5종 분류 색상(NPC 하얀색, Goal 노란색, 함정 보라색, 장애물 하늘색, 원소 초록색)으로 제목 및 본문 내 다른 오브젝트 명칭 자동 Rich Text 색칠(`장애물`, `불가` 등 오탐 방지).
   - 커서 옆 플로팅 배치 및 Canvas 경계 자동 반전/클램핑 (`raycastTarget = false`, `blocksRaycasts = false`).
4. `Assets/Scenes/TestScene_JW.unity`:
   - `InGamePalette`에 `ObjectHoverTooltip` 부착 및 `_map` 연결·저장(Edit Mode 인스펙터에서 지연 시간·색상·폰트 크기 즉시 수정 가능).
