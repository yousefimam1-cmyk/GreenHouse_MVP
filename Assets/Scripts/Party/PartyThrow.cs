using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Pick up and throw: watermelons and two hens by the games board, hay bales and crates, and a friend (who taps jump to get
/// free). The host keeps who holds what; every screen flies the same arc from the same start.
/// </summary>
public partial class Party
{
    public enum Thing { Melon, Hen, Bale, Friend }
    public const int Melons = 6, Hens = 2;
    private class Prop { public Thing kind; public Transform t; public Vector3 home; public ulong holder; public bool heldNow; public float back; }
    private readonly List<Prop> props = new List<Prop>();
    private class Flight { public Prop prop; public Carriable bale; public Vector3 v; public Transform t; public ulong by; public Vector3 from; public float age; }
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
    }

    private static Transform Melon(Transform parent, float size)
    {
        var go = new GameObject("Watermelon").transform; go.SetParent(parent, false);
        var dark = Build.Mat(new Color(0.12f, 0.36f, 0.14f), 0.4f); var light = Build.Mat(new Color(0.36f, 0.62f, 0.24f), 0.4f);
        Build.Part(PrimitiveType.Sphere, go, new Vector3(0f, size * 0.5f, 0f), new Vector3(size, size, size * 1.25f), dark, "Skin");
        for (int i = -1; i <= 1; i++) Build.Part(PrimitiveType.Sphere, go, new Vector3(i * size * 0.26f, size * 0.5f, 0f), new Vector3(size * 0.16f, size * (i == 0 ? 1.02f : 0.9f), size * 1.27f), light, "Stripe");
        return go;
    }

    /// <summary>F (pick up / put down) near something of ours; false = leave the key to the hay bales and crates.</summary>
    public bool TryGrabOrDrop()
    {
        if (!OnFoot) return false;
        if (HandsFull) { NetActions.Do("party", "throw", S(Hand()), S(Vector3.zero)); inHand = -1; holding = 0; return true; }
        var life = PlayerLife.Instance;
        if (life != null && life.Carried != null) return false;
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
            if (!props[i].heldNow && props[i].back <= 0f) { float d = Flat(props[i].t.position, p); if (d < best) { best = d; got = "p" + i; } }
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
            if (i < 0 || i >= props.Count || props[i].heldNow || (who.Position - props[i].t.position).sqrMagnitude > 25f) return;
            props[i].heldNow = true; props[i].holder = who.Id;
            if (who.IsLocal) inHand = i;
            NetWorld.MarkDirty("party");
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
            Vector3 p = f.t.position, q = p + f.v * dt;
            RaycastHit hit;
            Vector3 step = q - p; step.y = 0f;
            if (step.sqrMagnitude > 1e-6f && Physics.Raycast(p + Vector3.up * 0.3f, step.normalized, out hit, step.magnitude + 0.1f, Build.GroundMask, QueryTriggerInteraction.Ignore) && (player == null || !hit.collider.transform.IsChildOf(player)))
            { f.v.x = f.v.z = 0f; q = new Vector3(p.x, q.y, p.z); }
            float ground = Build.GroundNear(new Vector3(q.x, Mathf.Max(p.y, q.y), q.z), 0.3f, 30f).y;
            bool landed = f.v.y <= 0f && q.y <= ground + 0.02f || f.age > 8f;
            if (landed) q.y = ground;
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
        if (f.bale != null) { if (PlayerLife.Instance != null) PlayerLife.Instance.Settle(f.bale, f.t.position, f.t.rotation); }
        else if (f.prop != null)
        {
            f.t.rotation = Quaternion.identity;
            if (f.prop.kind == Thing.Melon) f.prop.back = 6f;
            else { f.prop.back = 4f; UiSounds.Play("boing"); }
        }
        else if (f == myFlight) myFlight = null;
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
            else if (p.back > 0f && (p.back -= dt) <= 0f) p.t.position = p.home;
        }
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
