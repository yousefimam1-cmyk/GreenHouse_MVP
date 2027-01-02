using System.Collections.Generic;
using UnityEngine;

public enum ActorMode { Wander, FollowPlayer, Fly, Stand, Driver, Worker, Remote }   // Remote: moved by RemotePlayer (co-op)

/// <summary>
/// Animated ambient life (CC0 models with legacy animation clips): wandering animals and people, a dog that
/// follows you, birds circling, shopkeepers, field workers, and a driver that appears in the cab while you drive.
/// Clips are picked by keyword (walk, run, idle, fly, drive, pick-up, emote-yes), so any similar model works.
/// </summary>
public class Actor : MonoBehaviour
{
    public ActorMode mode;
    public Vector3 home;
    public float radius = 8f, speed = 1.2f, flyHeight = 25f;
    public Vehicle vehicle;            // Driver mode
    /// <summary>Dog, cat, horse, eagle... (not a person): flees when bumped or startled (NpcBump).</summary>
    public bool IsAnimal;
    /// <summary>The player's pets (saluki, cat): never hidden by Settings > Ambient life, kept near the player by PetSystem.</summary>
    public bool IsPet;
    /// <summary>FollowPlayer: distance (m) it settles at next to the leader.</summary>
    public float followNear = 4.2f;
    /// <summary>A pet PetSystem moves itself (riding along, or on its way to the farm gate).</summary>
    public bool Held;
    private int act; private float actTime, actWait = 5f;

    private Animation anim;
    private readonly Dictionary<string, string> clips = new Dictionary<string, string>();
    private string playing;
    private Vector3 target;
    private float wait, angle;
    private GameObject model;

    public static Actor Spawn(string modelName, float size, bool byHeight, ActorMode mode, Vector3 pos, Transform parent = null)
    {
        var go = new GameObject("Actor " + modelName);
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.position = pos;
        // our own animals (Resources/Models/Animals): real size, code-driven gaits, levels of detail
        var body = AnimalBody.TryAttach(go, modelName, (Mathf.RoundToInt(pos.x * 7f + pos.z * 13f) + spawned++) & 0x7fff);
        if (body != null)
        {
            var animal = Attach(go, body.Model, mode, true);
            animal.Body = body; body.OnGround = mode != ActorMode.Fly;
            return animal;
        }
        var m = byHeight ? Build.TryModelHeight(modelName, go.transform, size) : Build.TryModel(modelName, go.transform, size, 0f);
        if (m == null) { Destroy(go); return null; }   // model not in Resources: skip quietly
        return Attach(go, m, mode, !modelName.StartsWith("Characters/"));
    }

    /// <summary>Make go (with its model child already in place, e.g. a primitive stand-in) an actor.</summary>
    public static Actor Attach(GameObject go, GameObject model, ActorMode mode, bool animal)
    {
        var a = go.AddComponent<Actor>();
        a.model = model;
        a.mode = mode;
        a.home = go.transform.position;
        a.IsAnimal = animal;
        a.SetupClips();
        return a;
    }

    public GameObject Model => model;
    /// <summary>The new animal body (null for people and older models).</summary>
    public AnimalBody Body { get; private set; }
    private static int spawned;
    private float calm;

    private PersonBody person;
    /// <summary>Field worker: the clip of the job (work-hoe, work-pick, work-sow, work-water, carry-walk, kneel-work); null = by the spot.</summary>
    public string job;
    private int step; private float rowYaw = float.NaN;
    /// <summary>Metres between two spots along a row, and between two rows.</summary>
    public const float RowStep = 0.9f, RowGap = 1.1f;
    /// <summary>The new people (Scripts/People), or null for animals and the old models.</summary>
    public PersonBody Person => person;
    /// <summary>Which job a field worker does, by its spot.</summary>
    private static readonly string[] jobs = { "work-hoe", "work-pick", "work-sow", "work-water" };
    private string WorkClip() { if (!string.IsNullOrEmpty(job)) return job; int k = Mathf.Abs(Mathf.RoundToInt(home.x * 7f + home.z * 13f)); return jobs[k % jobs.Length]; }

    private void SetupClips()
    {
        if (model == null) return;
        person = People.BodyOf(model);
        if (person != null)
        {
            foreach (var pair in new[] { "walking=walk", "walk=walk", "run=run", "sprint=sprint", "idle=idle", "drive=drive", "pick-up=work-pick", "interact-right=interact-right", "emote-yes=emote-greet", "sit=sit", "talk=talk", "idle-back=idle-back" })
            { var kv = pair.Split('='); clips[kv[0]] = kv[1]; }
            anim = person.GetComponent<Animation>();
            return;
        }
        anim = model.GetComponentInChildren<Animation>();
        if (anim == null) return;
        foreach (AnimationState s in anim)
        {
            s.wrapMode = WrapMode.Loop;
            string n = s.name.ToLowerInvariant();
            foreach (var key in new[] { "walking", "walk", "run", "sprint", "idle", "fly", "drive", "pick-up", "interact-right", "emote-yes", "sit" })
                if (n.Contains(key) && !clips.ContainsKey(key) && !(key == "walk" && n.Contains("walkslow"))) clips[key] = s.name;
        }
    }

    private string Clip(string key) => clips.TryGetValue(key, out var c) ? c : null;   // no array per call
    private string Clip(params string[] keys)
    {
        foreach (var k in keys) if (clips.TryGetValue(k, out var c)) return c;
        return null;
    }

    // Called every frame by every actor: these overloads make no array and stop at once while the same loop is playing.
    private string playKey;
    public void Play(string a) => PlayOne(a, null, null);
    public void Play(string a, string b) => PlayOne(a, b, null);
    public void Play(string a, string b, string c) => PlayOne(a, b, c);
    private void PlayOne(string a, string b, string c)
    {
        if (anim == null || (playKey != null && ReferenceEquals(playKey, a) && playing != null)) return;
        string clip;
        if (!clips.TryGetValue(a, out clip) && (b == null || !clips.TryGetValue(b, out clip)) && (c == null || !clips.TryGetValue(c, out clip))) return;
        if (clip != playing) { if (person != null) person.Play(clip, BlendTime); else anim.CrossFade(clip, BlendTime); playing = clip; }
        playKey = a;
    }

    public void Play(params string[] keys)
    {
        playKey = null;
        string c = Clip(keys);
        if (anim == null || c == null || c == playing) return;
        if (person != null) { person.Play(c, BlendTime); playing = c; return; }
        anim.CrossFade(c, BlendTime);
        playing = c;
    }

    // ---- graphics makeover: smoother blends, feet that match the ground speed, idle variety
    /// <summary>Cross-fade time between loops (longer = smoother, 0.35 s reads well for walk / idle).</summary>
    public const float BlendTime = 0.35f;
    private float idleVariety = -1f;
    /// <summary>One-off idle gestures played now and then while standing (picked from the clips the model has).</summary>
    private static readonly string[] IdleGestures = { "interact-right", "emote-yes", "pick-up" };

    /// <summary>Walk / run clips play at a speed matching how fast the actor really moves (no foot sliding).</summary>
    private string syncClip; private AnimationState syncState; private bool syncRun;
    private void SyncSpeed(float metresPerSecond)
    {
        if (anim == null || playing == null) return;
        if (person != null) { person.Pace(metresPerSecond); return; }
        if (!ReferenceEquals(syncClip, playing))
        {   // looked up once per clip: this made two strings and a clip search per actor and frame
            syncClip = playing; syncState = anim[playing];
            syncRun = playing.IndexOf("run", System.StringComparison.OrdinalIgnoreCase) >= 0 || playing.IndexOf("sprint", System.StringComparison.OrdinalIgnoreCase) >= 0;
        }
        var st = syncState; bool run = syncRun;
        if (st == null) return;
        float nominal = (run ? 3.2f : 1.25f) * Mathf.Max(0.3f, transform.lossyScale.y);
        st.speed = Mathf.Clamp(metresPerSecond / nominal, 0.6f, 1.8f);
    }

    /// <summary>While idling, now and then a short gesture (look busy) instead of a frozen loop.</summary>
    private void IdleVariety()
    {
        if (idleVariety < 0f) idleVariety = Random.Range(6f, 14f);
        idleVariety -= dt;
        if (idleVariety > 0f) return;
        idleVariety = Random.Range(8f, 16f);
        if (person != null) { React(Random.value < 0.75f ? "talk" : "emote-yes", 2.6f); return; }
        string g = IdleGestures[Random.Range(0, IdleGestures.Length)];
        if (Clip(g) != null) React(g, 1.6f);
    }

    /// <summary>One-off reaction (e.g. shopkeeper nods after a sale), then back to the loop.</summary>
    public void React(string key, float seconds = 1.5f)
    {
        string c = Clip(key);
        if (anim == null || c == null) return;
        if (person != null) { person.Play(c, 0.2f); seconds = Mathf.Max(seconds, 2f); }
        else anim.CrossFade(c, 0.15f);
        playing = c; playKey = null;
        wait = seconds;
    }

    private void Start() { target = home; wait = Random.Range(0f, 3f); angle = Random.Range(0f, 360f); }

    private float dt, farTime;
    private void Update()
    {
        // far wanderers and birds move in fewer, longer steps; pets and drivers stay smooth
        dt = IsPet || mode == ActorMode.FollowPlayer || mode == ActorMode.Driver ? Time.deltaTime : FarTick.Dt(ref farTime, transform.position, GetInstanceID());
        if (dt <= 0f) return;
        if (Body != null) Mood();
        switch (mode)
        {
            case ActorMode.Wander: case ActorMode.Worker: Wander(); break;
            case ActorMode.FollowPlayer: if (!Held) Follow(); break;
            case ActorMode.Fly: Fly(); break;
            case ActorMode.Stand: if ((wait -= dt) <= 0f) { Play("idle"); IdleVariety(); } break;
            case ActorMode.Driver:
                bool show = vehicle != null && (vehicle.IsDriving || vehicle.RemoteDriven);
                if (model != null && model.activeSelf != show) model.SetActive(show);
                if (show) Play("drive", "sit", "idle");
                break;
        }
    }

    /// <summary>Metres a wandering person keeps from the player.</summary>
    public const float Personal = 2.2f;
    /// <summary>Animals: graze or sit while they wait, look at whoever is close.</summary>
    private void Mood()
    {
        var q = Body.Pose; if (mode == ActorMode.Fly) { q.Fly = 1f; q.Flap = Mathf.Sin(Time.time * 0.35f + home.x) > 0.55f ? 1f : 0.05f; q.Bank = -18f; return; }
        bool still = q.Speed < 0.05f; calm = still ? calm + Time.deltaTime : 0f;
        var p = PlayerTransform(); Vector3 to = p != null ? transform.InverseTransformPoint(p.position) : Vector3.zero; float d = p != null ? to.magnitude : 99f;
        if (IsPet) { q.Graze = act == 2 ? 1f : 0f; q.FeedHeight = 0.02f; q.Sit = calm > 3f && act != 2 || act == 1 ? 1f : 0f; q.Lie = calm > 45f ? 1f : 0f; q.Alert = d < 4f && calm < 30f ? 1f : 0f; }
        else { q.Graze = Body.Species.grazer && calm > 1f && d > 3f ? 1f : 0f; q.FeedHeight = 0.02f; q.Alert = d < 4f ? 0.5f : 0f; }
        Body.Look(still && d < (IsPet ? 7f : 5f), to);
    }

    private void Wander()
    {
        Vector3 to = target - transform.position; to.y = 0f;
        if (wait > 0f)
        {
            going = 0f; wait -= dt;
            if (mode == ActorMode.Worker && person != null) { string job = WorkClip() == "carry-walk" ? carrying ? "work-pick" : "idle" : WorkClip(); if (wait < 0.35f && job != "idle") { } else if (playing != job) { person.Play(job, BlendTime); playing = job; playKey = null; } }
            else if (person != null && playing != null && playing != "walk" && playing != "idle" && playing != "carry-walk" && !playing.StartsWith("work-", System.StringComparison.Ordinal) && wait > 0.4f) { }   // a greeting or a talk plays to its end
            else if (mode == ActorMode.Worker && wait > 1f) Play("pick-up", "interact-right", "idle"); else Play("idle");
            return;
        }
        if (to.magnitude < 0.4f)
        {
            if (mode == ActorMode.Worker && person != null) { NextSpot(); return; }
            for (int i = 0; i < 4; i++)
            {
                Vector2 r = Random.insideUnitCircle * radius;
                target = home + new Vector3(r.x, 0f, r.y);
                if (person == null || Clear(target)) break;
                target = transform.position;   // a house or a wall is in the way: look for another way, else stay
            }
            wait = Random.Range(1.5f, 5f);
            return;
        }
        // people keep a polite distance: nobody walks up into the player's face
        var you = person != null ? PlayerTransform() : null;
        if (you != null)
        {
            Vector3 gap = you.position - transform.position; gap.y = 0f;
            if (gap.sqrMagnitude < Personal * Personal && Vector3.Dot(gap, to) > 0f) { target = transform.position - gap.normalized * 2.5f; wait = 1.5f; return; }
        }
        // set off and slow down gently, turn on the spot first when the way lies far to the side
        float off = Vector3.Angle(transform.forward, to);
        going = Mathf.MoveTowards(going, off > 60f ? 0f : Mathf.Min(speed, 0.15f + (to.magnitude - 0.35f) * 1.5f), (speed + 0.5f) * 2f * dt);
        Vector3 was = transform.position; MoveTowards(to, going);
        // judged after the turn: a step that ends closer than this is taken back, so turning on the way never cuts in
        if (you != null) { Vector3 now = you.position - transform.position, before = you.position - was; now.y = before.y = 0f; if (now.sqrMagnitude < Personal * Personal && now.sqrMagnitude < before.sqrMagnitude) { transform.position = was; going = 0f; } }
        if (going < 0.08f) { Play("idle"); return; }
        if (carrying && person != null) { person.Play("carry-walk", BlendTime); playing = "carry-walk"; playKey = null; }
        else Play("walking", "walk", "run");
        SyncSpeed(going);
    }

    private float going, turning; private bool carrying;
    /// <summary>Field workers go along the rows: a few strokes at a plant, a step to the next one, back along the next row. Pickers and carriers take the full crate to the edge.</summary>
    private void NextSpot()
    {
        if (float.IsNaN(rowYaw)) rowYaw = Mathf.Round(Mathf.Repeat(home.x * 37f + home.z * 17f, 4f)) * 90f;
        string clip = WorkClip(); bool carrier = clip == "carry-walk"; int along = Mathf.Max(2, Mathf.RoundToInt(radius * 2f / RowStep)), rows = Mathf.Max(1, Mathf.RoundToInt(radius * 2f / RowGap)); step++;
        if (carrier || clip == "work-pick" && step % (along + 1) == 0)
        {   // the crate: from the heap to the edge of the plot and back
            carrying = !carrying; target = home + Quaternion.Euler(0f, rowYaw, 0f) * new Vector3(0f, 0f, carrying ? radius : -radius); if (!Clear(target)) target = home; wait = carrier ? 2.2f : 1f; if (!carrier && !carrying) step++; else if (!carrier) step--; return;
        }
        carrying = false; int row = step / along % rows, at = step % along; if (row % 2 == 1) at = along - 1 - at;
        Vector3 spot = home + Quaternion.Euler(0f, rowYaw, 0f) * new Vector3(at * RowStep - radius, 0f, row * RowGap - radius);
        if (Clear(spot)) target = spot;
        wait = clip == "work-pick" ? 5.2f : clip == "work-hoe" ? 5.7f : clip == "work-sow" ? 2.4f : 6f;
    }

    /// <summary>Nothing solid between here and there at chest height.</summary>
    private bool Clear(Vector3 to) { Vector3 up = Vector3.up * 0.9f, a = transform.position + up; to.y = transform.position.y; return !Physics.Linecast(a, to + up, Solid, QueryTriggerInteraction.Ignore); }
    /// <summary>Walls and props stop them too (those lie on the layer ground rays skip).</summary>
    private const int Solid = ~((1 << 6) | (1 << 7) | (1 << 8));

    private Vector3 leaderLast; private float leaderSpeed, inTheWay; private bool heeling;

    /// <summary>
    /// Pets trail 3 to 5 m behind you, the dog to the right, the cat to the left and further back. One that ends up in front
    /// goes round the side, unless you aim at it (to pet it). Standing still, they sit, sniff or play. Vehicles and mounts: PetSystem.
    /// </summary>
    private void Follow()
    {
        Transform leader = PlayerTransform();
        if (leader == null || Vehicle.Current != null) return;
        float dt = Mathf.Max(Time.deltaTime, 1e-4f);
        Vector3 moved = leader.position - leaderLast; moved.y = 0f; leaderLast = leader.position;
        leaderSpeed = Mathf.Lerp(leaderSpeed, Mathf.Min(moved.magnitude / dt, 20f), 1f - Mathf.Exp(-dt * 5f));
        Vector3 to = leader.position - transform.position; to.y = 0f;
        float d = to.magnitude;
        if (d > 45f) { CatchUp(leader); return; } // catch up after fast travel
        Vector3 heel = HeelSpot(leader); Vector3 go = heel - transform.position; go.y = 0f; float off = go.magnitude;
        Vector3 local = Quaternion.Inverse(Quaternion.Euler(0f, leader.eulerAngles.y, 0f)) * (-to);
        bool aimed; bool front = InPicture(leader, out aimed) && local.z > -1f;
        inTheWay = front && !aimed && (leaderSpeed > 0.3f || d > 2.5f) ? inTheWay + dt : 0f;
        // sets off when you walk away, walk into it or it stands in the picture; settles when it is back behind you
        if (!heeling) heeling = d > followNear + 0.8f || (leaderSpeed > 0.5f && off > 1.2f) || inTheWay > 0.9f || (d < 1.4f && leaderSpeed > 0.2f && !aimed);
        else if (off < 0.45f || (aimed && leaderSpeed < 0.3f)) heeling = false;
        if (!heeling) { Pastime(leaderSpeed < 0.2f); return; }
        act = 0; actTime = 0f;
        // round you, not through you or across your view: first out to the side, then back
        float side = HeelSide;
        if (local.z > -1.5f && Mathf.Abs(local.x) < 1.3f && local.z < 5f && off > 1f)
        {
            float s = Mathf.Abs(local.x) > 0.25f ? Mathf.Sign(local.x) : side;
            go = Quaternion.Euler(0f, leader.eulerAngles.y, 0f) * new Vector3(s * 2f - local.x, 0f, Mathf.Min(0f, -local.z * 0.35f)); go.y = 0f;
        }
        float want = Mathf.Clamp(Mathf.Max(speed * 1.1f, leaderSpeed * 1.08f + (off - 0.8f) * 0.7f), speed * 0.7f, 8.5f);
        MoveTowards(go.sqrMagnitude > 1e-4f ? go : to, Mathf.Min(want, off / dt));
        Play(want > speed * 2f ? "run" : "walking", "walking", "walk", "run");
        SyncSpeed(want);
    }

    /// <summary>A pet with nothing to do: sits, sniffs the ground or chases its tail for a moment.</summary>
    private void Pastime(bool still)
    {
        if (!still) { act = 0; actTime = 0f; Play("idle", "sit"); return; }
        if (actTime > 0f)
        {
            actTime -= dt; if (act == 3) transform.rotation = Quaternion.Euler(0f, 260f * dt, 0f) * transform.rotation;
            if (actTime <= 0f) { act = 0; actWait = Random.Range(3f, 8f); }
        }
        else if ((actWait -= dt) <= 0f) { act = Random.Range(1, 4); actTime = act == 3 ? 1.4f : Random.Range(2.5f, 5f); }
        Play(act == 3 ? "walk" : act == 1 ? "sit" : "idle", "idle", "sit");
    }

    /// <summary>A held pet runs to a spot; true when it is there.</summary>
    public bool RunTo(Vector3 to, float s)
    {
        Vector3 go = to - transform.position; go.y = 0f; float off = go.magnitude; act = 0;
        if (off < 0.3f) { Play("idle", "sit"); return true; }
        float step = Mathf.Max(Time.deltaTime, 1e-4f); dt = step;
        transform.rotation = Quaternion.LookRotation(go / off);
        transform.position = Footing(transform.position + go / off * Mathf.Min(off, s * step), s);
        Play("run", "walking", "walk"); SyncSpeed(s);
        return false;
    }

    private float HeelSide => name.ToLowerInvariant().Contains("cat") ? -1f : 1f;

    /// <summary>Where a pet belongs: a few steps behind the leader, a little to one side.</summary>
    public Vector3 HeelSpot(Transform leader)
    {
        bool cat = HeelSide < 0f;
        return leader.position + Quaternion.Euler(0f, leader.eulerAngles.y, 0f) * new Vector3(cat ? -1.1f : 0.9f, 0f, cat ? -4.3f : -3.5f);
    }

    /// <summary>Close in front of the eyes? aimed: the player looks right at it, so it stays to be petted.</summary>
    private bool InPicture(Transform leader, out bool aimed)
    {
        var c = Camera.main; Transform eye = c != null ? c.transform : leader;
        aimed = false; Vector3 v = transform.position + Vector3.up * 0.45f - eye.position; float d = v.magnitude; if (d > 8f || d < 0.05f) return false;
        aimed = Vector3.Angle(eye.forward, v) < 9f && d < 5f;
        Vector3 f = eye.forward; f.y = 0f; v.y = 0f; return Vector3.Angle(f, v) < 34f;
    }

    // one shared, reset-on-load player lookup (CozyFx) instead of a second static cache that could outlive a scene
    private static Transform PlayerTransform() => CozyFx.Player;

    private void Fly()
    {
        angle += speed * 6f * dt;
        float rad = angle * Mathf.Deg2Rad;
        Vector3 p = home + new Vector3(Mathf.Cos(rad) * radius, flyHeight + Mathf.Sin(rad * 2f) * 2f, Mathf.Sin(rad) * radius);
        Vector3 dir = p - transform.position;
        transform.position = p;
        if (dir.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.LookRotation(dir.normalized);
        Play("fly", "idle");
    }

    /// <summary>Jump to a spot just behind / beside the leader, on the ground at the leader's level (not on a roof).</summary>
    public void CatchUp(Transform leader)
    {
        if (leader == null) return;
        Vector3 back = leader.forward; back.y = 0f;
        if (back.sqrMagnitude < 1e-4f) back = Vector3.forward;
        back.Normalize();
        Vector3 side = Vector3.Cross(Vector3.up, back) * (name.ToLowerInvariant().Contains("cat") ? -1.5f : 1.5f);
        transform.position = Build.GroundNear(mode == ActorMode.FollowPlayer ? HeelSpot(leader) : leader.position - back * 2.5f + side);
        transform.rotation = Quaternion.LookRotation(back); leaderLast = leader.position; heeling = false; inTheWay = 0f;
        target = transform.position;
    }

    private void MoveTowards(Vector3 to, float s)
    {
        Quaternion look = Quaternion.LookRotation(to.normalized);
        if (person != null) transform.rotation = Quaternion.Euler(0f, PersonFeet.Turn(transform.eulerAngles.y, look.eulerAngles.y, ref turning, 0.3f, 200f, dt), 0f);
        else transform.rotation = Quaternion.RotateTowards(transform.rotation, look, 240f * dt);
        Vector3 next = transform.position + transform.forward * s * dt;
        transform.position = Footing(next, s);
    }

    private Vector3 footAt = new Vector3(float.MaxValue, 0f, 0f); private float footY;
    /// <summary>The ground under the feet. A ray for every step of 2 cm was the biggest script cost on the farm: now one for every
    /// quarter metre, and the height in between follows smoothly.</summary>
    private Vector3 Footing(Vector3 next, float s)
    {
        float x = next.x - footAt.x, z = next.z - footAt.z, moved = x * x + z * z;
        if (moved > 0.0625f)
        {
            // Pets look for the ground just around their feet (a ray from 60 m up put them on roofs and greenhouses).
            footY = (IsPet || mode == ActorMode.FollowPlayer ? Build.GroundNear(next) : Build.OnGround(next)).y; footAt = next;
            if (moved > 4f || Mathf.Abs(footY - transform.position.y) > 0.6f) { next.y = footY; return next; }   // set down somewhere else
        }
        next.y = Mathf.MoveTowards(transform.position.y, footY, Mathf.Max(0.5f, s) * 1.2f * dt);
        return next;
    }
}
