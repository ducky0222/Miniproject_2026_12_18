[STATUS_HEADER]

RULE_LOADED: [YES]

CURRENT_PHASE: [EXECUTE]

USER_APPROVAL: [GRANTED]

BACKUP_STATUS: [N/A]

# 01.Tutorial 뒤로가기(UndoButton + Z 키캡) 안내 승인 계획 (2026-12-31)

## 확정 요구사항
1. **단계 확장**: `Movement` → `RotationDelay` → `RotationHint` → `SpaceHint` → `Returning` → **`UndoDelay`(1초)** → **`UndoHint`(뒤로가기 버튼 반짝임 + 버튼 위 `Z` 키캡)** → **`UndoExiting`** → `Completed`.
2. **직접 복귀 포함**: SPACE 키 복귀뿐만 아니라 회전 버튼으로 직접 원래 면에 돌아온 경우에도 `UndoDelay`(1초) → `UndoHint`로 진입.
3. **종료 조건**: 뒤로가기 버튼 클릭 또는 `Z` 키 입력으로 실제 `UndoStep()`이 1회 실행되면 버튼 반짝임을 즉시 끄고 `Z` 키캡 눌림 피드백 후 축소·페이드아웃 퇴장(`UndoExiting` → `Completed`).
4. **예외 처리**:
   - 이미 Undo를 1회 이상 사용했으면(`_undoUsed`) 뒤로가기 안내 생략.
   - 일시정지·팝업·미리보기 회전 중에는 `UndoDelay` 시간 차감 중단 및 `UndoHint` 임시 숨김.
   - NPC 실행, 실패/클리어, `02.Tutorial` 전환, 재시작 시 즉시 정리.
5. **리소스 및 UI**:
   - `Assets/Prefabs/TutorialKeys/Z.png`를 `W.png`와 동일한 규격/디자인으로 생성.
   - `UndoButton` 기준 UI 3레이어(`Glow`, `Base`, `Z`)로 해상도 독립적 정렬.
