using System.Collections.Generic;
using System.Globalization;
using StarterAssets;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Fun with friends: comic tumbles, throwing things, the farm games at the gate, the emote wheel and the day's funny titles.
/// The host runs the games and everything thrown; a tumble is decided by the player it happens to (only cosmetic).
/// Split: Party.cs (tumble, emotes, menu), PartyThrow.cs, PartyGames.cs.
/// </summary>
[MazraaSystem(82)]
[DefaultExecutionOrder(200)]
public partial class Party : MonoBehaviour, INetSection
{
    public static Party Instance { get; private set; }
    public const float TumbleSeconds = 1.5f;
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>The local player is on the ground (no walking, no jumping).</summary>
    public static bool Down => Instance != null && Instance.down > 0f;
    public int Tumbles { get; private set; }

    private float down, safe, scanIn;
    private bool wasFirstPerson;
    private Transform player, stars;
    private StarterAssetsInputs inputs;
    private Quaternion modelRest;
    private Vehicle[] vehicles = new Vehicle[0];
    private readonly Dictionary<Transform, Vector3> last = new Dictionary<Transform, Vector3>();
    private readonly Dictionary<ulong, Transform> friendStars = new Dictionary<ulong, Transform>();
    private readonly Dictionary<ulong, float> friendDown = new Dictionary<ulong, float>();

    private void Awake() { Instance = this; NetWorld.Register(this); }
    private void OnDestroy() { if (Instance == this) Instance = null; HudLines.Status.Remove(GameLine); }
    private void Start()
    {
        NetActions.Register("party", NetPermission.Visitor, Handle, 20f);
        HudLines.Status.Add(GameLine); HudLines.Now(GameLine, 60);
    }
    private void OnEnable() => WorldClock.DayStarted += OnDay;
    private void OnDisable() => WorldClock.DayStarted -= OnDay;

    private bool FindPlayer()
    {
        if (player != null) return true;
        inputs = FindAnyObjectByType<StarterAssetsInputs>();
        player = inputs != null ? inputs.transform : null;
        return player != null;
    }

    /// <summary>Menus, panels, typing, talking, a cutscene: nothing playful happens to you here.</summary>
    public static bool Busy => Time.timeScale == 0f || GameMenu.IsOpen || NetSession.Typing || CutsceneDirector.Busy || BuildMode.IsOpen
        || (UIManager.Instance != null && UIManager.Instance.IsUIOpened) || (VoiceLines.Instance != null && VoiceLines.Instance.Talking);

    private bool OnFoot => FindPlayer() && player.gameObject.activeInHierarchy && Vehicle.Current == null && !AnimalRide.Riding;

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        TickTumble(dt);
        TickThrow(dt);
        TickGames(dt);
        TickMenu();
        TickKeys();
        TickJuice(dt);
    }

    // ------------------------------------------------------------ tumble

    /// <summary>Knock the local player over for a moment: nobody is hurt. False when it may not happen now.</summary>
    public bool Tumble()
    {
        if (!GameSettings.Tumble || down > 0f || safe > 0f || Busy || !OnFoot || held != 0) return false;
        down = TumbleSeconds; safe = TumbleSeconds + 3f; Tumbles++;
        DropInHand();
        wasFirstPerson = ThirdPersonView.Instance != null && !ThirdPersonView.Instance.IsThirdPerson;
        if (wasFirstPerson) ThirdPersonView.SetMode(true);   // so you see yourself go over
        var m = Model; if (m != null) modelRest = m.localRotation;
        if (stars == null) stars = MakeStars(player);
        stars.gameObject.SetActive(true);
        UiSounds.Play("boing");
        if (AmbientAudio.Instance != null) AmbientAudio.Instance.PlayThump(player.position, 0.5f);
        HayLanding();
        NetActions.Do("party", "tumble");
        return true;
    }

    /// <summary>Down next to a hay bale: the bale and you give a soft bounce and the straw flies.</summary>
    private void HayLanding()
    {
        foreach (var x in props)
            if (x.kind == Thing.Bale && !x.broken && !x.heldNow && Flat(x.t.position, player.position) < 2f)
            { Smash.Squash(x.t, 0.4f); Smash.Squash(Model, 0.3f); Puff(x.t.position + Vector3.up * 0.4f, new Color(0.86f, 0.74f, 0.38f)); return; }
    }

    private Transform Model => ThirdPersonView.Instance != null && ThirdPersonView.Instance.Model != null ? ThirdPersonView.Instance.Model.transform : null;

    private static Transform MakeStars(Transform on)
    {
        var t = new GameObject("Stars").transform;
        t.SetParent(on, false); t.localPosition = new Vector3(0f, 1.1f, 0f);
        var mat = Build.Mat(new Color(1f, 0.85f, 0.2f), 0.2f, 0f, new Color(1.6f, 1.2f, 0.2f));
        for (int i = 0; i < 3; i++)
        {
            float a = i * Mathf.PI * 2f / 3f;
            var s = new GameObject("Star").transform; s.SetParent(t, false); s.localPosition = new Vector3(Mathf.Cos(a) * 0.45f, 0f, Mathf.Sin(a) * 0.45f);
            for (int k = 0; k < 3; k++) Build.Part(PrimitiveType.Cube, s, Vector3.zero, new Vector3(0.2f, 0.05f, 0.03f), mat, "Ray", new Vector3(0f, 0f, k * 60f));
        }
        return t;
    }

    /// <summary>Over, a little bounce, and up again (0..1 of the tumble).</summary>
    private static float Lean(float u) => u < 0.25f ? Mathf.Sin(u / 0.25f * Mathf.PI * 0.5f) : u < 0.65f ? 1f + 0.08f * Mathf.Sin((u - 0.25f) * 24f) * (0.65f - u) : Mathf.Cos((u - 0.65f) / 0.35f * Mathf.PI * 0.5f);

    private void TickTumble(float dt)
    {
        safe -= dt;
        foreach (var id in new List<ulong>(friendDown.Keys))
        {
            float left = friendDown[id] - dt; friendDown[id] = left;
            var r = Remote(id); Transform s; friendStars.TryGetValue(id, out s);
            if (r != null)
            {
                r.transform.rotation = Quaternion.Euler(left > 0f ? -85f * Lean(1f - left / TumbleSeconds) : 0f, r.transform.eulerAngles.y, 0f);
                if (s != null) s.Rotate(Vector3.up, 400f * dt, Space.Self);
            }
            if (left <= 0f) { friendDown.Remove(id); if (s != null) Destroy(s.gameObject); friendStars.Remove(id); }
        }
        if (down > 0f)
        {
            down -= dt;
            var m = Model;
            if (m != null) m.localRotation = modelRest * Quaternion.Euler(down > 0f ? -85f * Lean(1f - down / TumbleSeconds) : 0f, 0f, 0f);
            if (stars != null) stars.Rotate(Vector3.up, 400f * dt, Space.Self);
            if (down <= 0f) { if (stars != null) stars.gameObject.SetActive(false); if (wasFirstPerson) ThirdPersonView.SetMode(false); }
            return;
        }
        if (!GameSettings.Tumble || safe > 0f || !OnFoot) return;
        if ((scanIn -= dt) <= 0f) { scanIn = 2f; vehicles = FindObjectsByType<Vehicle>(FindObjectsSortMode.None); }
        Vector3 p = player.position;
        foreach (var v in vehicles)
            if (v != null && v != Vehicle.Current && Moving(v.transform, p, v.BodyHalfExtents.x + 0.5f, v.BodyHalfExtents.z + 0.5f, 2f, dt)) { Tumble(); return; }
        foreach (var a in AnimalBody.All)
            if (a != null && !a.Hidden && !AnimalRide.IsMount(a.transform) && (a.Species.id == "horse" || a.Species.id == "camel" || a.Species.id == "donkey")
                && Moving(a.transform, p, 0.8f, 1.2f, 3f, dt)) { Tumble(); return; }
        var traffic = WorldTraffic.Instance;
        if (traffic != null && traffic.Sim != null)
            foreach (var kv in traffic.Roots)
                if (kv != null && Moving(kv, p, 1.4f, 2.8f, 2f, dt)) { Tumble(); return; }
    }

    /// <summary>t came at least at speed since the last frame and p is inside its footprint, in front of its middle.</summary>
    private bool Moving(Transform t, Vector3 p, float halfX, float halfZ, float speed, float dt)
    {
        Vector3 now = t.position, d = p - now;
        if (d.x * d.x + d.z * d.z > 36f || Mathf.Abs(d.y) > 3f) { last.Remove(t); return false; }
        Vector3 was; bool had = last.TryGetValue(t, out was);
        last[t] = now;
        if (!had) return false;
        Vector3 step = now - was; step.y = 0f;
        float v = step.magnitude / dt;
        if (v < speed || v > 40f) return false;
        Vector3 local = Quaternion.Inverse(t.rotation) * d;
        return Mathf.Abs(local.x) <= halfX && Mathf.Abs(local.z) <= halfZ && Vector3.Dot(step, d) > 0f;
    }

    private static RemotePlayer Remote(ulong id)
    {
        var mp = MultiplayerManager.Instance;
        if (mp != null) foreach (var r in mp.Remotes) if (r != null && r.Id == id) return r;
        return null;
    }

    private void FriendTumbles(ulong id)
    {
        var r = Remote(id); if (r == null || friendDown.ContainsKey(id)) return;
        friendDown[id] = TumbleSeconds; friendStars[id] = MakeStars(r.transform);
    }

    // ------------------------------------------------------------ keys and emotes

    public static readonly string[] EmoteNames = { "Wave", "Dance", "Well done", "Thank you", "Laugh", "Come here", "Sit" };
    private float emote, emoteTime; private int emoteNow;

    private void TickKeys()
    {
        if (emote > 0f) AnimateEmote();
        if (MenuOpen || Busy || !OnFoot || down > 0f) return;
        var kb = Keyboard.current; var pad = Gamepad.current;
        if ((kb != null && kb.digit5Key.wasPressedThisFrame) || (pad != null && pad.dpad.right.wasPressedThisFrame)) OpenWheel();
    }

    public void OpenWheel()
    {
        var items = new List<string>();
        foreach (var e in EmoteNames) items.Add(Loc.Raw(e));
        if (Running) items.Add(Loc.Raw("Stop the game"));
        OpenMenu(Loc.Raw("Show your friends"), items, i => { if (i < EmoteNames.Length) Emote(i); else NetActions.Do("party", "stop"); });
    }

    /// <summary>Do it yourself and, on a shared farm, in front of everybody.</summary>
    public void Emote(int i)
    {
        if (i < 0 || i >= EmoteNames.Length) return;
        emoteNow = i; emote = emoteTime = i == 6 ? 8f : 2.4f;
        if (i == 4) UiSounds.Play("boing");
        if (MultiplayerManager.Instance != null) MultiplayerManager.Instance.SendEmote(i);
    }

    private void AnimateEmote()
    {
        emote -= Time.deltaTime;
        var view = ThirdPersonView.Instance; var m = Model;
        if (view == null || m == null || down > 0f || !OnFoot) { emote = 0f; return; }
        bool moved = inputs != null && inputs.move.sqrMagnitude > 0.01f;
        if (moved) emote = 0f;
        view.Hold = emote > 0f ? (emoteNow == 6 ? "sit" : "emote-yes") : null;
        // dance: a step, a hop and a half turn each beat; laugh: shaking shoulders
        float t = emoteTime - emote;
        bool dance = emoteNow == 1 && emote > 0f, laugh = emoteNow == 4 && emote > 0f;
        m.localRotation = Quaternion.Euler(0f, dance ? Mathf.Sin(t * 5f) * 70f : 0f, dance ? Mathf.Sin(t * 10f) * 8f : laugh ? Mathf.Sin(t * 28f) * 4f : 0f);
    }

    // ------------------------------------------------------------ net

    private string Handle(NetActor who, string[] a)
    {
        if (a.Length == 0) return null;
        switch (a[0])
        {
            case "tumble":
                Count(who.Name, Tally.Falls, 1f); DropLoad(who.Id);
                if (!who.IsLocal) FriendTumbles(who.Id);
                NetWorld.Event("party", "tumble;" + who.Id);
                break;
            case "start": StartGame(a.Length > 1 ? NetText.PI(a[1]) : -1); break;
            case "stop": StopGame(); break;
            case "grab": Grab(who, a.Length > 1 ? a[1] : ""); break;
            case "throw": if (a.Length > 2) Throw(who, V(a[1]), V(a[2])); break;
            case "free": Free(who.Id); break;
            case "catch": { int i = a.Length > 1 ? NetText.PI(a[1]) : -1; if (i >= 0 && i < props.Count) Catch(who, i); } break;
        }
        return null;
    }

    public void OnEvent(string data)
    {
        var p = data.Split(';');
        ulong id; if (p.Length < 2 || !ulong.TryParse(p[1], out id)) return;
        ulong me = NetSession.Backend != null ? NetSession.Backend.LocalId : 0;
        if (p[0] == "tumble" && id != me) FriendTumbles(id);
        else if (p[0] == "smash" && p.Length >= 4) { if (NetSession.IsOnline && !NetSession.IsHost && (int)id < props.Count) { flights.RemoveAll(f => f.prop == props[(int)id]); Shatter((int)id, V(p[2]), V(p[3])); } }
        else if (p[0] == "wsmash" && p.Length >= 4) { if (NetSession.IsOnline && !NetSession.IsHost) RemoteWorld(p[2], V(p[3])); }
        else if (p[0] == "fly" && p.Length >= 5) Launch(NetText.PI(p[2]), V(p[3]), V(p[4]), id);
    }

    private static string S(float f) => f.ToString("0.##", Inv);
    private static float F(string s) { float f; float.TryParse(s, NumberStyles.Float, Inv, out f); return f; }
    private static string S(Vector3 v) => S(v.x) + "," + S(v.y) + "," + S(v.z);
    private static Vector3 V(string s) { var p = s.Split(','); return p.Length == 3 ? new Vector3(F(p[0]), F(p[1]), F(p[2])) : Vector3.zero; }
}
