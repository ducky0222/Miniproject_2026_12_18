# 회전 화살표 테두리 스프라이트 여백 자동 보정(완전 밀착) 계획

- 작성일: 2026-12-29
- 대상 씬: `Assets/Scenes/TestScene_JW.unity`

## 1. 원인
- 회전 버튼에 사용된 Unity 기본 `Triangle` 스프라이트(`256×256`)의 상단에 `34.30px`의 투명 여백(`DataUtility.GetPadding`)이 존재해, `72×48` 버튼에서 실제 그려지는 삼각형 영역은 `72×41.57`이며 중심이 아래로 `3.215px` 내려가 있음.

## 2. 수정 내용
- `Assets/Scripts/Map/AdjacentObjectDisplay.cs`:
  - 버튼 `Image.sprite`의 `UnityEngine.Sprites.DataUtility.GetPadding(sprite)`를 읽어 실제 그려지는 삼각형 너비·높이(`triW`, `triH`)와 중심 오프셋(`triOffsetX`, `triOffsetY`)을 자동 산출.
  - 중공 삼각형 테두리 텍스처 생성(`EnsureSprites`)과 홀더 배치(`SyncHolderTransform`) 모두 실제 그려지는 삼각형 영역을 기준으로 계산해 3변과 꼭짓점 틈을 0px로 밀착.
