using UnityEngine;
using UnityEngine.InputSystem;

public class InteractionController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Camera playerCamera;

    [Header("Settings")]
    [SerializeField] private float interactDistance = 3f;
    [SerializeField] private LayerMask interactableMask;
    [SerializeField] private InteractionPromptUI promptUI;

    private IInteractable currentInteractable;
    private Collider currentCollider;
    public const float PromptInterval = 0.1f;
    private float nextPrompt;
    private string shownPrompt;

    /// <summary>True while something interactable is under the crosshair (A / Cross then interacts instead of jumping).</summary>
    public static bool HasTarget { get; private set; }
    /// <summary>Prompt of the interactable under the crosshair ("[E] Drive tractor"), null when none; the HUD shows it centre-bottom.</summary>
    public static string CurrentPrompt { get; private set; }

    private void Awake()
    {
        if (playerCamera == null) playerCamera = Camera.main;
    }

    private void Update()
    {
        // Don't look for or trigger interactions while a panel is open (E used to re-trigger behind the UI).
        if ((UIManager.Instance != null && UIManager.Instance.IsUIOpened) || UIManager.PanelClosedFrame == Time.frameCount || Time.timeScale == 0f || IrrigationPlanner.IsOpen || BuildMode.IsOpen)
        {
            ClearCurrent();
            HasTarget = false;
            return;
        }
        DetectInteractable();
        HasTarget = currentInteractable != null;
        DetectInteractInput();
    }

    private void DetectInteractable()
    {
        if (playerCamera == null) return;
        Ray ray = playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f));

        if (Physics.Raycast(ray, out RaycastHit hit, interactDistance, interactableMask))
        {
            // Look on parents too, so colliders on child meshes still work.
            IInteractable interactable = hit.collider.GetComponentInParent<IInteractable>();
            if (interactable != null && !interactable.CanInteract) interactable = null;
            if (interactable is Cropbed bed && Walled(ray.origin, hit.point, bed)) interactable = null;   // a bed is worked from inside its house

            if (interactable != currentInteractable)
            {
                ClearCurrent();
                currentInteractable = interactable;
                currentCollider = hit.collider;
                if (currentInteractable != null)
                {
                    currentInteractable.SetHighlighted(true);
                    shownPrompt = currentInteractable.InteractionPrompt;
                    CurrentPrompt = shownPrompt;
                }
            }
            else if (currentInteractable != null && (shownPrompt == null || Time.unscaledTime >= nextPrompt))
            {
                // Prompt can change while looking (growth %, harvest ready, language switch).
                // Ten times a second is enough: a field prompt sums up every cell and builds strings.
                nextPrompt = Time.unscaledTime + PromptInterval;
                string prompt = currentInteractable.InteractionPrompt;
                if (prompt != shownPrompt)
                {
                    shownPrompt = prompt;
                    CurrentPrompt = prompt;
                }
            }
        }
        else
        {
            ClearCurrent();
        }
    }

    private static readonly RaycastHit[] between = new RaycastHit[8];
    private Cropbed wallBed; private bool wallResult; private float wallNext;
    // asked every frame while a bed is in view: looked up ten times a second
    private bool Walled(Vector3 eye, Vector3 point, Cropbed bed)
    {
        if (bed != wallBed || Time.unscaledTime >= wallNext) { wallBed = bed; wallNext = Time.unscaledTime + 0.1f; wallResult = WallBetween(eye, point, bed); }
        return wallResult;
    }

    /// <summary>A greenhouse wall (any solid thing that is not the bed itself or the player) stands between the eye and the bed.</summary>
    public static bool WallBetween(Vector3 eye, Vector3 point, Cropbed bed)
    {
        if (OutsideHouse(eye, bed)) return true;
        Vector3 d = point - eye; float len = d.magnitude - 0.05f;
        if (len <= 0.05f) return false;
        int n = Physics.RaycastNonAlloc(eye, d / d.magnitude, between, len, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var c = between[i].collider;
            if (c == null || c is CharacterController || c.GetComponentInParent<IInteractable>() != null || (CozyFx.Player != null && c.transform.IsChildOf(CozyFx.Player.root))) continue;
            return true;
        }
        return false;
    }

    /// <summary>The panes have no collider everywhere: outside is also where you stand beyond the outer rows of the house's own beds.</summary>
    public static bool OutsideHouse(Vector3 eye, Cropbed bed)
    {
        var gm = GameManager.Instance; if (gm == null) return false;
        foreach (var g in gm.Greenhouses)
        {
            bool his = false; if (g != null) foreach (var b in g.Cropbeds) if (b == bed) { his = true; break; }
            if (!his) continue;
            var t = g.transform; Vector3 lo = Vector3.one * 1e6f, hi = Vector3.one * -1e6f;
            foreach (var b in g.Cropbeds)
            {
                if (b == null) continue;
                var col = b.GetComponentInChildren<Collider>();
                var bo = col != null ? col.bounds : new Bounds(b.transform.position, Vector3.one);
                for (int i = 0; i < 4; i++) { Vector3 l = t.InverseTransformPoint(new Vector3(i % 2 == 0 ? bo.min.x : bo.max.x, bo.center.y, i < 2 ? bo.min.z : bo.max.z)); lo = Vector3.Min(lo, l); hi = Vector3.Max(hi, l); }
            }
            Vector3 e = t.InverseTransformPoint(eye); Vector3 sc = t.lossyScale; float across = 0.35f, along = 4f;   // little room behind the outer beds, a walkway at the ends
            bool longX = (hi.x - lo.x) * Mathf.Abs(sc.x) > (hi.z - lo.z) * Mathf.Abs(sc.z);
            float mx = (longX ? along : across) / Mathf.Max(0.01f, Mathf.Abs(sc.x)), mz = (longX ? across : along) / Mathf.Max(0.01f, Mathf.Abs(sc.z));
            return e.x < lo.x - mx || e.x > hi.x + mx || e.z < lo.z - mz || e.z > hi.z + mz;
        }
        return false;
    }

    private void DetectInteractInput()
    {
        if (currentInteractable == null) return;
        // E on keyboard (rebindable) or A / Cross on a gamepad.
        if (GameInput.Pressed(GameAction.Interact))
        {
            var target = currentInteractable;
            if (!NetSession.HandleInteract(target)) target.Interact();   // co-op client: sent to the host instead
            if (!target.CanInteract) ClearCurrent();
            else shownPrompt = null; // force prompt refresh
        }
        // Q on keyboard (rebindable) or Y / Triangle: second action on a field (FarmCore: its Fields page). The tractor uses it while driving.
        else if (Vehicle.Current == null && GameInput.Pressed(GameAction.Implement) && currentInteractable is FarmFieldObject plot)
        {
            if (plot.SecondaryInteract()) shownPrompt = null;
        }
    }

    private void OnDisable() { HasTarget = false; CurrentPrompt = null; }

    private void ClearCurrent()
    {
        if (currentInteractable != null)
        {
            currentInteractable.SetHighlighted(false);
            currentInteractable = null;
            currentCollider = null;
            shownPrompt = null;
        }
        CurrentPrompt = null;
        if (promptUI != null) promptUI.Hide();
    }
}
