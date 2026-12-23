---
name: harness-test-loop
description: Unity C# 기능 구현과 버그 수정 시 재현 조건을 정하고 소스 백업, 컴파일, Edit Mode 및 Play Mode 검증을 수행한다.
---

# Unity 변경 및 테스트 절차

## Unity Editor 연결과 작업 안전 수칙

- Unity 구현 작업을 시작하기 전에 프로젝트 루트에서 `unity command console status`와 `unity command editor status`를 실행해 CLI와 Pipeline 연결 상태, 대상 프로젝트 경로를 확인한다.
- 수정 전에 기존 컴파일 실패 여부와 Console 오류를 기록한다. Console의 세션과 커서를 보관하고 기존 로그를 임의로 삭제하지 않는다.
- 연결에 실패하면 Editor 실행 여부를 별도로 확인한다. Editor가 종료된 상태라면 자동으로 실행하지 않고 사용자에게 현재 상태와 검증 제약을 알린다.
- Editor를 종료해야 하는 작업은 해당 작업에 착수하기 전에 이유와 종료 시점을 사용자에게 안내한다.
- Play Mode 실행 중에는 일시 정지 상태를 포함해 소스를 수정하지 않는다. Play Mode가 종료된 것을 확인한 뒤 수정한다.
- 사용자 승인 없이 Scene이나 Prefab을 저장하지 않는다.

## 1. 변경 범위와 재현 조건

- [Unity 개발 규칙](../unity-solid-principles/SKILL.md)을 적용하고 호출부, Inspector 참조와 기존 변경을 확인한다. 구조 변경이나 결과를 바꾸는 모호한 요구는 먼저 협의한다.
- 입력, 기대 결과와 실패 기준을 정한다. 버그는 수정 전 재현하고 실제 결과를 기록한다. 신규 기능은 가능하면 구현 전에 실패하는 테스트를 작성한다. 컴파일 오류나 테스트 미발견은 동작 재현으로 간주하지 않는다.
- 문서만 바꾸면 링크, 경로, 지침 간 충돌을 검증한다. 단순 수치나 표시 문구는 새 테스트를 생략할 수 있다. Inspector 연결이나 화면 표시가 바뀌면 실제 동작도 확인한다. 핵심 로직은 한 줄 변경에도 회귀 검증을 적용한다.

## 2. 테스트 선택

| 변경 대상 | 검증 환경 | 확인할 사례 |
|---|---|---|
| CubeTopology, CubeOrientation | Edit Mode | 모서리 왕복, 네 번 회전 후 원상태 |
| CubeBoard, Stage 데이터 | Edit Mode | 경계, 중복 점유, 이동 실패 시 상태 유지 |
| Movement2D, 상자 밀기, Input System | Play Mode | 키 해제 후 한 칸 완주, 막힌 상자, 입력 중복 |
| 면 전환과 Pool 재사용 | Play Mode | 전환 중 입력, 재대여 시 초기화, 이벤트 중복 구독 |
| StageDataEditor | Editor | Undo/Redo, 저장 후 다시 열기, 참조 유지 |

- 계산 로직은 가능하면 순수 C#으로 분리하고 시간과 난수는 테스트에서 제어한다. 기존 구조를 테스트만을 위해 전면 변경하지 않는다.
- 기존 테스트 구성을 먼저 찾는다. 새 테스트의 기본 위치는 `Assets/Tests/Editor/`와 `Assets/Tests/Runtime/`이다. NUnit 참조와 Test Runner에서 실제로 테스트가 발견되는지 확인한다.
- 테스트용 asmdef에서 기본 Assembly-CSharp를 직접 참조할 수 없다. 런타임 Assembly 재편이 필요하면 먼저 협의하고 가능한 컴파일과 수동 재현을 진행한다.
- C# 동작을 Python, Node.js 또는 PowerShell로 모사하거나 문자열 검색만으로 검증하지 않는다.

## 3. 백업과 구현

- 기존 테스트와 소스를 처음 편집하기 전에 [백업 규칙](../backup-conventions/SKILL.md)을 적용한다. 승인 문서 보존도 해당 규칙을 따른다.
- 원본 인코딩, UTF-8 BOM 유무와 줄바꿈을 확인한다. Codex 편집 도구로 요청 범위만 수정하고 원래 형식과 한글이 유지되는지 다시 읽어 확인한다. BOM이 없던 파일에 강제로 추가하지 않는다.

## 4. 재검증과 실패 처리

- 구현을 마치면 모든 변경이 반영된 뒤 Unity 컴파일 결과를 반드시 확인한다. 컴파일과 도메인 재로드가 끝나면 Editor 및 Console 상태를 다시 조회한다. 여러 파일을 수정하는 도중에만 발생한 일시적 오류와 최종 컴파일에 남은 오류를 구분한다. Unity 컴파일을 확인할 수 없으면 미검증 사유를 보고한다.

- Unity 버전과 패키지를 확인한다. 같은 프로젝트가 열려 있으면 해당 Editor의 컴파일 결과와 Test Runner를 이용한다. 중복 실행하거나 잠금 파일을 삭제하지 않는다.
- 생성된 프로젝트 파일이 최신 소스를 반영하고 SDK가 있으면 `dotnet build Assembly-CSharp.csproj --nologo -v q`로 보조 검증한다. Editor 코드 변경 시 `Assembly-CSharp-Editor.csproj`도 빌드한다. 빌드 성공만으로 Unity 테스트 통과를 보고하지 않는다.
- 프로젝트가 닫혀 있고 사용자가 Unity 배치 실행을 승인한 경우에만 프로젝트 루트에서 아래 PowerShell 예시를 사용한다. 필요하면 PlayMode로 바꾸거나 실제 테스트 이름으로 `-testFilter`를 추가한다. 그래픽 검증에는 화면이 있는 Editor를 사용한다.

```powershell
$version = (Get-Content ProjectSettings/ProjectVersion.txt -TotalCount 1).Split(' ')[1]
$unity = "C:\Program Files\Unity\Hub\Editor\$version\Editor\Unity.exe"
$result = Join-Path $env:TEMP ("UnityTests-" + [guid]::NewGuid() + ".xml")
& $unity -batchmode -nographics -runTests -projectPath $PWD.Path -testPlatform EditMode -testResults $result -logFile - | Out-Host
$LASTEXITCODE
$result
```

- 같은 재현 조건으로 다시 검증한다. 종료 코드, 로그, 이번 실행의 결과 XML에서 대상 테스트 이름과 실행·실패·건너뜀 수를 확인한다. 결과 누락이나 실행 0건은 통과로 처리하지 않는다.
- 기존 오류와 이번 변경을 구분하고 실패 원인을 수정해 다시 검증한다. 인코딩 손상이나 복구가 필요한 경우 백업 규칙에 따라 다른 작업자의 변경을 보호한다.
- 회귀 테스트는 보존한다. 이번 실행에서 만든 임시 산출물만 정리하고 결과와 미실행 항목, 남은 수동 확인 절차를 보고한다.
