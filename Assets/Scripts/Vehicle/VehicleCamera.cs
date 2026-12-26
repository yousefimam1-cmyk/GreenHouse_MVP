using UnityEngine;
using UnityEngine.InputSystem;

public enum DriveView { Chase, Far, Cab, Orbit }

/// <summary>
/// The driver's camera. Views (C): close chase, far chase, cab, free orbit. The mouse or right stick looks around in all of
/// them; the chase views swing back behind the vehicle by themselves after a moment, the orbit view stays where you put it.
/// No snaps: it hangs on the drawn (interpolated) pose of the vehicle, follows the heading through a spring, only the height
/// is softened, getting in glides from the player's eyes, and the boom shortens early and softly when something comes near its
/// path (a wall itself still stops it at once, so it is never inside one). The field of view opens a little with speed
/// (not with Reduce motion).
/// </summary>
[DefaultExecutionOrder(110)]   // after VehicleVisuals moved the body this frame
public class VehicleCamera : MonoBehaviour
{
    public const string ViewKey = "mazraa.settings.driveView";
    public const float BlendSeconds = 0.55f, BaseFov = 60f, FastFov = 75f, CabFov = 68f, FastSpeed = 27f, RecentreAfter = 1.6f;
    public const float HardRadius = 0.24f, SoftRadius = 0.75f, MinBoom = 1.4f;

    private Vehicle v;
    private Camera cam;
    public DriveView View { get; private set; }
    /// <summary>Look angles relative to the heading (chase, cab) or to the world (orbit).</summary>
    public float LookYaw { get; private set; }
    public float LookPitch { get; private set; }
    public float Boom { get; private set; } = -1f;
    private SpringValue heading, fov, reach;
    private bool wasBack;
    private float pivotY, idle, blend = 1f, orbitYaw;
    private bool first = true;
    private Vector3 fromPos; private Quaternion fromRot; private float fromFov;

    public static string Name(DriveView d) => d == DriveView.Far ? "Camera: far" : d == DriveView.Cab ? "Camera: cab" : d == DriveView.Orbit ? "Camera: free" : "Camera: close";

    /// <summary>Start following a vehicle; glides over from the pose of the camera that was on (cuts when that is far away).</summary>
    public void Begin(Vehicle vehicle, Vector3 pos, Quaternion rot, float lens)
    {
        v = vehicle; if (cam == null) cam = GetComponent<Camera>();
        View = (DriveView)Mathf.Clamp(PlayerPrefs.GetInt(ViewKey, 0), 0, 3);
        LookYaw = 0f; LookPitch = 0f; orbitYaw = v.Yaw;
        first = true; Boom = -1f;
        fromPos = pos; fromRot = rot; fromFov = lens;
        blend = GameSettings.ReduceMotion || (pos - v.transform.position).sqrMagnitude > 144f ? 1f : 0f;
        Step(0f, Vector2.zero);
    }

    /// <summary>The vehicle was moved to another place: do not fly there.</summary>
    public void Cut() { first = true; blend = 1f; Boom = -1f; }

    public void Next() => SetView((DriveView)(((int)View + 1) % 4));

    public void SetView(DriveView d)
    {
        if (cam != null && !GameSettings.ReduceMotion) { fromPos = transform.position; fromRot = transform.rotation; fromFov = cam.fieldOfView; blend = 0f; }
        View = d; LookYaw = 0f; LookPitch = 0f; Boom = -1f;
        if (v != null) orbitYaw = heading.x;
        PlayerPrefs.SetInt(ViewKey, (int)d);
    }

    private void LateUpdate()
    {
        if (v == null || !v.IsDriving) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        Vector2 look = Vector2.zero;
        bool ui = UIManager.Instance != null && UIManager.Instance.IsUIOpened;
        if (!ui)
        {
            var m = Mouse.current;
            if (m != null) look += m.delta.ReadValue() * (0.09f * GameSettings.MouseSensitivity);
            var p = Gamepad.current;
            if (p != null) { Vector2 s = GameSettings.ApplyDeadZone(p.rightStick.ReadValue()); look += s * (s.magnitude * 170f * GameSettings.StickSensitivity * dt); }
            if (GameSettings.InvertY) look.y = -look.y;
        }
        back = !ui && !NetSession.Typing && GameInput.Held(GameAction.LookBack);
        Step(dt, look);
    }

    private bool back;
    /// <summary>Hold X: turn round to the implement and tip down to it; let go and the view swings forward again.</summary>
    public bool LookingBack { get => back; set => back = value; }

    /// <summary>One frame. look = degrees to turn (x right, y up). Public so tests can run it at any frame rate.</summary>
    public void Step(float dt, Vector2 look)
    {
        if (v == null || cam == null) return;
        Transform t = v.transform;
        float speed = Mathf.Abs(v.Speed), yaw = t.eulerAngles.y;
        if (first) { heading.Set(yaw); fov.Set(BaseFov); reach.Set(0f); pivotY = t.position.y; }
        idle = look.sqrMagnitude > 1e-4f ? 0f : idle + dt;
        Look(look, dt, speed);

        Vector3 pos; Quaternion rot; float lens;
        if (View == DriveView.Cab) Cab(t, out pos, out rot, out lens);
        else Chase(t, yaw, speed, dt, out pos, out rot, out lens);

        bool seat = View == DriveView.Cab && (blend >= 1f || blend > 0.5f);
        HideDriver(seat);
        Inside(seat);
        if (blend < 1f)
        {
            blend = Mathf.Min(1f, blend + dt / BlendSeconds);
            float k = blend * blend * (3f - 2f * blend);
            pos = Vector3.Lerp(fromPos, pos, k); rot = Quaternion.Slerp(fromRot, rot, k); lens = Mathf.Lerp(fromFov, lens, k);
        }
        cam.nearClipPlane = View == DriveView.Cab ? 0.06f : 0.2f;
        cam.fieldOfView = lens;
        transform.SetPositionAndRotation(pos, rot);
        first = false;
    }

    private void Look(Vector2 look, float dt, float speed)
    {
        if (View == DriveView.Orbit)
        {
            orbitYaw = Mathf.Repeat(orbitYaw + look.x, 360f);
            LookPitch = Mathf.Clamp(LookPitch - look.y, -14f, 62f);
            return;
        }
        if (back)
        {
            float k = 1f - Mathf.Exp(-9f * dt), to = View == DriveView.Cab ? 128f : 179f;
            LookYaw = Mathf.Lerp(LookYaw, LookYaw < -1f ? -to : to, k); LookPitch = Mathf.Lerp(LookPitch, View == DriveView.Cab ? 16f : 20f, k);
            wasBack = true; idle = 0f;
            return;
        }
        if (wasBack)
        {
            LookYaw *= Mathf.Exp(-9f * dt); LookPitch *= Mathf.Exp(-9f * dt);
            if (Mathf.Abs(LookYaw) < 1f || look.sqrMagnitude > 0.5f) wasBack = false;
            return;
        }
        float side = View == DriveView.Cab ? 130f : 180f;
        LookYaw = View == DriveView.Cab ? Mathf.Clamp(LookYaw + look.x, -side, side) : Mathf.Repeat(LookYaw + look.x + 180f, 360f) - 180f;
        LookPitch = Mathf.Clamp(LookPitch - look.y, View == DriveView.Cab ? -40f : -14f, View == DriveView.Cab ? 45f : 55f);
        if (idle < RecentreAfter || speed < 1.5f) return;
        float ease = Mathf.Exp(-3f * Mathf.Clamp01((idle - RecentreAfter) * 1.5f) * dt);   // starts gently
        LookYaw *= ease; LookPitch *= ease;
    }

    private void Chase(Transform t, float yaw, float speed, float dt, out Vector3 pos, out Quaternion rot, out float lens)
    {
        bool calm = GameSettings.ReduceMotion;
        heading.StepAngle(yaw, 7f, 1f, dt);
        float fast = Mathf.Clamp01(speed / FastSpeed);
        lens = calm ? BaseFov : fov.Step(Mathf.Lerp(BaseFov, FastFov, fast * fast * (3f - 2f * fast)), 3f, 1f, dt);
        float far = View == DriveView.Far ? 1.6f : 1f;
        reach.Step(calm ? 0f : fast * 1.1f, 2.5f, 1f, dt);

        float y = t.position.y;
        pivotY = first ? y : Mathf.Clamp(Mathf.Lerp(pivotY, y, 1f - Mathf.Exp(-13f * dt)), y - 0.45f, y + 0.45f);
        float tall = v.BodyCenter.y + v.BodyHalfExtents.y;
        Vector3 pivot = new Vector3(t.position.x, pivotY + tall + 0.25f, t.position.z);
        float around = View == DriveView.Orbit ? orbitYaw : heading.x + LookYaw;
        rot = Quaternion.Euler(Mathf.Clamp((View == DriveView.Far ? 15f : 11f) + LookPitch, -6f, 72f), around, 0f);
        Vector3 back = rot * Vector3.back;
        float want = v.camDistance * far + reach.x + v.TrailerLength * 0.8f;

        float hard = Clearance(pivot, back, want, HardRadius, true), soft = Clearance(pivot, back, want, SoftRadius, false);
        float goal = Mathf.Max(MinBoom, Mathf.Min(hard, Mathf.Max(soft, hard * 0.55f)));
        if (Boom < 0f || first) Boom = goal;
        else Boom = Mathf.Lerp(Boom, goal, 1f - Mathf.Exp(-(goal < Boom ? 9f : 2.6f) * dt));
        Boom = Mathf.Min(Boom, Mathf.Max(0.6f, hard));                          // never behind the wall, whatever the easing says
        pos = pivot + back * Boom;
        if (GroundSnap.TryTerrainY(pos, out float ground) && pos.y < ground + 0.35f) pos.y = ground + 0.35f;
    }

    private CabView cab; private Vehicle cabOf;
    /// <summary>Dials and mirrors, only while somebody looks from the seat.</summary>
    public CabView CabNow => cab != null && cab.gameObject.activeSelf ? cab : null;
    private void Inside(bool on)
    {
        if (cabOf != v) { if (cab != null) Destroy(cab.gameObject); cab = null; cabOf = null; }
        if (on && cabOf == null) { cabOf = v; cab = CabView.For(v); }
        if (cab != null && cab.gameObject.activeSelf != on) cab.gameObject.SetActive(on);
    }
    private void OnDisable() { if (cab != null) cab.gameObject.SetActive(false); }

    private Vehicle seated; private Renderer[] driver; private bool hidden;
    /// <summary>In the cab view the eye is inside the driver's head: he keeps his shadow and is not drawn.</summary>
    private void HideDriver(bool hide)
    {
        if (seated != v) { Shown(driver, true); seated = v; driver = null; hidden = false; }
        if (hide == hidden) return;
        if (driver == null)
        {
            var l = new System.Collections.Generic.List<Renderer>();
            foreach (var a in v.GetComponentsInChildren<Actor>(true)) if (a.mode == ActorMode.Driver) l.AddRange(a.GetComponentsInChildren<Renderer>(true));
            if (l.Count == 0) return;   // not seated yet
            driver = l.ToArray();
        }
        hidden = hide; Shown(driver, !hide);
    }
    private static void Shown(Renderer[] list, bool on)
    {
        if (list == null) return;
        foreach (var r in list) if (r != null) r.shadowCastingMode = on ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
    }
    public bool DriverHidden => hidden;

    private void Cab(Transform t, out Vector3 pos, out Quaternion rot, out float lens)
    {
        var a = v.Look != null ? v.Look.Anchor("cabcam") : null;
        Vector3 e = v.BodyHalfExtents, c = v.BodyCenter;
        // no eye point in the model: just behind the windscreen, clear of a stand-in's solid cab
        pos = a != null ? a.position : t.TransformPoint(new Vector3(0f, c.y + e.y + 0.12f, c.z + e.z * 0.35f));
        Quaternion body = a != null && a.parent != null ? Quaternion.Slerp(t.rotation, a.rotation, 0.5f) : t.rotation;   // half of the sway: alive, not sickening
        rot = body * Quaternion.Euler(LookPitch + 3f, LookYaw, 0f);
        lens = CabFov;
        heading.Set(t.eulerAngles.y); pivotY = t.position.y;
    }

    // ---------------------------------------------------------------- walls
    private static readonly RaycastHit[] hits = new RaycastHit[16];
    private const int Mask = ~((1 << 8) | (1 << 7) | (1 << 6));

    /// <summary>How far the camera can go back from the pivot. Posts, trunks and low fences do not count (they would make it pump).</summary>
    private static float Clearance(Vector3 pivot, Vector3 dir, float len, float radius, bool terrain)
    {
        int n = Physics.SphereCastNonAlloc(pivot, radius, dir, hits, len, Mask, QueryTriggerInteraction.Ignore);
        float best = len;
        for (int i = 0; i < n; i++)
        {
            var c = hits[i].collider;
            if (c == null || hits[i].distance >= best) continue;
            if (c is TerrainCollider) { if (!terrain) continue; }
            else
            {
                Vector3 s = c.bounds.size;
                if (Mathf.Max(s.x, s.z) < 0.9f || s.y < 1.9f) continue;
                if (hits[i].distance <= 0f) continue;                            // the pivot itself is inside a big trigger-like volume (a shed): stay
            }
            best = hits[i].distance;
        }
        return best;
    }
}
