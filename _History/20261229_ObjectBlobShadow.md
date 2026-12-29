# 오브젝트·캐릭터·깃발 접촉 타원(블롭) 그림자 적용 계획

- 작성일: 2026-12-29
- 대상 씬: `Assets/Scenes/TestScene_JW.unity`
- 승인 조건:
  - 기존 `Sprite-Unlit-Default` 유지 (라이팅 전환 없음).
  - 전체 대상(플레이어, NPC, 장애물 4종, 원소 5종, 가시 함정, 깃발)에 부드러운 접촉 타원 그림자 적용(구멍·물웅덩이·불구덩이 제외).
  - `ObjectShadow` 컴포넌트를 프리팹에 부착해 인스펙터에서 개별 조절 가능하도록 구성.

## 변경 범위
1. `Assets/Scripts/Objects/ObjectShadow.cs` (신규):
   - 부드러운 방사형 그라데이션 타원 텍스처 1회 공유 생성(커스텀 `_sprite` 지정 가능).
   - 부모 `SpriteRenderer`의 `enabled`, `color.a`, `sortingOrder`를 `LateUpdate`에서 GC 0으로 동기화(`_useFixedOrder` 옵션으로 깃발 겹침 시 바닥 고정 지원).
   - 인스펙터 조절: `_offset`, `_size`, `_color`, `_sprite`, `_useFixedOrder`, `_sortingOrderOffset`, `_fixedSortingOrder`.
2. `Assets/Scripts/Map/PlayableCubemap.cs`:
   - 바닥 타일 `sortingOrder`를 `-1` → `-2`로 조정해 그림자 층(`-1`) 확보.
   - 씬 `Player`에 `ObjectShadow`가 없는 경우 기본 플레이어 프리셋으로 자동 보완.
3. `Assets/Prefabs/Test_JW/*.prefab` (13종):
   - `Player`, `Npc`, `Goal`, `Wall_Static/Ice/Tree/Rock`, `Item_Fire/Water/Dirt/Grass/Wind`, `Dig_Spikes`에 `ObjectShadow` 부착 및 실측 프리셋 적용.
