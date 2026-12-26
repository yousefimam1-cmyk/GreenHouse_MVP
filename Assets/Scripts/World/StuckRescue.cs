using StarterAssets;
using UnityEngine;

/// <summary>
/// Stuck rescue: if the player keeps pushing to move (or the driven vehicle keeps its throttle) for StuckSeconds without
/// getting anywhere, they are lifted to the nearest open spot - preferably a road (world roads, the farm road), else free
/// ground around them (no collider in a standing capsule, gentle slope). The vehicle's R reset stays as it was.
/// "Unstuck" (pause menu, F7, the hint after a few seconds of pushing): on foot, in the saddle or in a vehicle with its trailer to the nearest
/// safe open ground, else to the farm gate; free of charge, every 5 s. Whoever falls under the ground is brought back without asking.
/// Also gives the player's CharacterController enough step height / slope to walk over small bumps and road edges.
/// </summary>
[MazraaSystem(69)]
public class StuckRescue : MonoBehaviour
{
    public static StuckRescue Instance { get; private set; }
    public const float StuckSeconds = 3f, MinProgress = 0.35f, VehicleProgress = 0.6f;
    /// <summary>Character controller minimums: steps up to 35 cm (kerbs, island edges, seams), slopes up to 50 degrees.</summary>
    public const float StepOffset = 0.35f, SlopeLimit = 50f;
    /// <summary>Tests: pretend the move / throttle input is held (no input devices in the headless run).</summary>
    public static bool ForceInput;

    public int PlayerRescues { get; private set; }
    public int VehicleRescues { get; private set; }
    public Vector3 LastRescue { get; private set; }

    private StarterAssetsInputs inputs;
    private CharacterController cc;
    private Vector3 anchor; private float held;
    private Vehicle anchorVehicle;

    private void Awake() => Instance = this;
    private void OnDestroy() { if (Instance == this) Instance = null; }

    private float findTimer;
    private void Update()
    {
        if (Time.timeScale == 0f) { held = 0f; return; }
        bool busy = (UIManager.Instance != null && UIManager.Instance.IsUIOpened) || NetSession.Typing || BuildMode.IsOpen || CutsceneDirector.Busy;
        if (!busy && GameInput.Pressed(GameAction.Unstuck)) Unstuck();
        if (!busy) TickFall(Time.deltaTime);
        if (inputs == null && (findTimer -= Time.unscaledDeltaTime) <= 0f) { findTimer = 1f; inputs = FindAnyObjectByType<StarterAssetsInputs>(); if (inputs != null) cc = inputs.GetComponent<CharacterController>(); TuneController(); }
        var v = Vehicle.Current;
        if (v != null && v.IsDriving) { TickVehicle(v, Time.deltaTime); return; }
        anchorVehicle = null;
        if (inputs == null || !inputs.gameObject.activeInHierarchy) { held = 0f; return; }
        bool ui = UIManager.Instance != null && UIManager.Instance.IsUIOpened;
        Vector2 mv = ForceInput ? new Vector2(0f, 1f) : inputs.move;
        bool pushing = !ui && mv.x * mv.x + mv.y * mv.y > 0.25f;
        if (AnimalRide.Riding && !ForceInput) pushing &= Mathf.Abs(mv.y) > 0.4f;   // turning on the spot goes nowhere either
        Watch(inputs.transform, pushing, MinProgress, Time.deltaTime);
        if (pushing && (AnimalRide.Riding ? Time.time - AnimalRide.BlockedAt < 0.5f : AgainstWall(inputs.transform, mv))) pushing = false;   // walking into a wall is not stuck: turn round
        Tick(inputs.transform, pushing, MinProgress, Time.deltaTime, false);
    }

    private void TuneController()
    {
        if (cc == null) return;
        if (cc.stepOffset < StepOffset) cc.stepOffset = Mathf.Min(StepOffset, cc.height * 0.5f);
        if (cc.slopeLimit < SlopeLimit) cc.slopeLimit = SlopeLimit;
    }

    private void TickVehicle(Vehicle v, float dt)
    {
        if (anchorVehicle != v) { anchorVehicle = v; held = 0f; anchor = v.transform.position; }
        // pressed against a fence or a wall: that is not stuck (reverse out), only being wedged on the ground is
        bool gas = ForceInput || Mathf.Abs(v.ThrottleInput) > 0.3f; Watch(v.transform, gas, VehicleProgress, dt);
        bool pushing = gas && Time.time - v.LastObstacleTime > 0.5f;
        Tick(v.transform, pushing, VehicleProgress, dt, true);
    }

    private void Tick(Transform t, bool pushing, float progress, float dt, bool vehicle)
    {
        Vector3 moved = t.position - anchor; moved.y = 0f;
        if (!pushing || moved.magnitude > progress) { held = 0f; anchor = t.position; return; }
        held += dt;
        if (held < StuckSeconds) return;
        held = 0f;
        Rescue(t, vehicle);
        anchor = t.position;
    }

    /// <summary>A solid wall right ahead in the walking direction with free room behind (the player can just turn round).</summary>
    public static bool AgainstWall(Transform t, Vector2 move)
    {
        float yaw = t.eulerAngles.y + Mathf.Atan2(move.x, move.y) * Mathf.Rad2Deg;
        Vector3 dir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward, p = t.position;
        return Solid(p + dir * 0.6f, 0.3f) && !Solid(p - dir * 0.6f, 0.3f);
    }

    private static bool Solid(Vector3 q, float r)
    {
        const int mask = ~((1 << 8) | (1 << 7) | (1 << 6));
        return Physics.CheckCapsule(q + Vector3.up * (0.4f + r), q + Vector3.up * (1.6f - r), r, mask, QueryTriggerInteraction.Ignore);
    }

    /// <summary>Move the player / the vehicle to the nearest open spot now. Returns where (or the old position).</summary>
    public Vector3 Rescue(Transform t, bool vehicle)
    {
        Vector3 from = t.position;
        Vector3 spot; float yaw = t.eulerAngles.y;
        if (!(vehicle ? FindSpot(from, 2.2f, true, out spot, ref yaw) : Safe(t, out spot, ref yaw) || FindSpot(from, 0.6f, false, out spot, ref yaw))) return from;
        if (vehicle)
        {
            var v = t.GetComponent<Vehicle>();
            if (v != null) v.RescueTo(spot, yaw);
            VehicleRescues++;
            Say(Loc.T("Vehicle stuck - moved back onto the road"));
        }
        else
        {
            PutPlayer(t, spot);
            PlayerRescues++;
            Say(Loc.T("You were stuck - moved to open ground"));
        }
        LastRescue = spot;
        return spot;
    }

    /// <summary>Nearest open spot: a road point within 40 m (vehicles: 160 m) that is clear, else a clear spot on rings around p.</summary>
    public static bool FindSpot(Vector3 p, float radius, bool vehicle, out Vector3 spot, ref float yaw)
    {
        spot = p;
        var w = OpenWorld.Instance;
        float best = float.MaxValue; bool found = false;
        if (w != null && w.Layout != null)
        {
            float reach = vehicle ? 160f : 40f;   // 160 m: from the middle of the river
            foreach (var road in w.Layout.Roads)
                for (int i = 0; i + 1 < road.path.Count; i++)
                {
                    Vector3 a = road.path[i], b = road.path[i + 1];
                    float d = WorldShape.Seg(p, a, b, out float tt);
                    if (d > reach || d < 0.8f || d >= best) continue;   // d < 0.8: that's where we are stuck
                    Vector3 q = Vector3.Lerp(a, b, tt);
                    q = Ground(q);
                    if (!Clear(q, radius)) continue;
                    best = d; spot = q; found = true;
                    Vector3 dir = b - a; dir.y = 0f;
                    if (dir.sqrMagnitude > 0.01f)
                    {
                        float ry = Quaternion.LookRotation(dir.normalized).eulerAngles.y;
                        yaw = Mathf.Abs(Mathf.DeltaAngle(ry, yaw)) <= 90f ? ry : ry + 180f;   // keep roughly the same heading
                    }
                }
        }
        if (found) return true;
        for (float r = 1.5f; r <= 14f; r += 1.5f)
            for (int k = 0; k < 12; k++)
            {
                Vector3 q = p + Quaternion.Euler(0f, k * 30f, 0f) * Vector3.forward * r;
                q = Ground(q);
                if (!Clear(q, radius)) continue;
                spot = q;
                return true;
            }
        return false;
    }

    private static Vector3 Ground(Vector3 q)
    {
        var w = OpenWorld.Instance;
        q.y = w != null && w.IsBuilt ? w.TerrainY(q) : Build.GroundY(q);
        return q;
    }

    /// <summary>Room to stand / park at q: no solid collider in a capsule from 0.3 m to 1.9 m above the ground, gentle slope.</summary>
    public static bool Clear(Vector3 q, float radius)
    {
        const int mask = ~((1 << 8) | (1 << 7) | (1 << 6));   // ignore the player and the interactables' layers
        if (Physics.CheckCapsule(q + Vector3.up * (0.3f + radius), q + Vector3.up * Mathf.Max(0.3f + radius, 1.9f - radius), radius, mask, QueryTriggerInteraction.Ignore)) return false;
        var w = OpenWorld.Instance;
        if (w != null && w.IsBuilt)
        {
            float s = Mathf.Max(radius, 1f);
            float hx = w.TerrainY(q + Vector3.right * s) - w.TerrainY(q - Vector3.right * s), hz = w.TerrainY(q + Vector3.forward * s) - w.TerrainY(q - Vector3.forward * s);
            if (Mathf.Sqrt(hx * hx + hz * hz) / (2f * s) > 0.45f) return false;
        }
        return true;
    }

    // ---------------------------------------------------------------- unstuck: asked for by the player
    public const float HintAfter = 2.5f, HintStay = 6f, Cooldown = 5f;
    private float push, hintUntil = -1f, readyAt = -99f, under, fallTimer; private Vector3 pushFrom;
    /// <summary>Small hint for the HUD (a button on a phone) after pushing for a while without getting anywhere.</summary>
    public static string Prompt => Instance != null && Time.unscaledTime < Instance.hintUntil && Time.unscaledTime >= Instance.readyAt ? UiText.T("[F7] Stuck? Get free") : null;
    public int Unstucks { get; private set; }

    private void Watch(Transform t, bool pushing, float progress, float dt)
    {
        Vector3 moved = t.position - pushFrom; moved.y = 0f;
        if (moved.magnitude > progress * 2f) { hintUntil = -1f; push = 0f; pushFrom = t.position; return; }
        if (!pushing) { push = 0f; return; }
        push += dt; if (push >= HintAfter) hintUntil = Time.unscaledTime + HintStay;
    }

    /// <summary>Bring the player (with the vehicle or animal he is on) to the nearest safe ground. False while it cools down or when nobody plays.</summary>
    public static bool Unstuck() => Instance != null && Instance.GetFree(false);

    private bool GetFree(bool fell)
    {
        if (!fell && Time.unscaledTime < readyAt) { Say(Loc.T("Wait a few seconds")); return false; }
        var v = Vehicle.Current; var player = CozyFx.Player; Transform t = v != null ? v.transform : player;
        if (t == null || !t.gameObject.activeInHierarchy) return false;
        float yaw = t.eulerAngles.y; Vector3 spot;
        if (!Safe(t, out spot, ref yaw))
        {   // nothing near: the farm gate
            Vector3 gate = PlayerSpot.Gate(CozyFx.FarmStart); if (!Safe(t, gate, 0f, out spot, ref yaw)) spot = Build.OnGround(gate);
        }
        if (v != null) v.RescueTo(spot, yaw); else { if (cc == null) cc = player.GetComponent<CharacterController>(); PutPlayer(player, spot); }
        LastRescue = spot; Unstucks++; readyAt = Time.unscaledTime + Cooldown; hintUntil = -1f; push = held = under = 0f; anchor = pushFrom = spot;
        Say(Loc.T("You are free again")); return true;
    }

    private void PutPlayer(Transform t, Vector3 spot)
    {
        if (cc != null) cc.enabled = false;
        t.position = spot + Vector3.up * 0.05f;
        if (cc != null) cc.enabled = true;
        AnimalRide.Moved();
    }

    /// <summary>Under the terrain with nothing below the feet: falling out of the world.</summary>
    private void TickFall(float dt)
    {
        if ((fallTimer -= dt) > 0f) return; fallTimer = 0.2f;
        var w = OpenWorld.Instance; var t = Vehicle.Current != null ? Vehicle.Current.transform : CozyFx.Player;
        if (w == null || !w.IsBuilt || t == null || !t.gameObject.activeInHierarchy || !Under(w, t.position)) { under = 0f; return; }
        if ((under += 0.2f) >= 0.6f) GetFree(true);
    }
    private static bool Under(OpenWorld w, Vector3 p) => p.y < w.TerrainY(p) - 1.5f && !Physics.Raycast(p + Vector3.up * 0.5f, Vector3.down, out _, 2.5f, Built, QueryTriggerInteraction.Ignore);

    private const int Built = ~((1 << 8) | (1 << 7) | (1 << 6));   // ground and everything built: house walls and roofs stand on the props layer (2)
    private static readonly Collider[] near = new Collider[24];
    private const int Solids = ~((1 << 8) | (1 << 6));   // also the vehicles, animals and stalls on the interaction layer

    private static bool Safe(Transform t, out Vector3 spot, ref float yaw) => Safe(t, t.position, Vehicle.Current != null ? 3f : AnimalRide.Riding ? 2f : 1.5f, out spot, ref yaw);

    /// <summary>The nearest place round p with room for a person, an animal with its rider or a vehicle with its trailer: level open ground under the
    /// sky, dry, nothing solid in it, a way out, not off the map.</summary>
    private static bool Safe(Transform t, Vector3 p, float from, out Vector3 spot, ref float yaw)
    {
        var v = t.GetComponent<Vehicle>(); bool ride = v == null && AnimalRide.Riding; float r = v != null ? v.BodyHalfExtents.x + 0.3f : ride ? 0.6f : 0.45f, front = v != null ? v.BodyHalfExtents.z : ride ? 1.3f : 0f, back = v != null ? front + (v.Trailer != null ? v.TrailerLength + 1f : 0f) : front;
        spot = p;
        for (float ring = from; ring <= 120f; ring += ring < 12f ? 1.5f : ring < 40f ? 4f : 12f)
            for (int k = 0; k < (ring <= 0f ? 1 : 16); k++)
            {
                Vector3 q = p + Quaternion.Euler(0f, yaw + k * 22.5f, 0f) * Vector3.forward * ring;
                if (!Open(ref q) || !Clear(q, Mathf.Min(r, 1.2f))) continue;
                for (int a = 0; a < (front > 0f ? 4 : 1); a++)
                {
                    float y = yaw + (a == 1 ? 90f : a == 2 ? -90f : a == 3 ? 180f : 0f);
                    if (!Fits(q, y, r, front, back, t, v) || !WayOut(q, y, front, v, t)) continue;
                    spot = q; yaw = y; return true;
                }
            }
        return false;
    }

    /// <summary>Ground under the open sky at q (y is set): no roof, bridge or rock over it, no water, on the map.</summary>
    private static bool Open(ref Vector3 q)
    {
        q = Ground(q); var w = OpenWorld.Instance; bool built = w != null && w.IsBuilt; RaycastHit h;
        if (built && (!w.HasGroundAt(q) || w.WaterDepth(q) > 0.15f)) return false;
        if (Physics.Raycast(q + Vector3.up * 40f, Vector3.down, out h, 45f, Built, QueryTriggerInteraction.Ignore)) { if (h.point.y > q.y + 0.5f) return false; q.y = Mathf.Max(q.y, h.point.y); }
        return true;
    }

    private static bool Fits(Vector3 q, float yaw, float r, float front, float back, Transform self, Vehicle v)
    {
        Vector3 f = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward; float step = Mathf.Max(0.5f, r);
        for (float z = -back; z <= front + 0.01f; z += step)
        {
            Vector3 c = q + f * z; if (z != 0f && (!Open(ref c) || Mathf.Abs(c.y - q.y) > 0.4f + 0.3f * Mathf.Abs(z))) return false;
            int n = Physics.OverlapCapsuleNonAlloc(c + Vector3.up * (0.35f + r), c + Vector3.up * Mathf.Max(0.36f + r, 2f - r), r, near, Solids, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (!Own(near[i], self, v)) return false;
        }
        return true;
    }
    private static bool Own(Collider c, Transform self, Vehicle v) => c == null || c is TerrainCollider || c is CharacterController || c.transform.IsChildOf(self) || (v != null && v.Trailer != null && c.transform.IsChildOf(v.Trailer.transform)) || AnimalRide.IsMount(c.transform);

    /// <summary>Not into a closed corner: at least a quarter of the ways round are free for a few metres.</summary>
    private static bool WayOut(Vector3 q, float yaw, float front, Vehicle v, Transform self)
    {
        int free = 0; RaycastHit h;
        for (int k = 0; k < 8; k++) if (!Physics.Raycast(q + Vector3.up * 1f, Quaternion.Euler(0f, yaw + k * 45f, 0f) * Vector3.forward, out h, front + 4f, Solids, QueryTriggerInteraction.Ignore) || Own(h.collider, self, v)) free++;
        return free >= 2;
    }

    private static void Say(string msg) { if (UIManager.Instance != null) UIManager.Instance.ShowAlertMessage(msg); }
}
