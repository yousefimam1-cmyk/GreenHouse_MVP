using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One animal of the pen: its body (AnimalBody: Resources/Models/Animals; older models or primitives when that is missing)
/// and its link to the herd (HerdSim in AnimalPen decides where it goes and what it does; this only carries it out).
/// </summary>
public class FarmAnimal : MonoBehaviour
{
    public string animalId;
    public AnimalPen pen;
    /// <summary>HerdManager record of this animal (0 = not linked yet).</summary>
    public int uid;
    /// <summary>The new animal model, or null when this kind has none yet.</summary>
    public AnimalBody Body { get; private set; }
    /// <summary>This animal in the pen's herd logic.</summary>
    public HerdAgent Agent { get; private set; }
    private float speed;
    private Transform head;
    private readonly List<Transform> legs = new List<Transform>();
    private float walkPhase;

    /// <summary>Hook for animals added by data packs: build the body and return true (e.g. camel, goat).</summary>
    public static System.Func<FarmAnimal, bool> CustomBody;

    public static FarmAnimal Create(string id, AnimalPen pen, Vector3 pos)
    {
        var root = new GameObject("Animal " + id);
        root.transform.position = pos;
        root.transform.rotation = Quaternion.Euler(0, Random.Range(0f, 360f), 0);
        var a = root.AddComponent<FarmAnimal>();
        a.animalId = id; a.pen = pen;
        a.Body = AnimalBody.TryAttach(root, id, a.GetHashCode() & 0xffff);
        if (a.Body == null && (CustomBody == null || !CustomBody(a)))
        {
            float fit = id == "cow" ? 2.2f : id == "sheep" ? 1.3f : 0.55f;
            var model = Build.TryModel(id, root.transform, fit, 0f);
            if (model == null) a.BuildBody();
            else { a.SetupAnimation(model); if (a.anim == null) { a.bob = model.transform; a.bobPos = a.bob.localPosition; a.bobRot = a.bob.localRotation; } }
        }
        a.speed = id == "chicken" ? 1.1f : id == "sheep" ? 0.8f : 0.6f;
        if (pen != null) a.Agent = pen.Join(a);
        return a;
    }

    /// <summary>HerdManager gave this body its record: the same animal always looks the same, is as big as its age and knows you.</summary>
    public void Link(AnimalRecord r)
    {
        uid = r != null ? r.uid : 0;
        if (r == null) return;
        if (Body != null) Body.SetCoat(Body.Species.Coat(r.uid, AnimalBody.Delta));
        grow = r.Adult ? 1f : Mathf.Lerp(0.5f, 1f, r.ageDays / Mathf.Max(1f, SpeciesTraits.Get(r.species).maturity));
        recordAge = r.ageDays; transform.localScale = Vector3.one * grow;
        if (Agent != null) { Agent.scale = grow; Agent.trust = r.trust; }
        AnimalCare.Prepare(this);
    }
    private int recordAge = -1;
    /// <summary>A day older: young ones grow with their record.</summary>
    public void Aged(AnimalRecord r) { if (r != null && r.ageDays != recordAge) Link(r); else if (r != null && Agent != null) Agent.trust = r.trust; }

    private void BuildBody()
    {
        Transform t = transform;
        if (animalId == "cow")
        {
            var white = Build.Mat(new Color(0.93f, 0.92f, 0.88f)); var black = Build.Mat(new Color(0.12f, 0.11f, 0.1f));
            var pink = Build.Mat(new Color(0.9f, 0.62f, 0.6f)); var horn = Build.Mat(new Color(0.85f, 0.8f, 0.65f));
            Build.Part(PrimitiveType.Cube, t, new Vector3(0, 1.05f, 0), new Vector3(0.9f, 0.8f, 1.8f), white, "Body");
            Build.Part(PrimitiveType.Cube, t, new Vector3(0.46f, 1.15f, 0.2f), new Vector3(0.02f, 0.45f, 0.6f), black);
            Build.Part(PrimitiveType.Cube, t, new Vector3(-0.46f, 1.0f, -0.4f), new Vector3(0.02f, 0.5f, 0.5f), black);
            Build.Part(PrimitiveType.Cube, t, new Vector3(0, 1.46f, -0.3f), new Vector3(0.6f, 0.02f, 0.5f), black);
            head = Build.Part(PrimitiveType.Cube, t, new Vector3(0, 1.35f, 1.05f), new Vector3(0.5f, 0.5f, 0.55f), white, "Head").transform;
            Build.Part(PrimitiveType.Cube, head, new Vector3(0, -0.25f, 0.45f), new Vector3(0.9f, 0.5f, 0.35f), pink);
            Build.Part(PrimitiveType.Cylinder, head, new Vector3(0.4f, 0.55f, 0), new Vector3(0.12f, 0.2f, 0.12f), horn, null, new Vector3(0, 0, -35));
            Build.Part(PrimitiveType.Cylinder, head, new Vector3(-0.4f, 0.55f, 0), new Vector3(0.12f, 0.2f, 0.12f), horn, null, new Vector3(0, 0, 35));
            Build.Part(PrimitiveType.Sphere, t, new Vector3(0, 0.62f, -0.45f), new Vector3(0.4f, 0.25f, 0.35f), pink, "Udder");
            Legs(white, black, 0.65f, 0.32f, 0.7f, 0.16f);
        }
        else if (animalId == "sheep")
        {
            var wool = Build.Mat(new Color(0.95f, 0.94f, 0.9f), 0.05f); var dark = Build.Mat(new Color(0.16f, 0.14f, 0.13f));
            for (int i = 0; i < 7; i++)
                Build.Part(PrimitiveType.Sphere, t, new Vector3((i % 2 == 0 ? -0.18f : 0.18f), 0.75f + (i % 3) * 0.08f, -0.45f + i * 0.15f), Vector3.one * 0.62f, wool, "Wool");
            head = Build.Part(PrimitiveType.Cube, t, new Vector3(0, 0.95f, 0.7f), new Vector3(0.28f, 0.32f, 0.38f), dark, "Head").transform;
            Build.Part(PrimitiveType.Cube, head, new Vector3(0.55f, 0.2f, -0.1f), new Vector3(0.5f, 0.2f, 0.3f), dark);
            Build.Part(PrimitiveType.Cube, head, new Vector3(-0.55f, 0.2f, -0.1f), new Vector3(0.5f, 0.2f, 0.3f), dark);
            Legs(dark, dark, 0.45f, 0.2f, 0.42f, 0.1f);
        }
        else // chicken
        {
            var white = Build.Mat(new Color(0.97f, 0.96f, 0.93f)); var red = Build.Mat(new Color(0.85f, 0.15f, 0.12f)); var yellow = Build.Mat(new Color(0.95f, 0.7f, 0.15f));
            Build.Part(PrimitiveType.Sphere, t, new Vector3(0, 0.32f, 0), new Vector3(0.36f, 0.34f, 0.44f), white, "Body");
            Build.Part(PrimitiveType.Sphere, t, new Vector3(0, 0.42f, -0.22f), new Vector3(0.18f, 0.24f, 0.14f), white, "Tail");
            head = Build.Part(PrimitiveType.Sphere, t, new Vector3(0, 0.56f, 0.18f), new Vector3(0.18f, 0.2f, 0.18f), white, "Head").transform;
            Build.Part(PrimitiveType.Cube, head, new Vector3(0, 0.55f, 0), new Vector3(0.25f, 0.45f, 0.6f), red);
            Build.Part(PrimitiveType.Cube, head, new Vector3(0, -0.05f, 0.55f), new Vector3(0.3f, 0.2f, 0.45f), yellow);
            Legs(yellow, yellow, 0.18f, 0.08f, 0.08f, 0.035f);
        }
    }

    private void Legs(Material upper, Material hoof, float height, float halfWidth, float halfLength, float thick)
    {
        foreach (var o in new[] { new Vector2(halfWidth, halfLength), new Vector2(-halfWidth, halfLength), new Vector2(halfWidth, -halfLength), new Vector2(-halfWidth, -halfLength) })
        {
            var pivot = new GameObject("Leg").transform;
            pivot.SetParent(transform, false);
            pivot.localPosition = new Vector3(o.x, height, o.y);
            Build.Part(PrimitiveType.Cube, pivot, new Vector3(0, -height * 0.5f, 0), new Vector3(thick, height, thick), upper);
            Build.Part(PrimitiveType.Cube, pivot, new Vector3(0, -height + 0.04f, 0), new Vector3(thick * 1.1f, 0.08f, thick * 1.1f), hoof);
            legs.Add(pivot);
        }
    }

    private float grow = 1f;

    // Legacy animation clips imported with the CC0 models (Quaternius cow/sheep, CDmir chicken).
    private Animation anim;
    private Transform bob;            // static (unrigged) model: gentle gait sway instead of clips
    private Vector3 bobPos; private Quaternion bobRot;
    private string walkClip, idleClip, eatClip, playing;

    public void SetupAnimation(GameObject model)
    {
        anim = model.GetComponentInChildren<Animation>();
        if (anim == null) return;
        foreach (AnimationState s in anim)
        {
            string n = s.name.ToLowerInvariant();
            s.wrapMode = WrapMode.Loop;
            if (n.Contains("walkslow") || (walkClip == null && n.Contains("walk"))) walkClip = s.name;
            else if (n.EndsWith("idle") && idleClip == null) idleClip = s.name;
            else if ((n.Contains("eat") || n.Contains("peck")) && eatClip == null) eatClip = s.name;
        }
        if (idleClip == null) idleClip = walkClip;
        Play(idleClip);
    }

    private void Play(string clip)
    {
        if (anim == null || string.IsNullOrEmpty(clip) || clip == playing) return;
        anim.CrossFade(clip, 0.25f);
        playing = clip;
    }

    /// <summary>Newborn: starts small and grows to full size over about two in-game days.</summary>
    public void MakeBaby() { grow = 0.55f; transform.localScale = Vector3.one * grow; }

    // bumped or startled (BumpReaction moves the object itself meanwhile): the herd keeps the place it ends up in
    private void OnDisable() { if (Agent != null) Agent.doing = AnimalDoing.Held; }
    private void OnEnable()
    {
        if (Agent == null || pen == null) return;
        Vector3 p = pen.transform.InverseTransformPoint(transform.position); p.y = 0f; Agent.pos = p;
        Agent.heading = Mathf.DeltaAngle(pen.transform.eulerAngles.y, transform.eulerAngles.y); Agent.doing = AnimalDoing.Idle; Agent.timer = 0.5f; Agent.speed = 0f; Agent.arrived = true;
    }
    private void OnDestroy() { if (pen != null) pen.Leave(this); }

    private float groundY, groundTimer; private bool grounded;

    /// <summary>Put the body where the herd logic has the animal.</summary>
    private void Update()
    {
        float dt = Time.deltaTime;
        if (grow < 1f && recordAge < 0)
        {
            float day = WorldClock.Instance != null ? WorldClock.Instance.secondsPerDay : 360f;
            grow = Mathf.Min(1f, grow + dt / (day * 2f) * 0.45f);
            transform.localScale = Vector3.one * grow; if (Agent != null) Agent.scale = grow;
        }
        if (Agent == null || pen == null) return;
        if (Agent.doing == AnimalDoing.Held) return;
        bool walking = Agent.Moving;
        Vector3 w = pen.transform.TransformPoint(Agent.pos);
        if (!grounded || (walking && (groundTimer -= dt) <= 0f)) { groundTimer = 0.12f; float y = Build.OnGround(w).y; groundY = y; if (!grounded) w.y = y; else w.y = transform.position.y; grounded = true; }
        w.y = Mathf.Lerp(transform.position.y, groundY, 1f - Mathf.Exp(-dt * 10f)); if (Mathf.Abs(w.y - groundY) > 1f) w.y = groundY;
        transform.SetPositionAndRotation(w, Quaternion.Euler(0f, pen.transform.eulerAngles.y + Agent.heading, 0f));
        if (Body != null) { Body.Apply(Agent, pen.PlayerHasFeed); return; }
        if (walking) walkPhase += dt * Mathf.Max(Agent.speed, speed) * 7f;
        if (anim != null) Play(walking ? (walkClip ?? idleClip) : (eatClip != null && Agent.arrived && (Agent.doing == AnimalDoing.Eat || Agent.doing == AnimalDoing.Graze) ? eatClip : idleClip));
        if (bob != null)
        {
            float g = walking ? Mathf.Sin(walkPhase) : 0f;
            bob.localPosition = bobPos + new Vector3(0f, walking ? Mathf.Abs(Mathf.Sin(walkPhase)) * 0.025f : 0f, 0f);
            bob.localRotation = bobRot * Quaternion.Euler(walking ? Mathf.Sin(walkPhase * 2f) * 0.8f : 0f, 0f, g * 1.6f);
        }
        float swing = walking ? Mathf.Sin(walkPhase) * 25f : 0f;
        for (int i = 0; i < legs.Count; i++) legs[i].localRotation = Quaternion.Euler((i == 0 || i == 3) ? swing : -swing, 0, 0);
        if (head != null)
        {
            // Graze (head down) while standing, bob while walking.
            float graze = !walking && pen != null && pen.HasFeed ? 28f : 0f;
            head.localRotation = Quaternion.Slerp(head.localRotation, Quaternion.Euler(graze + (walking ? Mathf.Sin(walkPhase * 2f) * 4f : 0f), 0, 0), 4f * Time.deltaTime);
        }
    }
}
