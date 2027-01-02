using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The farm games by the gate: short rounds for one to four, together against a neighbour's score and the farm's record.
/// The host moves everything and counts; guests draw what the "party" section says. Coins have a daily limit.
/// </summary>
public partial class Party
{
    public enum Game { None = -1, Chickens, Delivery, Toss, Football, Race }
    public enum Phase { None, Count, Play, Result }
    public enum Tally { Falls, Throw, Lost, Clean }
    public static readonly string[] GameNames = { "Catch the chickens", "Wobbly delivery", "Watermelon toss", "Tractor football", "Race round the posts" };
    private static readonly string[] Hints = { "Run after them", "Drive gently to the finish", "Pick up a melon and throw it at the rings", "Push the giant ball into a goal", "Pass the flags in order, on foot or in the saddle" };
    private static readonly float[] Length = { 90f, 90f, 60f, 90f, 90f };
    private static readonly int[] Neighbour = { 4, 8, 10, 2, 35 };   // the race is a time in seconds: less is better
    public const int Chickens = 5, Flags = 6, Load = 6;

    public Game Now { get; private set; } = Game.None;
    public Phase State { get; private set; }
    public float Time_ { get; private set; }
    public int Score { get; private set; }
    public int Lost { get; private set; }
    public int Record { get; private set; }
    public int LastPrize { get; private set; }
    public bool Running => State == Phase.Count || State == Phase.Play;
    public Vector3 Arena { get; private set; }

    public readonly List<Vector3> Points = new List<Vector3>();                   // chickens, or the ball
    public readonly Dictionary<ulong, int> Per = new Dictionary<ulong, int>();    // melons on the head, or the next flag
    private Vector3 ballV;
    private readonly List<Transform> things = new List<Transform>();
    private readonly Dictionary<ulong, Transform> stacks = new Dictionary<ulong, Transform>();
    private Transform look, board, flag;
    private Game lookOf = Game.None;
    private Phase shown;
    private struct Who { public ulong id; public string name; public Vector3 pos; public float speed; public bool vehicle; public float size, yaw; }
    private readonly List<Who> who = new List<Who>();
    private readonly Dictionary<ulong, Vector3> was = new Dictionary<ulong, Vector3>();

    private Vector3 At(float x, float z) => Build.OnGround(Arena + new Vector3(x, 0f, z));
    private float seatAt;
    private Vector3 Target => At(9.5f, -3f);
    public Vector3 FlagAt(int i) { float a = i * Mathf.PI * 2f / Flags; return At(Mathf.Sin(a) * 15f, -Mathf.Cos(a) * 9f); }

    private void MakeBoard()
    {
        Arena = Build.OnGround(new Vector3(-23.5f, 0f, 80f));
        board = new GameObject("Farm games board").transform; board.SetParent(transform, false);
        board.position = Build.OnGround(new Vector3(-10f, 0f, 64f));   // on the edge of the pitch, clear of the palms by the road
        SignBoard.Stand(board, Vector3.zero, 180f, "Farm games", 1.8f, 0.8f, 1.5f, new Color(0.55f, 0.2f, 0.12f));
        var col = board.gameObject.AddComponent<BoxCollider>(); col.center = new Vector3(0f, 0.95f, 0f); col.size = new Vector3(2f, 1.9f, 0.5f);
        board.gameObject.layer = 7;
        var p = board.gameObject.AddComponent<CozyProp>();
        p.prompt = () => Loc.T("[E] Farm games");
        p.use = OpenBoard;
    }

    public void OpenBoard()
    {
        var items = new List<string>();
        if (Running) items.Add(Loc.Raw("Stop the game"));
        else for (int i = 0; i < GameNames.Length; i++)
        {
            int best = SaveData.GetInt("mazraa.party.best" + i, 0);
            items.Add(Loc.Raw(GameNames[i]) + (best > 0 ? "  (" + string.Format(Loc.Raw("record {0}"), best) + ")" : ""));
        }
        OpenMenu(Loc.Raw("Farm games"), items, i => NetActions.Do("party", Running ? "stop" : "start", NetText.I(i)));
    }

    // ------------------------------------------------------------ rules (host)

    private void Players()
    {
        who.Clear();
        var v = Vehicle.Current;
        var mp = MultiplayerManager.Instance;
        if (v != null) who.Add(new Who { id = Me, name = mp != null ? NameOf(Me) : "", pos = v.transform.position, yaw = v.transform.eulerAngles.y, vehicle = true, size = 2.2f });
        else if (FindPlayer()) who.Add(new Who { id = Me, name = NameOf(Me), pos = player.position, size = 0.5f });
        if (mp != null && NetSession.IsOnline) foreach (var r in mp.Remotes)
        {
            if (r == null) continue;
            var car = r.VehicleId.Length > 0 ? NetIds.Find<Vehicle>(r.VehicleId) : null;
            who.Add(new Who { id = r.Id, name = r.PlayerName, pos = car != null ? car.transform.position : r.transform.position, yaw = car != null ? car.transform.eulerAngles.y : 0f, vehicle = car != null, size = car != null ? 2.2f : 0.5f });
        }
    }

    private void Speeds(float dt)
    {
        for (int i = 0; i < who.Count; i++)
        {
            var w = who[i]; Vector3 last_;
            if (was.TryGetValue(w.id, out last_)) w.speed = Mathf.Min(30f, Flat(w.pos, last_) / dt);
            who[i] = w;
        }
    }

    public void StartGame(int i)
    {
        if (!NetSession.IsHost && NetSession.IsOnline) return;
        if (i < 0 || i >= GameNames.Length || Running || board == null) return;
        Now = (Game)i; State = Phase.Count; Time_ = 3f; Score = 0; Lost = 0; LastPrize = 0;
        Record = SaveData.GetInt("mazraa.party.best" + i, 0);
        Remember(Vehicle.Current != null ? Vehicle.Current : Now == Game.Delivery ? (Vehicle)FarmTruck.Instance : null);
        Points.Clear(); Per.Clear(); was.Clear(); yawWas.Clear(); spillWait.Clear(); ballV = Vector3.zero;
        Players();
        if (Now == Game.Chickens) for (int k = 0; k < Chickens; k++) Points.Add(At(Mathf.Sin(k * 1.26f) * 5f, Mathf.Cos(k * 1.26f) * 5f));
        if (Now == Game.Football) Points.Add(At(0f, 0f));
        if (Now == Game.Delivery) foreach (var w in who) Per[w.id] = who.Count == 1 ? Load + 3 : Load;
        if (Now == Game.Race) foreach (var w in who) Per[w.id] = 0;
        if (Now == Game.Delivery) Line();
        UiSounds.Play("boing");
        NetWorld.MarkDirty("party");
    }

    /// <summary>Your own vehicle (or the farm truck) to the start line, you in the seat. No vehicle: the melons go on your head.</summary>
    private void Line()
    {
        var v = Vehicle.Current != null ? Vehicle.Current : (Vehicle)FarmTruck.Instance;
        if (v == null || v.RemoteDriven) return;
        v.RescueTo(At(-13f, 0f), 90f);
        if (Vehicle.Current == null && OnFoot) v.Interact();
    }

    private Vehicle parked; private Vector3 parkedAt; private float parkedYaw; private Phase roundPhase;

    /// <summary>Where the vehicle of this round stood before it (the first word counts: not the start line).</summary>
    private void Remember(Vehicle v) { if (parked == null && v != null && !v.RemoteDriven) { parked = v; parkedAt = v.transform.position; parkedYaw = v.transform.eulerAngles.y; } }

    /// <summary>The round is over (every player's own machine): the vehicle goes back where it was, you stand by the board.</summary>
    private void AfterRound()
    {
        bool here = Vehicle.Current != null ? Flat(Vehicle.Current.transform.position, Arena) < 60f : FindPlayer() && Flat(player.position, Arena) < 60f;
        if (parked != null && !parked.RemoteDriven)
        {
            if (Vehicle.Current == parked) parked.Exit();
            parked.RescueTo(parkedAt, parkedYaw);
        }
        parked = null;
        if (!here || board == null || Vehicle.Current != null || !FindPlayer()) return;
        var cc = player.GetComponent<CharacterController>(); if (cc != null) cc.enabled = false;
        player.position = Build.OnGround(board.position + new Vector3(0f, 0f, -1.8f), 0.05f); player.rotation = Quaternion.identity;
        if (cc != null) cc.enabled = true;
    }

    public void StopGame()
    {
        if (!NetSession.IsHost && NetSession.IsOnline) return;
        Now = Game.None; State = Phase.None; Points.Clear(); Per.Clear();
        NetWorld.MarkDirty("party");
    }

    private void Rules(float dt)
    {
        if (State == Phase.None) return;
        Time_ -= dt;
        if (State == Phase.Result) { if (Time_ <= 0f) StopGame(); return; }
        Players(); Speeds(dt); step_ = dt;
        bool near = false; foreach (var w in who) near |= Flat(w.pos, Arena) < 90f;
        if (!near) { StopGame(); return; }   // everybody went home
        if (State == Phase.Count)
        {
            if (Time_ <= 0f) { State = Phase.Play; Time_ = Length[(int)Now]; UiSounds.Play("ui_open"); }
        }
        else
        {
            switch (Now)
            {
                case Game.Chickens: ChickenRules(dt); break;
                case Game.Delivery: DeliveryRules(); break;
                case Game.Football: BallRules(dt); break;
                case Game.Race: RaceRules(); break;
            }
            if (State == Phase.Play && Time_ <= 0f) Finish();
        }
        was.Clear(); foreach (var w in who) was[w.id] = w.pos;
    }

    private void ChickenRules(float dt)
    {
        for (int i = Points.Count - 1; i >= 0; i--)
        {
            Vector3 c = Points[i], away = Vector3.zero; float nearest = 99f;
            foreach (var w in who) { float d = Flat(w.pos, c); if (d < nearest) { nearest = d; away = c - w.pos; } }
            if (nearest < (who.Count > 0 ? 1.1f : 0f)) { Points.RemoveAt(i); Score++; UiSounds.Play("boing"); continue; }
            if (nearest < 6f)
            {
                away.y = 0f;
                float side = Mathf.Sin((Length[0] - Time_) * 3f + i * 2f);
                away = away.normalized + Vector3.Cross(Vector3.up, away.normalized) * side * 0.8f;
                // slower than a running player, and it tires as the round goes on
                c += away.normalized * (2.4f + 1.2f * Time_ / Length[0]) * dt;
                Vector3 off = c - Arena; off.x = Mathf.Clamp(off.x, -13f, 13f); off.z = Mathf.Clamp(off.z, -9f, 9f);
                Points[i] = At(off.x, off.z);
            }
        }
        if (Points.Count == 0) Finish();
    }

    public static readonly float[] Bumps = { -6f, -0.5f, 5f };
    private readonly Dictionary<ulong, float> spillWait = new Dictionary<ulong, float>(), yawWas = new Dictionary<ulong, float>();
    public const float Finish_ = 11f;
    private float step_ = 0.02f;
    private void DeliveryRules()
    {
        foreach (var w in who)
        {
            int n; Vector3 before;
            if (!Per.TryGetValue(w.id, out n) || n <= 0 || !was.TryGetValue(w.id, out before)) continue;
            float limit = w.vehicle ? 3f : MoveFeel.WalkSpeed + 0.8f;
            foreach (var b in Bumps)
                if ((before.x - Arena.x - b) * (w.pos.x - Arena.x - b) < 0f && Mathf.Abs(w.pos.z - Arena.z) < 5f && w.speed > limit) { Spill(w.id, w.name, 2); break; }
            // a hard turn throws one out
            float yaw, wait, turn = 0f; spillWait.TryGetValue(w.id, out wait);
            if (yawWas.TryGetValue(w.id, out yaw)) turn = Mathf.Abs(Mathf.DeltaAngle(yaw, w.yaw)) * Mathf.Deg2Rad / Mathf.Max(0.001f, step_);
            yawWas[w.id] = w.yaw; spillWait[w.id] = wait - step_;
            if (w.vehicle && wait <= 0f && turn * w.speed > 3.5f) { Spill(w.id, w.name, 1); spillWait[w.id] = 1.2f; }
            if (Flat(w.pos, At(Finish_, 0f)) < 3.5f)
            {
                n = Per[w.id]; Score += n; Per[w.id] = 0; UiSounds.Play("boing");
                if (n >= Load) Count(w.name, Tally.Clean, 1f);
            }
        }
        bool left = false; foreach (var kv in Per) left |= kv.Value > 0;
        if (!left) Finish();
    }

    private void Spill(ulong id, string name, int eggs)
    {
        int n; if (!Per.TryGetValue(id, out n) || n <= 0) return;
        int gone = Mathf.Min(n, eggs);
        Per[id] = n - gone; Lost += gone; Count(name, Tally.Lost, gone);
        UiSounds.Play("boing");
        NetWorld.MarkDirty("party");
    }

    private void DropLoad(ulong id) { if (Now == Game.Delivery && State == Phase.Play && (NetSession.IsHost || !NetSession.IsOnline)) Spill(id, NameOf(id), 2); }

    private void BallRules(float dt)
    {
        if (Points.Count == 0) return;
        Vector3 b = Points[0];
        foreach (var w in who)
        {
            Vector3 d = b - w.pos; d.y = 0f;
            if (d.magnitude > 1.1f + w.size) continue;
            float push = Mathf.Max(2.5f, w.speed * 1.25f + 1f);
            if (Vector3.Dot(ballV, d.normalized) < push) { if (ballV.sqrMagnitude < 1f) Puff(b, Dust); ballV = d.normalized * push; }
        }
        b += ballV * dt;
        ballV *= Mathf.Exp(-0.7f * dt);
        Vector3 off = b - Arena;
        if (Mathf.Abs(off.x) > 14f && Mathf.Abs(off.z) < 3f) { Score++; Puff(b + Vector3.up, Gold); UiSounds.Play("boing"); off = Vector3.zero; ballV = Vector3.zero; }
        if (Mathf.Abs(off.x) > 14f) { ballV.x = -ballV.x * 0.7f; off.x = Mathf.Sign(off.x) * 14f; }
        if (Mathf.Abs(off.z) > 9f) { ballV.z = -ballV.z * 0.7f; off.z = Mathf.Sign(off.z) * 9f; }
        Points[0] = At(off.x, off.z);
    }

    private void RaceRules()
    {
        foreach (var w in who)
        {
            int n; if (!Per.TryGetValue(w.id, out n)) continue;
            // the last one is the start again
            if (Flat(w.pos, FlagAt((n + 1) % Flags)) > 3.5f) continue;
            Per[w.id] = ++n; UiSounds.Play("ui_click"); NetWorld.MarkDirty("party");
            if (n >= Flags) { Score = Mathf.Max(1, Mathf.RoundToInt(Length[4] - Time_)); Count(w.name, Tally.Clean, w.vehicle ? 1f : 0f); Finish(); return; }
        }
    }

    private void TossLanded(Prop p, Vector3 at)
    {
        if (p.kind != Thing.Melon || Now != Game.Toss || State != Phase.Play || (NetSession.IsOnline && !NetSession.IsHost)) return;
        float d = Flat(at, Target);
        int got = d < 1f ? 3 : d < 2f ? 2 : d < 3.2f ? 1 : 0;
        if (got == 0) return;
        Score += got; UiSounds.Play("boing"); NetWorld.MarkDirty("party");
    }

    private bool Better(int score) => score > 0 && (Record == 0 || (Now == Game.Race ? score < Record : score > Record));

    /// <summary>The last seconds of a round (robot pictures of the result).</summary>
    public void Hurry() { if (State == Phase.Play && Time_ > 1f) Time_ = 1f; }

    private void Finish()
    {
        int i = (int)Now;
        State = Phase.Result; Time_ = 15f;
        if (Better(Score)) { Record = Score; SaveData.SetInt("mazraa.party.best" + i, Score); }
        bool won = Score > 0 && (Now == Game.Race ? Score <= Neighbour[i] : Score >= Neighbour[i]);
        LastPrize = Pay(Score <= 0 ? 0 : Prices.Reward(won ? 120 : 40));
        SaveData.Save();
        UiSounds.Play("ui_open");
        NetWorld.MarkDirty("party");
    }

    public static int DailyCap => Prices.Reward(300);
    private int Pay(int prize)
    {
        var eco = EconomyManager.Instance;
        if (eco == null || prize <= 0) return 0;
        int day = WorldClock.Instance != null ? WorldClock.Instance.Day : 1;
        int paid = SaveData.GetInt("mazraa.party.day", 0) == day ? SaveData.GetInt("mazraa.party.paid", 0) : 0;
        prize = Mathf.Clamp(prize, 0, DailyCap - paid);
        if (prize <= 0) return 0;
        using (Ledger.As(Ledger.Rewards)) eco.AddMoney(prize);
        SaveData.SetInt("mazraa.party.day", day); SaveData.SetInt("mazraa.party.paid", paid + prize);
        return prize;
    }

    // ------------------------------------------------------------ what everybody sees

    private string GameLine() => held != 0 ? Loc.T("A friend picked you up! Jump to get free") : null;

    private void TickGames(float dt)
    {
        if (board == null)
        {
            if (OpenWorld.Instance == null || !OpenWorld.Instance.IsBuilt) return;
            MakeBoard();
        }
        if (NetSession.IsHost || !NetSession.IsOnline) Rules(dt);
        if (State != roundPhase)
        {
            if (State == Phase.Count || State == Phase.Play) Remember(Vehicle.Current);
            else if (roundPhase == Phase.Count || roundPhase == Phase.Play) AfterRound();
            roundPhase = State;
        }
        // the board is put up while the world is still being made: it stays on whatever ground is there now
        if ((seatAt -= dt) <= 0f)
        {
            seatAt = 2f;
            var own = board.GetComponent<Collider>(); own.enabled = false;
            board.position = Build.OnGround(new Vector3(-10f, 0f, 64f)); own.enabled = true;
        }
        if (lookOf != Now) MakeLook();
        // the result card waits for a menu or a film to end (a neighbour talking must not swallow it)
        if (State != shown && (State != Phase.Result || !(GameMenu.IsOpen || CutsceneDirector.Busy || UIManager.Instance != null && UIManager.Instance.IsUIOpened)))
        {
            shown = State;
            if (State == Phase.Result) ResultCard();
        }
        TickHud(dt);
        if (look == null) return;
        Cheer(dt);
        for (int i = 0; i < things.Count; i++)
        {
            var t = things[i];
            if (t == null) continue;
            bool on = i < Points.Count;
            if (t.gameObject.activeSelf != on) { if (!on) Puff(t.position + Vector3.up * 0.3f, Gold); t.gameObject.SetActive(on); }
            if (!on) continue;
            Vector3 d = Points[i] - t.position;
            if (Now == Game.Football) t.Rotate(Vector3.Cross(Vector3.up, d), d.magnitude * 52f, Space.World);
            else if (d.x * d.x + d.z * d.z > 1e-5f) t.rotation = Quaternion.LookRotation(new Vector3(d.x, 0f, d.z));
            t.position = Vector3.Lerp(t.position, Points[i], 1f - Mathf.Exp(-15f * dt));
        }
        ulong me = Me;
        if (Now == Game.Delivery) Stacks();
        if (flag != null) { int n; flag.gameObject.SetActive(Running && Per.TryGetValue(me, out n)); if (Per.TryGetValue(me, out n)) flag.position = FlagAt((n + 1) % Flags) + Vector3.up * (3f + Mathf.Sin(Time.time * 4f) * 0.25f); }
    }

    /// <summary>The melons in the truck bed (or wobbling on the head of somebody without a vehicle).</summary>
    private void Stacks()
    {
        foreach (var kv in Per)
        {
            Transform s;
            if (!stacks.TryGetValue(kv.Key, out s) || s == null)
            {
                s = new GameObject("Load").transform; s.SetParent(look, false);
                for (int k = 0; k < Load + 3; k++) Melon(s, 0.42f);
                stacks[kv.Key] = s;
            }
            Vehicle car = null; Transform body = null;
            if (kv.Key == Me) { car = Vehicle.Current; body = car != null ? car.transform : player; }
            else { var r = Remote(kv.Key); if (r != null) { car = r.VehicleId.Length > 0 ? NetIds.Find<Vehicle>(r.VehicleId) : null; body = car != null ? car.transform : r.transform; } }
            if (body == null) continue;
            // in the bed: its own floor and size, so the melons stay between the boards of any vehicle
            Transform bed = car != null ? car.cargoRoot : null;
            Vector3 room = car != null ? BedLoad.SizeOf(car.Def) : Vector3.zero;
            float dx = Mathf.Clamp((room.x - 0.44f) * 0.5f, 0f, 0.46f), dz = Mathf.Clamp(room.z - 0.44f, 0f, 0.52f);
            for (int k = 0; k < s.childCount; k++)
            {
                var m = s.GetChild(k);
                m.gameObject.SetActive(Running && k < kv.Value);
                float jig = Mathf.Sin(Time.time * 9f + k * 2.1f);
                m.localPosition = car != null ? new Vector3((k % 3 - 1) * dx + jig * 0.01f, 0.22f + k / 6 * 0.3f + Mathf.Abs(jig) * 0.03f, (k % 6 / 3 - 0.5f) * dz)
                    : new Vector3((k % 2) * 0.2f - 0.1f + jig * 0.01f * k, k / 2 * 0.3f, 0f);
                m.localRotation = Quaternion.Euler(0f, k * 47f, car != null ? jig * 8f : 0f);
                float soft = jig * 0.07f;
                m.localScale = new Vector3(1f - soft, 1f + soft, 1f - soft);
            }
            if (car == null) { s.position = body.position + Vector3.up * 2f; s.rotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 7f) * 8f); }
            else
            {
                s.position = bed != null ? bed.position : body.TransformPoint(new Vector3(0f, 0.6f, -1.2f));
                s.rotation = body.rotation;
            }
        }
    }

    private Transform Load_(ulong id) { Transform s; return stacks.TryGetValue(id, out s) ? s : null; }

    // ------------------------------------------------------------ the day's funny titles

    private readonly Dictionary<string, float>[] tally = { new Dictionary<string, float>(), new Dictionary<string, float>(), new Dictionary<string, float>(), new Dictionary<string, float>() };
    private readonly List<string> titles = new List<string>();
    /// <summary>Yesterday's titles, translated and not shaped.</summary>
    public IReadOnlyList<string> Titles => titles;

    public void Count(string name, Tally t, float v)
    {
        if (v <= 0f || (NetSession.IsOnline && !NetSession.IsHost)) return;
        float old; tally[(int)t].TryGetValue(name ?? "", out old);
        tally[(int)t][name ?? ""] = t == Tally.Throw ? Mathf.Max(old, v) : old + v;
    }

    private static readonly string[] TitleText = { "Star gazer of the day: {0} ({1} tumbles)", "Strongest arm: {0} ({1} m throw)", "Melon gardener: {0} ({1} spilled)", "Steady hands: {0} ({1} clean runs)" };

    private void OnDay(int day)
    {
        Mend();
        titles.Clear();
        foreach (int t in new[] { (int)Tally.Throw, (int)Tally.Falls, (int)Tally.Clean, (int)Tally.Lost })
        {
            string best = null; float top = 0f;
            foreach (var kv in tally[t]) if (kv.Value > top) { top = kv.Value; best = kv.Key; }
            if (best != null && titles.Count < 3) titles.Add(string.Format(Loc.Raw(TitleText[t]), best.Length > 0 ? best : Loc.Raw("You"), Mathf.RoundToInt(top)));
            tally[t].Clear();
        }
    }

    // ------------------------------------------------------------ sync

    string INetSection.Id => "party";
    float INetSection.Every => 0.15f;

    public string Capture()
    {
        var sb = new System.Text.StringBuilder();
        sb.Append((int)Now).Append(';').Append((int)State).Append(';').Append(S(Mathf.Ceil(Time_ * 2f) * 0.5f)).Append(';').Append(Score).Append(';').Append(Lost).Append(';').Append(Record).Append(';').Append(LastPrize).Append('|');
        foreach (var p in Points) sb.Append(S(p)).Append('/');
        sb.Append('|'); foreach (var kv in Per) sb.Append(kv.Key).Append(':').Append(kv.Value).Append('/');
        sb.Append('|'); for (int i = 0; i < props.Count; i++) if (props[i].heldNow) sb.Append(i).Append(':').Append(props[i].holder).Append('/');
        sb.Append('|'); foreach (var kv in carrying) sb.Append(kv.Key).Append(':').Append(kv.Value).Append('/');
        sb.Append('|'); for (int i = 0; i < props.Count; i++) if (props[i].broken) sb.Append(i).Append('/');
        sb.Append('|').Append(worldText);
        return sb.ToString();
    }

    public void Apply(string data)
    {
        var p = data.Split('|'); if (p.Length < 5) return;
        var h = p[0].Split(';'); if (h.Length < 7) return;
        Now = (Game)Mathf.Clamp(NetText.PI(h[0]), -1, GameNames.Length - 1); State = (Phase)Mathf.Clamp(NetText.PI(h[1]), 0, 3); Time_ = F(h[2]);
        Score = NetText.PI(h[3]); Lost = NetText.PI(h[4]); Record = NetText.PI(h[5]); LastPrize = NetText.PI(h[6]);
        Points.Clear(); foreach (var s in p[1].Split('/')) if (s.Length > 0) Points.Add(V(s));
        Per.Clear(); foreach (var kv in Pairs(p[2])) Per[kv.Key] = (int)kv.Value;
        ulong me = Me; inHand = -1; held = 0; holding = 0;
        foreach (var x in props) x.heldNow = false;
        if (p.Length > 5) { var gone = new HashSet<string>(p[5].Split('/')); for (int i = 0; i < props.Count; i++) SetBroken(i, gone.Contains(i.ToString())); }
        if (p.Length > 6) SetWorld(p[6]);
        foreach (var kv in Pairs(p[3])) { int i = (int)kv.Key; if (i < props.Count) { flights.RemoveAll(f => f.prop == props[i]); props[i].heldNow = true; props[i].holder = kv.Value; props[i].back = 0f; if (kv.Value == me) inHand = i; } }
        foreach (var kv in Pairs(p[4])) { if (kv.Key == me) holding = kv.Value + 1; if (kv.Value == me) held = kv.Key + 1; }
    }

    private static IEnumerable<KeyValuePair<ulong, ulong>> Pairs(string s)
    {
        foreach (var part in s.Split('/'))
        {
            var kv = part.Split(':'); ulong a, b;
            if (kv.Length == 2 && ulong.TryParse(kv[0], out a) && ulong.TryParse(kv[1], out b)) yield return new KeyValuePair<ulong, ulong>(a, b);
        }
    }

    public void RestoreLocal() { Now = Game.None; State = Phase.None; Points.Clear(); Per.Clear(); inHand = -1; held = holding = 0; carrying.Clear(); foreach (var x in props) x.heldNow = false; LoadBroken(); }
}
