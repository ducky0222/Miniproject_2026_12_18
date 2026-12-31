# 6-3단계 승인 작업 계획: PlayScene 기존 텍스트 NotoSansKR-SemiBold SDF TMP 일괄 통일

- 승인 일시: 2026-12-30 20:25
- 대상 씬/파일:
  - `Assets/Scripts/UI/InGameUIController.cs`
  - `Assets/Scripts/UI/ObjectHoverTooltip.cs`
  - `Assets/Scenes/MainStream/PlayScene.unity`
- 표준 폰트: `Assets/Fonts/NotoSansKR-SemiBold SDF.asset` (및 공유 머티리얼)

## 작업 항목
1. 수정 대상 원본 3건을 `C:\UnityProjects\Miniproject_2026_12_18_Backup\`에 백업하고 SHA-256 해시를 검증한다.
2. `InGameUIController.cs`가 `TestScene_JW`의 기존 Legacy `Text`(`_title`, `_status`, `_heading`, `_message`)를 유지하면서 `TMP_Text`도 병행 지원하도록 확장한다.
3. `ObjectHoverTooltip.cs`에 선택적 `[SerializeField] private TMP_FontAsset _fontAsset;`를 추가해, `PlayScene`에서는 `NotoSansKR-SemiBold SDF` 기반 `TextMeshProUGUI` 카드를 생성하고 미지정 씬(`TestScene_JW`)에서는 기존 Legacy `Text` 동작을 유지한다.
4. `PlayScene.unity`에 남아 있는 Legacy `Text` 10개와 `LiberationSans SDF` TMP 3개를 모두 `NotoSansKR-SemiBold SDF` `TextMeshProUGUI`로 통일하고, `InGameUIController` 및 `ObjectHoverTooltip._fontAsset` 참조를 연결한다.
5. Unity Editor 컴파일 오류 0건, Console 오류 0건, `PlayScene` 내 `Legacy Text = 0` / `LiberationSans SDF = 0`, 기존 테스트 및 신규 폰트/호버 툴팁 검증 통과를 확인한다.
