using UnityEngine;

/// <summary>커스텀 맵과 NPC 예제의 실행 상태를 OnGUI 테스트 패널에 표시합니다.</summary>
public sealed partial class PlayableCubemap
{
    /// <summary>배치 중에는 직전 실패 이유를, 이동 중에는 현재 상태를 표시합니다.</summary>
    private string RunLabel => _run?.State switch
    {
        NpcState.Cleared => "스테이지 성공",
        NpcState.Moving => "자동 이동",
        NpcState.Stuck => "고립",
        NpcState.Trapped => "함정 진입",
        NpcState.Repeated => "경로 5회 반복",
        _ => _lastResult ?? "맵 배치"
    };

    /// <summary>페이지 양 끝에서 순환하며 이전 실행을 취소합니다.</summary>
    /// <param name="page">첫 페이지가 0인 테스트 번호입니다.</param>
    private void ShowNpcExample(int page)
    {
        int count = NpcExamples.Names.Length;
        _npcExample = (page + count) % count;
        _testMode = TestMode.NpcExample;
        ShowBoard(NpcExamples.Create(_npcExample), CubeEdge.East);
    }

    /// <summary>시작과 재시작은 현재 상태에 맞춰 활성화하고 초기화는 항상 허용합니다.</summary>
    private void DrawNpcPanel()
    {
        if (_testMode == TestMode.NpcExample)
        {
            if (GUI.Button(new Rect(8, 34, 78, 25), "< PgUp")) ShowNpcExample(_npcExample - 1);
            GUI.Box(new Rect(86, 34, 304, 25),
                $"{_npcExample + 1:00}/{NpcExamples.Names.Length}   {NpcExamples.Names[_npcExample]}");
            if (GUI.Button(new Rect(390, 34, 78, 25), "PgDn >")) ShowNpcExample(_npcExample + 1);
        }
        else GUI.Box(new Rect(8, 34, 460, 25), $"{_stage.name}  ·  {_stage.StageName}");

        string status = _npcStart < 0 ? "NPC와 도착 지점을 하나씩 배치하세요." :
            $"{RunLabel}  ·  {CurrentFace}  ·  진행 방향 {_run?.Direction ?? InitialHeading}";
        GUI.Box(new Rect(8, 60, 460, 25), status);
        bool enabled = GUI.enabled;
        GUI.enabled = enabled && CanStartNpc;
        if (GUI.Button(new Rect(8, 86, 165, 26), "NPC 시작 (Space)")) StartNpc();
        GUI.enabled = enabled && CanRestoreRun;
        if (GUI.Button(new Rect(173, 86, 165, 26), "배치 복귀 (T)")) RestoreRun();
        GUI.enabled = enabled;
        if (GUI.Button(new Rect(338, 86, 130, 26), "초기화 (R)")) RestartStage();
    }
}
