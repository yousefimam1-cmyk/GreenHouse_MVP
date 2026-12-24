using System.Collections.Generic;
using UnityEngine;

/// <summary>Names people here give their animals. Every animal has one from birth (by its number); the records board changes it.</summary>
public static class AnimalNames
{
    private static readonly string[,] names =
    {
        { "Lulu", "لولو" }, { "Warda", "وردة" }, { "Najma", "نجمة" }, { "Qamar", "قمر" }, { "Reem", "ريم" }, { "Ghazal", "غزال" }, { "Shahba", "شهباء" }, { "Sahaba", "سحابة" },
        { "Barq", "برق" }, { "Raad", "رعد" }, { "Antar", "عنتر" }, { "Dahab", "دهب" }, { "Simsim", "سمسم" }, { "Zaytouna", "زيتونة" }, { "Tamra", "تمرة" }, { "Bunduq", "بندق" },
        { "Mishmish", "مشمش" }, { "Karkadeh", "كركديه" }, { "Asal", "عسل" }, { "Sukkar", "سكر" }, { "Fulla", "فلة" }, { "Yasmina", "ياسمينة" }, { "Rimal", "رمال" }, { "Hail", "هيل" },
        { "Zaafaran", "زعفران" }, { "Khokha", "خوخة" }, { "Loza", "لوزة" }, { "Habhab", "حبحب" }, { "Nasma", "نسمة" }, { "Shams", "شمس" }, { "Naana", "نعناع" }, { "Rummana", "رمانة" },
    };
    public static int Count => names.GetLength(0);
    public static string At(int i) { i = ((i % Count) + Count) % Count; return names[i, Loc.IsArabic ? 1 : 0]; }
    public static int IndexOf(AnimalRecord a) => a == null ? 0 : int.TryParse(a.name, out int n) ? n : a.uid * 7 + 3;
    public static string For(AnimalRecord a) => At(IndexOf(a));
    /// <summary>Next or previous name on the list.</summary>
    public static void Change(AnimalRecord a, int d) { if (a != null) a.name = ((((IndexOf(a) + d) % Count) + Count) % Count).ToString(); }
}

/// <summary>
/// What you can do with an animal of yours by hand: [E] feeds it from the feed store when it is hungry (the same ration as
/// feeding the herd), else pets it (once a day it counts), else, on a grown camel or horse that trusts you, gets on.
/// Care raises trust: a trusting animal lets you close, looks at you and comes over.
/// </summary>
public static class AnimalCare
{
    public const float PetTrust = 0.10f, FeedTrust = 0.12f, RideTrust = 0.25f, PetHappiness = 0.08f;

    private static int Today => WorldClock.Instance != null ? WorldClock.Instance.Day : 0;

    /// <summary>Make a pen animal reachable with [E].</summary>
    public static void Prepare(FarmAnimal a)
    {
        if (a == null || a.GetComponent<CozyProp>() != null) return;
        var sp = AnimalSpecies.Get(a.animalId); if (sp == null) return;
        float tall = sp.leg > 0f ? sp.leg * 1.35f : sp.halfLength;
        var p = CozyFx.MakeInteractable(a.gameObject, new Vector3(0f, tall * 0.55f, 0f), new Vector3(Mathf.Max(0.3f, sp.halfWidth * 1.7f), Mathf.Max(0.35f, tall * 1.1f), Mathf.Max(0.4f, sp.halfLength * 1.5f)), () => Prompt(a), () => CozyFx.Alert(Use(a)));
        p.available = () => !AnimalRide.IsMount(a.transform);
    }

    public enum Act { None, Feed, Pet, Ride, Stroke }

    public static Act Next(FarmAnimal a)
    {
        var h = HerdManager.Instance; var r = h != null && a != null ? h.Find(a.uid) : null; if (r == null) return Act.None;
        var eco = EconomyManager.Instance;
        if (r.food < 0.75f && r.treatDay != Today && eco != null && eco.Feed >= SpeciesTraits.Get(r.species).ration) return Act.Feed;
        if (r.petDay != Today) return Act.Pet;
        return AnimalRide.Can(a, r) ? Act.Ride : Act.Stroke;
    }

    public static string Prompt(FarmAnimal a)
    {
        var h = HerdManager.Instance; var r = h != null ? h.Find(a.uid) : null; if (r == null) return "";
        string key; switch (Next(a)) { case Act.Feed: key = "[E] Feed"; break; case Act.Ride: key = "[E] Ride"; break; default: key = "[E] Pet"; break; }
        return Loc.Display(Loc.Raw(key) + " " + AnimalNames.For(r));
    }

    /// <summary>Do it; returns the message (shaped).</summary>
    public static string Use(FarmAnimal a)
    {
        var h = HerdManager.Instance; var r = h != null && a != null ? h.Find(a.uid) : null; if (r == null) return "";
        string name = AnimalNames.For(r); Vector3 above = a.transform.position + Vector3.up * (AnimalSpecies.Get(a.animalId)?.leg * 1.6f ?? 1f);
        switch (Next(a))
        {
            case Act.Feed:
                if (!EconomyManager.Instance.ConsumeFeed(SpeciesTraits.Get(r.species).ration)) return Loc.T("No feed - buy feed at the shop");
                r.food = 1f; r.treatDay = Today; r.trust = Mathf.Clamp01(r.trust + FeedTrust); Told(a, r, AnimalDoing.Come, 5f); CozyFx.Hearts(above);
                return Loc.Display(name + " " + Loc.Raw("eats from your hand"));
            case Act.Pet:
                r.petDay = Today; r.trust = Mathf.Clamp01(r.trust + PetTrust); r.happiness = Mathf.Clamp01(r.happiness + PetHappiness); Told(a, r, AnimalDoing.Idle, 4f); CozyFx.Hearts(above); GameEvents.RaiseCustom("petAnimal", 1f);
                return Loc.Display(name + " " + Loc.Raw(r.trust < 0.3f ? "is getting used to you" : r.trust < 0.7f ? "likes that" : "leans against you"));
            case Act.Ride: return AnimalRide.Mount(a) ? Loc.T("Move to ride, sprint to gallop, crouch to get off") : "";
            default: Told(a, r, AnimalDoing.Idle, 3f); CozyFx.Hearts(above); return Loc.Display(name + " " + Loc.Raw("likes that"));
        }
    }

    private static void Told(FarmAnimal a, AnimalRecord r, AnimalDoing doing, float seconds)
    {
        if (HerdManager.Instance != null) HerdManager.Instance.Save();
        var g = a.Agent; if (g == null) return;
        g.trust = r.trust; if (g.doing == AnimalDoing.Sleep || g.doing == AnimalDoing.Rest) return;      // stays lying down
        g.doing = doing; g.arrived = true; g.target = g.pos; g.timer = seconds; g.speed = 0f; g.watch = 20f;
    }
}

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
    public static float SpeedFactor => !Riding ? 1f : Instance.camel ? 1.15f : 1.35f;

    private Transform mount; private FarmAnimal farm; private Actor actor; private AnimalBody body; private bool camel;
    private readonly List<Transform> away = new List<Transform>(); private float awayTimer, heading, drop0, dropTimer; private Vector3 last;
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
        if (life != null) life.SetCrouch(false);
        mount = t; body = b; camel = b.Species.id == "camel"; heading = t.eulerAngles.y;
        // the camera rides on the crouch height: a negative drop lifts it (and the capsule) to the saddle
        if (dropTimer <= 0f) drop0 = fpc.CrouchDrop; dropTimer = 0f; fpc.CrouchDrop = -(b.Species.rideHeight * t.localScale.y - (camel ? 0.80f : 0.78f));
        PlayerAt(t.position); last = p.position; b.Pose.Lie = b.Pose.Sleep = b.Pose.Graze = 0f;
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

    private void LateUpdate() { if (mount != null) Carry(Time.deltaTime); }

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
            PlayerAt(Build.GroundNear(t.position + side));
        }
        body.Pose.Alert = 0f; body.Pose.LookYaw = 0f;
        if (farm != null)
        {
            if (farm.pen != null && farm.pen.Contains(t.position)) farm.enabled = true;
            else { away.Add(t); body.Pose.Graze = 1f; body.Pose.FeedHeight = 0.02f; AnimalCare.Prepare(farm); }
        }
        else if (actor != null) { actor.home = t.position; actor.enabled = true; }
        farm = null; actor = null;
    }

    private void Home(Transform t)
    {
        var a = t != null ? t.GetComponent<FarmAnimal>() : null; if (a == null || a.pen == null) return;
        t.position = a.pen.RandomPoint(); a.Body.Pose.Graze = 0f; a.enabled = true;
    }
    public int AwayCount => away.Count;
}
