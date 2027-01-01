using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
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
    /// <summary>How long one message stays (times Settings > Accessibility > Message duration).</summary>
    public const float MessageSeconds = 3f;

    public bool IsUIOpened { get; private set; } = false;
    public ConfigurationData configurationData;

    private GreenhouseManager currentGreenHouse;
    private Cropbed currentCropbed;
    private CropbedData currentCropData;
    private StarterAssetsInputs inputs;
    private TMP_Text cropTitleText;
    private bool controlStationOpen, cropbedOpen, waterOpen;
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
        // the scene's old sheets stay off: GreenhousePanel, the HUD's crop card and ToastView took their place
        if (controlStationUI != null) controlStationUI.gameObject.SetActive(false);
        if (cropbedUI != null) cropbedUI.gameObject.SetActive(false);
        if (alertMsg != null) alertMsg.gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        Loc.OnLanguageChanged -= RefreshOpenPanels;
        if (Instance == this) Instance = null;
    }

    private void LateUpdate() => TopStack.Layout();

    private void Update()
    {
        TickAlerts();
        if (controlStationOpen && station != null) station.Tick();
        if (waterOpen && waterPanel != null) waterPanel.Tick();
        if (!IsUIOpened || Time.frameCount == openedFrame || GameMenu.IsOpen) return;
        if (MenuNav.BackOrTab())   // Esc / Tab / B (Circle)
        {
            if (cropbedOpen) HideCropbedUI();
            if (controlStationOpen) HideControlStationUI();
            if (waterOpen) HideWaterUI();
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
        if (!controlStationOpen && !cropbedOpen && !waterOpen) SetGameplayInput(!externalOpen);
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

    private GreenhousePanel station;
    /// <summary>The greenhouse control panel (tests, robot).</summary>
    public GreenhousePanel Station => station;

    // ---------------- Greenhouse water ----------------

    private WaterPanel waterPanel;
    /// <summary>The greenhouse water page (tests, robot).</summary>
    public WaterPanel WaterPage => waterPanel;

    public void ShowWaterUI(GreenhouseWater water)
    {
        if (water == null) return;
        if (cropbedOpen) HideCropbedUI(); if (controlStationOpen) HideControlStationUI();
        waterOpen = true; openedFrame = Time.frameCount;
        if (waterPanel == null) waterPanel = new WaterPanel(transform);
        waterPanel.Open(water); SetGameplayInput(false);
    }

    public void HideWaterUI()
    {
        PanelClosedFrame = Time.frameCount; waterOpen = false; if (waterPanel != null) waterPanel.Close();
        if (!cropbedOpen && !controlStationOpen && !externalOpen) SetGameplayInput(true);
    }

    // ---------------- Control station ----------------

    public void ShowControlStationUI(GreenhouseManager greenhouseManager)
    {
        if (greenhouseManager == null) return;
        if (cropbedOpen) HideCropbedUI(); if (waterOpen) HideWaterUI();
        currentGreenHouse = greenhouseManager;
        controlStationOpen = true;
        openedFrame = Time.frameCount;
        if (station == null) station = new GreenhousePanel(transform);
        station.Open(greenhouseManager);
        UpdateControlStationUI();
        SetGameplayInput(false);
        OnControlStationPanelChanged?.Invoke(greenhouseManager);
    }

    private void UpdateControlStationUI()
    {
        if (currentGreenHouse == null) return;
        if (station != null) station.Refresh();
        if (moduleStatsUI == null) return;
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
        if (station != null) station.Close();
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
        if (controlStationOpen) HideControlStationUI(); if (waterOpen) HideWaterUI();
        currentCropData = data;
        cropbedOpen = true;
        openedFrame = Time.frameCount;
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
        OnCropbedPanelChanged?.Invoke(null);
    }

    private void RefreshOpenPanels()
    {
        if (controlStationOpen) UpdateControlStationUI();
        if (waterOpen && waterPanel != null) waterPanel.Refresh();
        if (cropbedOpen) { UpdateCropbedUI(); OnCropbedPanelChanged?.Invoke(currentCropbed); }
    }

    // ---------------- Alerts ----------------

    /// <summary>Show a short message (already localized): one at a time, at most eight words, three seconds; the others wait.</summary>
    public void ShowAlertMessage(string msg)
    {
        if (string.IsNullOrEmpty(msg)) return;
        string was = toasts.Current;
        toasts.Add(msg, Time.unscaledTime, MessageSeconds * GameSettings.NotificationScale);   // Settings > Accessibility
        LastMessage = msg;
        if (toastView == null) toastView = new ToastView(transform);
        if (!MessagesWait && (toasts.Current != was || toastView.Shown == "")) toastView.Show(toasts.Current);
    }

    /// <summary>The day card or a celebration is up: messages come after it, one thing at a time.</summary>
    private bool MessagesWait => !IsUIOpened && ((DaySummary.Instance != null && DaySummary.Instance.IsOpen) || CelebrationCard.Showing);

    /// <summary>The newest message in full (the details card).</summary>
    public string LastMessage { get; private set; } = "";
    /// <summary>The words of the message on the screen now, "" when there is none.</summary>
    public string MessageShown => toastView != null ? toastView.Shown : "";

    private readonly ToastQueue toasts = new ToastQueue();
    private ToastView toastView;
    /// <summary>Messages on the screen and waiting (tests).</summary>
    public int AlertCount => toasts.Count;
    /// <summary>The message on the screen first, then those waiting (tests).</summary>
    public string AlertText => toasts.Text();

    // unscaled time: alerts raised in a paused menu show and leave as well
    private void TickAlerts()
    {
        if (toastView == null || toasts.Count == 0) return;
        if (MessagesWait) { if (toastView.Shown != "") toastView.Hide(); toasts.Restart(Time.unscaledTime); return; }
        if (toastView.Shown == "") toastView.Show(toasts.Current);
        if (!toasts.Tick(Time.unscaledTime)) return;
        if (toasts.Count > 0) toastView.Show(toasts.Current); else toastView.Hide();
    }
}
