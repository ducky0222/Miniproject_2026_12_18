# 6-2단계 승인본 (PlayScene 일시정지 팝업 & 클리어 결과창 UI)

1. 두 팝업(PausePopup, ClearResultPopup) 모두 Canvas의 직계 자식 오브젝트로 두고, 루트에 전체 화면 어두운 반투명 Image(raycastTarget=true, 인스펙터 조절 가능)를 배치한 뒤 그 자식에 UI 카드를 구성해 팝업에 집중되도록 한다. 모든 신규 텍스트는 Assets/Fonts/NotoSansKR-SemiBold SDF.asset을 사용한다.
2. 일시정지 팝업 (PausePopup):
   - 우측 PauseButton 클릭(또는 Esc)으로 토글.
   - 기존 BottomLeftArea의 RestartButton과 ResetButton을 제거해 BottomLeftArea에는 UndoButton만 남기고, 재시작·초기화는 PausePopup 내부 버튼에서만 처리한다. (TestScene_JW 호환 유지)
   - PlacementPaused(맵 배치 중 일시정지): 제목 "맵 배치 중 일시정지", 재시작 비활성화(연회색), 하단 문구 "재시작 버튼 비활성화" / "계속하기를 누르면 중단된 맵 배치 재개".
   - Observing(NPC 이동 중 일시정지): 제목 "NPC 이동 중 일시정지", 재시작 활성화(RestoreRun), 하단 문구 "재시작 시 NPC 실행 직전 배치로 복구" / "계속하기를 누르면 NPC 이동 재개".
   - 2x3 버튼: 계속하기(RequestResume), 재시작(RestoreRun), 초기화(확인창->RestartStage), 환경 설정(UI 자리만 배치, 기능 미연결), 스테이지 선택(확인창->TryPrepareLeave+SelectScene), 게임 종료(확인창->종료).
   - PausePopup 열림 중 뒤쪽 플레이어·관찰자 이동 및 수동 회전 입력을 차단한다.
3. 클리어 결과창 (ClearResultPopup / StageClearResultUI):
   - PlaySceneController.ClearCompleted 수신 시(진행도 저장 완료 후) 오픈.
   - 어두운 다크 그린-슬레이트 반투명 배경(인스펙터 알파 조절 가능, 뒤쪽 NPC_Victory 확인 가능) 위에 금색 트로피 아이콘, "STAGE CLEAR", "STAGE-XX 클리어", 세로 3단 버튼("다음 스테이지"[STAGE-10 등 마지막 스테이지에서 숨김], "다시하기", "스테이지 선택") 배치.
   - SaveFailed 수신 시 오류 문구와 "저장 재시도" 버튼을 표시하고 미저장 상태에서 다음 스테이지·스테이지 선택을 차단한다.
4. 시블링 순서: InGamePalette -> PausePopup -> ClearResultPopup -> ActionDialog(최상단).
5. PlayScene 기존 텍스트 TMP 일괄 통일(6-3)과 전체 E2E·Windows 빌드(6-4)는 6-2 완료 후 진행한다.
