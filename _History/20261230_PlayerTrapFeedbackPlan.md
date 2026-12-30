# 플레이어 함정 연출 및 물웅덩이 리플렉션 3단계 구현 계획 (승인본)

- 승인 일시: 2026-12-30
- 대상 프로젝트: `C:\UnityTeamProjects\Miniproject_2026_12_18` (`TestScene_JW`)
- 선택 사양:
  - 물웅덩이 리플렉션: 1안(경량 커스텀 URP 2D 물결 왜곡 + 세로 페이드 셰이더 + 진입 파문/물방울)
  - 북쪽 물가 전신 반사: 포함
  - 나머지 3종 함정(`구멍`, `불구덩이`, `바위가시`): A안(공통 마법 부유 + 함정별 맞춤 파티클/구멍 그림자 숨김)
  - 진행 방식: 1단계 → 중간 확인 → 2단계 → 중간 확인 → 3단계 마무리

## 1단계: 공통 부유(호버링) + ObjectShadow 고도 연동 + PlayableCubemap 기반 연결
- `ObjectShadow.cs`: `SetElevation(float elevation, bool forceHidden, float alphaScale)` 추가(그림자 바닥 고정, 고도 연동 축소·연화, 구멍 숨김/물웅덩이 연화).
- `PlayerTrapFeedback.cs` 신설(1차 골격): 함정별 목표 부유 높이, `Sin` 둥실거림, 이륙/착지 보간, 논리 바닥 좌표 기준 오프셋 적용 및 일시정지 제어.
- `PlayableCubemap` 연동: `TryBeginStep` 논리 좌표 분리, 보드 로드/이동/웨이브/Undo/면 회전/넉백/관찰·NPC 실행/일시정지 시점 연동, 동기식 검사(`animate: false`) 오프셋 억제.
- 검증: 컴파일 에러/경고 0, 기존 EditMode/PlayMode 테스트 통과, 4종 함정 부유·그림자 연동 및 좌표 드리프트 0 검증.

## 2단계: 물웅덩이 리플렉션 셰이더 + SpriteMask + 수면 파문/물방울
- `SpriteWaterReflection.shader` 및 머티리얼 신설(가로 사인파 왜곡 + 세로 페이드 + 물빛 틴트).
- `PuddleReflectionMask.cs` 신설 및 `Dig_Puddle.prefab` 연동(공유 프로시저럴 둥근 사각 `SpriteMask`, 소멸·풀 반환 시 해제).
- `PlayerWaterReflection.cs` 신설(물웅덩이 위 압축 반사 + 북쪽 인접 칸 전신 반사 + 진입/체류 수면 파문 및 물방울 파티클).

## 3단계: 나머지 3종 함정 파티클·마법 링 완성 및 통합 검증
- `PlayerTrapFeedback.cs` 확장: 구멍(보라 마법 링 + 상승 입자), 불구덩이(불티 상승 + 보호 링 + 미세 RGB 하이라이트), 바위가시(높은 부유 + 보호 링 + 반짝임 입자).
- 일시정지/재개 시 파티클·파문·셰이더 일렁임 동기화 및 4종 함정 통합 회귀 검증.
