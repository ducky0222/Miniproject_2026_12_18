# 12월 22일 · Generic Object Pool 설계

**승인 범위**  공통 Pool 구현만 승인됐다. 맵 연동과 Inspector 확장은 후속 제안이다.

**사용자 실행 요청 원문**

> 먼저 공통 pool을 구현해줘

---

# Generic Object Pool 설계안

현재 프로젝트의 `PlayableCubeMap`, `CubeBoard`, `CubeTransition`, `StageData`, `StageDataEditor`, `MapEnums`와 새로 추가된 `Objects` 폴더를 확인했습니다.

이번 프로젝트에는 **제네릭 기반 Object Pool을 공통 기능으로 만들고, 맵 전용 Pool 관리자가 오브젝트의 종류별 Pool을 관리하는 구조**를 추천합니다.

향후 스테이지가 늘어나거나 아이템과 장애물의 상호작용으로 오브젝트가 빈번하게 생성 및 제거되는 상황까지 고려했습니다.

아직 구현은 진행하지 않았습니다.

---

# 1. 현재 프로젝트의 생성 구조 분석

현재 `PlayableCubeMap`의 `CreateCell()`에서는 다음 방식으로 오브젝트를 생성합니다.

```csharp
var tile = new GameObject("Floor")
    .AddComponent<SpriteRenderer>();

var wall = Instantiate(_wallTemplate);

_boxes[index] = Instantiate(_boxTemplate);
```

현재 `Stage_001.asset`의 실제 배치 데이터를 확인한 결과입니다.

| 오브젝트 | 생성 개수 |
|---|---:|
| Face Root | 6 |
| Floor | 150 |
| Player | 1 (기존 Scene 참조) |
| StaticWall | 13 |
| Item | 1 |
| **런타임 신규 생성 합계** | **170** |

현재는 게임 시작 시 한 번 생성하고 면을 전환할 때 `SetActive()`로 재사용하고 있습니다.

따라서 현재 구조에서 면을 이동할 때마다 170개가 다시 생성되는 문제는 없습니다.

다만 앞으로 다음 기능이 추가되면 생성과 제거가 반복될 가능성이 높습니다.

- 스테이지 재시작
- 다음 스테이지 진입
- 아이템 사용 및 소모
- 얼음벽이 녹거나 나무가 타는 상호작용
- 물웅덩이가 얼거나 구멍이 메워지는 상태 변화
- Undo 및 스테이지 초기화
- 파괴 효과 및 파티클 생성

이러한 상황에 대비해 지금 Pool 구조를 마련하는 것은 적절하다고 생각합니다.

---

# 2. Pool 적용 대상 분류

모든 오브젝트에 동일하게 Pool을 적용할 필요는 없습니다.

## 2.1. 현재 기획 기준

| 대분류 | 세부 종류 | 관리 방식 | Pool 적용 |
|---|---|---|---|
| NPC | NPC | 개별 관리 | ❌ |
| PLAYER | Player | 기존 Scene 참조 | ❌ |
| CLEAR | Goal | 개별 관리 | ❌ |
| FLOOR | 기본 바닥 | 최초 생성 후 유지 | ❌ |
| WALL | 일반벽 | Object Pool | ✅ |
| WALL | 얼음 | Object Pool | ✅ |
| WALL | 나무 | Object Pool | ✅ |
| WALL | 바위 | Object Pool | ✅ |
| DIG | 구멍 | Object Pool | ✅ |
| DIG | 물웅덩이 | Object Pool | ✅ |
| DIG | 불구덩이 | Object Pool | ✅ |
| DIG | 가시 | Object Pool | ✅ |
| ITEM | 불 | Object Pool | ✅ |
| ITEM | 물 | Object Pool | ✅ |
| ITEM | 흙 | Object Pool | ✅ |
| ITEM | 풀 | Object Pool | ✅ |
| ITEM | 바람 | Object Pool | ✅ |

총 **13종류의 Pool 대상**이 존재합니다.

## 2.2. 바닥은 왜 제외하는가?

현재 맵은 모든 스테이지에서 동일한 규격을 사용합니다.

```text
5 × 5 × 6 = 150개
```

바닥은 스테이지가 변경되어도 150개가 항상 필요합니다.

따라서 최초 한 번만 생성한 뒤 계속 유지하고, 필요할 때 Sprite나 상태를 변경하는 방식이 효율적입니다.

```text
게임 시작
   │
   ├── Face Root 6개 생성
   └── Floor 150개 생성
          │
          ▼
      Stage 01
          │
      Stage 02   ← 기존 Floor 재사용
          │
      Stage 03   ← 기존 Floor 재사용
```

바닥이 파괴되거나 특수 지형으로 변경되는 기획이 생겨도 우선 기존 바닥의 상태를 변경하는 방향으로 대응할 수 있습니다.

---

# 3. 전체 Object Pool 아키텍처

추천하는 구조는 다음과 같습니다.

```text
                   PlayableCubeMap
                          │
                          ▼
                   MapObjectPool
                          │
          ┌───────────────┼───────────────┐
          ▼               ▼               ▼
        WALL             DIG             ITEM
          │               │               │
    ┌─────┴─────┐    ┌────┴────┐    ┌─────┴─────┐
    │ StaticWall│    │ Hole    │    │ Fire      │
    │ Ice       │    │ Swamp   │    │ Water     │
    │ Tree      │    │ Caldron │    │ Dirt      │
    │ Rock      │    │ Sworn   │    │ Grass     │
    └───────────┘    └─────────┘    │ Wind      │
                                     └───────────┘
                          │
                          ▼
                  ComponentPool<T>
                          │
                          ▼
            UnityEngine.Pool.ObjectPool<T>
```

각 클래스의 책임을 다음과 같이 구분합니다.

| 클래스 | 책임 |
|---|---|
| `ComponentPool<T>` | 제네릭 생성, 대여, 반환, 초기화 관리 |
| `IPoolable` | Pool 대여 및 반환 시 실행할 공통 규칙 |
| `MapObjectPool` | 맵에서 사용하는 Prefab별 Pool 관리 |
| `MapObjectDefinition` | 오브젝트 종류, Prefab, Pool 설정 |
| `MapObjectCatalog` | 사용할 오브젝트 정의 목록 |
| `MapObject` | 맵에 배치되는 오브젝트의 공통 상태 |
| `PlayableCubeMap` | 스테이지 배치 및 제거 요청 |

---

# 4. 제네릭 Object Pool 구현 방식

## 4.1. Unity 기본 ObjectPool 활용

Unity 6에는 다음 네임스페이스가 존재합니다.

```csharp
using UnityEngine.Pool;
```

Unity에서 제공하는 `ObjectPool<T>`를 내부적으로 활용하는 것을 추천합니다.

[Unity 6.3 ObjectPool 공식 문서](https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Pool.ObjectPool_1-ctor.html)

| 비교 항목 | 직접 Stack 구현 | Unity ObjectPool |
|---|---|---|
| 제네릭 지원 | 직접 작성 | 지원 |
| 생성 콜백 | 직접 작성 | 지원 |
| 대여 콜백 | 직접 작성 | 지원 |
| 반환 콜백 | 직접 작성 | 지원 |
| 중복 반환 검사 | 직접 작성 | Editor 지원 |
| 최대 보관 개수 | 직접 작성 | 지원 |
| 유지보수 | 상대적으로 많음 | 상대적으로 적음 |

Unity 기본 기능을 활용하면서 프로젝트에서 필요한 위치 설정, 상태 초기화, 사전 생성 기능을 추가하겠습니다.

## 4.2. ComponentPool<T>

프로젝트 전체에서 재사용할 수 있는 일반 C# 클래스입니다.

다음은 구상 중인 API 예시입니다.

```csharp
public sealed class ComponentPool<T>
    where T : Component
{
    #region Constants and Fields

    private readonly ObjectPool<T> _pool;
    private readonly T _prefab;
    private readonly Transform _poolRoot;

    #endregion

    #region Public Properties

    public int CountAll => _pool.CountAll;
    public int CountActive => _pool.CountActive;
    public int CountInactive => _pool.CountInactive;

    #endregion
}
```

### 주요 메서드

| 메서드 | 역할 |
|---|---|
| `Get()` | Pool에서 오브젝트 대여 |
| `Release()` | 사용이 끝난 오브젝트 반환 |
| `Prewarm()` | 필요한 개수 사전 생성 |
| `Clear()` | 보관 중인 오브젝트 정리 |
| `Dispose()` | Pool 사용 종료 및 자원 정리 |
| `CreateInstance()` | Pool이 비어 있을 때 신규 생성 |

### 사용 예시

```csharp
ComponentPool<Wall> wallPool;
ComponentPool<Dig> digPool;
ComponentPool<Item> itemPool;
```

향후 맵과 무관한 기능에도 그대로 사용할 수 있습니다.

```csharp
ComponentPool<ParticleSystem> effectPool;
ComponentPool<AudioSource> audioPool;
ComponentPool<DamageText> damageTextPool;
```

맵에 종속되는 코드는 `ComponentPool<T>`에 포함하지 않겠습니다.

`ObjectPool<T>`라는 클래스명을 직접 사용하면 Unity 기본 클래스와 이름이 겹치기 때문에 `ComponentPool<T>`를 추천합니다.

---

# 5. IPoolable 인터페이스

Object Pool을 사용할 때 가장 주의해야 하는 부분은 **이전에 사용했던 오브젝트의 상태가 남아 있는 문제**입니다.

예를 들어 얼음벽이 다음과 같은 상태에서 반환되었다고 가정하겠습니다.

```text
얼음벽
├── 내구도 0
├── 녹는 중
├── Sprite 투명도 0.3
├── Collider 비활성화
└── 이벤트 등록 상태
```

이 오브젝트를 그대로 다시 꺼내면 다음 스테이지에서도 잘못된 상태가 유지됩니다.

이를 방지하기 위해 `IPoolable`을 정의합니다.

```csharp
/// <summary>
/// Object Pool에서 대여하고 반환할 때 필요한
/// 상태 초기화와 정리 작업을 정의합니다.
/// </summary>
public interface IPoolable
{
    /// <summary>
    /// Pool에서 대여할 때 사용할 상태를 초기화합니다.
    /// </summary>
    void OnRent();

    /// <summary>
    /// Pool에 반환하기 전에 사용 중인 상태를 정리합니다.
    /// </summary>
    void OnReturn();
}
```

## 오브젝트 생명주기

```text
최초 생성
    │
    ▼
Awake
    │
    ▼
Pool 보관
    │
    ▼
Get()
    │
    ├── 부모 설정
    ├── 위치 설정
    ├── 회전 및 크기 설정
    ├── 오브젝트 데이터 설정
    ├── OnRent()
    └── SetActive(true)
            │
            ▼
        게임에서 사용
            │
            ▼
Release()
    │
    ├── 맵 참조 해제
    ├── OnReturn()
    ├── SetActive(false)
    ├── Pool Root로 이동
    └── Pool 보관
```

비활성 Prefab은 첫 활성화 전까지 `Awake()`가 실행되지 않을 수 있으므로, Pool이 활성화 전에 필요로 하는 참조는 별도의 초기화 단계에서 확보하도록 설계하겠습니다.

### 초기화 항목

| 항목 | OnRent | OnReturn |
|---|---|---|
| 내구도 | 기본값 설정 | 상태 정리 |
| Sprite | 초기 이미지 적용 | 임시 상태 제거 |
| Color | 원본 색상 복원 | 투명도 초기화 |
| Collider | 기본 상태 복원 | 필요 시 비활성화 |
| Transform | 배치 위치 설정 | 부모 및 변환 초기화 |
| Coroutine | 필요 시 시작 | 실행 중인 작업 종료 |
| 이벤트 | 필요 시 등록 | 등록 해제 |
| 애니메이션 | 초기 상태 설정 | 진행 상태 정리 |
| 타일 인덱스 | 배치 좌표 설정 | 참조 해제 |

---

# 6. 맵 오브젝트 클래스 구조

현재 프로젝트에는 이미 다음 클래스가 존재합니다.

```text
Objects/
├── Goal.cs
├── Npc.cs
└── Player.cs
```

이를 유지하면서 Pool 대상 오브젝트의 공통 기능을 구성하는 것을 추천합니다.

```text
MonoBehaviour
    │
    ├── Player
    ├── Npc
    ├── Goal
    │
    └── MapObject : IPoolable
            │
            ├── Wall
            │     ├── StaticWall
            │     └── InteractableWall
            │
            ├── Dig
            │
            └── Item
```

### MapObject

```csharp
public abstract class MapObject
    : MonoBehaviour, IPoolable
{
    #region Constants and Fields

    [SerializeField] private SpriteRenderer _spriteRenderer;

    #endregion

    #region Public Properties

    public int CellIndex { get; private set; }

    public SpriteRenderer SpriteRenderer => _spriteRenderer;

    #endregion
}
```

공통 관리 항목은 다음과 같습니다.

- 현재 위치한 타일 인덱스
- SpriteRenderer 참조
- 오브젝트 정의 데이터
- Pool 소속 정보
- 대여 및 반환 상태
- 기본 Transform 정보

다만 처음부터 `FireItem`, `WaterItem`, `GrassItem` 등 13종류를 전부 별도 클래스로 만들 필요는 없습니다.

현재 존재하는 enum을 활용해 데이터로 구분하고, 고유한 동작이 생겼을 때 필요한 클래스만 분리하는 방식을 추천합니다.

---

# 7. Pool을 어떤 기준으로 구분할 것인가?

이 부분은 중요합니다.

현재 프로젝트에는 다음 enum이 정의되어 있습니다.

```csharp
public enum MapObjectType
{
    None,
    Player,
    StaticWall,
    Item,
    Npc,
    Goal,
    Dig,
    InteractableWall
}
```

```csharp
public enum ItemType
{
    Fire, Water, Dirt, Grass, Wind
}
```

만약 `MapObjectType.Item`만 기준으로 Pool을 구분하면 다음 문제가 생길 수 있습니다.

```text
Item Pool
├── 불
├── 물
├── 흙
├── 풀
└── 바람
```

불 아이템을 요청했는데 물 아이템에 사용했던 Prefab이 반환될 수 있습니다.

따라서 **Pool을 구분하는 기준은 실제 Prefab으로 설정**하는 것을 추천합니다.

```text
FireItem.prefab
    └── ComponentPool<MapObject>

WaterItem.prefab
    └── ComponentPool<MapObject>

IceWall.prefab
    └── ComponentPool<MapObject>
```

관리자는 다음과 같은 형태로 Pool을 보관합니다.

```csharp
private readonly Dictionary<MapObject, ComponentPool<MapObject>>
    _pools = new();
```

Dictionary의 Key에는 Prefab의 `MapObject` 참조를 사용합니다.

이 방식의 장점은 다음과 같습니다.

- Prefab별 독립적인 초기 상태 유지
- 새로운 오브젝트 추가 시 Pool 관리자 수정 최소화
- 문자열 검색 불필요
- 같은 Prefab을 사용하는 여러 데이터는 Pool 공유 가능
- 잘못된 종류의 오브젝트 반환 방지

---

# 8. ScriptableObject를 이용한 Pool 설정

기존에 제작한 `StageData`, `StageCatalog`와 동일한 관리 방식을 활용하겠습니다.

## 8.1. MapObjectDefinition

오브젝트 한 종류에 필요한 설정을 저장합니다.

```csharp
[CreateAssetMenu(
    fileName = "MapObjectDefinition",
    menuName = "Game/Map Object Definition")]
public sealed class MapObjectDefinition
    : ScriptableObject
{
    #region Constants and Fields

    [SerializeField] private MapObjectType _objectType;
    [SerializeField] private MapObject _prefab;

    [SerializeField, Min(0)] private int _prewarmCount;
    [SerializeField, Min(1)] private int _maxPoolSize = 30;

    #endregion
}
```

### Inspector 예상 화면

```text
┌──────────────────────────────────────┐
│ Ice Wall Definition                  │
├──────────────────────────────────────┤
│                                      │
│ Object Type    [ InteractableWall ▼] │
│ Wall Type      [ Ice              ▼] │
│ Prefab         [ IceWall           ] │
│                                      │
│ Pool Settings                        │
│                                      │
│ Prewarm Count  [ 5                 ] │
│ Max Pool Size  [ 30                ] │
│                                      │
└──────────────────────────────────────┘
```

`Object Type`에 따라 필요한 세부 enum만 표시하도록 Custom Inspector를 확장할 수 있습니다.

## 8.2. MapObjectCatalog

전체 오브젝트 정의 목록을 관리합니다.

```text
┌──────────────────────────────────────┐
│ Map Object Catalog                   │
├──────────────────────────────────────┤
│                                      │
│ ▼ Wall                           4   │
│    [ StaticWall Definition       ]   │
│    [ IceWall Definition          ]   │
│    [ TreeWall Definition         ]   │
│    [ RockWall Definition         ]   │
│                                      │
│ ▼ Dig                            4   │
│    [ Hole Definition             ]   │
│    [ Swamp Definition            ]   │
│    [ Caldron Definition          ]   │
│    [ Sworn Definition            ]   │
│                                      │
│ ▼ Item                           5   │
│    [ Fire Definition             ]   │
│    [ Water Definition            ]   │
│    [ Dirt Definition             ]   │
│    [ Grass Definition            ]   │
│    [ Wind Definition             ]   │
│                                      │
└──────────────────────────────────────┘
```

신규 리소스를 추가할 때 코드 변경 없이 Definition과 Prefab을 등록하는 방향입니다.

---

# 9. Pool 크기 및 메모리 관리 전략

개인적으로 이번 프로젝트에서 가장 중요하다고 생각하는 부분입니다.

150개의 타일에 모든 종류의 오브젝트가 대량 배치될 수 있다고 해서 각 Pool에 150개씩 사전 생성하면 문제가 발생합니다.

```text
13종류 × 150개 = 1,950개
```

현재 맵의 점유 구조에서는 전체 150칸을 초과하여 동시에 배치할 수 없는데도 1,950개를 메모리에 유지하게 됩니다.

Object Pool이 오히려 메모리 사용량을 크게 증가시킬 수 있습니다.

## 9.1. 스테이지 데이터 기반 동적 Prewarm

스테이지 로딩 전에 `StageData`를 순회하여 이번 스테이지에서 필요한 오브젝트 수량을 계산하는 방식을 추천합니다.

### Stage 01

| 종류 | 필요 수량 | Pool 보관량 | 추가 생성 |
|---|---:|---:|---:|
| 일반벽 | 30 | 0 | 30 |
| 얼음벽 | 10 | 0 | 10 |
| 구멍 | 5 | 0 | 5 |
| 불 | 3 | 0 | 3 |
| 물 | 2 | 0 | 2 |
| 합계 | 50 | 0 | 50 |

### Stage 02

이전 스테이지의 오브젝트가 모두 반환되었다고 가정합니다.

| 종류 | 필요 수량 | Pool 보관량 | 추가 생성 |
|---|---:|---:|---:|
| 일반벽 | 20 | 30 | 0 |
| 얼음벽 | 15 | 10 | 5 |
| 구멍 | 5 | 5 | 0 |
| 불 | 4 | 3 | 1 |
| 물 | 2 | 2 | 0 |
| 합계 | 46 | 50 | **6** |

46개의 오브젝트가 필요하지만 실제 신규 생성은 6개만 발생합니다.

초기 로딩에서 한꺼번에 배치할 경우 별도의 Prewarm 과정 없이 대여하면서 부족한 수량을 생성하는 방식도 적용할 수 있습니다.

## 9.2. Pool 크기 관리 기준

| 설정 | 초기 추천값 |
|---|---:|
| 기본 사전 생성 수량 | 0 |
| Prefab별 기본 최대 보관 수량 | 30 |
| 전체 비활성 Pool 목표 수량 | 150 |
| 부족할 경우 | 동적 생성 |
| 초과할 경우 | 반환 시 정리 |

위 수치는 초기 제안값이며 실제 Profiler 결과에 따라 조정하겠습니다.

특히 일반벽처럼 한 스테이지에서 100개 이상 반복적으로 사용하는 종류는 개별 최대 보관량을 높여야 합니다.

Unity `ObjectPool<T>`의 `maxSize`는 반환된 비활성 객체의 최대 보관 수량입니다. 현재 게임에서 사용할 수 있는 활성 오브젝트 수량을 제한하지 않습니다.

전체 Pool 보관량 제한은 별도로 관리해야 합니다.

---

# 10. 현재 Custom Inspector와의 연동

현재 프로젝트를 분석하면서 향후 함께 수정해야 할 부분도 발견했습니다.

현재 `CellData`에는 다음 데이터만 저장되어 있습니다.

```csharp
[SerializeField] private MapObjectType _occupant;
```

따라서 현재 구조만으로는 해당 타일의 오브젝트가 `Item`이라는 것은 알 수 있어도 불인지 물인지는 구분할 수 없습니다.

또한 현재 `StageDataEditor`에는 다음 브러시만 존재합니다.

```csharp
private static readonly string[] _Brushes =
{
    "지우개",
    "P 플레이어",
    "W 벽",
    "B 상자"
};
```

새로 추가된 `Npc`, `Goal`, `Dig`, `InteractableWall`을 표시하고 배치하는 기능도 아직 연동되지 않았습니다.

현재 브러시 및 집계 배열 크기 때문에 해당 enum 값이 저장되면 Inspector에서 인덱스 범위 오류가 발생할 가능성도 있습니다.

## 추천하는 CellData 구조

기존 데이터를 유지하면서 세부 정의 참조를 추가합니다.

```csharp
[Serializable]
public struct CellData
{
    [SerializeField] private MapObjectType _occupant;
    [SerializeField] private MapObjectDefinition _definition;
}
```

예를 들어 다음과 같이 저장됩니다.

| 타일 | Occupant | Definition |
|---|---|---|
| (0, 0) | None | null |
| (1, 0) | Player | null |
| (2, 0) | Item | FireDefinition |
| (3, 0) | Dig | HoleDefinition |
| (4, 0) | InteractableWall | IceWallDefinition |

기존 `_occupant` 값과 enum의 직렬화 번호는 보존하고 기존 스테이지에 대한 호환 처리를 마련하겠습니다.

## Custom Inspector 확장 예시

```text
┌─────────────────────────────────────────┐
│ Stage Editor                            │
├─────────────────────────────────────────┤
│                                         │
│ [ Player ] [ NPC ] [ Goal ] [ Eraser ]  │
│                                         │
│ [ WALL ] [ DIG ] [ ITEM ]               │
│                                         │
│ ───────── ITEM ──────────────────────── │
│                                         │
│ [ 🔥 ] [ 💧 ] [ 🟫 ] [ 🌿 ] [ 💨 ]     │
│   불     물     흙     풀     바람       │
│                                         │
│ ───────── MAP ───────────────────────── │
│                                         │
│              [ Top ]                    │
│                                         │
│ [ Left ] [ Front ] [ Right ] [ Back ]   │
│                                         │
│             [ Bottom ]                  │
│                                         │
└─────────────────────────────────────────┘
```

브러시 목록은 `MapObjectCatalog`에 등록된 데이터를 기반으로 구성할 수 있습니다.

---

# 11. 큐브 회전 시스템과 Pool의 관계

이번 프로젝트에서 특히 주의해야 하는 부분입니다.

기존 `CubeTransition`은 현재 보이지 않는 면을 다음과 같이 비활성화합니다.

```csharp
_outgoing.gameObject.SetActive(false);
```

만약 Pool 대상 오브젝트에 다음과 같은 코드가 들어간다면 문제가 발생합니다.

```csharp
private void OnDisable()
{
    _pool.Release(this);
}
```

면을 이동할 때마다 해당 면에 배치된 오브젝트가 모두 Pool로 반환되어 기존 맵 상태가 사라질 수 있습니다.

따라서 **면 비활성화와 Pool 반환을 명확하게 구분해야 합니다.**

| 상황 | Pool 반환 |
|---|---|
| 플레이어가 다른 면으로 이동 | ❌ |
| 큐브 회전 애니메이션 | ❌ |
| 보이지 않는 면 비활성화 | ❌ |
| 상자가 다른 면으로 이동 | ❌ |
| 아이템이 소모됨 | ✅ |
| 장애물이 파괴됨 | ✅ |
| 함정이 제거됨 | ✅ |
| 스테이지 재시작 | ✅ |
| 다음 스테이지로 변경 | ✅ |

Pool 반환은 반드시 명시적인 `Release()` 호출을 통해 처리하겠습니다.

---

# 12. 오브젝트 상호작용 시 처리 방식

예를 들어 불 아이템이 얼음벽을 녹이는 상황을 가정하겠습니다.

실제 상호작용 규칙은 이후 기획에 따라 결정합니다.

```text
Fire Item + Ice Wall
          │
          ▼
    상호작용 판정
          │
          ▼
    연출 및 효과 실행
          │
          ▼
 CubeBoard 점유 상태 변경
          │
          ▼
 CubeTransition 렌더러 참조 해제
          │
          ├── Fire Item Pool 반환
          └── Ice Wall Pool 반환
          │
          ▼
 필요하다면 새로운 오브젝트 대여
```

현재 `CubeTransition`에는 다음 배열이 존재합니다.

```csharp
private readonly (SpriteRenderer Sprite, Color Color)[]
    _objects;
```

Pool 반환 전에 이 배열에서 해당 오브젝트의 참조를 제거해야 합니다.

그렇지 않으면 다른 타일에 재사용된 오브젝트가 이전 타일의 회전 및 명암 효과를 적용받을 수 있습니다.

따라서 다음과 같은 기능이 필요합니다.

| 메서드 | 역할 |
|---|---|
| `RegisterObject()` | 타일에 새 오브젝트 등록 |
| `UnregisterObject()` | 기존 렌더러 참조 해제 |
| `MoveObject()` | 타일 간 참조 이동 |
| `ReplaceObject()` | 기존 오브젝트를 새로운 종류로 교체 |

기존 `MoveBox()`도 향후 여러 종류의 오브젝트를 처리할 수 있도록 일반화하는 것을 추천합니다.

---

# 13. Scene Hierarchy 구상

```text
TestScene_JW
│
├── Main Camera
│
├── MapObjectPool
│   ├── StaticWall Pool
│   ├── IceWall Pool
│   ├── TreeWall Pool
│   ├── RockWall Pool
│   ├── Hole Pool
│   ├── Swamp Pool
│   ├── Caldron Pool
│   ├── Sworn Pool
│   ├── Fire Pool
│   ├── Water Pool
│   ├── Dirt Pool
│   ├── Grass Pool
│   └── Wind Pool
│
├── PlayableCubemap
│   ├── Front
│   │   ├── Floor
│   │   ├── StaticWall
│   │   ├── Fire
│   │   └── IceWall
│   ├── Back
│   ├── Left
│   ├── Right
│   ├── Top
│   └── Bottom
│
├── Player
├── NPC
└── Goal
```

사용 중인 오브젝트는 해당 면의 자식으로 이동합니다.

```text
Fire Pool
    │
    │ Get()
    ▼
Front
    └── Fire Item
```

반환 시 다시 Pool 소속으로 이동합니다.

```text
Front
    └── Fire Item
           │
           │ Release()
           ▼
       Fire Pool
```

이 구조라면 기존 큐브 회전 기능도 활용할 수 있습니다.

---

# 14. 권장 프로젝트 폴더 구조

```text
Assets/
├── Scripts/
│   ├── Core/
│   │
│   ├── Pool/
│   │   ├── ComponentPool.cs
│   │   ├── IPoolable.cs
│   │   └── MapObjectPool.cs
│   │
│   ├── Objects/
│   │   ├── MapObject.cs
│   │   ├── Player.cs
│   │   ├── Npc.cs
│   │   ├── Goal.cs
│   │   ├── Wall.cs
│   │   ├── Dig.cs
│   │   └── Item.cs
│   │
│   ├── Map/
│   │   ├── PlayableCubeMap.cs
│   │   ├── CubeBoard.cs
│   │   ├── CubeTransition.cs
│   │   └── MapEnums.cs
│   │
│   ├── Data/
│   │   ├── MapObjectDefinition.cs
│   │   └── MapObjectCatalog.cs
│   │
│   ├── Stage/
│   │   ├── StageData.cs
│   │   ├── CellData.cs
│   │   └── StageCatalog.cs
│   │
│   └── Utilities/
│
├── Editor/
│   ├── Stage/
│   │   └── StageDataEditor.cs
│   └── Data/
│       └── MapObjectDefinitionEditor.cs
│
├── GameData/
│   ├── Stages/
│   ├── MapObjects/
│   │   ├── Wall/
│   │   ├── Dig/
│   │   └── Item/
│   └── MapObjectCatalog.asset
│
└── Prefabs/
    └── MapObjects/
        ├── Wall/
        ├── Dig/
        └── Item/
```

---

# 15. Singleton 사용 여부

현재 프로젝트의 `Utilities`에는 이미 다음 클래스들이 존재합니다.

- `SingletonMonoBehaviour`
- `SingletonDontDestroy`

이번 `MapObjectPool`에는 Singleton을 사용하지 않는 것을 추천합니다.

```csharp
[SerializeField] private MapObjectPool _objectPool;
```

`PlayableCubeMap`에서 Inspector를 통해 직접 참조하도록 구성합니다.

이유는 다음과 같습니다.

- 특정 게임 Scene에서만 사용
- 스테이지 변경 시 동일한 Pool 재사용 가능
- Scene 종료 시 메모리 정리 용이
- 불필요한 전역 의존성 방지
- 테스트 Scene 간 간섭 방지

AGENTS.md의 불필요한 Singleton 추가 금지 및 과도한 추상화 방지 규칙에도 적합합니다.

---

# 16. GC와 성능 관리 방안

Object Pool을 적용해도 모든 GC Alloc이 사라지는 것은 아닙니다.

다음 사항도 함께 관리하겠습니다.

| 항목 | 대응 방식 |
|---|---|
| 반복적인 Instantiate | Pool 재사용 |
| 반복적인 Destroy | Release |
| 반복적인 GetComponent | 최초 생성 시 캐싱 |
| 매 프레임 배열 생성 | 기존 배열 재사용 |
| Dictionary 확장 | 예상 크기 설정 |
| 반복적인 LINQ | 빈번한 실행 경로에서 제외 |
| 이벤트 등록 누적 | 반환 시 해제 |
| Material 복제 | sharedMaterial 사용 |
| 과도한 사전 생성 | StageData 수요 기반 생성 |
| Pool 메모리 증가 | 최대 보관량 관리 |
| 중복 반환 | Pool 소속 및 대여 상태 검사 |

### 구현 이후 검증할 항목

- 동일 스테이지 100회 재시작 시 생성량
- 스테이지 변경 100회 반복 시 메모리 변화
- 아이템 대여 및 반환 1,000회 반복
- 큐브 면 전환 중 Pool 반환 여부
- 오브젝트 재사용 시 색상과 크기 복원
- 중복 반환 및 잘못된 Pool 반환 검사
- 이동 및 회전 중 추가 GC Alloc 발생 여부
- 스테이지 종료 후 참조 및 이벤트 잔존 여부

실제 성능 개선 수치는 Unity Profiler로 측정한 뒤 판단해야 합니다.

---

# 17. 권장 구현 순서

이번 작업은 다음 단계로 나눠 진행하는 것을 추천합니다.

| 단계 | 구현 내용 |
|---|---|
| 1단계 | `IPoolable`, `ComponentPool<T>` 구현 |
| 2단계 | `MapObject`, `MapObjectPool` 구현 |
| 3단계 | `MapObjectDefinition`, `MapObjectCatalog` 구현 |
| 4단계 | 기존 일반벽과 상자를 Pool 시스템에 연동 |
| 5단계 | `CubeTransition` 참조 등록 및 해제 기능 확장 |
| 6단계 | `CellData` 세부 종류 저장 기능 추가 |
| 7단계 | Custom Inspector 브러시 확장 |
| 8단계 | 스테이지 초기화 및 반복 테스트 |
| 9단계 | Profiler 성능 검증 |

현재는 각 오브젝트의 상호작용 기획이 완전히 확정되지 않았으므로, Pool 시스템과 배치 시스템을 먼저 완성하고 실제 상호작용 기능은 이후에 추가하는 것이 좋겠습니다.

---

# 18. 구현 전 추가로 고려할 사항

현재 기획에서 구조적으로 한 가지 더 고려해야 하는 부분이 있습니다.

**함정과 도착 지점 위에 다른 오브젝트가 올라갈 수 있는지**입니다.

예를 들어 NPC가 구멍에 빠지거나 Goal에 도착하려면 동일한 타일에 여러 종류의 정보가 존재해야 할 수 있습니다.

```text
┌───────────────────────┐
│       NPC / Item      │  점유 오브젝트
├───────────────────────┤
│       Dig / Goal      │  특수 지형
├───────────────────────┤
│         Floor         │  기본 바닥
└───────────────────────┘
```

현재 `CellData`와 `CubeBoard`는 한 칸에 하나의 점유 종류만 저장합니다.

향후 다음 구조로 확장하는 것을 추천합니다.

| Layer | 배치 대상 |
|---|---|
| Floor | 기본 바닥 |
| Terrain | Dig, Goal |
| Occupant | Player, NPC, Wall, Item |

다만 이는 기존 이동 판정과 Custom Inspector에도 영향을 주는 구조적 변경입니다. 이번 제네릭 Pool 자체는 이 결정과 독립적으로 사용할 수 있도록 설계하겠습니다.

---

# 최종 추천안

| 항목 | 추천 방식 |
|---|---|
| Pool 기반 | UnityEngine.Pool.ObjectPool |
| 제네릭 클래스 | `ComponentPool<T>` |
| 공통 인터페이스 | `IPoolable` |
| 맵 관리 클래스 | `MapObjectPool` |
| Pool 구분 기준 | Prefab 참조 |
| 관리 범위 | 게임 Scene |
| Singleton | 사용하지 않음 |
| Pool 대상 | Wall, Dig, Item |
| 제외 대상 | Player, NPC, Goal |
| 바닥 | 최초 생성 후 지속 재사용 |
| 사전 생성 | 스테이지 배치 수량 기반 |
| 설정 데이터 | ScriptableObject |
| 반환 방식 | 명시적 Release |
| 기존 큐브 회전 | 유지 |
| 외부 패키지 | 추가 없음 |

**가장 중요한 설계 원칙은 제네릭 Pool 자체는 게임의 규칙을 전혀 몰라도 동작하고, 맵 관련 처리는 `MapObjectPool`과 `PlayableCubeMap`이 담당하도록 하는 것입니다.**

이렇게 하면 추후 이펙트, 투사체, 사운드 등에도 동일한 Pool 시스템을 사용할 수 있습니다.

---

## 작업 결과 보고

- **변경 파일** — [History/2026-12-22_GenericPoolPlan.txt](History/2026-12-22_GenericPoolPlan.txt)
- **주요 작업** — 기존 생성 구조 분석 및 제네릭 Object Pool 설계
- **설계 이유** — 반복적인 생성 및 제거 비용 감소, 스테이지 확장성 확보
- **검증 결과** — 현재 스테이지 수량과 기존 클래스 의존성 분석 완료
- **추가 확인 사항** — 함정과 도착 지점의 중첩 배치 규칙, 실제 Pool 보관 수량

현재는 설계 단계이므로 **코드, Scene, Prefab, Inspector, 기존 `.meta` 파일을 변경하지 않았으며 성능 측정도 아직 진행하지 않았습니다.**