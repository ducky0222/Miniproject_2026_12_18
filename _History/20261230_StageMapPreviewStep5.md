# 5단계 승인본 (SelectScene 단면 드래그 맵 미리보기)

1. 방식: 기획서 4-8.10 및 그림 6-03 기준에 맞춰 6면 전개도는 제외하고, 단면 5×5 마우스 드래그 면 전환 미리보기로 구현한다.
2. 표시:
   - 스테이지 선택/변경 시 플레이어가 위치한 시작 면(CubeOrientation(0))을 기본 표시한다.
   - 바닥 타일(floor_01) 위에 MapObjectCatalog의 프리팹 기본 SpriteRenderer 스프라이트만 캐싱해 작게 축소 표시한다(프리팹 Instantiate 없음, 오브젝트 정립 유지).
   - 오브젝트 크기 비율(_objectScale), 드래그 임계 거리(_dragThreshold), 드래그 방향 반전(_invertDragDirection), 타일 간격(_tileGap) 등을 Inspector에서 조절할 수 있게 노출한다.
   - 현재 면 표기(A안): "현재 면 : F (앞면)" 등 영문 기호(F/B/L/R/U/D)와 한글을 함께 표시한다.
   - NPC 칸에는 현재 면 회전을 반영한 초기 진행 방향(NpcStartDirection)을 작은 화살표로 표시한다.
3. 조작 및 격리:
   - PreviewViewport 위에서 마우스 드래그로 인접 면 전환(CubeTopology.Cross + CubeOrientation.Align 재사용).
   - 미리보기 중 게임 로직·물리·애니메이터·진행도 저장은 일절 호출하지 않는다.
4. 검증: CubeMapPreviewModelTests(EditMode), StageMapPreviewUITests(PlayMode), Game View 캡처 시각 확인.
