using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A person of the town, shown: takes position and mood from a citizen of NpcSim, drives the Actor's clips itself (its own
/// Update is off), steps aside for the player, looks at them and greets when they come close, and stays bumpable by
/// vehicles (NpcBump sees the Actor). Indoors the model is switched off.
/// </summary>
public class TownWalker : MonoBehaviour
{
    public static readonly List<TownWalker> All = new List<TownWalker>();
    public const float GreetDistance = 2.4f, GreetAgain = 45f;

    public Actor actor;
    public NpcSim.Citizen citizen;
    public bool sitting => citizen != null && citizen.Sitting;
    public float Travelled => citizen != null ? citizen.travelled : 0f;
    public bool Visible { get; private set; } = true;
    public int Greetings { get; private set; }
    /// <summary>Outside the paved town: stand on the ground under the feet.</summary>
    public bool onGround; private Vector3 groundAt = new Vector3(0f, -9999f, 0f); private float groundY;
    private Transform root; private float lift, greetAt = -100f, look, turning; private Vector3 aside, glide; private bool set;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => All.Clear();

    private void OnEnable() { if (!All.Contains(this)) All.Add(this); }
    private void OnDisable() => All.Remove(this);

    /// <summary>frame = the town's transform (the simulation runs in its local space), lift = sidewalk height.</summary>
    public void Setup(Actor a, NpcSim.Citizen c, Transform frame, float height)
    {
        actor = a; citizen = c; root = frame; lift = height;
        if (a != null) a.enabled = false;   // we move it
        Place();
    }

    private void Place()
    {
        Vector3 p = root.TransformPoint(citizen.pos); p.y += citizen.Sitting ? 0f : lift;
        p += aside + shoved;
        // starts, stops and corners are not made from one picture to the next (they used to jump to their place at a stall)
        Vector3 at = transform.position, by = p - at; if (set && by.x * by.x + by.z * by.z < 2.25f && Time.deltaTime > 0f) { float y = p.y; p = PersonFeet.Glide(new Vector3(at.x, 0f, at.z), new Vector3(p.x, 0f, p.z), ref glide, 0.3f, Time.deltaTime); p.y = y; } else glide = Vector3.zero; set = Visible;
        if (onGround) { if ((p.x - groundAt.x) * (p.x - groundAt.x) + (p.z - groundAt.z) * (p.z - groundAt.z) > 0.04f) { groundAt = p; groundY = Build.GroundNear(p + Vector3.up).y; } p.y = Mathf.MoveTowards(transform.position.y, groundY, Mathf.Max(0.02f, Time.deltaTime)); if (Mathf.Abs(p.y - groundY) > 1f) p.y = groundY; }
        transform.position = p;
    }

    private float held; private Transform heldBy;
    private Vector3 shoved, wasAt; private float pace, shovedAt = -9f;
    /// <summary>Somebody has been pressing to get past: a step to the side (BodyRoom), taken back a moment later.</summary>
    public void Shove(Vector3 step) { shoved += step; if (shoved.magnitude > 1f) shoved = shoved.normalized; shovedAt = Time.time; }
    /// <summary>Somebody talks with them: they stop, turn and stay for so long; then they walk back into their day.</summary>
    public void Hold(float seconds, Transform with) { held = Mathf.Max(held, seconds); heldBy = with; }
    public bool Held => held > 0f;
    /// <summary>Where their day has them now (without the lift of the pavement).</summary>
    public Vector3 DayPosition => root != null && citizen != null ? root.TransformPoint(citizen.pos) : transform.position;
    /// <summary>They were led away by hand (a race, a lift): from here they walk back.</summary>
    public void Resume() { held = 0f; aside = transform.position - DayPosition; aside.y = 0f; if (aside.sqrMagnitude > 40f * 40f) aside = Vector3.zero; }

    private void Update()
    {
        if (actor == null || citizen == null || root == null) return;
        if (held > 0f && Visible)
        {
            held -= Time.deltaTime;
            if (heldBy != null && !citizen.Sitting) { Vector3 to = heldBy.position - transform.position; to.y = 0f; if (to.sqrMagnitude > 0.01f) Face(Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, 0.28f, 240f, Time.deltaTime); } glide = Vector3.zero; pace = 0f;
            if (citizen.Sitting) actor.Play("sit", "idle"); else if (VoiceLines.Instance != null && VoiceLines.Instance.Talking && VoiceLines.Instance.LastSpeaker == gameObject) actor.Play("talk", "interact-right", "idle"); else actor.Play("idle");
            if (held <= 0f) Resume();
            return;
        }
        var react = actor.GetComponent<BumpReaction>();
        if (react != null && react.Busy) return;                         // tumbling: it gets up by itself
        bool show = !citizen.Hidden;
        if (show != Visible) { Visible = show; if (actor.Model != null) actor.Model.SetActive(show); }
        if (!show) { Place(); return; }
        float dt = Time.deltaTime, yaw = root.eulerAngles.y + citizen.yaw;
        var player = Minimap.Anchor(); Vector3 want = Vector3.zero;
        if (player != null && Vehicle.Current == null)
        {
            Vector3 d = player.position - transform.position; d.y = 0f; float m = d.magnitude;
            if (m < GreetDistance)
            {
                look = 1f;
                if (Time.time - greetAt > GreetAgain) { greetAt = Time.time; Greetings++; if (PeopleTalk.Instance == null || VoiceLines.Instance == null) WorldBark.Say(transform, WorldBark.Greeting(citizen.id, citizen.female)); PersonFace.Speak(gameObject, 2.2f); }
                if (m < 0.9f && m > 0.01f) { want = aside - d / m * (1f - m); if (want.sqrMagnitude > 1f) want = want.normalized; } else if (m < 1.5f) want = aside;     // makes room instead of being walked through, and stays there until you are past
            }
            if (look > 0f && m > 0.01f && !citizen.moving && !citizen.Sitting) yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        }
        look = Mathf.Max(0f, look - dt * 0.5f);
        if (player != null && !citizen.Sitting && (player.position - transform.position).sqrMagnitude < 400f)
            foreach (var o in All)   // two at one stall stand side by side, not inside each other
            {
                if (o == this || o.citizen == null || !o.Visible) continue; Vector3 d = transform.position - o.transform.position; d.y = 0f; float m = d.sqrMagnitude; if (m > 2.9f) continue;
                if (citizen.moving) { if (Vector3.Dot(transform.forward, d) < 0f && Vector3.Dot(transform.forward, o.transform.forward) < 0.3f) { want = transform.right * 0.45f; break; } continue; }   // two who meet: each keeps to the right
                if (o.citizen.moving) continue; if (m > 0.64f) { if (m < 1.2f && want == Vector3.zero) want = aside; continue; }   // far enough now: no step back, or it would start again
                want = aside + (m > 0.001f ? d.normalized : Quaternion.Euler(0f, citizen.id * 77f, 0f) * Vector3.forward) * 0.5f; if (want.sqrMagnitude > 2.2f) want = aside; break;
            }
        aside = Vector3.MoveTowards(aside, want, dt * 1.1f);
        if (Time.time - shovedAt > 2.5f) shoved = Vector3.MoveTowards(shoved, Vector3.zero, dt * 0.6f);
        wasAt = transform.position; Place();
        // the legs follow what the body really did: no gliding while making room, no walking on the spot
        Vector3 went = transform.position - wasAt; went.y = 0f; float v = went.magnitude / Mathf.Max(dt, 1e-4f); if (v > 5f) v = pace;   // set down somewhere else
        pace = Mathf.Lerp(pace, v, 1f - Mathf.Exp(-10f * dt));
        bool walks = pace > (actor.Person != null && actor.Person.Current == "walk" ? 0.12f : 0.25f);
        if (walks && went.sqrMagnitude > 1e-8f) yaw = Mathf.Atan2(went.x, went.z) * Mathf.Rad2Deg;   // the way the body really goes: a bend, not a corner
        Face(yaw, walks ? 0.18f : 0.3f, walks ? 360f : 200f, dt);
        if (walks) { actor.Play("walking", "walk", "run"); if (actor.Person != null) actor.Person.Pace(pace); }
        else if (citizen.Sitting) actor.Play("sit", "idle");
        else if (look > 0.6f && Time.time - greetAt < 1.6f) actor.Play("emote-yes", "interact-right", "idle");
        else if (citizen.act == NpcSim.Act.Work && (Time.time + citizen.id * 1.7f) % 9f < 2f) actor.Play("interact-right", "idle");   // hands busy at the stall
        else if (!citizen.female && (citizen.id * 5 + (int)(Time.time / 17f)) % 4 == 0) actor.Play("idle-back", "idle");   // hands behind the back for a while
        else actor.Play("idle");
    }

    private void Face(float yaw, float time, float most, float dt) => transform.rotation = Quaternion.Euler(0f, PersonFeet.Turn(transform.eulerAngles.y, yaw, ref turning, time, most, dt), 0f);
}
