using System;
using System.IO;
using UnityEngine;

/// <summary>진행도를 임시 파일에 쓴 뒤 교체하며 손상된 원본은 정상 사본으로 복구합니다.</summary>
public sealed class JsonSaveRepository : ISaveRepository
{
    #region Constants and Fields

    // 동일 폴더 안에서만 교체하여 파일 시스템 경계를 넘지 않습니다.
    private readonly string _directory;
    // 정상 로드 시 가장 먼저 검사하는 파일입니다.
    private readonly string _main;
    // 마지막으로 교체된 정상 파일을 유지합니다.
    private readonly string _backup;
    // 쓰기 도중 중단되어도 원본을 보존합니다.
    private readonly string _temp;

    #endregion

    #region Public Methods

    /// <summary>플랫폼별 앱 저장 폴더를 사용합니다.</summary>
    public JsonSaveRepository() : this(Application.persistentDataPath) { }

    /// <summary>테스트용 기록을 실제 기록과 분리할 때 사용합니다.</summary>
    /// <param name="directory">진행 파일 전용 폴더입니다.</param>
    public JsonSaveRepository(string directory)
    {
        _directory = Path.GetFullPath(directory);
        _main = Path.Combine(_directory, "progress.json");
        _backup = Path.Combine(_directory, "progress.backup.json");
        _temp = Path.Combine(_directory, "progress.tmp");
    }

    /// <summary>원본, 이전 사본, 중단된 쓰기 순으로 유효한 기록을 찾습니다.</summary>
    /// <param name="catalog">스테이지 ID를 검증할 카탈로그입니다.</param>
    /// <returns>복원된 진행 기록 또는 최초 실행 시 생성한 기록입니다.</returns>
    /// <exception cref="InvalidDataException">기록이 있지만 복구할 수 없는 경우입니다.</exception>
    public StageProgressService Load(StageCatalog catalog)
    {
        var progress = new StageProgressService(catalog);
        if (TryRead(_main, progress)) return progress;
        if (TryRead(_backup, progress))
        {
            Write(progress, false);
            return progress;
        }
        if (TryRead(_temp, progress))
        {
            Install(false);
            return progress;
        }
        if (File.Exists(_main) || File.Exists(_backup) || File.Exists(_temp))
            throw new InvalidDataException("진행 기록을 복구할 수 없어 기존 파일을 보존했습니다.");
        Save(progress);
        return progress;
    }

    /// <summary>게임에서 진행이 변경되었을 때 호출합니다. 실패하면 예외를 전달합니다.</summary>
    /// <param name="progress">저장할 현재 진행 기록입니다.</param>
    public void Save(StageProgressService progress)
    {
        if (progress == null) throw new ArgumentNullException(nameof(progress));
        Write(progress, true);
    }

    #endregion

    #region Private Methods

    /// <summary>파일 손상과 접근 오류 또는 지원하지 않는 버전을 구분합니다.</summary>
    /// <param name="path">검사할 후보 파일입니다.</param>
    /// <param name="progress">유효한 기록만 반영할 대상입니다.</param>
    /// <returns>파일이 없거나 손상되었으면 false입니다.</returns>
    private static bool TryRead(string path, StageProgressService progress)
    {
        if (!File.Exists(path)) return false;
        string json = File.ReadAllText(path);
        StageProgressData data;
        try { data = JsonUtility.FromJson<StageProgressData>(json); }
        catch (ArgumentException) { return false; }
        if (data != null && data.version > StageProgressData.CurrentVersion)
            throw new NotSupportedException($"더 최신 버전의 진행 기록입니다. 버전 {data.version}");
        return progress.TryRestore(data);
    }

    /// <summary>완전히 쓴 임시 파일만 원본으로 승격합니다.</summary>
    /// <param name="progress">저장할 기록입니다.</param>
    /// <param name="rotate">정상 저장일 때만 이전 원본을 백업합니다.</param>
    private void Write(StageProgressService progress, bool rotate)
    {
        Directory.CreateDirectory(_directory);
        File.WriteAllText(_temp, JsonUtility.ToJson(progress.Capture(), true));
        Install(rotate);
    }

    /// <summary>복구 시 손상된 원본이 정상 백업을 덮어쓰지 않게 합니다.</summary>
    /// <param name="rotate">이전 원본을 백업 파일로 남길지 결정합니다.</param>
    private void Install(bool rotate)
    {
        if (File.Exists(_main)) File.Replace(_temp, _main, rotate ? _backup : null);
        else File.Move(_temp, _main);
    }

    #endregion
}
