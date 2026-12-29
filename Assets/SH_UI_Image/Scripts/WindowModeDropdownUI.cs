using System.Collections.Generic;
using UnityEngine;
using TMPro;

[RequireComponent(typeof(TMP_Dropdown))]
public class WindowModeDropdownUI : MonoBehaviour
{
    private static readonly string[] ModeLabels =
    {
        "Windowed",
        "Borderless",
        "FullScreen",
    };

    [SerializeField] private TMP_Dropdown dropdown;
    private ResolutionManager manager;
    private bool initialized;

    void Awake()
    {
        if (dropdown == null) dropdown = GetComponent<TMP_Dropdown>();
    }

    void OnEnable()
    {
        EnsureOptions();

        if (dropdown != null)
        {
            dropdown.onValueChanged.RemoveListener(OnChanged);
            dropdown.onValueChanged.AddListener(OnChanged);
        }

        BindManager();
        Sync();
    }

    void Start()
    {
        EnsureOptions();
        BindManager();
        Sync();
    }

    void OnDisable()
    {
        if (dropdown != null) dropdown.onValueChanged.RemoveListener(OnChanged);
        UnbindManager();
    }

    void OnDestroy()
    {
        if (dropdown != null) dropdown.onValueChanged.RemoveListener(OnChanged);
        UnbindManager();
    }

    private void EnsureOptions()
    {
        if (initialized || dropdown == null) return;

        int count = Mathf.Min(ModeLabels.Length, ResolutionManager.DisplayModes.Length);
        var options = new List<string>(count);
        for (int i = 0; i < count; i++)
        {
            options.Add(ModeLabels[i]);
        }

        dropdown.ClearOptions();
        dropdown.AddOptions(options);
        initialized = true;
    }

    private void BindManager()
    {
        var current = ResolutionManager.Instance;
        if (current == null || current == manager) return;
        UnbindManager();
        manager = current;
        manager.OnDisplayModeChanged += OnExternalChanged;
    }

    private void UnbindManager()
    {
        if (manager == null) return;
        manager.OnDisplayModeChanged -= OnExternalChanged;
        manager = null;
    }

    private void OnChanged(int index)
    {
        ResolutionManager.Instance?.ApplyDisplayMode(index);
    }

    private void OnExternalChanged(int index)
    {
        Sync(index);
    }

    private void Sync(int? forcedIndex = null)
    {
        if (dropdown == null) return;
        int maxIndex = Mathf.Max(0, Mathf.Min(ModeLabels.Length, ResolutionManager.DisplayModes.Length) - 1);
        int idx = forcedIndex ?? (ResolutionManager.Instance != null ? ResolutionManager.Instance.CurrentDisplayModeIndex : 0);
        idx = Mathf.Clamp(idx, 0, maxIndex);
        dropdown.SetValueWithoutNotify(idx);
        dropdown.RefreshShownValue();
    }
}