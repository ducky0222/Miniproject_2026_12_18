using System;
using System.Collections.Generic;
using UnityEngine;

public class ResolutionManager : MonoBehaviour
{
    [Serializable]
    public readonly struct ResolutionPreset
    {
        public int Width { get; }
        public int Height { get; }

        public ResolutionPreset(int width, int height)
        {
            Width = width;
            Height = height;
        }
    }

    private const string ResolutionPrefKey = "SavedResolutionIndex";
    private const string DisplayModePrefKey = "SavedDisplayModeIndex";

    private static readonly ResolutionPreset[] PresetArray =
    {
        new ResolutionPreset(1920, 1080),
        new ResolutionPreset(1600, 900),
        new ResolutionPreset(1280, 720),
    };

    public static readonly FullScreenMode[] DisplayModes =
    {
        FullScreenMode.Windowed,
        FullScreenMode.FullScreenWindow,
        FullScreenMode.ExclusiveFullScreen,
    };

    public static IReadOnlyList<ResolutionPreset> Presets => PresetArray;
    public static ResolutionManager Instance { get; private set; }

    public event Action<int> OnResolutionChanged;
    public event Action<int> OnDisplayModeChanged;

    [SerializeField] private bool keepAcrossScenes = true;
    [SerializeField] private bool clampToDisplayMax = false;

    public int CurrentIndex { get; private set; }
    public int CurrentDisplayModeIndex { get; private set; }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        if (keepAcrossScenes) DontDestroyOnLoad(gameObject);

        CurrentIndex = LoadResolutionIndex();
        CurrentDisplayModeIndex = LoadDisplayModeIndex();

        ApplyScreen(saveToPrefs: false, notify: true);
    }

    public void ApplyResolution(int index)
    {
        if (index < 0 || index >= PresetArray.Length) return;
        CurrentIndex = index;
        ApplyScreen(saveToPrefs: true, notify: true);
    }

    public void ApplyDisplayMode(int index)
    {
        if (index < 0 || index >= DisplayModes.Length) return;
        CurrentDisplayModeIndex = index;
        ApplyScreen(saveToPrefs: true, notify: true);
    }

    private void ApplyScreen(bool saveToPrefs, bool notify)
    {
        ResolutionPreset preset = PresetArray[CurrentIndex];
        FullScreenMode mode = DisplayModes[CurrentDisplayModeIndex];

        int width = mode == FullScreenMode.FullScreenWindow ? Screen.currentResolution.width : preset.Width;
        int height = mode == FullScreenMode.FullScreenWindow ? Screen.currentResolution.height : preset.Height;

        if (clampToDisplayMax && mode == FullScreenMode.Windowed)
        {
            int maxW = Screen.currentResolution.width;
            int maxH = Screen.currentResolution.height;
            if (maxW > 0 && maxH > 0 && (width > maxW || height > maxH))
            {
                float scale = Mathf.Min((float)maxW / width, (float)maxH / height);
                width = Mathf.Max(1, Mathf.RoundToInt(width * scale));
                height = Mathf.Max(1, Mathf.RoundToInt(height * scale));
            }
        }

        RefreshRate rate = Screen.currentResolution.refreshRateRatio;
        if (rate.denominator > 0)
            Screen.SetResolution(width, height, mode, rate);
        else
            Screen.SetResolution(width, height, mode);

        if (saveToPrefs)
        {
            PlayerPrefs.SetInt(ResolutionPrefKey, CurrentIndex);
            PlayerPrefs.SetInt(DisplayModePrefKey, CurrentDisplayModeIndex);
            PlayerPrefs.Save();
        }

        if (notify)
        {
            OnResolutionChanged?.Invoke(CurrentIndex);
            OnDisplayModeChanged?.Invoke(CurrentDisplayModeIndex);
        }
    }

    private int LoadResolutionIndex()
    {
        if (PlayerPrefs.HasKey(ResolutionPrefKey))
            return Mathf.Clamp(PlayerPrefs.GetInt(ResolutionPrefKey, 0), 0, PresetArray.Length - 1);

        for (int i = 0; i < PresetArray.Length; i++)
        {
            if (PresetArray[i].Width == Screen.width && PresetArray[i].Height == Screen.height)
                return i;
        }
        return 0;
    }

    private int LoadDisplayModeIndex()
    {
        if (PlayerPrefs.HasKey(DisplayModePrefKey))
            return Mathf.Clamp(PlayerPrefs.GetInt(DisplayModePrefKey, 0), 0, DisplayModes.Length - 1);

        return Screen.fullScreenMode switch
        {
            FullScreenMode.FullScreenWindow => 1,
            FullScreenMode.ExclusiveFullScreen => 2,
            _ => 0,
        };
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }
}