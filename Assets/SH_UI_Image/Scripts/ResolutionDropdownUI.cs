using System.Collections.Generic;
using UnityEngine;
using TMPro;

[RequireComponent(typeof(TMP_Dropdown))]
public class ResolutionDropdownUI : MonoBehaviour
{
    [SerializeField] private TMP_Dropdown dropdown;

    private ResolutionManager subscribedManager;
    private bool initialized;

    void Awake()
    {
        if (dropdown == null)
        {
            dropdown = GetComponent<TMP_Dropdown>();
        }
    }

    void OnEnable()
    {
        EnsureOptions();
        SubscribeIfReady();
        SyncWithManager();
    }

    void Start()
    {
        SubscribeIfReady();
        SyncWithManager();
    }

    void OnDisable()
    {
        Unsubscribe();
    }

    void OnDestroy()
    {
        Unsubscribe();
    }

    private void SubscribeIfReady()
    {
        if (dropdown != null)
        {
            dropdown.onValueChanged.RemoveListener(HandleDropdownChanged);
            dropdown.onValueChanged.AddListener(HandleDropdownChanged);
        }

        ResolutionManager manager = ResolutionManager.Instance;
        if (manager != null && subscribedManager != manager)
        {
            UnsubscribeManager();
            manager.OnResolutionChanged += HandleExternalResolutionChanged;
            subscribedManager = manager;
        }
    }

    private void Unsubscribe()
    {
        if (dropdown != null)
        {
            dropdown.onValueChanged.RemoveListener(HandleDropdownChanged);
        }

        UnsubscribeManager();
    }

    private void UnsubscribeManager()
    {
        if (subscribedManager != null)
        {
            subscribedManager.OnResolutionChanged -= HandleExternalResolutionChanged;
            subscribedManager = null;
        }
    }

    private void EnsureOptions()
    {
        if (initialized || dropdown == null) return;

        IReadOnlyList<ResolutionManager.ResolutionPreset> presets = ResolutionManager.Presets;
        var options = new List<string>(presets.Count);
        for (int i = 0; i < presets.Count; i++)
        {
            options.Add($"{presets[i].Width} x {presets[i].Height}");
        }

        dropdown.ClearOptions();
        dropdown.AddOptions(options);
        initialized = true;
    }

    private void SyncWithManager()
    {
        if (dropdown == null) return;

        int maxIndex = ResolutionManager.Presets.Count - 1;
        int index = ResolutionManager.Instance != null
            ? ResolutionManager.Instance.CurrentIndex
            : 0;

        index = Mathf.Clamp(index, 0, maxIndex);
        dropdown.SetValueWithoutNotify(index);
        dropdown.RefreshShownValue();
    }

    private void HandleDropdownChanged(int index)
    {
        if (ResolutionManager.Instance != null)
        {
            ResolutionManager.Instance.ApplyResolution(index);
        }
    }

    private void HandleExternalResolutionChanged(int index)
    {
        if (dropdown == null) return;

        int maxIndex = ResolutionManager.Presets.Count - 1;
        dropdown.SetValueWithoutNotify(Mathf.Clamp(index, 0, maxIndex));
        dropdown.RefreshShownValue();
    }
}