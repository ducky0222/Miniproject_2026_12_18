using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>에디터에서 스테이지 해금·클리어·초기화 저장 파일을 원클릭으로 전환하는 테스트 도구입니다.</summary>
public static class StageProgressDebugMenu
{
    #region Constants and Fields

    // 기본 스테이지 목록 에셋 경로입니다.
    private const string CatalogPath = "Assets/GameData/StageCatalog.asset";
    // Unity 상단 메뉴 경로 접두사입니다.
    private const string MenuRoot = "Tools/Stage Progress/";
    // 저장소가 관리하는 진행 파일 이름 목록입니다.
    private static readonly string[] SaveFileNames = { "progress.json", "progress.backup.json", "progress.tmp" };

    #endregion

    #region Menu Methods

    /// <summary>01~09를 클리어하고 10까지 전체 해금된 테스트 저장 파일을 생성합니다.</summary>
    [MenuItem(MenuRoot + "모든 스테이지 해금 (01~09 클리어, 10 해금)", false, 10)]
    public static void UnlockAllStages()
    {
        if (!TryLoadCatalog(out var catalog)) return;
        var progress = new StageProgressService(catalog);
        for (int i = 0; i < catalog.Stages.Count - 1; i++)
            progress.TryClear(catalog.Stages[i].StageId);

        SaveProgress(progress, "모든 스테이지 해금 완료 (STAGE-01~09 클리어, STAGE-10 해금)");
    }

    /// <summary>PlayMode 중 메모리 진행도와 충돌하지 않도록 편집 모드에서만 허용합니다.</summary>
    /// <returns>플레이 모드가 아닐 때 true입니다.</returns>
    [MenuItem(MenuRoot + "모든 스테이지 해금 (01~09 클리어, 10 해금)", true)]
    private static bool ValidateUnlockAllStages() => !Application.isPlaying;

    /// <summary>01~10 전체 스테이지가 클리어된 테스트 저장 파일을 생성합니다.</summary>
    [MenuItem(MenuRoot + "모든 스테이지 클리어 (01~10 전체 클리어)", false, 11)]
    public static void ClearAllStages()
    {
        if (!TryLoadCatalog(out var catalog)) return;
        var progress = new StageProgressService(catalog);
        for (int i = 0; i < catalog.Stages.Count; i++)
            progress.TryClear(catalog.Stages[i].StageId);

        SaveProgress(progress, "전체 스테이지 클리어 저장 완료 (STAGE-01~10 모두 클리어)");
    }

    /// <summary>PlayMode 중 메모리 진행도와 충돌하지 않도록 편집 모드에서만 허용합니다.</summary>
    /// <returns>플레이 모드가 아닐 때 true입니다.</returns>
    [MenuItem(MenuRoot + "모든 스테이지 클리어 (01~10 전체 클리어)", true)]
    private static bool ValidateClearAllStages() => !Application.isPlaying;

    /// <summary>기존 진행 파일을 정리하고 STAGE-01만 해금된 초기 상태로 되돌립니다.</summary>
    [MenuItem(MenuRoot + "진행도 초기화 (STAGE-01만 해금)", false, 20)]
    public static void ResetProgress()
    {
        if (!TryLoadCatalog(out var catalog)) return;
        string directory = Application.persistentDataPath;
        foreach (string fileName in SaveFileNames)
        {
            string fullPath = Path.Combine(directory, fileName);
            if (File.Exists(fullPath)) File.Delete(fullPath);
        }

        var progress = new StageProgressService(catalog);
        SaveProgress(progress, "진행도 초기화 완료 (STAGE-01만 해금)");
    }

    /// <summary>PlayMode 중 메모리 진행도와 충돌하지 않도록 편집 모드에서만 허용합니다.</summary>
    /// <returns>플레이 모드가 아닐 때 true입니다.</returns>
    [MenuItem(MenuRoot + "진행도 초기화 (STAGE-01만 해금)", true)]
    private static bool ValidateResetProgress() => !Application.isPlaying;

    /// <summary>현재 로컬 저장 파일의 스테이지별 해금·클리어 상태를 Console에 출력합니다.</summary>
    [MenuItem(MenuRoot + "현재 저장 상태 출력", false, 40)]
    public static void PrintCurrentProgress()
    {
        if (!TryLoadCatalog(out var catalog)) return;
        var repo = new JsonSaveRepository();
        var progress = repo.Load(catalog);
        var sb = new StringBuilder();
        sb.AppendLine($"[StageProgress] 경로: {Path.Combine(Application.persistentDataPath, "progress.json")}");
        for (int i = 0; i < catalog.Stages.Count; i++)
        {
            var stage = catalog.Stages[i];
            sb.AppendLine($"  {stage.StageId} ({stage.StageName}): {progress.GetState(stage.StageId)}");
        }
        Debug.Log(sb.ToString());
    }

    /// <summary>진행 파일이 저장된 로컬 폴더를 파일 탐색기에서 엽니다.</summary>
    [MenuItem(MenuRoot + "저장 폴더 열기", false, 41)]
    public static void OpenSaveFolder()
    {
        string directory = Application.persistentDataPath;
        Directory.CreateDirectory(directory);
        string mainFile = Path.Combine(directory, "progress.json");
        EditorUtility.RevealInFinder(File.Exists(mainFile) ? mainFile : directory);
    }

    #endregion

    #region Private Methods

    /// <summary>빌드용 StageCatalog 에셋을 로드합니다.</summary>
    /// <param name="catalog">로드된 스테이지 카탈로그이며 실패 시 null입니다.</param>
    /// <returns>카탈로그를 정상적으로 찾았으면 true입니다.</returns>
    private static bool TryLoadCatalog(out StageCatalog catalog)
    {
        catalog = AssetDatabase.LoadAssetAtPath<StageCatalog>(CatalogPath);
        if (catalog) return true;
        Debug.LogError($"StageCatalog 에셋을 찾을 수 없습니다: {CatalogPath}");
        return false;
    }

    /// <summary>구성한 진행 상태를 실제 JsonSaveRepository로 저장하고 안내 로그를 남깁니다.</summary>
    /// <param name="progress">저장할 진행 서비스입니다.</param>
    /// <param name="summary">Console에 출력할 완료 요약 문구입니다.</param>
    private static void SaveProgress(StageProgressService progress, string summary)
    {
        var repo = new JsonSaveRepository();
        repo.Save(progress);
        Debug.Log($"[StageProgress] {summary}\n경로: {Path.Combine(Application.persistentDataPath, "progress.json")}");
    }

    #endregion
}
