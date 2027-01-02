# 승인된 1단계 작업

고정 장애물을 보드 복사 전에 판정한다. 일반 대기 캐시는 유지하고 실시간 대기 객체는 분리한다. 싱글톤 소유자 파괴 시 참조를 해제하고 튜토리얼 대기 코루틴을 통합한다.

변경 전후 동작을 반복 검증한다. 사용할 씬은 Assets/Scenes/MainStream의 TitleScene, SelectScene, LoadingScene, PlayScene으로 제한한다.
