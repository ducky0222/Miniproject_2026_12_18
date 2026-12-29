# 큐브 면 전환 시 NPC 시선 선반영 수정 계획

- 작성일: 2026-12-29
- 대상 씬: `Assets/Scenes/TestScene_JW.unity`

## 1. 원인
- `CubeTransition._keepObjectsUpright`는 이미 `true`로 NPC에 적용 중이나, 도착 면으로 면 전환(`TryBeginStep`, `PreparePreview`, `AnimateKnockback`)을 시작할 때 도착 면 회전값(`_nextOrientation`)을 반영한 `RefreshNpcFacing()`이 전환 완료 시점(`FinishStep`, `DisplayPreview`, `FinishKnockback`)에야 호출되어, 회전 중 구 방향(`Idle_R` 등)이 보이다가 완료 순간 90도 꺾이는 현상이 발생함.

## 2. 수정 계획
1. `PlayableCubeMap.Interactions.cs`에 도착 면에 NPC가 있는 경우에만 시선을 선반영하는 `PrepareNpcFacing(FaceType incomingFace, CubeOrientation incomingOrientation)` 추가 (출발 면에 있는 NPC는 건드리지 않음).
2. `PlayableCubemap.cs`의 `TryBeginStep()`, `PreparePreview()`(`_run == null`), `AnimateKnockback()`에서 `CubeTransition.Prepare*` 직전에 `PrepareNpcFacing` 호출.
3. `Npc.cs`의 `OnEnable()`에서 비활성 면이 켜지는 첫 프레임에 이전 방향 스프라이트가 1프레임 스치지 않도록 `ApplyAnimation()` 직후 `_animator.Update(0f)` 평가 보강.
4. Unity 컴파일, EditMode 테스트, PlayMode 전체 검증 및 면 전환 중간 프레임(`progress = 0.25/0.5/0.75`)에서 NPC 방향과 Animator 상태 일치 확인.
