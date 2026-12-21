
# AGENTS.md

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
- 불필요한 주석은 작성하지 않는다.
- #region,#endregion을 사용해 Constants and Fields/Public Properties/Public Methods/Private Methods/MonoBehaviour Methods 등으로
분류해서 정리한다. 만약 새로운 클래스를 상속한다면 그 상속해서 사용하는 가상함수들도 구분한다.

## 3. Unity Development Rules
- MonoBehaviour의 생명주기를 고려한다.
- 초기화와 외부 객체 참조 시점을 구분한다.
- 물리 연산은 FixedUpdate 사용을 우선 검토한다.
- 프레임에 독립적인 이동 및 회전을 구현한다.
- Unity 버전에 맞는 API를 사용한다.
- 기존 Scene, Prefab, Inspector 참조를 유지한다.
- Unity 관련 작업에는 설치된 Unity Skill을 활용한다.

## 4. Performance
- Update에서 불필요한 메모리 할당을 피한다.
- 반복적인 GetComponent 호출을 피한다.
- 빈번하게 사용하는 Animator 파라미터는
  Animator.StringToHash 사용을 고려한다. 
  또한 코드 상에서 색상을 변경하려고 Shader의 _BaseColor 등에도 접근할 떼
  Shader.PropertyToID 사용을 고려한다.
- 빈번한 객체 생성 및 제거에는 Object Pooling을 검토한다.
- 이벤트 등록 및 해제 시점을 관리한다.
- 불필요한 최적화나 과도한 추상화를 피한다.

## 5. Architecture
- 클래스의 책임을 명확하게 분리한다.
- 기존 프로젝트 구조를 우선적으로 따른다.
- 재사용성과 유지보수성을 고려한다.
- 필요하지 않은 Singleton을 추가하지 않는다.
- 작은 기능을 위해 복잡한 구조를 도입하지 않는다.

## 6. Development Workflow
- 코드 수정 전 관련 파일과 의존성을 확인한다.
- 여러 파일을 수정하는 경우 작업 계획을 먼저 설명한다.
- 요청받은 기능과 관련된 파일만 수정한다.
- 기존 기능이 동작하는 상태를 최대한 유지한다.
- 구조적 변경이 필요한 경우 사용자와 먼저 협의한다.

## 7. Safety Rules
- 기존 .meta 파일을 임의로 삭제하거나 변경하지 않는다.
- Library, Temp, Obj 등 자동 생성 폴더를 수정하지 않는다.
- Scene과 Prefab의 변경이 필요한 경우 먼저 설명한다.
- 승인 없이 패키지를 설치하거나 제거하지 않는다.
- 승인 없이 Git commit, push를 수행하지 않는다.
- API Key, 비밀번호 등의 정보를 코드에 작성하지 않는다.

## 8. Testing
- 변경 후 컴파일 오류 여부를 확인한다.
- 가능한 경우 Unity Test Framework를 사용한다.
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
- 모든 작업은 프로젝트 루트에 History 폴더를 만들어서 그 안에 txt 파일로 AGENT에게 한 명령과 AGENT가 어떻게 구현했는지 정리해서 항상 기록한다.