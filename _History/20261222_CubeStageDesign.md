# 12월 22일 · 정육면체 맵과 스테이지 제작 v2

**승인 범위**  Custom Inspector와 예시 맵 제작 후 TestScene_JW에 플레이 가능한 큐브맵을 생성한다. 미니맵은 보류한다.

**사용자 실행 요청 원문**

> 플레이 화면은 현재 면을 중심 표시하고 나중에 UI 쪽으로 전체적인 미니맵을 구상할 생각이야. 일단 너가 권장한 프로젝트 폴더 구조를 따라 커스텀 인스펙터를 제작해 인스펙터에서 스테이지를 구성할 수 있도록 해주고, 내가 예시로 볼 수 있게 간단한 예시 맵도 만들어줘. 마지막으로 코드를 짤 때 모든 줄에 주석은 필요없는데 함수위에 xml summary를 추가해서(/// 사용) 이 함수가 어떤 함수이고, 매개변수가 무엇인지 간단히 정리해서 표시해줘.

> 이제 다음 단계로 stage01_asset을 이용해 TestScene_JW에 cubemap을 생성해서 만들어줘. 그리고 혹시라도 cubemap class가 rendering 쪽에서 이미 사용하거나 그래서 겹치면 PlayableCubemap으로 변경해도 돼. 아직 미니맵은 내비둬줘.

---

# 정육면체 맵 및 스테이지 제작 시스템 설계안 v2

이번에는 **정육면체의 모든 면이 연결되는 이동 시스템**과 **Inspector에서 직접 스테이지를 제작할 수 있는 시스템**을 함께 고려했습니다.

제가 가장 추천하는 구성은 다음과 같습니다.

- **CubeMap** — 실제 게임이 진행되는 맵
- **CubeTopology** — 정육면체의 면 연결 및 좌표 변환
- **StageData** — 스테이지별 초기 배치 데이터
- **StageCatalog** — 전체 스테이지 목록 및 순서 관리
- **StageDataEditor** — Inspector에서 전개도를 직접 편집하는 도구

이렇게 구성하면 새로운 스테이지를 추가할 때마다 Scene을 만들거나 코드를 수정할 필요가 없습니다.

---

# 1. 정육면체 맵 이동 시스템

## 1.1. 기본 전개도

앞서 제안했던 전개도 형태를 유지합니다.

```text
                 ┌───────────┐
                 │           │
                 │    Top    │
                 │           │
     ┌───────────┼───────────┼───────────┬───────────┐
     │           │           │           │           │
     │   Left    │   Front   │   Right   │   Back    │
     │           │           │           │           │
     └───────────┼───────────┼───────────┴───────────┘
                 │           │
                 │  Bottom   │
                 │           │
                 └───────────┘
```

각 면의 좌표는 왼쪽 아래를 `(0, 0)`, 오른쪽 위를 `(4, 4)`로 설정합니다.

전개도상 떨어져 있는 면도 실제 정육면체로 접었을 때 모서리를 공유한다면 이동할 수 있습니다.

## 1.2. 전체 면 연결 관계

| 현재 면 | ↑ Up | ↓ Down | ← Left | → Right |
|---|---|---|---|---|
| **Front** | Top | Bottom | Left | Right |
| **Back** | Top | Bottom | Right | Left |
| **Left** | Top | Bottom | Back | Front |
| **Right** | Top | Bottom | Front | Back |
| **Top** | Back | Front | Left | Right |
| **Bottom** | Front | Back | Left | Right |

정육면체에는 총 12개의 모서리가 존재하며, 각각 양방향으로 이동할 수 있습니다.

여기서 중요한 부분은 **면을 넘어갈 때 좌표와 진행 방향이 함께 변환되어야 한다는 점**입니다.

---

# 2. 면 이동 시 좌표 변환

## 2.1. 일반적인 면 이동

Front에서 Right로 이동하는 경우입니다.

```text
       Front             Right

    □ □ □ □ □         □ □ □ □ □
    □ □ □ □ □         □ □ □ □ □
    □ □ □ □ P  ───→   P □ □ □ □
    □ □ □ □ □         □ □ □ □ □
    □ □ □ □ □         □ □ □ □ □
```

| 항목 | 이동 전 | 이동 후 |
|---|---|---|
| Face | Front | Right |
| Position | (4, 2) | (0, 2) |
| Direction | → | → |

진행 방향과 경계 좌표가 그대로 유지됩니다.

## 2.2. 진행 방향이 변경되는 면 이동

Top에서 오른쪽으로 이동하면 Right의 위쪽에서 진입하게 됩니다.

```text
        Top                     Right

    □ □ □ □ □                □ P □ □ □
    □ □ □ □ P →                ↓
    □ □ □ □ □                □ □ □ □ □
    □ □ □ □ □                □ □ □ □ □
    □ □ □ □ □                □ □ □ □ □
                             □ □ □ □ □
```

| 항목 | 이동 전 | 이동 후 |
|---|---|---|
| Face | Top | Right |
| Position | (4, 3) | (1, 4) |
| Direction | → | ↓ |

이 경우에는 좌표의 순서도 반전됩니다.

```csharp
int targetX = faceSize - 1 - currentY;
```

5×5 맵이라면 다음과 같습니다.

| Top의 Y 좌표 | Right의 X 좌표 |
|---:|---:|
| 0 | 4 |
| 1 | 3 |
| 2 | 2 |
| 3 | 1 |
| 4 | 0 |

이러한 변환을 모든 이동 가능 오브젝트에 공통으로 적용해야 합니다.

---

# 3. CubeTopology 클래스 추가

이전 설계에서는 `MapFace`가 각자 연결 정보를 관리하도록 구상했습니다.

이번에는 모든 스테이지가 동일한 정육면체 구조를 사용하기 때문에 **면 연결 규칙을 담당하는 `CubeTopology` 클래스를 별도로 분리하는 것을 추천합니다.**

```text
CubeMap
   │
   ├── CubeTopology
   │      ├── 면 연결 조회
   │      ├── 좌표 변환
   │      └── 진행 방향 변환
   │
   └── MapFace[6]
          └── MapCell[5, 5]
```

### FaceConnection

```csharp
public readonly struct FaceConnection
{
    public FaceType TargetFace { get; }
    public Direction TargetEdge { get; }
    public bool IsReversed { get; }
}
```

기존에 제안했던 `IsConnected`는 모든 모서리가 연결되므로 제거할 수 있습니다.

### 전체 모서리 연결 규칙

아래 12개를 정의하고 역방향 연결을 함께 생성하는 방식입니다.

| 출발 면 | 출발 변 | 도착 면 | 진입 변 | 좌표 반전 |
|---|---|---|---|---|
| Front | Right | Right | Left | X |
| Front | Left | Left | Right | X |
| Front | Up | Top | Down | X |
| Front | Down | Bottom | Up | X |
| Right | Right | Back | Left | X |
| Back | Right | Left | Left | X |
| Top | Left | Left | Up | X |
| Top | Right | Right | Up | O |
| Top | Up | Back | Up | O |
| Bottom | Left | Left | Down | O |
| Bottom | Right | Right | Down | X |
| Bottom | Down | Back | Down | O |

### 이동 결과 구조체

```csharp
public readonly struct MoveResult
{
    public MapPosition Position { get; }
    public Direction Direction { get; }
    public bool ChangedFace { get; }
}
```

면을 넘어간 결과로 위치와 방향을 함께 반환합니다.

```csharp
MoveResult result = topology.GetNextPosition(
    currentPosition,
    direction
);
```

이 구조는 나중에 다음 기능을 개발할 때도 활용할 수 있습니다.

- 플레이어 이동
- 상자 밀기
- 미끄러지는 오브젝트
- 자동 이동하는 장애물
- 투사체 이동
- 면 전환 애니메이션

---

# 4. 여러 스테이지를 제작하는 방법

Unity에서 스테이지를 제작하는 방식은 크게 세 가지를 고려할 수 있습니다.

| 비교 항목 | Scene별 제작 | Prefab별 제작 | ScriptableObject |
|---|---|---|---|
| 직관적인 배치 | 매우 좋음 | 좋음 | 전용 Editor 필요 |
| 스테이지 추가 | Scene 생성 | Prefab 생성 | Asset 생성 |
| 공통 기능 변경 | 관리 부담 있음 | 비교적 편리 | 편리 |
| 스테이지 복제 | 가능 | 가능 | 매우 편리 |
| 데이터 관리 | 분산됨 | 오브젝트 중심 | 데이터 중심 |
| 초기화 및 재시작 | 별도 처리 | 재생성 | 초기 데이터 재사용 |
| 스테이지 순서 변경 | 별도 관리 | 별도 관리 | 편리 |
| 현재 프로젝트 추천도 | ★★☆☆☆ | ★★★☆☆ | ★★★★★ |

현재 제작 중인 게임은 바닥 위에 플레이어, 상자, 벽 등을 배치하는 퍼즐 게임이므로 **ScriptableObject + Custom Inspector** 방식이 가장 적합하다고 생각합니다.

---

# 5. StageData — 스테이지 데이터

각 스테이지를 하나의 ScriptableObject Asset으로 저장합니다.

```text
Assets/
└── GameData/
    └── Stages/
        ├── Stage_001.asset
        ├── Stage_002.asset
        ├── Stage_003.asset
        ├── Stage_004.asset
        └── Stage_005.asset
```

각 Asset에 해당 스테이지의 초기 배치를 저장합니다.

## 5.1. StageData 구조

아래 코드는 설계 예시입니다.

```csharp
[CreateAssetMenu(
    fileName = "Stage_001",
    menuName = "Game/Stage Data")]
public sealed class StageData : ScriptableObject
{
    #region Constants and Fields

    [SerializeField] private string _stageName;
    [SerializeField] private string _description;

    [SerializeField, Min(1)]
    private int _faceSize = 5;

    [SerializeField]
    private FaceData[] _faces;

    #endregion

    #region Public Properties

    public string StageName => _stageName;
    public string Description => _description;
    public int FaceSize => _faceSize;

    #endregion
}
```

## 5.2. FaceData

```csharp
[System.Serializable]
public sealed class FaceData
{
    [SerializeField] private FaceType _faceType;
    [SerializeField] private CellData[] _cells;
}
```

## 5.3. CellData

```csharp
[System.Serializable]
public struct CellData
{
    [SerializeField] private FloorType _floorType;
    [SerializeField] private MapObjectType _objectType;
}
```

```csharp
public enum FloorType
{
    Normal
}

public enum MapObjectType
{
    None,
    Player,
    Wall,
    Pushable
}
```

Inspector에 저장할 배열은 Unity의 직렬화 방식을 고려하여 1차원 배열을 사용합니다.

```csharp
int index = y * faceSize + x;
```

실제 게임이 시작되면 `CubeMap`에서 이를 런타임용 `MapCell[,]`로 변환합니다.

---

# 6. Custom Inspector 제작 ⭐ 가장 추천하는 기능

기본 Inspector에서 배열 150개를 하나씩 펼쳐서 수정하는 것은 상당히 불편합니다.

따라서 `StageData` Asset을 선택하면 **Inspector에 실제 전개도가 나타나고 마우스로 타일을 배치할 수 있도록** 전용 Editor를 제작하는 것을 추천합니다.

## 6.1. Inspector 예상 화면

아래는 실제 구현 전 UI 구상도입니다.

```text
┌─────────────────────────────────────────────────────┐
│ Stage_001                              Stage Data   │
├─────────────────────────────────────────────────────┤
│                                                     │
│ Stage Name     [ First Step                       ] │
│ Face Size      [ 5                                ] │
│ Description    [ 기본 이동 튜토리얼                  ] │
│                                                     │
├─────────────────────────────────────────────────────┤
│ BRUSH                                               │
│                                                     │
│ [ Floor ] [ Player ] [ Wall ] [ Box ] [ Eraser ]    │
│                                                     │
├─────────────────────────────────────────────────────┤
│ MAP EDITOR                                          │
│                                                     │
│                 Top                                 │
│                 □ □ □ □ □                           │
│                 □ □ ■ □ □                           │
│                 □ □ ■ □ □                           │
│                 □ □ □ □ □                           │
│                 □ □ □ □ □                           │
│                                                     │
│   Left          Front         Right        Back     │
│   □ □ □ □ □     □ □ □ □ □     □ □ □ □ □    □ □ □ □ □ │
│   □ ■ ■ □ □     □ □ □ ■ □     □ □ □ □ □    □ □ □ □ □ │
│   □ □ □ □ □     □ P □ B □     □ □ ■ □ □    □ □ □ □ □ │
│   □ □ □ □ □     □ □ □ □ □     □ □ ■ □ □    □ □ □ □ □ │
│   □ □ □ □ □     □ □ □ □ □     □ □ □ □ □    □ □ □ □ □ │
│                                                     │
│                 Bottom                              │
│                 □ □ □ □ □                           │
│                 □ □ □ □ □                           │
│                 □ □ □ □ □                           │
│                 □ □ □ □ □                           │
│                 □ □ □ □ □                           │
│                                                     │
├─────────────────────────────────────────────────────┤
│ Stage Summary                                       │
│                                                     │
│ Player       1       Wall         8                 │
│ Box          1       Total      150                 │
│                                                     │
│ ✓ Stage Valid                                       │
│                                                     │
│ [ Clear Objects ] [ Validate ] [ Duplicate Stage ]   │
└─────────────────────────────────────────────────────┘
```

실제 구현에서는 문자 대신 색상과 아이콘을 활용합니다.

### 타일 색상 예시

| 표시 | 종류 | 색상 |
|---|---|---|
| ⬜ | Floor | 밝은 회색 |
| 🟦 | Player | 파란색 |
| ⬛ | Wall | 진한 회색 |
| 🟧 | Pushable | 주황색 |
| 🟩 | Goal | 초록색, 추후 확장 |
| 🟥 | Trap | 빨간색, 추후 확장 |

실제 게임에서 사용하는 Sprite가 준비되면 해당 Sprite를 미리보기로 표시할 수도 있습니다.

## 6.2. 마우스 조작

| 조작 | 기능 |
|---|---|
| 좌클릭 | 선택한 오브젝트 배치 |
| 좌클릭 드래그 | 연속 배치 |
| 우클릭 | 오브젝트 제거 |
| 우클릭 드래그 | 연속 제거 |
| Shift + 좌클릭 | 해당 타일의 오브젝트를 브러시로 선택 |
| Ctrl + Z | 실행 취소 |
| Ctrl + Y | 다시 실행 |
| 마우스 Hover | 면 이름과 좌표 표시 |

벽을 연속으로 배치할 때 드래그 기능이 특히 편리할 것입니다.

## 6.3. Inspector 크기에 따른 편집 방식

Inspector는 일반적으로 가로 폭이 좁기 때문에 두 가지 편집 모드를 제공하는 것이 좋겠습니다.

### 전체 전개도 모드

```text
           [Top]

[Left] [Front] [Right] [Back]

          [Bottom]
```

전체적인 맵 구조를 확인하고 여러 면을 빠르게 수정할 수 있습니다.

### 단일 면 확대 모드

```text
[Front] [Back] [Left] [Right] [Top] [Bottom]

                 Front

        ┌────┬────┬────┬────┬────┐
        │    │    │    │    │    │
        ├────┼────┼────┼────┼────┤
        │    │    │    │ ■  │    │
        ├────┼────┼────┼────┼────┤
        │    │ P  │    │ B  │    │
        ├────┼────┼────┼────┼────┤
        │    │    │    │    │    │
        ├────┼────┼────┼────┼────┤
        │    │    │    │    │    │
        └────┴────┴────┴────┴────┘
```

Inspector가 좁아도 원하는 면을 세밀하게 편집할 수 있습니다.

추후 필요하면 동일한 편집 기능을 별도의 `EditorWindow`로 확장할 수 있도록 구성합니다.

---

# 7. 정육면체 전용 편집 기능

이번 프로젝트에서는 일반적인 타일 배치 도구 외에 한 가지 기능을 추가하는 것을 추천합니다.

## 모서리 연결 미리보기

전개도만 보고는 특정 모서리가 실제로 어떤 면과 연결되는지 파악하기 어렵습니다.

마우스를 경계 타일에 올리면 연결된 타일까지 함께 강조하는 기능입니다.

```text
                Top

             □ □ □ □ □
             □ □ □ □ 🟨 →
             □ □ □ □ □
             □ □ □ □ □
             □ □ □ □ □

                              Right

                             □ 🟨 □ □ □
                               ↓
                             □ □ □ □ □
                             □ □ □ □ □
                             □ □ □ □ □
                             □ □ □ □ □
```

Inspector 하단에도 연결 정보를 표시합니다.

```text
Selected Cell

Face           Top
Coordinates    (4, 3)

Right    →    Right (1, 4)
Direction     Down ↓
```

이 기능이 있다면 스테이지를 제작하면서 다른 면으로 넘어가는 퍼즐을 설계하기 훨씬 편리할 것입니다.

실제 게임과 Editor가 동일한 `CubeTopology`의 좌표 계산 메서드를 사용하도록 구성합니다.

---

# 8. StageCatalog — 여러 스테이지 관리

`StageData`들을 하나의 목록으로 관리하는 ScriptableObject입니다.

```csharp
[CreateAssetMenu(
    fileName = "StageCatalog",
    menuName = "Game/Stage Catalog")]
public sealed class StageCatalog : ScriptableObject
{
    #region Constants and Fields

    [SerializeField]
    private List<StageData> _stages = new();

    #endregion

    #region Public Properties

    public int StageCount => _stages.Count;

    #endregion
}
```

Inspector에서는 다음과 같이 관리합니다.

```text
┌──────────────────────────────────────┐
│ Stage Catalog                        │
├──────────────────────────────────────┤
│                                      │
│ Stages                          5    │
│                                      │
│ ≡  01   [ Stage_001             ]    │
│ ≡  02   [ Stage_002             ]    │
│ ≡  03   [ Stage_003             ]    │
│ ≡  04   [ Stage_004             ]    │
│ ≡  05   [ Stage_005             ]    │
│                                      │
│                           [ + ] [ - ]│
│                                      │
└──────────────────────────────────────┘
```

목록의 순서가 실제 게임 진행 순서가 됩니다.

- 드래그로 스테이지 순서 변경
- 기존 스테이지 복제
- 특정 스테이지 삽입 및 제거
- 여러 챕터 구성으로 확장 가능

스테이지 번호를 Asset마다 직접 저장할 필요도 없습니다.

---

# 9. 게임 실행 시 데이터 관리

이 부분은 반드시 구분하는 것이 좋습니다.

**StageData에는 스테이지의 초기 상태만 저장하고, 게임 도중 변경되는 정보는 CubeMap에서 관리합니다.**

```text
        StageCatalog
             │
             ▼
         StageData
        초기 배치 정보
             │
             │ 읽어서 생성
             ▼
          CubeMap
             │
     ┌───────┴────────┐
     ▼                ▼
  MapFace          MapObject
     │                │
     ▼                ├── Player
  MapCell             ├── Wall
                      └── Pushable
```

예를 들어 플레이어가 상자를 이동시켰을 때 다음과 같이 관리됩니다.

| 데이터 | 시작 시 | 이동 후 |
|---|---|---|
| StageData의 상자 위치 | (2, 2) | (2, 2) |
| CubeMap의 상자 위치 | (2, 2) | (3, 2) |

재시작할 때 `StageData`를 다시 읽어 초기 상태를 복원합니다.

이 구조는 향후 Undo, Restart, Save 기능을 구현할 때도 유리합니다.

---

# 10. 스테이지 자동 검증 기능

Inspector에서 잘못된 스테이지를 만들었을 때 즉시 확인할 수 있도록 검증 기능도 추가하는 것을 추천합니다.

### 오류 검사

| 조건 | 처리 |
|---|---|
| 플레이어가 없음 | Error |
| 플레이어가 2개 이상 | Error |
| 면이 6개가 아님 | Error |
| 타일 배열 크기 불일치 | Error |
| 동일한 면 정보 중복 | Error |
| StageCatalog에 빈 항목 존재 | Error |
| 동일 스테이지 중복 등록 | Warning |

플레이어는 현재 한 명이라는 가정으로, 새로운 위치에 배치하면 기존 위치에서 자동으로 제거하도록 구성할 수 있습니다.

```text
┌─────────────────────────────────────────┐
│ ⚠ Stage Validation                      │
│                                         │
│ ✕ 플레이어가 배치되지 않았습니다.          │
│ ✓ 전체 타일 150개                        │
│ ✓ 면 연결 정상                           │
└─────────────────────────────────────────┘
```

퍼즐 자체의 클리어 가능 여부를 판정하는 기능은 별도의 탐색 알고리즘이 필요하므로 초기 구현 범위에서는 제외하는 것이 좋겠습니다.

---

# 11. 권장 프로젝트 폴더 구조

```text
Assets/
├── Scripts/
│   ├── Core/
│   │   ├── Movement2D.cs
│   │   ├── PlayerMoveInput.cs
│   │   ├── PlayerPush2D.cs
│   │   └── Pushable2D.cs
│   │
│   ├── Map/
│   │   ├── CubeMap.cs
│   │   ├── CubeTopology.cs
│   │   ├── MapFace.cs
│   │   ├── MapCell.cs
│   │   ├── MapObject.cs
│   │   ├── MapPosition.cs
│   │   ├── MoveResult.cs
│   │   ├── FaceConnection.cs
│   │   └── MapEnums.cs
│   │
│   ├── Stage/
│   │   ├── StageData.cs
│   │   ├── FaceData.cs
│   │   ├── CellData.cs
│   │   ├── StageCatalog.cs
│   │   └── StageManager.cs
│   │
│   └── Utilities/
│
├── Editor/
│   └── Stage/
│       └── StageDataEditor.cs
│
├── GameData/
│   ├── StageCatalog.asset
│   └── Stages/
│       ├── Stage_001.asset
│       ├── Stage_002.asset
│       └── Stage_003.asset
│
└── Prefabs/
    └── Map/
        ├── Floor.prefab
        ├── Wall.prefab
        ├── Player.prefab
        └── Box.prefab
```

Editor 전용 코드는 `Editor` 폴더로 분리하여 게임 빌드에 포함되지 않도록 합니다.

---

# 12. Scene 구성 제안

스테이지마다 별도의 Scene을 생성할 필요 없이 하나의 게임 Scene을 재사용합니다.

```text
GameScene
│
├── Main Camera
│
├── StageManager
│
├── CubeMap
│   ├── Front
│   ├── Back
│   ├── Left
│   ├── Right
│   ├── Top
│   └── Bottom
│
└── Canvas
```

### StageManager Inspector

```text
┌─────────────────────────────────────┐
│ Stage Manager                       │
├─────────────────────────────────────┤
│ Stage Catalog   [ StageCatalog    ] │
│ Cube Map        [ CubeMap         ] │
│ Start Stage     [ 1               ] │
│                                     │
│ [ Previous ] [ Restart ] [ Next ]   │
└─────────────────────────────────────┘
```

### CubeMap Inspector

```text
┌─────────────────────────────────────┐
│ Cube Map                            │
├─────────────────────────────────────┤
│ Floor Prefab    [ Floor           ] │
│ Player Prefab   [ Player          ] │
│ Wall Prefab     [ Wall            ] │
│ Box Prefab      [ Box             ] │
│                                     │
│ Cell Size       [ 1               ] │
│ Face Spacing    [ 0               ] │
└─────────────────────────────────────┘
```

Prefab 참조를 `CubeMap`에서 공통으로 관리하면 오브젝트의 외형을 변경할 때 모든 스테이지에 일괄 반영할 수 있습니다.

---

# 13. 실제 구현 권장 순서

| 순서 | 작업 | 우선순위 |
|---|---|---|
| 1 | 기본 enum 및 좌표 구조체 | 필수 |
| 2 | CubeTopology 및 모서리 변환 검증 | 필수 |
| 3 | StageData 및 StageCatalog | 필수 |
| 4 | 전개도 Custom Inspector | 필수 |
| 5 | CubeMap, MapFace, MapCell | 필수 |
| 6 | Prefab을 통한 맵 생성 | 필수 |
| 7 | 기존 이동 및 밀기 시스템 연동 | 필수 |
| 8 | StageManager 및 스테이지 전환 | 필수 |
| 9 | 모서리 연결 시각화 | 추천 |
| 10 | 면 전환 애니메이션 | 추후 |
| 11 | Undo 및 저장 시스템 | 추후 |

---

# 14. 구현 전 결정하면 좋은 사항

정육면체의 논리적인 이동 규칙은 이번 설계로 정리할 수 있습니다. 다만 실제 플레이 화면을 어떻게 보여줄지는 별도로 결정해야 합니다.

## A. 전체 전개도 표시

```text
           [Top]

[Left] [Front] [Right] [Back]

          [Bottom]
```

모든 면을 화면에 표시하고 연결된 타일로 이동합니다.

- 전체 퍼즐 상황 파악이 쉬움
- 기존 2D 이동 시스템 활용 가능
- 떨어진 면 사이의 이동 연출 필요

## B. 현재 면 중심 표시

```text
           ┌─────────────┐
           │ □ □ □ □ □   │
           │ □ ■ □ □ □   │
           │ □ P B □ □   │
           │ □ □ □ □ □   │
           │ □ □ □ □ □   │
           └─────────────┘
                Front
```

현재 플레이어가 존재하는 면만 표시하고 경계를 넘어가면 다른 면으로 화면이 전환됩니다.

- 플레이 화면이 깔끔함
- 면 전환 연출 구현 가능
- 다른 면의 상황을 확인하는 기능이 필요할 수 있음

## C. 실제 3D 정육면체 표시

```text
           ┌──────────┐
          /   Top    /│
         /          / │
        ┌──────────┐  │
        │          │ R│
        │  Front   │  │
        │          │ /
        └──────────┘
```

면을 넘어갈 때 큐브 자체를 회전시키는 방식입니다.

- 정육면체라는 게임의 특징을 강조하기 좋음
- 카메라와 회전 연출 설계 필요
- 기존 2D 시스템과의 연동 작업 증가

**현재는 A 방식으로 개발 및 디버깅을 진행할 수 있도록 설계하고, 실제 표현 방식을 맵의 논리 구조와 분리하는 것을 추천합니다.** 이렇게 하면 나중에 B나 C 방식으로 변경하더라도 스테이지 데이터를 재사용할 수 있습니다.

---

## 작업 결과

| 항목 | 결과 |
|---|---|
| 변경 파일 | [History/2026-12-22_CubeStageDesign.txt](History/2026-12-22_CubeStageDesign.txt) |
| 주요 작업 | 정육면체 연결 규칙 및 스테이지 편집 시스템 설계 |
| 설계 이유 | 면 이동 규칙의 일관성과 스테이지 제작 편의성 확보 |
| 좌표 검증 | 임시 계산으로 경계 좌표 120개의 중복 여부 및 역방향 연결 일치 확인 |
| Unity 검증 | 설계 단계이므로 컴파일 및 Play Mode 테스트 미실시 |
| 기존 프로젝트 변경 | 없음. 작업 기록만 생성 |
| 참고 자료 | Unity 공식 [Custom Inspector](https://docs.unity3d.com/6000.3/Documentation/Manual/UIE-HowTo-CreateCustomInspector.html), [ScriptableObject](https://docs.unity3d.com/es/current/Manual/class-ScriptableObject.html) 문서 |

최종적으로 제가 추천하는 제작 환경은 **기획자가 `Stage_001.asset`을 선택하고 Inspector에서 그림을 그리듯 스테이지를 제작한 후, `StageCatalog`에 등록하면 바로 플레이할 수 있는 구조**입니다.