# 6-1단계 승인본 (TitleScene 통합)

1. TitleScene.unity에 독립 루트 StageProgressManager를 배치하고 StageCatalog.asset을 연결한다.
2. Assets/Scripts/UI/TitleSceneController.cs를 추가해 StartButton(ToStageSelectScene) 클릭 시 진행도 초기화 확인 후 SelectScene으로 이동하고, GameExit 클릭 시 게임을 종료한다. 초기화 실패 시 NotoSansKR-SemiBold SDF 기반 오류 안내·재시도 패널을 표시한다.
3. 기존 OptionButton(CreatePopup)과 GameConfigPopupArea 연결은 그대로 보존한다.
4. PlayMode 통합 테스트로 TitleScene -> SelectScene 씬 이동, StageProgressManager 싱글톤 유지, OptionButton 동작 유지 및 오류 0건을 검증한다.
5. 6-2(PlayScene 성공 결과창 UI 및 기존 텍스트 TMP 통일)는 6-1 완료 보고 후 진행한다. (일시정지 BackToStageChange 버튼은 추후 별도 팝업 작업으로 제외한다.)
