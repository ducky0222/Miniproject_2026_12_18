# 플레이어 4방향 넉백 애니메이션 연결 계획

## 1. 목표

장애물 생성(예: `물 + 나무` 또는 연쇄 장애물 생성)으로 플레이어가 1칸 밀려날 때, 순간이동 대신 `Assets/animation/Player1/Knockback_anim/`의 4방향 넉백 클립과 부드러운 1칸 밀려남 연출을 재생한다.

## 2. 승인된 세부 기준

- 4개 `Player_Knockback_*.anim` 클립의 `m_LoopTime`을 `0`(1회 재생)으로 변경.
- `Player1.controller`에 `KnockbackSpeed` Float 파라미터 및 `Knockback_D/L/R/U` 상태(`Action == 4 && Direction == 0/1/2/3`) 추가, 4방향 클립 길이 차이와 무관하게 `_knockbackDuration`(기본 `0.32초`, Inspector 수정 가능)으로 재생 속도 통일.
- 연쇄 장애물 생성 포함 모든 넉백에서 시선 방향은 밀려나는 방향의 반대(충돌한 장애물을 마주보는 방향)로 통일.

## 3. 수정 대상

- `Assets/animation/Player1/Knockback_anim/*/*.anim` (4개)
- `Assets/animation/Player1/Player1.controller`
- `Assets/Scripts/Objects/Player.cs`
- `Assets/Scripts/Core/Movement2D.cs`
- `Assets/Scripts/Map/InteractionBoard.cs`
- `Assets/Scripts/Map/PlayableCubemap.cs`
- `Assets/Scripts/Map/PlayableCubeMap.Interactions.cs`
- `Assets/Scripts/Objects/PlayerTurnChecks.cs`, `Assets/Scripts/Map/GameStateIntegrationChecks.cs`, `Assets/Tests/Editor/InteractionChainTests.cs`

## 4. 검증 계획

- 원본 13개 파일 백업 및 SHA-256 검증.
- Unity 컴파일 및 Console 오류 0건 확인.
- EditMode NUnit 테스트 전체 통과(넉백 경로 기록 포함).
- `TestScene_JW` PlayMode 내장 검증 6종(`PlayerTurnChecks` 4방향 넉백 클립·속도·비반복 포함, `VerifyGameState` 넉백 슬라이드·면 경계 넉백 포함, `VerifyGameplay` 물+나무 포함) 통과 확인.
