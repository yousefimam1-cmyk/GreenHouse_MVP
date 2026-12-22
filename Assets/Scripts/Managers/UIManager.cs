using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using DG.Tweening;
using StarterAssets;

[Serializable]
public class ControlStationUI
{
    public ModuleType moduleType;
    public TextMeshProUGUI valueTxt;
    public GameObject optimizeButton;
}

[Serializable]
public class CropbedUI
{
    public CropAttributeType attributeType;
    public TextMeshProUGUI valueTxt;
    public TextMeshProUGUI satisfiedText;
}

public class UIManager : MonoBehaviour
{
    public static UIManager Instance;

    [Header("References")]
    [SerializeField] private CanvasGroup controlStationUI;
    [SerializeField] private CanvasGroup cropbedUI;

    [Space]
    [Header("Control Station UI")]
    public ControlStationUI[] moduleStatsUI;

    [Space]
    [Header("Crop Bed UI")]
    public CropbedUI[] cropbedStatsUI;

    [SerializeField] private TextMeshProUGUI alertMsg;
    [SerializeField] private float alertDuration = 1.6f;

    public bool IsUIOpened { get; private set; } = false;
    public ConfigurationData configurationData;

    private GreenhouseManager currentGreenHouse;
    private Cropbed currentCropbed;
    private CropbedData currentCropData;
    private StarterAssetsInputs inputs;
    private TMP_Text cropTitleText;
    private bool controlStationOpen, cropbedOpen;
    private int openedFrame = -1;

    /// <summary>Raised when the crop bed panel opens (bed) or closes (null). Used by the HUD info panel.</summary>
    public event Action<Cropbed> OnCropbedPanelChanged;
    /// <summary>Raised when the control station panel opens (greenhouse) or closes (null). Used for partner slots.</summary>
    public event Action<GreenhouseManager> OnControlStationPanelChanged;

    private void Awake()
    {
        Instance = this;
        GreenHouseHelper.Initialize(configurationData);
        // Find the title before any localization changes its text.
        if (cropbedUI != null)
            foreach (var t in cropbedUI.GetComponentsInChildren<TMP_Text>(true))
                if (t.text.Trim() == "Crop Stats") { cropTitleText = t; break; }
        // Texts this script rewrites itself must not be reset by the scene-wide translation pass.
        Loc.ExcludeFromScene(alertMsg);
        Loc.ExcludeFromScene(cropTitleText);
        if (moduleStatsUI != null) foreach (var m in moduleStatsUI) Loc.ExcludeFromScene(m.valueTxt);
        if (cropbedStatsUI != null) foreach (var c in cropbedStatsUI) { Loc.ExcludeFromScene(c.valueTxt); Loc.ExcludeFromScene(c.satisfiedText); }
    }

    private void Start()
    {
        inputs = FindAnyObjectByType<StarterAssetsInputs>();
        Loc.OnLanguageChanged += RefreshOpenPanels;
        Loc.LocalizeScene();
    }

    private void OnDestroy()
    {
        Loc.OnLanguageChanged -= RefreshOpenPanels;
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        TickAlerts();
        if (!IsUIOpened || Time.frameCount == openedFrame || GameMenu.IsOpen) return;
        if (MenuNav.BackOrTab())   // Esc / Tab / B (Circle)
        {
            if (cropbedOpen) HideCropbedUI();
            if (controlStationOpen) HideControlStationUI();
        }
    }

    private int externalCount;
    private bool externalOpen => externalCount > 0;

    /// <summary>Frame on which a panel last closed; interaction ignores that frame so the closing key doesn't reopen it.</summary>
    public static int PanelClosedFrame { get; private set; } = -1;

    /// <summary>For panels built in code (shop, pause, intro): unlocks the cursor while any of them is open. Calls must be paired.</summary>
    public void SetExternalPanel(bool open)
    {
        externalCount = Mathf.Max(0, externalCount + (open ? 1 : -1));
        if (!open) PanelClosedFrame = Time.frameCount;
        if (!controlStationOpen && !cropbedOpen) SetGameplayInput(!externalOpen);
    }

    private void SetGameplayInput(bool enabled)
    {
        IsUIOpened = !enabled;
        if (inputs != null)
        {
            inputs.cursorInputForLook = enabled;
            inputs.SetCursorState(enabled);
            if (!enabled) inputs.LookInput(Vector2.zero);
        }
        else
        {
            Cursor.lockState = enabled ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !enabled;
        }
    }

    private static void FadeIn(CanvasGroup g)
    {
        if (g == null) return;
        g.DOKill();
        g.gameObject.SetActive(true);
        g.DOFade(1.0f, 0.3f);
    }

    private static void FadeOut(CanvasGroup g)
    {
        if (g == null) return;
        g.DOKill();
        // Kill + check prevents a quick close/reopen from hiding the panel that was just reopened.
        g.DOFade(0.0f, 0.3f).OnComplete(() => g.gameObject.SetActive(false));
    }

    // ---------------- Control station ----------------

    public void ShowControlStationUI(GreenhouseManager greenhouseManager)
    {
        if (greenhouseManager == null) return;
        if (cropbedOpen) HideCropbedUI();
        currentGreenHouse = greenhouseManager;
        controlStationOpen = true;
        openedFrame = Time.frameCount;
        FadeIn(controlStationUI);
        UpdateControlStationUI();
        SetGameplayInput(false);
        OnControlStationPanelChanged?.Invoke(greenhouseManager);
    }

    private void UpdateControlStationUI()
    {
        if (currentGreenHouse == null) return;
        foreach (var moduleUI in moduleStatsUI)
        {
            if (moduleUI.valueTxt != null)
                moduleUI.valueTxt.text = currentGreenHouse.GetModuleValue(moduleUI.moduleType).ToString("F1");
            if (moduleUI.optimizeButton != null)
                moduleUI.optimizeButton.SetActive(!currentGreenHouse.IsModuleOptimized(moduleUI.moduleType));
        }
    }

    public void HideControlStationUI()
    {
        PanelClosedFrame = Time.frameCount;
        currentGreenHouse = null;
        controlStationOpen = false;
        if (!cropbedOpen && !externalOpen) SetGameplayInput(true);
        FadeOut(controlStationUI);
        OnControlStationPanelChanged?.Invoke(null);
    }

    public void OptimizeButtonCallback(string module)
    {
        if (currentGreenHouse == null) return;
        if (!Enum.TryParse(module, out ModuleType moduleType))
        {
            Debug.LogWarning("[UIManager] Unknown module name on Optimize button: " + module);
            return;
        }
        if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX();
        currentGreenHouse.OptimizeModule(moduleType);
        NetSession.OnOptimized(currentGreenHouse, moduleType);   // co-op: same module on the other players' farms
        UpdateControlStationUI();
    }

    // ---------------- Crop bed ----------------

    public void ShowCropbedUI(Cropbed bed)
    {
        currentCropbed = bed;
        ShowCropbedUI(bed != null ? bed.data : null);
    }

    public void ShowCropbedUI(CropbedData data)
    {
        if (data == null) return;
        if (controlStationOpen) HideControlStationUI();
        currentCropData = data;
        cropbedOpen = true;
        openedFrame = Time.frameCount;
        FadeIn(cropbedUI);
        UpdateCropbedUI();
        SetGameplayInput(false);
        OnCropbedPanelChanged?.Invoke(currentCropbed);
    }

    private void UpdateCropbedUI()
    {
        if (currentCropData == null) return;
        foreach (var row in cropbedStatsUI)
        {
            float value = GreenHouseHelper.Get(currentCropData, row.attributeType);
            bool ok = GreenHouseHelper.IsValueSatisfied(value, row.attributeType);
            if (row.valueTxt != null) row.valueTxt.text = value.ToString("F1");
            if (row.satisfiedText != null)
            {
                Loc.Set(row.satisfiedText, ok ? "Satisfied" : "Not Satisfied");
                row.satisfiedText.color = ok ? Color.green : Color.red;
            }
        }
        if (cropTitleText != null)
        {
            if (currentCropbed != null && currentCropbed.Crop != null)
                Loc.SetDisplay(cropTitleText, Loc.Raw("Crop Stats") + " - " + Loc.CropName(currentCropbed.Crop));
            else
                Loc.Set(cropTitleText, "Crop Stats");
        }
    }

    public void HideCropbedUI()
    {
        PanelClosedFrame = Time.frameCount;
        cropbedOpen = false;
        currentCropbed = null;
        currentCropData = null;
        if (!controlStationOpen && !externalOpen) SetGameplayInput(true);
        FadeOut(cropbedUI);
        OnCropbedPanelChanged?.Invoke(null);
    }

    private void RefreshOpenPanels()
    {
        if (controlStationOpen) UpdateControlStationUI();
        if (cropbedOpen) { UpdateCropbedUI(); OnCropbedPanelChanged?.Invoke(currentCropbed); }
    }

    // ---------------- Alerts ----------------

    /// <summary>
    /// Show a short message. Text should already be localized (Loc.T). Up to three messages stay on screen together
    /// (ToastQueue): "Mission complete", "+150" and "Harvested 72 kg" in the same second no longer overwrite each other.
    /// </summary>
    public void ShowAlertMessage(string msg)
    {
        if (alertMsg == null) { Debug.Log(msg); return; }
        toasts.Add(msg, Time.unscaledTime, 0.2f + alertDuration * GameSettings.NotificationScale);   // Settings > Accessibility
        alertMsg.DOKill();
        alertMsg.gameObject.SetActive(true);
        alertFading = false;
        Loc.ApplyFont(alertMsg);
        alertMsg.text = UiKit.Toast(toasts.Text());   // dark plate behind the lines (design system), fades with the text
        alertMsg.alpha = Mathf.Min(alertMsg.alpha, 1f);
        alertMsg.DOFade(1.0f, 0.2f).SetUpdate(true);
    }

    private readonly ToastQueue toasts = new ToastQueue();
    private bool alertFading;
    /// <summary>Messages on screen now (tests).</summary>
    public int AlertCount => toasts.Count;
    /// <summary>The alert lines as shown, oldest first (tests).</summary>
    public string AlertText => toasts.Text();

    // unscaled time: alerts raised in a paused menu show and leave as well
    private void TickAlerts()
    {
        if (alertMsg == null || toasts.Count == 0 || !toasts.Tick(Time.unscaledTime)) return;
        if (toasts.Count > 0) { alertMsg.text = UiKit.Toast(toasts.Text()); return; }
        alertFading = true;
        alertMsg.DOFade(0.0f, 0.3f).SetUpdate(true).OnComplete(() => { if (alertFading && toasts.Count == 0) alertMsg.gameObject.SetActive(false); });
    }
}
