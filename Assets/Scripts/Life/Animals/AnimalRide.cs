using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Riding: the player keeps his own controller (so walls, slopes, streaming and the camera work as on foot), sits higher and
/// moves faster, and the animal walks, trots or gallops under him. Get off with crouch. An animal left outside the pen
/// waits where it is and is back home when you are gone or it is a new day.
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
        if (mount != null || p == null || b == null || !b.Species.rideable || Vehicle.Current != null || (life != null && life.Carried != null)) return false;
        fpc = p.GetComponent<StarterAssets.FirstPersonController>(); cc = p.GetComponent<CharacterController>(); if (fpc == null) return false;
        if (gettingOff) EndGlide();
        if (life != null) life.SetCrouch(false);
        mount = t; body = b; camel = b.Species.id == "camel"; heading = t.eulerAngles.y;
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
        if (mount == null) return;
        bool ui = (UIManager.Instance != null && UIManager.Instance.IsUIOpened) || Time.timeScale == 0f || NetSession.Typing;
        var pl = CozyFx.Player;
        if (pl == null || !pl.gameObject.activeInHierarchy || Vehicle.Current != null || (!ui && GameInput.Pressed(GameAction.Crouch))) Dismount();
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
    private void EndGlide() { gettingOff = false; glide = 0f; if (wakeFarm != null) wakeFarm.enabled = true; if (wakeActor != null) wakeActor.enabled = true; wakeFarm = null; wakeActor = null; }

    /// <summary>Keep the animal under the rider, turning into the way they go.</summary>
    public void Carry(float dt)
    {
        var p = CozyFx.Player; if (p == null || dt <= 0f) return;
        Vector3 v = (p.position - last) / dt; v.y = 0f; last = p.position; float speed = Mathf.Min(v.magnitude, 20f);
        float want = speed > 0.4f ? Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg : Mathf.Abs(Mathf.DeltaAngle(heading, p.eulerAngles.y)) > 50f ? p.eulerAngles.y : heading;
        float turn = Mathf.DeltaAngle(heading, want); heading += Mathf.Clamp(turn, -dt * (150f + speed * 12f), dt * (150f + speed * 12f)) * Mathf.Clamp01(Mathf.Abs(turn) / 12f);
        Vector3 f = Quaternion.Euler(0f, heading, 0f) * Vector3.forward; Vector3 at = p.position - f * body.Species.rideBack;
        mount.SetPositionAndRotation(new Vector3(at.x, p.position.y, at.z), Quaternion.Euler(0f, heading, 0f));
        body.Pose.LookYaw = Mathf.Clamp(Mathf.DeltaAngle(heading, p.eulerAngles.y), -35f, 35f); body.Pose.Alert = 0.3f;
    }

    public void Dismount()
    {
        if (mount == null) return;
        var t = mount; mount = null;
        dropTimer = 0.6f;      // the camera glides down first, then crouching means crouching again
        var life = PlayerLife.Instance; if (life != null) life.SetCrouch(false);
        // down on the side that has room
        Vector3 side = t.right * -(body.Species.halfWidth + 0.75f), up = Vector3.up * 0.6f; var p = CozyFx.Player;
        if (p != null && p.gameObject.activeInHierarchy)
        {
            if (Physics.CheckCapsule(t.position + side + up, t.position + side + up * 2.6f, 0.35f, ~((1 << 2) | (1 << 7) | (1 << 8)), QueryTriggerInteraction.Ignore)) side = -side;
            glideFrom = p.position; glideTo = Build.GroundNear(t.position + side); glide = GlideTime; gettingOff = true;
            if (rig != null) rig.Leave(glideTo, Quaternion.Euler(0f, p.eulerAngles.y, 0f));
        }
        else if (rig != null) { rig.Held = false; rig.Let(); }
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
