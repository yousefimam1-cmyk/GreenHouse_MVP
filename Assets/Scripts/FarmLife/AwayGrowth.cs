using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// While you were away: real time away (up to 8 hours) grows the beds and fields, ripe crops wait (nothing rots or dries),
/// and the roadside stand sells a little of the store. A card on return takes you to what is ready.
/// Saved per farm as mazraa.fl.seen (UTC seconds). Only the farm's owner (offline / host).
/// </summary>
[MazraaSystem(81)]
public class AwayGrowth : MonoBehaviour
{
    public const string SeenKey = "mazraa.fl.seen";
    public static AwayGrowth Instance { get; private set; }
    /// <summary>UTC seconds (tests replace it).</summary>
    public static Func<double> Clock = Utc;
    private static double Utc() => DateTime.UtcNow.Subtract(new DateTime(2020, 1, 1)).TotalSeconds;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Clock = Utc; Online = null; granted = false; }

    /// <summary>Online time minus the device clock, in seconds; null while there is none (offline).</summary>
    public static double? Online;
    private static bool granted;   // offline, away time counts once per run of the game: moving the clock forward again gives nothing
    public static void NewSession() => granted = false;   // tests and the robot

    public int Beds { get; private set; }
    public int Fields { get; private set; }
    public int Trees { get; private set; }
    public int Sold { get; private set; }
    private float timer;
    private bool started;

    private void Awake() { Instance = this; AskTime(); }
    private void OnEnable() => GameEvents.NewGameStarted += OnNewGame;
    private void OnDisable() => GameEvents.NewGameStarted -= OnNewGame;
    private void OnDestroy() { if (Instance == this) Instance = null; }
    private void Start() => Invoke(nameof(Arrive), 5f);   // beds and fields restore themselves first
    private void OnNewGame() { SaveData.DeleteKey(SeenKey); Stamp(); }

    private static double Seen => double.TryParse(SaveData.GetString(SeenKey, "0"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : 0;
    private static void Store(double v) { SaveData.SetString(SeenKey, Math.Floor(v).ToString(System.Globalization.CultureInfo.InvariantCulture)); SaveData.Save(); }
    private void Stamp() { if (NetSession.IsClient) return; double n = Clock(); Store(Math.Max(n, Seen)); }

    private void Update()
    {
        if (!started || (timer += Time.unscaledDeltaTime) < 30f) return;
        timer = 0f; Stamp();
    }

    private void OnApplicationPause(bool paused) { if (!started) return; if (paused) { Stamp(); SaveData.Flush(); } else { Online = null; AskTime(); Invoke(nameof(Arrive), 4f); } }
    private void OnApplicationQuit() { if (started) Stamp(); }

    /// <summary>The time of a web server (the Date header of an empty request; nothing about the player is sent).</summary>
    private void AskTime()
    {
#if UNITY_5_3_OR_NEWER
        if (!Application.isBatchMode) StartCoroutine(Ask());
#endif
    }
#if UNITY_5_3_OR_NEWER
    private System.Collections.IEnumerator Ask()
    {
        using (var req = UnityEngine.Networking.UnityWebRequest.Head("https://www.cloudflare.com"))
        {
            req.timeout = 4;
            yield return req.SendWebRequest();
            DateTimeOffset at;
            if (DateTimeOffset.TryParse(req.GetResponseHeader("Date"), System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out at))
                Online = at.UtcDateTime.Subtract(new DateTime(2020, 1, 1)).TotalSeconds - Utc();
        }
    }
#endif

    /// <summary>Count the time since the farm was last played and show what it did.</summary>
    public void Arrive()
    {
        if (NetSession.IsClient) return;
        started = true;
        bool trusted = Online.HasValue;
        double next, away = ComeBackRules.Away(Seen, Clock() + (Online ?? 0), trusted, out next);
        Store(next);
        if (away <= 0 || (granted && !trusted)) return;
        granted = true;
        Grow((float)away);
        Sold = Sell((float)away / 3600f);
        Count();
        ShowCard(away);
    }

    private void Grow(float seconds)
    {
        var gm = GameManager.Instance;
        if (gm != null)
            foreach (var gh in gm.Greenhouses) if (gh != null) foreach (var b in gh.Cropbeds) if (b != null) { b.Skip(seconds); b.SaveGrowth(); }
        var ff = FarmFields.Instance;
        if (ff == null) return;
        float spd = WorldClock.Instance != null ? Mathf.Max(10f, WorldClock.Instance.secondsPerDay) : 1440f;
        var env = FarmEnv.Now();
        foreach (var f in ff.Fields) if (!f.IsJob) FarmSim.Away(f, seconds / spd, env);
        ff.SaveDirty();
    }

    /// <summary>The stand sells at most a tenth of each good, 40 SAR worth an hour in all.</summary>
    private static int Sell(float hours)
    {
        var eco = EconomyManager.Instance;
        if (eco == null || RoadsideStand.Instance == null) return 0;
        float left = 40f * hours, money = 0f;
        foreach (var g in eco.Data.goods)
        {
            if (g.price <= 0f || left < 1f) continue;
            float kg = Mathf.Floor(Mathf.Min(eco.Stored(g.id) * 0.1f, left / g.price));
            if (kg < 1f || !eco.TakeGood(g.id, kg)) continue;
            left -= kg * g.price; money += kg * g.price;
        }
        int sar = Mathf.RoundToInt(money);
        if (sar > 0) using (Ledger.As(Ledger.Sales)) eco.AddMoney(sar);
        return sar;
    }

    private static List<Cropbed> RipeBeds()
    {
        var l = new List<Cropbed>();
        if (GameManager.Instance != null) foreach (var gh in GameManager.Instance.Greenhouses) if (gh != null) foreach (var b in gh.Cropbeds) if (b != null && b.IsReadyToHarvest) l.Add(b);
        return l;
    }

    private FarmField ripeField;
    private TreeSlot ripeTree;
    private void Count()
    {
        Beds = RipeBeds().Count; Fields = 0; Trees = 0; ripeField = null; ripeTree = null;
        if (FarmFields.Instance != null)
            foreach (var f in FarmFields.Instance.Fields) if (!f.IsJob && FarmFields.RipeCells(f, f.plantedCrop) > 0) { Fields++; ripeField = f; }
        if (OrchardManager.Instance != null) foreach (var t in OrchardManager.Instance.Trees) if (t != null && t.FruitKg > 0f) { Trees++; ripeTree = t; }
    }

    private void ShowCard(double away)
    {
        var lines = new List<string>();
        lines.Add(Loc.Raw("You were away {0} hours").Replace("{0}", Math.Max(1, Math.Round(away / 3600)).ToString("0")));
        if (Beds > 0) lines.Add(Loc.Raw("{0} beds are ready to harvest").Replace("{0}", Beds.ToString()));
        if (Fields > 0) lines.Add(Loc.Raw("{0} fields are ripe").Replace("{0}", Fields.ToString()));
        if (Trees > 0) lines.Add(Loc.Raw("{0} trees have fruit").Replace("{0}", Trees.ToString()));
        if (Sold > 0) lines.Add(Loc.Raw("The roadside stand sold goods for {0} SAR").Replace("{0}", Sold.ToString("N0")));
        if (lines.Count == 1) lines.Add(Loc.Raw("The farm is waiting for you"));
        var card = ChoiceCard.Get();
        if (Beds + Fields + Trees > 0) card.Show(Loc.Raw("While you were away"), string.Join("\n", lines.ToArray()), new[] { Loc.Raw("Take me there"), Loc.Raw("Later") }, new Action[] { TakeMeThere, null });
        else card.Show(Loc.Raw("While you were away"), string.Join("\n", lines.ToArray()), new[] { Loc.Raw("Lovely") }, new Action[] { null });
    }

    public void TakeMeThere()
    {
        var beds = RipeBeds();
        Vector3 at;
        if (beds.Count > 0)
        {
            var b = beds[0];
            at = b.meshRenderer != null ? b.meshRenderer.bounds.center : b.transform.position;
            float side = b.meshRenderer != null ? Mathf.Min(b.meshRenderer.bounds.size.x, b.meshRenderer.bounds.size.z) * 0.5f + 0.6f : 1.2f;
            Warp(at + Vector3.right * side, at);
        }
        else if (ripeTree != null) Warp(ripeTree.transform.position + Vector3.right * 2f, ripeTree.transform.position);
        else if (ripeField != null && ripeField.View != null) Warp(ripeField.View.transform.position, ripeField.View.transform.position + Vector3.forward);
    }

    private static void Warp(Vector3 to, Vector3 look)
    {
        var p = CozyFx.Player;
        if (p == null || Vehicle.Current != null) return;
        var cc = p.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        Vector3 d = Vector3.ProjectOnPlane(look - to, Vector3.up);
        p.SetPositionAndRotation(Build.OnGround(to, 0.1f), d.sqrMagnitude > 0.01f ? Quaternion.LookRotation(d) : p.rotation);
        if (cc != null) cc.enabled = true;
    }
}
