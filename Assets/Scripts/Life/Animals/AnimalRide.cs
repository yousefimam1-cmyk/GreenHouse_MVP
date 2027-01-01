using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Riding: the player keeps his own controller (so walls, slopes, streaming and the camera work as on foot), sits higher and
/// moves faster, and the animal walks, trots or gallops under him. Get off with crouch. An animal left outside the pen
/// waits where it is and is back home when you are gone or it is a new day.
/// Steering (Drive, asked by the FirstPersonController): an animal goes only where its nose points, never sideways. Forward follows the
/// view, left and right turn it (and the view with it), back brakes and then steps back. Head and rump are felt for (Ahead): the capsule
/// under the rider is much shorter than a horse. Its own collider is off while somebody sits on it, or it would push the rider out.
/// </summary>
[MazraaSystem(68)]
public class AnimalRide : MonoBehaviour
{
    public static AnimalRide Instance { get; private set; }
    public static bool Riding => Instance != null && Instance.mount != null;
    public static bool IsMount(Transform t) => t != null && Instance != null && Instance.mount == t;
    /// <summary>Speed against walking on foot (walk and sprint).</summary>
    public static float SpeedFactor => !Riding ? 1f : Instance.body.Species.id == "donkey" ? 0.95f : Instance.camel ? 1.15f : 1.35f;

    /// <summary>Where the rider sits (world) and which way the animal faces.</summary>
    public static Vector3 SaddlePoint => !Riding ? Vector3.zero : Instance.mount.position + Vector3.up * (Instance.body.Species.rideHeight * Instance.mount.localScale.y) + Instance.mount.forward * Instance.body.Species.rideBack;
    public static float Heading => Riding ? Instance.heading : 0f;

    /// <summary>One letter for the network: h horse, c camel, d donkey, empty on foot.</summary>
    public static string Code => !Riding ? "" : Instance.body.Species.id.Substring(0, 1);
    public static string Species(string code) => code == "h" ? "horse" : code == "c" ? "camel" : code == "d" ? "donkey" : null;

    private Transform mount; private FarmAnimal farm; private Actor actor; private AnimalBody body; private bool camel;
    private readonly List<Transform> away = new List<Transform>(); private float awayTimer, heading, drop0, dropTimer; private Vector3 last;
    private RideRig rig; private float glide; private bool gettingOff; private Vector3 glideFrom, glideTo; private FarmAnimal wakeFarm; private Actor wakeActor;
    public const float GlideTime = 0.55f;
    /// <summary>Saddle, reins and rider of the animal under the player (also while getting off).</summary>
    public static RideRig Rig => Instance != null ? Instance.rig : null;
    private StarterAssets.FirstPersonController fpc; private CharacterController cc;

    private void Awake() => Instance = this;
    private void Start() => WorldClock.DayStarted += OnDay;
    /// <summary>What the HUD (and the button on a phone) offers in the saddle.</summary>
    public static string Prompt => Riding && Instance.glide <= 0f && Mathf.Abs(Instance.pace) < 0.3f ? UiText.T("[Ctrl] Get off") : null;
    private void OnDestroy() { WorldClock.DayStarted -= OnDay; if (Instance == this) Instance = null; }
    private void OnDay(int d) { for (int i = away.Count - 1; i >= 0; i--) Home(away[i]); away.Clear(); }

    public static bool Can(FarmAnimal a, AnimalRecord r) => Instance != null && !Riding && a != null && a.Body != null && a.Body.Species.rideable && r != null && r.Adult && !r.Sick && !r.Pregnant && r.trust >= AnimalCare.RideTrust;

    public static bool Mount(FarmAnimal a)
    {
        if (Instance == null || a == null || !Instance.Begin(a.transform, a.Body)) return false;
        Instance.farm = a; a.enabled = false; Instance.away.Remove(a.transform); return true;
    }
    public static bool Mount(Actor a)
    {
        if (Instance == null || a == null || a.Body == null || !Instance.Begin(a.transform, a.Body)) return false;
        Instance.actor = a; a.enabled = false; return true;
    }

    private bool Begin(Transform t, AnimalBody b)
    {
        var p = CozyFx.Player; var life = PlayerLife.Instance;
        if (mount != null || p == null || b == null || b.Hidden || !b.Species.rideable || Vehicle.Current != null || (life != null && life.Carried != null)) return false;
        fpc = p.GetComponent<StarterAssets.FirstPersonController>(); cc = p.GetComponent<CharacterController>(); if (fpc == null) return false;
        if (gettingOff) EndGlide();
        if (life != null) life.SetCrouch(false);
        Lost(); solid.Clear(); foreach (var c in t.GetComponentsInChildren<Collider>()) if (c.enabled && !c.isTrigger) { c.enabled = false; solid.Add(c); }   // the rider sits inside it
        pace = turning = 0f; getOff = 0f; halt = false; had = true; mount = t; body = b; camel = b.Species.id == "camel"; heading = t.eulerAngles.y;
        // the camera rides on the crouch height: a negative drop lifts it (and the capsule) to the saddle
        if (dropTimer <= 0f) drop0 = fpc.CrouchDrop; dropTimer = 0f; fpc.CrouchDrop = -(b.Species.rideHeight * t.localScale.y - (camel ? 0.80f : 0.78f));
        rig = RideRig.On(b); if (rig != null) rig.Held = true;
        glide = GlideTime; glideFrom = p.position; last = p.position; b.Pose.Lie = b.Pose.Sleep = b.Pose.Graze = 0f;
        return true;
    }

    private void PlayerAt(Vector3 pos) { var p = CozyFx.Player; if (p == null) return; bool on = cc != null && cc.enabled; if (on) cc.enabled = false; p.position = pos + Vector3.up * 0.05f; if (on) cc.enabled = true; }

    private void Update()
    {
        if (dropTimer > 0f && (dropTimer -= Time.deltaTime) <= 0f && fpc != null) fpc.CrouchDrop = drop0;
        if ((awayTimer -= Time.deltaTime) <= 0f)
        {
            awayTimer = 1f; var p = CozyFx.Player;
            for (int i = away.Count - 1; i >= 0; i--) if (away[i] == null) away.RemoveAt(i); else if (p != null && (away[i].position - p.position).magnitude > 90f) { Home(away[i]); away.RemoveAt(i); }
        }
        if (mount == null) { if (had) Lost(); return; }
        bool ui = (UIManager.Instance != null && UIManager.Instance.IsUIOpened) || Time.timeScale == 0f || NetSession.Typing;
        var pl = CozyFx.Player;
        if (pl == null || !pl.gameObject.activeInHierarchy || Vehicle.Current != null || !mount.gameObject.activeInHierarchy) { Dismount(); return; }
        if (!ui && glide <= 0f && GameInput.Pressed(GameAction.Crouch)) getOff = 1.6f;
        if (getOff <= 0f) return;
        getOff -= Time.deltaTime; if (Mathf.Abs(pace) > 1f && getOff > 0f) return;   // it stops first
        getOff = 0f; Vector3 at; if (Step(out at)) Dismount(); else CozyFx.Alert(Loc.T("No room to get off here"));
    }

    // ---------------------------------------------------------------- steering
    private readonly List<Collider> solid = new List<Collider>(); private bool had, halt; private float pace, turning, getOff, stall, drivenAt = -9f, groundY; private bool grounded;
    /// <summary>Metres per second forward (minus: stepping back).</summary>
    public static float Pace => Riding ? Instance.pace : 0f;
    /// <summary>Time.time when head or rump last met something.</summary>
    public static float BlockedAt { get; private set; } = -9f;
    /// <summary>The rider was put somewhere else: stand, do not turn into the jump.</summary>
    public static void Moved() { if (!Riding) return; var p = CozyFx.Player; Instance.halt = true; Instance.pace = 0f; Instance.grounded = false; if (p != null) { Instance.last = p.position; Instance.glideFrom = p.position; } Instance.glide = 0f; }

    /// <summary>The speed an animal goes for: forward as fast as asked, slower round a bend; back = brake, then a slow step back.</summary>
    public static float Want(float go, float target, float bend) => go > 0.1f ? target * (1f - 0.4f * Mathf.Clamp01(Mathf.Abs(bend))) : go < -0.1f ? -1.3f : 0f;
    /// <summary>One frame of getting faster or slower (m/s): a horse gathers speed over a few strides and brakes harder than it starts.</summary>
    public static float Gather(float now, float want, float go, float dt, float heavy)
    {
        float rate = want > now ? (now < 0f ? 7f : 5.5f / heavy) : now > 0f ? (go < -0.1f ? 11f : go > 0.1f ? 5f : 7f) : 3f;
        return Mathf.MoveTowards(now, want, rate * dt);
    }
    /// <summary>Degrees per second it can turn: round on the spot, wider the faster it goes.</summary>
    public static float TurnRate(AnimalSpecies s, float speed) => Mathf.Lerp(s.turn * 1.25f, s.turn * 0.8f, Mathf.Abs(speed) / 10f);

    /// <summary>The new flat velocity of the rider for this frame. move: stick or keys; target: the speed asked for; now: what the last step really came to.</summary>
    public Vector3 Drive(Transform p, float dt, Vector2 move, float target, Vector3 now)
    {
        drivenAt = Time.time; Vector3 f = Forward(heading);
        if (mount == null || glide > 0f || halt) { halt = false; pace = 0f; return Vector3.zero; }
        now.y = 0f; float real = Vector3.Dot(now, f); // something took the speed; the first slow steps up a slope hardly move the capsule, so only a real stop counts
        stall = Mathf.Abs(real) < Mathf.Abs(pace) * 0.5f ? stall + dt : 0f; if (stall > 0.2f && Mathf.Abs(pace) > 2f) pace = Mathf.Sign(pace) * Mathf.Max(2f, Mathf.Abs(pace) - 25f * dt);
        if (getOff > 0f) move = new Vector2(0f, pace > 1f ? -1f : 0f);
        float rate = TurnRate(body.Species, pace), steer = Mathf.Abs(move.x) > 0.15f ? move.x : 0f, go = move.y;
        turning = Mathf.MoveTowards(turning, steer * rate, rate * 5f * dt); float by = turning * dt;
        if (by != 0f) { by = Turn(p, by, dt); p.Rotate(Vector3.up * by); }                                      // the view turns with the animal
        else if (go > 0.1f) { float off = Mathf.DeltaAngle(heading, p.eulerAngles.y); target *= Mathf.Clamp(1.25f - Mathf.Abs(off) / 80f, 0.15f, 1f); by = Turn(p, Mathf.Clamp(off * Mathf.Min(1f, 5f * dt), -rate * dt, rate * dt), dt); }   // it follows the view
        f = Forward(heading); float bend = by / Mathf.Max(1e-4f, rate * dt);
        pace = Gather(pace, Want(go, target, bend), go, dt, camel ? 1.4f : 1f);
        float free = pace > 0f ? Ahead(p.position, heading, pace * dt + 0.05f) : pace < 0f ? Ahead(p.position, heading + 180f, -pace * dt + 0.05f) : 1f, step = Mathf.Abs(pace) * dt;
        if (pace < 0f && free < step && Ahead(p.position, heading, 0f) < 0f) free = step;   // wedged at both ends: let it back out (the capsule still holds)
        if (free < step && pace > 0f && steer == 0f)
        {   // a tree or a rock in the way: round it on the side with more room; a wall across the way just stops it
            float l = Ahead(p.position, heading - 40f, 1.2f), r = Ahead(p.position, heading + 40f, 1.2f);
            if (Mathf.Max(l, r) > 1f) { float round = Turn(p, (l > r ? -rate : rate) * 0.8f * dt, dt); p.Rotate(Vector3.up * round); f = Forward(heading); }
        }
        if (free < step) { BlockedAt = Time.time; pace = Mathf.Sign(pace) * Mathf.Max(0f, free) / dt; }
        return f * pace;
    }
    private static Vector3 Forward(float yaw) => Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;

    /// <summary>Turn on the spot as far as head and rump have room; with too little of it the animal steps aside first.</summary>
    private float Turn(Transform p, float by, float dt)
    {
        if (by == 0f) return 0f; float to = heading + by, nose = -Ahead(p.position, to, 0f), rump = -Ahead(p.position, to + 180f, 0f), tight = Mathf.Max(nose, rump);
        if (tight > 0.01f && tight > Mathf.Max(-Ahead(p.position, heading, 0f), -Ahead(p.position, heading + 180f, 0f)) - 0.002f)
        {
            BlockedAt = Time.time; float s = Mathf.Min(tight, 1.6f * dt);
            if (cc != null && cc.enabled && (nose <= 0.01f || rump <= 0.01f)) cc.Move(Forward(to) * (nose > rump ? -s : s));
            if (tight > s + 0.02f) return 0f;
        }
        heading = Mathf.Repeat(to, 360f); return by;
    }

    private static readonly RaycastHit[] felt = new RaycastHit[16];
    private const int Walls = ~((1 << 8) | (1 << 6) | (1 << 4));
    /// <summary>Free way beyond the nose (yaw + 180: beyond the rump), at most more; below zero: that much of it is in something. Ground that can be walked up does not count.</summary>
    private float Ahead(Vector3 at, float yaw, float more)
    {
        var s = body.Species; float k = mount.localScale.y, len = s.halfLength * k + 0.2f, r = Mathf.Max(0.16f, s.halfWidth * 0.62f) * k; Vector3 f = Forward(yaw), o = at + Vector3.up * (s.rideHeight * 0.68f * k);
        float y = at.y; for (int i = 1; i <= 4; i++) { float g = Build.GroundNear(new Vector3(at.x, y, at.z) + f * (len * 0.25f * i), 0.6f, 2f).y; if (g - y > len * 0.3f) break; y = Mathf.Max(g, y - len * 0.3f); }   // the lie of the land, not the top of a low wall
        float hill = y - at.y; Vector3 d = (f * len + Vector3.up * hill).normalized; float flat = new Vector2(d.x, d.z).magnitude, reach = (len + more) / flat;
        int n = Physics.SphereCastNonAlloc(o, r, d, felt, Mathf.Max(0.01f, reach - r), Walls, QueryTriggerInteraction.Ignore); float free = more;
        for (int i = 0; i < n; i++)
        {
            var h = felt[i]; if (h.collider == null || h.collider is CharacterController || h.distance <= 0f || h.normal.y > 0.6f || h.collider.transform.IsChildOf(mount)) continue;
            free = Mathf.Min(free, (h.distance + r) * flat - len);
        }
        var w = OpenWorld.Instance; if (more > 0f && w != null && w.IsBuilt && w.WaterDepth(at + f * len) > s.leg * k * 0.9f && w.WaterDepth(at) < w.WaterDepth(at + f * len)) free = Mathf.Min(free, 0f);   // it does not swim
        return free;
    }

    /// <summary>The animal is gone (sold, region changed): the player stands on the ground again.</summary>
    private void Lost()
    {
        if (!had) return; had = false; mount = null; body = null; rig = null; farm = null; actor = null; glide = 0f; gettingOff = false; solid.Clear();
        if (fpc != null) dropTimer = 0.6f; var life = PlayerLife.Instance; if (life != null) life.SetCrouch(false);
    }

    private static readonly Vector2[] sides = { new Vector2(-1f, 0f), new Vector2(1f, 0f), new Vector2(-1f, -0.7f), new Vector2(1f, -0.7f), new Vector2(-1f, 0.7f), new Vector2(1f, 0.7f), new Vector2(0f, -1f), new Vector2(0f, 1f) };
    /// <summary>A place to get down to: the left side first, then where there is room; not through a wall, off a ledge or into deep water.</summary>
    private bool Step(out Vector3 at)
    {
        at = mount.position; var s = body.Species; float k = mount.localScale.y; var w = OpenWorld.Instance;
        for (int i = 0; i < sides.Length; i++)
        {
            var o = sides[i]; Vector3 q = mount.position + mount.right * o.x * (s.halfWidth * k + 0.75f) + mount.forward * o.y * (o.x == 0f ? s.halfLength * k + 0.75f : s.halfLength * k);
            q = Build.GroundNear(q, 1.3f, 2.5f); if (Mathf.Abs(q.y - mount.position.y) > 1.3f || !VehicleExits.Free(q) || (w != null && w.IsBuilt && w.WaterDepth(q) > 1f)) continue;
            if (Physics.Linecast(mount.position + Vector3.up * 1.2f, q + Vector3.up * 1.2f, ~((1 << 8) | (1 << 7) | (1 << 6)), QueryTriggerInteraction.Ignore)) continue;
            at = q; return true;
        }
        return false;
    }


    private void LateUpdate() { if (gettingOff) GlideOff(Time.deltaTime); else if (mount != null) { if (glide > 0f) GlideOn(Time.deltaTime); else Carry(Time.deltaTime); } }

    /// <summary>Up into the saddle: the animal stands, the player (and the camera with him) moves over to it.</summary>
    private void GlideOn(float dt)
    {
        var p = CozyFx.Player; if (p == null) return; glide -= dt; float k = Mathf.Clamp01(1f - glide / GlideTime); k = k * k * (3f - 2f * k);
        PlayerAt(Vector3.Lerp(glideFrom, mount.position + mount.forward * body.Species.rideBack + Vector3.up * 0.05f, k) - Vector3.up * 0.05f); last = p.position;
    }
    private void GlideOff(float dt)
    {
        var p = CozyFx.Player; glide -= dt; float k = Mathf.Clamp01(1f - glide / GlideTime); k = k * k * (3f - 2f * k);
        if (p != null) PlayerAt(Vector3.Lerp(glideFrom, glideTo, k)); if (glide <= 0f) EndGlide();
    }
    private void EndGlide() { gettingOff = false; foreach (var c in solid) if (c != null) c.enabled = true; solid.Clear(); glide = 0f; if (wakeFarm != null) wakeFarm.enabled = true; if (wakeActor != null) wakeActor.enabled = true; wakeFarm = null; wakeActor = null; }

    /// <summary>Keep the animal under the rider, turning into the way they go.</summary>
    public void Carry(float dt)
    {
        var p = CozyFx.Player; if (p == null || dt <= 0f) return;
        Vector3 v = (p.position - last) / dt; v.y = 0f; last = p.position; bool driven = Time.time - drivenAt < 0.1f; if (!driven) pace = 0f; float speed = Mathf.Min(v.magnitude, 20f);
        float want = speed > 0.4f ? Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg : Mathf.Abs(Mathf.DeltaAngle(heading, p.eulerAngles.y)) > 50f ? p.eulerAngles.y : heading;
        float turn = Mathf.DeltaAngle(heading, want); if (!driven) heading += Mathf.Clamp(turn, -dt * (150f + speed * 12f), dt * (150f + speed * 12f)) * Mathf.Clamp01(Mathf.Abs(turn) / 12f);
        Vector3 f = Quaternion.Euler(0f, heading, 0f) * Vector3.forward; Vector3 at = p.position - f * body.Species.rideBack;
        // kerbs and steps lift the capsule at once: the animal comes up smoothly (its feet find the ground themselves, AnimalBody.Stand)
        float y = Build.GroundNear(new Vector3(at.x, p.position.y, at.z), 1f, 1.5f).y; if (Mathf.Abs(y - p.position.y) > 0.7f) y = p.position.y;
        groundY = grounded ? Mathf.Clamp(Mathf.Lerp(groundY, y, 1f - Mathf.Exp(-dt * 16f)), y - 0.3f, y + 0.3f) : y; grounded = true;
        mount.SetPositionAndRotation(new Vector3(at.x, groundY, at.z), Quaternion.Euler(0f, heading, 0f));
        body.Pose.LookYaw = Mathf.Clamp(Mathf.DeltaAngle(heading, p.eulerAngles.y), -35f, 35f); body.Pose.Alert = 0.3f;
    }

    public void Dismount()
    {
        if (mount == null) return;
        var t = mount; mount = null;
        dropTimer = 0.6f;      // the camera glides down first, then crouching means crouching again
        var life = PlayerLife.Instance; if (life != null) life.SetCrouch(false);
        var p = CozyFx.Player; Vector3 down; mount = t; if (!Step(out down)) down = Build.GroundNear(t.position - t.right * (body.Species.halfWidth + 0.75f)); mount = null; had = false; getOff = 0f; grounded = false; pace = 0f;
        if (p != null && p.gameObject.activeInHierarchy)
        {
            glideFrom = p.position; glideTo = down; glide = GlideTime; gettingOff = true;
            if (rig != null) rig.Leave(glideTo, Quaternion.Euler(0f, p.eulerAngles.y, 0f));
        }
        else { if (rig != null) { rig.Held = false; rig.Let(); } EndGlide(); }
        body.Pose.Alert = 0f; body.Pose.LookYaw = 0f;
        if (farm != null)
        {
            if (farm.pen != null && farm.pen.Contains(t.position)) { if (gettingOff) wakeFarm = farm; else farm.enabled = true; }
            else { away.Add(t); body.Pose.Graze = 1f; body.Pose.FeedHeight = 0.02f; AnimalCare.Prepare(farm); }
        }
        else if (actor != null) { actor.home = t.position; if (gettingOff) wakeActor = actor; else actor.enabled = true; }
        farm = null; actor = null;
    }

    private void Home(Transform t)
    {
        var a = t != null ? t.GetComponent<FarmAnimal>() : null; if (a == null || a.pen == null) return;
        t.position = a.pen.RandomPoint(); RideRig.Off(a.Body); a.Body.Pose.Graze = 0f; a.enabled = true;
    }
    public int AwayCount => away.Count;
}
