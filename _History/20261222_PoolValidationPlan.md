# 12월 22일 · Pool 단계별 검증

**승인 범위**  같은 공통 Pool 요청에 해당하는 1차만 진행 대상이다. 2~4차는 검증 계획으로 남아 있다.

**사용자 실행 요청 원문**

> 먼저 공통 pool을 구현해줘

---

제 판단으로는 **총 4회로 나누어 구현하고 검증하는 것이 가장 안전합니다.**

현재 프로젝트는 큐브 회전, 이동, 점유 판정, Custom Inspector가 서로 연결되어 있기 때문에 기능별 의존성을 기준으로 나누는 것이 좋겠습니다.

## 1. 전체 작업 계획

| 작업 회차 | 기존 단계 | 작업 내용 | 위험도 |
|---|---|---|---|
| 1차 | 1단계 | 제네릭 Object Pool 기반 구현 | 🟢 낮음 |
| 2차 | 2~3단계 | 맵 오브젝트 및 데이터 관리 구현 | 🟡 보통 |
| 3차 | 4~5단계 | 기존 큐브맵과 Pool 연동 | 🔴 높음 |
| 4차 | 6~9단계 | Custom Inspector 확장 및 최종 검증 | 🟠 다소 높음 |

---

## 2. 1차 — 제네릭 Object Pool 구현

기존 게임 시스템과 독립적으로 구현합니다.

### 생성 파일

```text
Scripts/
└── Pool/
    ├── ComponentPool.cs
    └── IPoolable.cs
```

### 검증 항목

- [ ] Get 및 Release 정상 작동
- [ ] 반환된 인스턴스 재사용
- [ ] Prewarm 수량 검증
- [ ] 중복 반환 방지
- [ ] 최대 보관 수량 초과 처리
- [ ] OnRent 및 OnReturn 호출 순서
- [ ] Clear 및 Dispose 처리
- [ ] 1,000회 반복 대여 및 반환

**기존 게임 코드에 영향을 주지 않고 검증할 수 있는 단계입니다.**

---

## 3. 2차 — 맵 전용 Pool 및 데이터 관리

### 생성 파일

```text
Scripts/
├── Pool/
│   └── MapObjectPool.cs
├── Objects/
│   ├── MapObject.cs
│   ├── Wall.cs
│   ├── Dig.cs
│   └── Item.cs
└── Data/
    ├── MapObjectDefinition.cs
    └── MapObjectCatalog.cs
```

### 검증 항목

- [ ] Prefab별 독립적인 Pool 생성
- [ ] 서로 다른 종류의 오브젝트 혼용 방지
- [ ] 잘못된 Pool로의 반환 방지
- [ ] 오브젝트 상태 초기화
- [ ] ScriptableObject 데이터 등록
- [ ] 동일한 Prefab의 Pool 공유
- [ ] 오브젝트 참조 및 이벤트 정리

이 단계까지는 기존 `PlayableCubeMap`의 생성 방식을 유지합니다.

---

## 4. 3차 — 기존 큐브맵 연동

**이번 작업에서 가장 주의해야 하는 단계입니다.**

### 수정 대상

```text
Scripts/
├── Map/
│   ├── PlayableCubeMap.cs
│   ├── CubeTransition.cs
│   └── CubeBoard.cs (필요 시)
└── Core/
    └── Pushable2D.cs (필요 시)

Scenes/
└── TestScene_JW.unity
```

기존 일반벽과 상자를 이용해 먼저 Pool 연동을 검증합니다.

### 검증 항목

- [ ] Stage_001 기존 배치 유지
- [ ] 기존 플레이어 이동 및 밀기
- [ ] 큐브 6개 면 전환
- [ ] 480개 경계 및 방향 조합 재검증
- [ ] 면 비활성화 시 오브젝트 반환 방지
- [ ] 회전 이후 색상과 Transform 복원
- [ ] 다른 면으로 상자 이동
- [ ] 스테이지 재시작 시 인스턴스 재사용
- [ ] CubeTransition의 이전 참조 제거

여기서 문제가 발생하면 1차, 2차에서 검증한 Pool을 토대로 연동 코드에 집중해서 원인을 찾을 수 있습니다.

---

## 5. 4차 — Custom Inspector 확장 및 최종 검증

### 수정 대상

```text
Scripts/
└── Stage/
    ├── CellData.cs
    └── StageData.cs

Editor/
├── Stage/
│   └── StageDataEditor.cs
└── Data/
    └── MapObjectDefinitionEditor.cs
```

### 검증 항목

- [ ] Wall 4종 배치
- [ ] Dig 4종 배치
- [ ] Item 5종 배치
- [ ] NPC, Player, Goal 배치
- [ ] 기존 StageData 호환성
- [ ] Inspector Undo/Redo
- [ ] 스테이지 저장 및 재로드
- [ ] 대량 배치 테스트
- [ ] 스테이지 반복 변경 테스트
- [ ] Unity Profiler를 통한 GC Alloc 및 메모리 측정

이 단계에 들어가기 전에는 앞서 말씀드린 `Terrain`과 `Occupant`의 중첩 배치 규칙을 확정하는 것이 좋겠습니다.

---

## 6. 성능 검증 계획

성능 비교를 위해 **1차 구현 전에 현재 프로젝트의 성능을 먼저 측정**하는 것을 추천합니다.

| 측정 항목 | 구현 전 | 3차 완료 후 | 4차 완료 후 |
|---|---|---|---|
| 맵 초기 생성 시간 | 측정 | 비교 | 비교 |
| 스테이지 재생성 시간 | 비교 기준 확보 | 측정 | 측정 |
| Instantiate 호출 횟수 | 측정 | 비교 | 비교 |
| Destroy 호출 횟수 | 측정 | 비교 | 비교 |
| GC Alloc | 측정 | 비교 | 비교 |
| 메모리 점유량 | 측정 | 비교 | 비교 |

Pool은 메모리를 보관하면서 생성 비용을 줄이는 방식이므로 GC와 메모리 사용량을 함께 확인해야 합니다.

## 7. 최종 권장 진행 방식

```text
1차. 공통 Pool 구현
        ↓
     단위 검증
        ↓
2차. 맵 전용 Pool 구현
        ↓
     독립 검증
        ↓
3차. 기존 큐브맵 연동
        ↓
     게임 동작 검증
        ↓
4차. Inspector 확장
        ↓
     통합 및 성능 검증
```

각 회차가 끝날 때마다 구현 내용과 검증 결과를 보고하고 다음 회차로 넘어가는 방식을 추천합니다.

특히 **1~2차까지는 기존 게임을 그대로 플레이할 수 있는 상태를 유지하고, 3차부터 실제 게임에 적용**하는 것이 안전합니다.

모든 단계에서 기존 AGENTS.md 규칙과 XML 문서 주석 규칙을 준수하겠습니다.

이번에는 구현 없이 계획만 [History/2026-12-22_PoolValidationPlan.txt](History/2026-12-22_PoolValidationPlan.txt)에 기록했습니다.