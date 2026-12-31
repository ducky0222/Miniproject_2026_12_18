[STATUS_HEADER]

RULE_LOADED: [YES]

CURRENT_PHASE: [EXECUTE]

USER_APPROVAL: [GRANTED]

BACKUP_STATUS: [N/A]

# 01.Tutorial 못 미는 오브젝트 호버 힌트 안내 승인 계획 (2026-12-31)

## 확정 요구사항
1. **트리거 조건**: `01.Tutorial` (`PlayScene`, `STAGE-01`)에서 WASD 첫 이동 완료 이후, 어떤 오브젝트든 밀다가 실패하는 애니메이션(`PrepareBlockedBump` / `BeginBlockedPush`)이 발동하면 **현재 진행 중인 단계보다 최우선으로 먼저 진행**.
2. **대상 오브젝트**: 방금 밀다가 부딪힌 바로 그 앞칸 오브젝트(`blockedCell`, 일반 벽·NPC 등 호버 가능한 대상)를 가리켜 호버 유도.
3. **시각 연출 (`TutorialWallHoverGuide.cs`)**:
   - 대상 타일 테두리 반짝임 + 가상 마우스 커서가 우하단에서 대상 중앙으로 이동 후 **1초 머무름(호버) + 원형 진행 링** 시범 루프(`raycastTarget = false`, 실제 OS 마우스 강제 이동 없음).
   - 실제 마우스가 대상 칸 위에 올라와 있을 때는 가상 커서를 살짝 투명화해 겹침 방지.
4. **완료 및 생략 조건**:
   - `ObjectHoverTooltip`에서 실제 호버 힌트가 1회 표시되면(`TooltipShown`) 즉시 안내 완료 → 페이드아웃 퇴장 → 중단해 두었던 `_resumeStep`으로 복귀.
   - 벽/오브젝트에 부딪히기 전에 이미 호버 힌트를 1회 이상 띄워봤다면 안내 생략.
5. **예외 처리**: 일시정지·팝업·다른 면 회전 시 임시 숨김, NPC 실행·실패/클리어·재시작·`02.Tutorial` 전환 시 즉시 정리.
