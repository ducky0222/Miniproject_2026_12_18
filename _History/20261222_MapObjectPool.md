# MapObjectPool 2차 구현 계획

사용자 요청에 따라 공통 ComponentPool을 사용하는 맵 전용 Pool, MapObjectDefinition, MapObjectCatalog를 구현한다. Assets/Prefabs/Test_JW 아래 NPC, PLAYER, CLEAR와 WALL 4종, DIG 4종, ITEM 5종의 배치용 예시 Prefab을 만든다. NPC, Player, Goal은 풀에서 제외한다. 상호작용과 기존 맵 및 스테이지 편집기 연동은 제외한다.

신규 파일만 생성한다. 기존 소스, Scene, Prefab과 메타 파일을 보존한다. Unity 컴파일과 정의 및 배치, 종류별 재사용을 검증한다.
