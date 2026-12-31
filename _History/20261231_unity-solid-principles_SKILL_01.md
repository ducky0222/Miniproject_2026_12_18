---
name: unity-solid-principles
description: 이 Unity 프로젝트에서 C# 코드, Asset, Editor 도구를 개발하거나 검토할 때 프로젝트의 설계, 협업 및 검증 규칙을 적용한다.
---

# Unity Solid Principles

## 1. Project Environment
- Engine: Unity 6
- Language: C#
- Render Pipeline: URP
- Input: New Input System
- Target Platform: Windows PC
- IDE: Visual Studio Code
- 실제 Unity 버전과 패키지는 ProjectSettings 및
  Packages/manifest.json을 확인한다.

## 2. Coding Convention
- 클래스, 함수, 프로퍼티는 PascalCase를 사용한다.
- private 필드는 _camelCase를 사용한다.
- 지역 변수와 매개변수는 camelCase를 사용한다.
- 접근 제한자를 명시적으로 작성한다.
- Inspector에서 설정할 private 필드는
  [SerializeField]를 사용한다.
- 기존 프로젝트의 네이밍 규칙을 우선한다.
- #region,#endregion을 사용해 Constants and Fields/Public Properties/Public Methods/Private Methods/MonoBehaviour Methods 등으로
분류해서 정리한다. 만약 새로운 클래스를 상속한다면 그 상속해서 사용하는 가상함수들도 구분한다.

### 주석 작성 방식

- 각 클래스, 함수, 프로퍼티, 필드에 역할과 사용법을 한국어로 설명한다. 이름이나 구현을 그대로 반복하는 설명은 피한다.
- 클래스와 구조체는 `/// <summary>`에 책임과 사용 목적을 적는다. partial 클래스는 각 파일이 맡은 기능을 설명한다.
- 함수는 `/// <summary>`에 동작과 호출 조건을 적는다. Unity 생명주기 함수는 그 시점에 처리하는 작업을 설명한다.
- 매개변수는 `<param>`에 의미, 단위와 제약을 적고, 반환값은 `<returns>`에 성공 결과와 실패 시 반환값을 적는다. out 값이 유효한 조건도 명시한다.
- 프로퍼티는 `/// <summary>`에 제공하는 정보와 `null`, `-1` 등 특수값의 의미를 적는다.
- 내부 필드는 `//`로 저장 목적과 사용 시점을 설명한다. Inspector 설정 필드에는 코드 주석과 함께 `[Tooltip]`으로 설정 방법, 단위, 적용 조건을 안내한다.
- 함수 내부에서는 복잡한 처리의 이유나 순서상 주의점이 있을 때만 `//`를 사용한다. 동작이 바뀌면 관련 주석과 툴팁도 함께 갱신한다.

## 3. Unity Development Rules
- MonoBehaviour의 생명주기를 고려한다.
- 초기화와 외부 객체 참조 시점을 구분한다.
- 물리 연산은 FixedUpdate 사용을 우선 검토한다.
- 프레임에 독립적인 이동 및 회전을 구현한다.
- Unity 버전에 맞는 API를 사용한다.
- 기존 Scene, Prefab, Inspector 참조를 유지한다.
- Unity 관련 작업에는 설치된 Unity Skill을 활용한다.
- Input Action의 활성화와 비활성화는 소유자가 담당한다. 공유 Action Map을
  개별 컴포넌트가 임의로 비활성화하지 않는다.
- 물리 이동에 사용할 단발 입력은 입력 처리 시점에 저장하고
  물리 단계에서 한 번만 소비한다. 비활성화 시 남은 입력을 초기화한다.
- Runtime 코드가 UnityEditor에 의존하지 않도록 Editor 전용 코드는
  Editor 폴더, Editor 전용 Assembly 또는 #if UNITY_EDITOR로 분리한다.

## 4. Performance
- Update에서 불필요한 메모리 할당을 피한다.
- 반복적인 GetComponent 호출을 피한다.
- 빈번하게 사용하는 Animator 파라미터는
  Animator.StringToHash 사용을 고려한다. 
  또한 코드 상에서 색상을 변경하려고 Shader의 _BaseColor 등에도 접근할 때
  Shader.PropertyToID 사용을 고려한다.
- 빈번한 객체 생성 및 제거에는 Object Pooling을 검토한다.
- 이벤트 등록 및 해제 시점을 관리한다.
- 불필요한 최적화나 과도한 추상화를 피한다.
- Pool 객체는 반환할 때 이전 사용의 이벤트 구독과 예약된 작업을 정리한다.
  다시 대여할 때 속도, 타이머, 대상 참조 등이 초기화되었는지 확인한다.
- 성능 개선은 가능한 경우 동일한 Scene과 조건에서 Unity Profiler로
  변경 전후의 Frame Time과 GC Alloc을 비교하고 측정 환경을 기록한다.

## 5. Architecture
- 클래스의 책임을 명확하게 분리한다.
- 기존 프로젝트 구조를 우선적으로 따른다.
- 재사용성과 유지보수성을 고려한다.
- 필요하지 않은 Singleton을 추가하지 않는다.
- 작은 기능을 위해 복잡한 구조를 도입하지 않는다.

## 6. Development Workflow
- 코드 수정 전 관련 파일과 의존성을 확인한다.
- Git 작업 전 git status --short로 기존 변경을 확인하고, 작업 후 diff와
  새 파일을 검토한다. 다른 작업자의 변경을 덮어쓰거나 되돌리지 않는다.
- 여러 파일을 수정하는 경우 작업 계획을 먼저 설명한다.
- 요청받은 기능과 관련된 파일만 수정한다.
- 기존 기능이 동작하는 상태를 최대한 유지한다.
- 구조적 변경이 필요한 경우 사용자와 먼저 협의한다.

## 7. Safety Rules
- 기존 .meta 파일을 임의로 삭제하거나 변경하지 않는다.
- Asset 이동과 이름 변경은 Unity Editor에서 우선 처리한다. 외부에서
  이동할 때는 대응하는 .meta도 함께 이동해 기존 GUID를 유지한다.
- Scene과 Prefab의 diff에서 의도하지 않은 재직렬화나 참조 변경을 확인한다.
  충돌을 해결한 뒤에는 Missing Script와 누락된 Inspector 참조를 점검한다.
- Library, Temp, Obj 등 자동 생성 폴더를 수정하지 않는다.
- Scene과 Prefab의 변경이 필요한 경우 먼저 설명한다.
- 승인 없이 패키지를 설치하거나 제거하지 않는다.
- 소스 백업, Git commit과 push, 승인 문서 보존은 [backup-conventions](../backup-conventions/SKILL.md)를 따른다.
- API Key, 비밀번호 등의 정보를 코드에 작성하지 않는다.

## 8. Testing
- 변경 후 컴파일 오류 여부를 확인한다.
- 가능한 경우 Unity Test Framework를 사용한다.
- 좌표 변환과 Stage 데이터 검증 같은 순수 로직은 Edit Mode에서,
  생명주기, 물리, Pool 재사용처럼 실행 상태에 의존하는 동작은 Play Mode에서 검증한다.
- 버그 수정 시 재현 조건과 기대 결과를 기록하고 같은 조건으로 수정 후 확인한다.
  자동화하기 어려운 경우 수동 재현 절차와 실제 결과를 남긴다.
- Editor 전용 의존성이나 플랫폼별 코드가 변경되면 가능한 경우
  Windows Player 빌드도 확인하고 Editor 검증과 구분해 보고한다.
- Unity 실행 환경을 사용할 수 없는 경우 이를 명시한다.
- 실행하지 않은 테스트를 성공했다고 보고하지 않는다.

## 9. Communication
- 모든 설명은 한국어로 작성한다.
- 기술 용어와 코드 식별자는 영어를 유지한다.
- 작업 완료 후 다음 내용을 보고한다.
  1. 변경된 파일
  2. 주요 변경 내용
  3. 변경 이유
  4. 검증 결과
  5. 추가로 확인해야 할 사항

## 10. Serialization and Editor Tools
- 직렬화된 필드의 이름을 변경할 때는 [FormerlySerializedAs("이전필드명")]으로
  기존 값을 보존하고 FindProperty 등 문자열로 참조하는 코드도 갱신한다.
- Stage나 저장 데이터에 쓰이는 enum은 기존 숫자 값을 유지한다.
  항목 추가 시 기존 값이 밀리지 않도록 하고 삭제한 값을 다른 의미로 재사용하지 않는다.
- 필드 타입이나 데이터 구조 변경 시 기존 데이터의 변환 방법을 먼저 협의한다.
  변경 후 기존 Asset을 다시 열어 값과 참조가 유지되는지 확인한다.
- Custom Inspector는 SerializedObject와 SerializedProperty를 우선 사용한다.
  직접 수정할 때는 변경 전에 Undo.RecordObject를 호출하고 Prefab Instance의
  변경은 PrefabUtility.RecordPrefabInstancePropertyModifications로 기록한다.
- Editor 도구 변경 후에는 해당 편집 동작의 Undo/Redo와 저장 후 다시 열기를 확인한다.
