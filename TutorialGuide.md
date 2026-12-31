# 01.Tutorial 조작 안내 인수인계

2026년 12월 31일 기준 · Unity 6000.3.26f1

**구현 완료** — 첫 이동을 알려 주는 WASD 키캡부터 회전 버튼 강조, SPACE로 플레이어 시점에 복귀하는 안내까지 연결했다. 조작을 강제하지 않으며, 이미 조작법을 아는 플레이어는 안내를 기다리지 않고 진행할 수 있다.

**다음 작업** — [PlayScene](Assets/Scenes/MainStream/PlayScene.unity)에서 실제 마우스와 키보드로 전체 흐름을 한 번에 확인한다. 기존 검증은 가상 키보드, 이동 메서드와 버튼의 `onClick` 호출을 사용했다. 실제 포인터 위치와 클릭 판정은 별도 확인이 필요하다.

## 적용 범위

- 씬 경로가 `Assets/Scenes/MainStream/PlayScene.unity`이고 현재 보드가 [01.Tutorial 원본](Assets/GameData/Stages/01.Tutorial.asset)이며 `StageId`가 `STAGE-01`일 때만 안내를 시작한다. 이름이 같은 복제 맵이나 다른 씬은 대상에서 제외한다.
- 재시작하거나 01.Tutorial에 다시 진입하면 처음부터 안내한다. 해당 플레이에서 첫 이동을 되돌리거나 중앙으로 돌아와도 WASD를 다시 표시하지 않는다.
- `Utility`는 PlayScene 전체에서 사용한다. 다른 스테이지에서도 카메라 캐시를 사용할 수 있지만 튜토리얼은 표시하지 않는다.

## 플레이 흐름

| 단계 | 화면과 동작 | 다음 단계로 넘어가는 조건 |
|---|---|---|
| `Movement` | 시작점 주변에 위 W, 오른쪽 D, 아래 S, 왼쪽 A를 고정한다. 시계 방향으로 눌림 시범을 보이고 WASD와 방향키에 반응한다. | 확정된 플레이어 칸이 시작 칸과 달라진다. 이동 실패 시 유지한다. |
| `RotationDelay` | WASD가 0.25초 동안 사라진다. 첫 이동 확정과 동시에 2초 대기를 시작한다. | 대기 완료 또는 조기 회전 |
| `RotationHint` | 상하좌우 회전 버튼에 노란 삼각형을 겹쳐 밝기와 크기를 바꾼다. 강조 이미지는 클릭을 가로채지 않는다. | 실제 미리보기 시작 |
| `SpaceHint` | 버튼 강조를 끄고 맵 하단에 SPACE 키캡을 한 개 표시한다. 다른 면으로 연속 회전해도 중복 생성하지 않는다. | 복귀 요청 또는 직접 원래 면으로 회전 |
| `Returning` | 복귀 예약에도 즉시 눌림을 표시한다. 0.1초 뒤부터 0.25초 동안 축소하며 숨긴다. | 키캡 퇴장 완료 |
| `Completed` | 안내와 대기 코루틴을 정리한다. 실제 시점 복귀는 기존 회전 컨트롤러가 끝까지 처리한다. | 새 보드 로드 또는 재시작 |

| 이동 안내 | 회전 버튼 강조 | SPACE 복귀 안내 |
|---|---|---|
| [![시작 칸 주변 WASD](History/20261231_PlayScene_TutorialKeys.png)](History/20261231_PlayScene_TutorialKeys.png) | [![회전 버튼 강조](History/20261231_TutorialRotation.png)](History/20261231_TutorialRotation.png) | [![하단 SPACE 키캡](History/20261231_TutorialSpace.png)](History/20261231_TutorialSpace.png) |

### 예외 처리

- **첫 이동 전 회전** — 미리보기 동안 WASD를 숨긴다. 플레이어 시점으로 돌아오면 이동 안내를 재개한다.
- **첫 이동 후 2초 이내 회전** — 대기 코루틴을 취소하고 바로 SPACE 단계로 넘어간다. 추가 이동으로 대기가 다시 시작되지 않는다.
- **회전 도중 SPACE 입력** — 기존 복귀 예약을 따른다. SPACE 없이 직접 원래 면으로 돌아오면 눌림 시범을 종료한다.
- **일시정지·팝업** — 안내를 숨기고 회전 입력이 허용되지 않는 구간을 대기에서 제외한다. 재개 후 남은 시간을 이어서 계산한다.
- **NPC 실행·관찰, 실패·클리어, 스테이지 교체** — 진행 중인 안내를 정리한다. 이동에 따른 자동 면 전환은 수동 미리보기로 취급하지 않는다.

## 수정할 때 찾아볼 곳

PlayScene의 `PlayableCubemap` 오브젝트에서 아래 두 컴포넌트를 조절한다. 수치는 현재 씬에 저장된 값이다.

| 컴포넌트 | Inspector 항목 | 현재 값 |
|---|---|---|
| Tutorial Move Guide | Size / Brightness / Speed | 0.78 / 0.6 / 1배 |
| Tutorial Move Guide | Fade Seconds / Rotation Guide Delay | 0.25초 / 2초 |
| Tutorial Rotation Guide | Brightness / Pulse Scale / Pulse Seconds | 0.8 / 1.15배 / 1.2초 |
| Tutorial Rotation Guide | Size / Offset Y | 2.2 × 0.6타일 / −1.8타일 |
| Tutorial Rotation Guide | Interval / Fade Seconds | 1.2초 / 0.25초 |

| 파일 | 담당 기능 |
|---|---|
| [TutorialMoveGuide.cs](Assets/Scripts/Map/TutorialMoveGuide.cs) | 대상 맵 판별, 단계 전환, 첫 이동 확정, 대기와 재시작 처리 |
| [PlayableCubemap.Guide.cs](Assets/Scripts/Map/PlayableCubemap.Guide.cs) | 확정 칸, 방향 입력, 표시 가능 여부, 시작 면 위치 연결 |
| [TutorialRotationGuide.cs](Assets/Scripts/Map/TutorialRotationGuide.cs) | 버튼 강조, 마우스 접근 시 밝기 변화, SPACE 등장과 퇴장 |
| [CubePreviewController.cs](Assets/Scripts/Map/CubePreviewController.cs) | 실제 회전·복귀와 예약 처리. 안내는 `IsPreviewing`, `IsReturning`을 읽는다. |
| [TutorialKeycap.cs](Assets/Scripts/Map/TutorialKeycap.cs) | 글자판, 받침, 빛 레이어의 공통 연출 |
| [이동 키 프리팹](Assets/Prefabs/TutorialKeys/TutorialKeycap.prefab) · [SPACE 프리팹](Assets/Prefabs/TutorialKeys/TutorialSpaceKey.prefab) | 키 모양과 스프라이트 연결. 이미지는 같은 폴더에 있다. |
| [Utility.cs](Assets/Scripts/Utilities/Utility.cs) | 대기 객체 재사용과 메인 카메라 등록·해제 |
| [ObjectHoverTooltip.cs](Assets/Scripts/UI/ObjectHoverTooltip.cs) | 직접 지정한 카메라를 우선하고 Utility 캐시와 `Camera.main`을 차례로 확인 |

### 유지보수 시 주의점

- `WaitForRotationGuide()`는 `Utility.GetWaitForSeconds(0.05f)`를 재사용한다. 대기 구간 양끝에서 `CanTickPreview`가 참이면 실제 경과 시간을 차감한다. 표시 시작에는 프레임과 대기 간격에 따른 오차가 있다. 매 프레임 달라지는 잔여 시간을 캐시 키로 사용하지 않는다.
- PlayScene 루트의 `Utility`는 한 개다. 정적 대기 함수는 인스턴스 없이 호출할 수 있지만 카메라 등록은 인스턴스의 `Awake`와 `Start`에서 처리한다. SPACE는 맵 기준 월드 좌표에 배치한다.
- 회전 버튼의 원래 색상과 클릭 영역은 유지한다. 강조가 끝나도 비활성화된 이미지가 재사용을 위해 남을 수 있으므로 검증 시 실제 표시 여부를 확인한다.

## 검증 기록

아래는 기능 구현 당시의 Play Mode 결과다. 문서 작성 시에는 현재 코드, 씬 설정과 기록을 대조했다.

| 확인 항목 | 기록된 결과 |
|---|---|
| WASD와 방향키 8개, 이동 거절, 되돌리기, 재시작 | 첫 이동 성공 후 0개, 되돌리기 후 0개, 재시작 후 4개. 차단 칸 이동 거절 확인 |
| 회전 대기와 일시정지 | 2초 설정에서 약 2.033초 후 4개 강조. 일시정지 중 대기 유지 |
| 조기·연속 회전, 회전 중 SPACE, 수동 복귀 | SPACE 1개 유지, 복귀 후 안내 종료 |
| NPC 시작, 02.Tutorial로 전환 후 회전 | 이동 키·회전 강조·SPACE 표시 없음 |
| Unity와 보조 빌드 | Unity Console 오류 0건. 보조 빌드 오류 0건, 기존 경고 6건 |

상세 기록은 [WASD 검증](History/20261231_PlayScene_TutorialMoveGuide.txt)과 [회전·SPACE·Utility 검증](History/20261231_TutorialRotation_Utility.txt)에 있다. 작업 전 백업은 프로젝트 외부 `Miniproject_2026_12_18_Backup`의 `20261231_1525`와 `20261231_1558` 버전이다.

## 다음 작업과 완료 기준

아래 목록은 후속 작업 제안이다. 새 안내 기능의 범위는 아직 확정되지 않았다.

1. [ ] **실제 입력으로 전체 경로 확인** — PlayScene에서 첫 이동 → 2초 대기 → 회전 버튼 클릭 → SPACE 복귀를 한 번에 진행한다. 네 버튼 각각에서 마우스를 올렸을 때 밝아지는지, 클릭 한 번에 한 번만 회전하는지, 복귀 후 플레이어가 정상 이동하는지 확인한다.
2. [ ] **화면 배치와 가독성 점검** — 16:9, 16:10, 4:3에서 SPACE 키가 하단 회전 버튼이나 퍼즐 정보를 가리는지 확인한다. 필요하면 `Size`와 `Offset Y`를 조절하고 같은 장면을 다시 캡처한다.
3. [ ] **예외 회귀 검사** — 대기 중 팝업 열기·닫기, 재시작, 연속 이동으로 면 바꾸기, 02.Tutorial 전환을 반복한다. 이전 코루틴이 뒤늦게 강조를 켜지 않고 각 단계에서 가이드가 중복되지 않아야 한다. 다른 씬과 독립 실행 빌드에서도 대상 제한을 확인한다.
4. [ ] **반복 검증 자동화** — 단계 전환과 대기 취소를 Play Mode 테스트로 보존한다. 특히 회전 중 SPACE 예약, 첫 이동 전 회전, 다른 보드 로드 직후의 표시 개수를 검증한다.
5. [ ] **다음 안내 범위 결정** — 실제 플레이에서 복귀 후 무엇을 해야 할지 헷갈리는지 관찰한다. 필요하면 기존 `NPC 시작` 버튼을 한 번 강조하는 방안을 검토한다. 현재 구현은 SPACE 복귀 안내에서 끝난다.
