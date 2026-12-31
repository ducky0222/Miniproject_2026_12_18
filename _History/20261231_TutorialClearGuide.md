[STATUS_HEADER]

RULE_LOADED: [YES]

CURRENT_PHASE: [EXECUTE]

USER_APPROVAL: [GRANTED]

BACKUP_STATUS: [N/A]

# 01.Tutorial 클리어 유도 4단계 연출 승인 계획 (2026-12-31)

## 확정 요구사항
1. **① 1차 `NPC 시작` 유도**: 보드에 `흙(Dirt)` 생성(물+불구덩이 상호작용) 후 `NPC 시작` 버튼 반짝임.
2. **② 한 바퀴 관찰 → `||` + `ESC` 유도**: NPC 출발 후 **한 바퀴 완료(`HasCompletedLoop`) 또는 경과 시간(`_npcPauseGuideDelay`, 기본 10초) 중 먼저 도달하는 시점**에 우상단 일시정지 `||` 버튼 반짝임 + 바로 아래 `ESC` 키캡 연출.
3. **③ 일시정지 팝업 `재시작` 유도**: `GameState.Observing`에서 팝업 내 `재시작` 버튼 반짝임 → 클릭 시 직전 배치 복구.
4. **④ 2차 강화 `NPC 시작` 유도**: 보드에 `풀(Grass)` 생성(흙+나무 상호작용) 시 1차보다 훨씬 강한 골드 반짝임으로 `NPC 시작` 유도 → 클리어.
5. **사전 확인**: 수정된 `01.Tutorial.asset`에서 흙 생성 후 NPC 실행 시 반복(`Repeated`) 경로 여부 확인.
