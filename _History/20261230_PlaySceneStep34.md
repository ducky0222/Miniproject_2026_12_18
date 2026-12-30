# 3-4단계 승인본

PlaySceneController에 같은 씬 내 다음 스테이지 전환(TryLoadNextStage), 다시하기(TryRestartStage), 선택 화면 복귀 준비(TryPrepareLeave)와 조회 프로퍼티(CurrentStage, HasNextStage, GetNextStage, CanRestartStage)를 구현한다.
StageProgressManager에는 로드 실패 시 로딩 상태를 안전하게 정리·복구할 수 있는 CancelLoading을 추가하고, PlayableCubemap.State의 CanLoadBoard를 internal로 공개해 중복 상태 검사를 피한다.
PlaySceneClearTests와 StageProgressManagerTests를 확장해 연속 클리어·다음 스테이지 전환, 다시하기·재클리어, 저장 실패 차단 및 재시도 후 전환, 마지막 스테이지(STAGE-10) 다음 차단, 로드 실패 롤백, 디스크 재로드 영속성 및 자연 프레임 PlayMode 실행을 검증한다.
결과창 UI 및 버튼 연결은 후속 단계에서 진행하며 PlayScene.unity는 수정하지 않는다.
