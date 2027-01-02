using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Pick up and throw: watermelons and two hens by the games board, hay bales and crates, and a friend (who taps jump to get
/// free). The host keeps who holds what; every screen flies the same arc from the same start.
/// </summary>
public partial class Party
{
    public enum Thing { Melon, Hen, Bale, Friend, Pumpkin, Tomato, Jar, Crate, Fence, Sack, Tyre }
    public const int Melons = 6, Hens = 2;
    private class Prop { public Thing kind; public Transform t; public Vector3 home; public ulong holder; public bool heldNow; public float back; public bool broken; }
    private readonly List<Prop> props = new List<Prop>();
    private class Flight { public Prop prop; public Carriable bale; public Vector3 v; public Transform t; public ulong by; public Vector3 from; public float age, hit; }
    private readonly List<Flight> flights = new List<Flight>();
    private int inHand = -1;                 // prop index in my hands
    private ulong held, holding;             // who carries me / whom I carry (player id + 1; 0 = nobody)
    private float heldFor;
    private Flight myFlight;
    public float LastThrow { get; private set; }

    private static ulong Me => NetSession.Backend != null && NetSession.IsOnline ? NetSession.Backend.LocalId : 0;
    public bool HandsFull => inHand >= 0 || holding != 0;
    public Vector3 PropPosition(int i) => i >= 0 && i < props.Count && props[i].t != null ? props[i].t.position : Vector3.zero;
    public int PropCount => props.Count;

    private void MakeProps()
    {
        for (int i = 0; i < Melons + Hens; i++)
        {
            bool melon = i < Melons;
            var home = Build.OnGround(Arena + (melon ? new Vector3(8.5f + (i % 3) * 0.6f, 0f, -12f + (i / 3) * 0.6f) : new Vector3(11f + (i - Melons), 0f, -12f)));
            Transform t;
            if (melon) t = Melon(transform, 0.42f);
            else
            {
                var hen = Actor.Spawn("chicken", 0.45f, false, ActorMode.Remote, home, transform);
                t = hen != null ? hen.transform : Melon(transform, 0.3f);
            }
            t.position = home;
            props.Add(new Prop { kind = melon ? Thing.Melon : Thing.Hen, t = t, home = home });
        }
        MakeYard();
        LoadBroken();
    }

    /// <summary>The yard of things to throw and run over, south of the games field. All of it belongs to the game: no goods,
    /// mission things or anything the player bought is ever here.</summary>
    private static readonly (Thing kind, float x, float z)[] Yard =
    {
        (Thing.Jar, -7f, -12.5f), (Thing.Jar, -6.2f, -12.5f), (Thing.Jar, -5.4f, -12.5f), (Thing.Crate, -3.8f, -12.5f), (Thing.Crate, -2.9f, -12.5f),
        (Thing.Bale, -1.2f, -12.8f), (Thing.Bale, 0.2f, -12.8f), (Thing.Pumpkin, 1.8f, -12.4f), (Thing.Pumpkin, 2.5f, -12.6f),
        (Thing.Tomato, 3.6f, -12.3f), (Thing.Tomato, 3.9f, -12.6f), (Thing.Tomato, 4.2f, -12.3f), (Thing.Sack, 5.4f, -12.6f), (Thing.Tyre, 6.6f, -12.6f),
        (Thing.Fence, -7f, -15f), (Thing.Fence, -5.1f, -15f), (Thing.Fence, -3.2f, -15f),
    };

    private void MakeYard()
    {
        foreach (var y in Yard)
        {
            var home = Build.OnGround(Arena + new Vector3(y.x, 0f, y.z));
            Transform t;
            if (y.kind == Thing.Sack)
            {
                t = new GameObject("Sack").transform; t.SetParent(transform, false);
                var cloth = Build.Mat(new Color(0.76f, 0.64f, 0.44f), 0.05f);
                Bare(Build.Part(PrimitiveType.Sphere, t, new Vector3(0f, 0.26f, 0f), new Vector3(0.52f, 0.52f, 0.46f), cloth, "Body"));
                Bare(Build.Part(PrimitiveType.Sphere, t, new Vector3(0f, 0.54f, 0f), new Vector3(0.16f, 0.16f, 0.14f), cloth, "Neck"));
            }
            else if (y.kind == Thing.Tyre)
            {
                t = new GameObject("Old tyre").transform; t.SetParent(transform, false);
                var rubber = Build.Mat(new Color(0.09f, 0.09f, 0.09f), 0.2f);
                for (int k = 0; k < 10; k++) { float a = k * 36f; Bare(Build.Part(PrimitiveType.Cube, t, new Vector3(Mathf.Sin(a * Mathf.Deg2Rad) * 0.27f, 0.09f, Mathf.Cos(a * Mathf.Deg2Rad) * 0.27f), new Vector3(0.2f, 0.18f, 0.13f), rubber, "Tread", new Vector3(0f, a, 0f))); }
            }
            else if (y.kind == Thing.Jar && MazraaModels.Has(MazraaModels.Zir)) t = Look8(MazraaModels.Zir, 0.65f);
            else if (y.kind == Thing.Crate && MazraaModels.Has("Props/Crates")) t = Look8("Props/Crates", 0.8f);
            else t = Smash.Whole(KindOf(y.kind), transform);
            t.position = home;
            props.Add(new Prop { kind = y.kind, t = t, home = home });
        }
    }

    /// <summary>The finished jar or crate model, scaled to the yard, without colliders.</summary>
    private Transform Look8(string model, float wide)
    {
        var t = new GameObject(model).transform; t.SetParent(transform, false);
        var m = MazraaModels.Spawn(model, t);
        foreach (var c in t.GetComponentsInChildren<Collider>()) Destroy(c);
        Bounds b = PlaceModel.LocalBounds(t);
        if (m != null && b.size.x > 0.05f) { float k = wide / Mathf.Max(b.size.x, b.size.z); m.transform.localScale *= k; m.transform.localPosition = -new Vector3(b.center.x, b.min.y, b.center.z) * k; }
        return t;
    }

    private static void Bare(GameObject g) { var c = g.GetComponent<Collider>(); if (c != null) Destroy(c); }

    private static Smash.Kind KindOf(Thing t) => t == Thing.Pumpkin ? Smash.Kind.Pumpkin : t == Thing.Tomato ? Smash.Kind.Tomato : t == Thing.Jar ? Smash.Kind.Jar
        : t == Thing.Crate ? Smash.Kind.Crate : t == Thing.Bale ? Smash.Kind.Bale : t == Thing.Fence ? Smash.Kind.Fence : Smash.Kind.Melon;

    /// <summary>Only these break. Hens, people, sacks and tyres never do.</summary>
    public static bool Breakable(Thing t) => t == Thing.Melon || t == Thing.Pumpkin || t == Thing.Tomato || t == Thing.Jar || t == Thing.Crate || t == Thing.Bale || t == Thing.Fence;

    public Thing PropKind(int i) => props[i].kind;
    public Transform PropBody(int i) => props[i].t;
    public bool PropBroken(int i) => i >= 0 && i < props.Count && props[i].broken;

    private void SetBroken(int i, bool on)
    {
        var p = props[i]; if (p.broken == on) return;
        p.broken = on;
        if (p.t != null) { p.t.gameObject.SetActive(!on); if (!on) { p.t.position = p.home; p.t.rotation = Quaternion.identity; Smash.Squash(p.t, 0.3f); } }
    }

    private static int Today => WorldClock.Instance != null ? WorldClock.Instance.Day : 1;

    /// <summary>What is broken today stays broken through a save; melons come back by themselves.</summary>
    private void SaveBroken()
    {
        var sb = new System.Text.StringBuilder().Append(Today).Append(';');
        for (int i = 0; i < props.Count; i++) if (props[i].broken && props[i].kind != Thing.Melon) sb.Append(i).Append(',');
        SaveData.SetString("mazraa.smash", sb.ToString());
    }

    private void LoadBroken()
    {
        LoadWorld();
        var p = SaveData.GetString("mazraa.smash", "").Split(';');
        bool today = p.Length == 2 && NetText.PI(p[0]) == Today;
        var list = today ? new HashSet<string>(p[1].Split(',')) : new HashSet<string>();
        for (int i = 0; i < props.Count; i++) SetBroken(i, list.Contains(i.ToString()));
    }

    /// <summary>A new day: the pots and fences are back.</summary>
    private void Mend()
    {
        if (NetSession.IsOnline && !NetSession.IsHost) return;
        for (int i = 0; i < props.Count; i++) SetBroken(i, false);
        worldGone.Clear(); SyncWorld(); SaveWorld();
        SaveBroken(); NetWorld.MarkDirty("party");
    }

    /// <summary>The host (or a lone player) breaks a thing; everybody else is told.</summary>
    public bool Break(int i, Vector3 at, Vector3 vel)
    {
        if (NetSession.IsOnline && !NetSession.IsHost) return false;
        if (i < 0 || i >= props.Count || props[i].broken || props[i].heldNow || !Breakable(props[i].kind)) return false;
        flights.RemoveAll(f => f.prop == props[i]);
        Shatter(i, at, vel);
        if (props[i].kind == Thing.Melon) props[i].back = 6f;
        else SaveBroken();
        NetWorld.Event("party", "smash;" + i + ";" + S(at) + ";" + S(vel));
        NetWorld.MarkDirty("party");
        return true;
    }

    private void Shatter(int i, Vector3 at, Vector3 vel)
    {
        var p = props[i];
        Smash.Burst(KindOf(p.kind), at, p.t.rotation, vel);
        SetBroken(i, true);
        if (p.kind == Thing.Melon) p.back = 6f;
        React(at);
    }

    private static readonly (string en, string ar)[] Laughs = { ("Ha ha! What a splash!", "هههه يا سلام على الطرطشة"), ("That one is juice now!", "هذا صار عصير") };
    private int laughs;

    /// <summary>Whoever is near finds it funny: a camera nudge, a laugh, heads turn.</summary>
    private void React(Vector3 at)
    {
        if (!FindPlayer() || Flat(at, player.position) >= 14f) return;
        Nudge(2f);
        Smash.Laugh(at);
        if (emote <= 0f && down <= 0f && OnFoot && inputs != null && inputs.move.sqrMagnitude < 0.01f) Emote(4);
        bool said = false;
        foreach (var a in FindObjectsByType<Actor>(FindObjectsSortMode.None))
        {
            if (a == null || a.Person == null || Flat(a.transform.position, at) > 10f) continue;
            a.React("emote-yes", 2f);
            var walker = a.GetComponent<TownWalker>(); if (walker != null) walker.Hold(2.5f, player);
            if (said) continue;
            said = true;
            VoiceLines.Say("bump", a.gameObject);
            WorldBark.Say(a.transform, Laughs[laughs++ % Laughs.Length]);
        }
    }

    /// <summary>Vehicles of anybody, moving, over the yard: pots and fences break, sacks and tyres only squash.</summary>
    private void RunOver(float dt)
    {
        if (NetSession.IsOnline && !NetSession.IsHost) return;
        Drives(Vehicle.Current, dt);
        var mp = MultiplayerManager.Instance;
        if (mp != null && NetSession.IsOnline) foreach (var r in mp.Remotes) if (r != null && r.VehicleId.Length > 0) Drives(NetIds.Find<Vehicle>(r.VehicleId), dt);
    }

    private readonly Dictionary<Vehicle, Vector3> drove = new Dictionary<Vehicle, Vector3>();
    private void Drives(Vehicle v, float dt)
    {
        if (v == null) return;
        Vector3 now = v.transform.position, was;
        bool had = drove.TryGetValue(v, out was);
        drove[v] = now;
        if (!had) return;
        Vector3 step = now - was; step.y = 0f;
        float speed = step.magnitude / dt;
        if (speed < 3f || speed > 40f) return;   // a teleport is not a hit
        DrivesWorld(v, now, step, speed, dt);
        if (Flat(now, Arena) > 40f) return;
        var back = Quaternion.Inverse(v.transform.rotation);
        for (int i = 0; i < props.Count; i++)
        {
            var p = props[i];
            if (p.broken || p.heldNow || p.kind == Thing.Hen) continue;
            Vector3 d = back * (p.t.position - now);
            if (Mathf.Abs(d.x) > v.BodyHalfExtents.x + 0.4f || Mathf.Abs(d.z) > v.BodyHalfExtents.z + 0.4f || Mathf.Abs(d.y) > 2.5f) continue;
            if (Breakable(p.kind)) Break(i, p.t.position, step / dt);
            else if (Smash.Squashing == 0) Smash.Squash(p.t, 0.4f);
        }
    }

    /// <summary>Catch a thing in the air: points when it was somebody else's throw.</summary>
    private void Catch(NetActor who, int i)
    {
        var f = flights.Find(x => x.prop == props[i]);
        if (f == null || Holds(who.Id) >= 0 || carrying.ContainsKey(who.Id) || (who.Position - f.t.position).sqrMagnitude > 12f) return;
        flights.Remove(f);
        ulong by = f.by;
        Take(who, i);
        if (by == who.Id) return;
        Count(who.Name, Tally.Clean, 1f);
        if (props[i].kind == Thing.Melon && Now == Game.Toss && State == Phase.Play) Score += 2;
        UiSounds.Play("ui_open");
        CozyFx.Alert(Loc.Display(Loc.Raw("Clean catch!")));
    }

    private void Take(NetActor who, int i)
    {
        props[i].heldNow = true; props[i].holder = who.Id; props[i].back = 0f;
        if (who.IsLocal) inHand = i;
        Smash.Squash(props[i].t, 0.3f);
        NetWorld.MarkDirty("party");
    }

    private static Transform Melon(Transform parent, float size)
    {
        var t = Smash.Whole(Smash.Kind.Melon, parent);
        t.name = "Watermelon"; t.localScale = Vector3.one * (size / 0.42f);
        return t;
    }

    /// <summary>F (pick up / put down) near something of ours; false = leave the key to the hay bales and crates.</summary>
    public bool TryGrabOrDrop()
    {
        if (!OnFoot) return false;
        if (HandsFull) { NetActions.Do("party", "throw", S(Hand()), S(Vector3.zero)); inHand = -1; holding = 0; return true; }
        var life = PlayerLife.Instance;
        if (life != null && life.Carried != null) return false;
        for (int i = flights.Count - 1; i >= 0; i--)
            if (flights[i].prop != null && flights[i].age > 0.25f && (flights[i].t.position - player.position - Vector3.up).sqrMagnitude < 5f)
            { NetActions.Do("party", "catch", NetText.I(props.IndexOf(flights[i].prop))); return true; }
        string what = Near();
        if (what == null) return false;
        NetActions.Do("party", "grab", what);
        return true;
    }

    /// <summary>"p3" a prop, "f2" a friend within reach, or null.</summary>
    private string Near()
    {
        Vector3 p = player.position; float best = 2f; string got = null;
        for (int i = 0; i < props.Count; i++)
            if (!props[i].heldNow && !props[i].broken && props[i].kind != Thing.Fence && (props[i].back <= 0f || props[i].kind != Thing.Melon)) { float d = Flat(props[i].t.position, p); if (d < best) { best = d; got = "p" + i; } }
        var mp = MultiplayerManager.Instance;
        if (mp != null && NetSession.IsOnline) foreach (var r in mp.Remotes) if (r != null && r.VehicleId.Length == 0) { float d = Flat(r.transform.position, p); if (d < best) { best = d; got = "f" + r.Id; } }
        return got;
    }

    private static float Flat(Vector3 a, Vector3 b) { a.y = b.y = 0f; return Vector3.Distance(a, b); }
    private Vector3 Hand() => player.position + player.forward * 0.6f + Vector3.up * 1.1f;

    private void Grab(NetActor who, string what)
    {
        if (what.Length < 2 || Holds(who.Id) >= 0) return;
        if (what[0] == 'p')
        {
            int i = NetText.PI(what.Substring(1));
            if (i < 0 || i >= props.Count || props[i].heldNow || props[i].broken || props[i].kind == Thing.Fence || (who.Position - props[i].t.position).sqrMagnitude > 25f) return;
            Take(who, i);
        }
        else
        {
            ulong id; if (!ulong.TryParse(what.Substring(1), out id) || id == who.Id || carrying.ContainsKey(who.Id) || carrying.ContainsKey(id)) return;
            carrying[who.Id] = id; carriedSince[who.Id] = Time.time;
            if (who.IsLocal) holding = id + 1;
            NetWorld.MarkDirty("party");
        }
    }

    private readonly Dictionary<ulong, ulong> carrying = new Dictionary<ulong, ulong>();   // holder -> friend
    private readonly Dictionary<ulong, float> carriedSince = new Dictionary<ulong, float>();

    private int Holds(ulong id) { for (int i = 0; i < props.Count; i++) if (props[i].heldNow && props[i].holder == id) return i; return -1; }

    private void Free(ulong friend)
    {
        foreach (var kv in new List<KeyValuePair<ulong, ulong>>(carrying))
            if (kv.Value == friend) { carrying.Remove(kv.Key); if (kv.Key == Me) holding = 0; NetWorld.MarkDirty("party"); }
    }

    /// <summary>The attack key with something in your hands: a soft arc where you look. False when your hands are empty.</summary>
    public bool ThrowNow()
    {
        if (!OnFoot) return false;
        var life = PlayerLife.Instance;
        var cam = Camera.main;
        Vector3 aim = cam != null ? cam.transform.forward : player.forward;
        aim.y = Mathf.Clamp(aim.y, -0.2f, 0.6f);
        Vector3 v = aim.normalized * 9f + Vector3.up * 3.5f;
        if (HandsFull) { NetActions.Do("party", "throw", S(Hand()), S(v)); inHand = -1; holding = 0; return true; }
        var c = life != null ? life.Carried : null;
        if (c == null) return false;
        life.LetGo();
        c.transform.SetParent(null, true); c.transform.position = Hand();
        flights.Add(new Flight { bale = c, t = c.transform, v = v * 0.75f, from = player.position, by = Me });
        UiSounds.Play("boing");
        return true;
    }

    private void DropInHand()
    {
        if (HandsFull) { NetActions.Do("party", "throw", S(Hand()), S(Vector3.zero)); inHand = -1; holding = 0; }
    }

    private void Throw(NetActor who, Vector3 from, Vector3 v)
    {
        if ((from - who.Position).sqrMagnitude > 36f) from = who.Position + Vector3.up;
        if (v.magnitude > 14f) v = v.normalized * 14f;
        int i = Holds(who.Id);
        ulong friend = 0;
        int what = -1;
        if (i >= 0) { props[i].heldNow = false; what = i; }
        else if (carrying.TryGetValue(who.Id, out friend)) { carrying.Remove(who.Id); what = props.Count + (int)friend; }
        if (what < 0) return;
        Launch(what, from, v, who.Id);
        NetWorld.Event("party", "fly;" + who.Id + ";" + what + ";" + S(from) + ";" + S(v));
        NetWorld.MarkDirty("party");
    }

    /// <summary>Start an arc: a prop, or (index past the props) a friend; my own client flies me.</summary>
    private void Launch(int what, Vector3 from, Vector3 v, ulong by)
    {
        if (what < 0) return;
        var f = new Flight { v = v, from = from, by = by };
        if (what < props.Count)
        {
            f.prop = props[what]; f.t = f.prop.t; f.prop.heldNow = false; f.prop.back = 0f;
            flights.RemoveAll(x => x.prop == f.prop);
        }
        else
        {
            if ((ulong)(what - props.Count) != Me) return;   // the friend's own pose shows it to us
            held = 0;
            if (!FindPlayer()) return;
            f.t = player; myFlight = f;
        }
        f.t.position = from;
        flights.Add(f);
        if (v.sqrMagnitude > 1f) UiSounds.Play("boing");
        if (f.prop != null && f.prop.kind == Thing.Hen) Smash.Squash(f.t, -0.25f);
    }

    private void TickThrow(float dt)
    {
        if (props.Count == 0) { if (board == null) return; MakeProps(); }
        for (int i = flights.Count - 1; i >= 0; i--)
        {
            var f = flights[i];
            if (f.t == null) { flights.RemoveAt(i); continue; }
            bool hen = f.prop != null && f.prop.kind == Thing.Hen;
            f.age += dt;
            f.v.y -= (hen && f.v.y < 0f ? 2.5f : 9.8f) * dt;
            if (hen && f.v.y < -1.6f) f.v.y = -1.6f;   // flutters down
            f.hit = Mathf.Max(f.hit, f.v.magnitude);
            Vector3 p = f.t.position, q = p + f.v * dt;
            RaycastHit hit;
            Vector3 step = q - p; step.y = 0f;
            if (step.sqrMagnitude > 1e-6f && Physics.Raycast(p + Vector3.up * 0.3f, step.normalized, out hit, step.magnitude + 0.1f, Build.GroundMask, QueryTriggerInteraction.Ignore) && (player == null || !hit.collider.transform.IsChildOf(player)))
            { f.v.x = f.v.z = 0f; q = new Vector3(p.x, q.y, p.z); }
            float ground = Build.GroundNear(new Vector3(q.x, Mathf.Max(p.y, q.y), q.z), 0.3f, 30f).y;
            bool landed = f.v.y <= 0f && q.y <= ground + 0.02f || f.age > 8f;
            if (landed) q.y = ground;
            if (f.prop != null && !hen && f.v.sqrMagnitude > 36f && HitsWorld(q, f.v)) { f.v.x = f.v.z = 0f; q.x = p.x; q.z = p.z; }
            Move(f.t, q);
            if (hen) f.t.rotation = Quaternion.Euler(0f, Mathf.Atan2(f.v.x, f.v.z) * Mathf.Rad2Deg, Mathf.Sin(f.age * 30f) * 25f);
            // a flying watermelon bowls people over
            if (f.prop != null && f.prop.kind == Thing.Melon && f.by != Me && f.v.sqrMagnitude > 9f && OnFoot && Flat(q, player.position) < 0.7f && Mathf.Abs(q.y - player.position.y - 0.8f) < 1.2f) Tumble();
            if (!landed) continue;
            flights.RemoveAt(i);
            Land(f);
        }
        if (NetSession.IsHost || !NetSession.IsOnline)
        {
            inHand = Holds(Me); held = 0; holding = 0;
            foreach (var kv in carrying) { if (kv.Key == Me) holding = kv.Value + 1; if (kv.Value == Me) held = kv.Key + 1; }
        }
        TickHeld(dt);
    }

    private void Move(Transform t, Vector3 to)
    {
        var cc = t == player ? t.GetComponent<CharacterController>() : null;
        if (cc != null) cc.enabled = false;
        t.position = to;
        if (cc != null) cc.enabled = true;
    }

    private void Land(Flight f)
    {
        float far = Flat(f.from, f.t.position);
        if (f.v.sqrMagnitude > 0.01f && f.bale == null && f.prop != null)
        {
            LastThrow = far;
            if (NetSession.IsHost && far > 1.5f) Count(NameOf(f.by), Tally.Throw, far);
            TossLanded(f.prop, f.t.position);
        }
        int at = f.prop != null ? props.IndexOf(f.prop) : -1;
        if (at >= 0 && Breakable(f.prop.kind) && Smash.Breaks(KindOf(f.prop.kind), f.hit) && Break(at, f.t.position, f.v)) return;
        if (f.bale != null) { if (PlayerLife.Instance != null) PlayerLife.Instance.Settle(f.bale, f.t.position, f.t.rotation); }
        else if (f.prop != null)
        {
            f.t.rotation = Quaternion.identity;
            if (f.prop.kind == Thing.Melon) f.prop.back = 6f;
            else if (f.prop.kind == Thing.Hen) { f.prop.back = 4f; UiSounds.Play("boing"); }
            else f.prop.back = 30f;
            Smash.Squash(f.t, f.prop.kind == Thing.Hen ? 0.45f : 0.35f);
        }
        else
        {
            if (f == myFlight) myFlight = null;
            HayLanding();
        }
        if (f.bale != null) Smash.Squash(f.t, 0.3f);
        if (AmbientAudio.Instance != null) AmbientAudio.Instance.PlayThump(f.t.position, 0.3f);
        if (f.v.sqrMagnitude > 1f) Puff(f.t.position + Vector3.up * 0.15f, Dust);
    }

    /// <summary>Held things follow their holder; a thrown melon is back on the pile after a moment.</summary>
    private void TickHeld(float dt)
    {
        for (int i = 0; i < props.Count; i++)
        {
            var p = props[i];
            if (p.heldNow)
            {
                Vector3 at;
                if (p.holder == Me && OnFoot) at = Hand();
                else { var r = Remote(p.holder); if (r == null) { if (NetSession.IsHost) { p.heldNow = false; p.back = 0.1f; if (p.holder == Me) inHand = -1; } continue; } at = r.transform.position + r.transform.forward * 0.6f + Vector3.up * 1.1f; }
                p.t.position = at - Vector3.up * 0.2f;
            }
            else if (p.back > 0f && (p.back -= dt) <= 0f) { if (p.kind == Thing.Melon) SetBroken(i, false); p.t.position = p.home; }
        }
        if (dt > 0f) RunOver(dt);
        if (NetSession.IsHost)
            foreach (var kv in new List<KeyValuePair<ulong, float>>(carriedSince))
                if (carrying.ContainsKey(kv.Key) && (Time.time - kv.Value > 10f || (kv.Key != Me && Remote(kv.Key) == null))) { carrying.Remove(kv.Key); if (kv.Key == Me) holding = 0; NetWorld.MarkDirty("party"); }
        if (held == 0 || !OnFoot) { heldFor = 0f; return; }
        heldFor += dt;
        var holder = Remote(held - 1);
        if (holder == null || heldFor > 10f || inputs.jump || MenuNav.Confirm()) { NetActions.Do("party", "free"); held = 0; inputs.jump = false; return; }
        Move(player, holder.transform.position + Vector3.up * 1.9f);
    }

    private static string NameOf(ulong id)
    {
        var mp = MultiplayerManager.Instance;
        string n;
        return mp != null && mp.Players.TryGetValue(id, out n) ? n : "";
    }
}
