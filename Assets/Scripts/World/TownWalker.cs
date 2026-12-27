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
    private Transform root; private float lift, greetAt = -100f, look; private Vector3 aside;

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
        p += aside;
        if (onGround) { if ((p.x - groundAt.x) * (p.x - groundAt.x) + (p.z - groundAt.z) * (p.z - groundAt.z) > 0.04f) { groundAt = p; groundY = Build.GroundNear(p + Vector3.up).y; } p.y = Mathf.MoveTowards(transform.position.y, groundY, Mathf.Max(0.02f, Time.deltaTime)); if (Mathf.Abs(p.y - groundY) > 1f) p.y = groundY; }
        transform.position = p;
    }

    private float held; private Transform heldBy;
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
            if (heldBy != null && !citizen.Sitting) { Vector3 to = heldBy.position - transform.position; to.y = 0f; if (to.sqrMagnitude > 0.01f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), 260f * Time.deltaTime); }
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
                if (m < 0.9f && m > 0.01f) want = -d / m * (0.9f - m);     // makes room instead of being walked through
            }
            if (look > 0f && m > 0.01f && !citizen.moving && !citizen.Sitting) yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        }
        look = Mathf.Max(0f, look - dt * 0.5f);
        if (player != null && !citizen.moving && !citizen.Sitting && (player.position - transform.position).sqrMagnitude < 400f)
            foreach (var o in All)   // two at one stall stand side by side, not inside each other
            {
                if (o == this || o.citizen == null || !o.Visible) continue; Vector3 d = transform.position - o.transform.position; d.y = 0f; float m = d.sqrMagnitude; if (m > 0.64f) continue;
                want = aside + (m > 0.001f ? d.normalized : Quaternion.Euler(0f, citizen.id * 77f, 0f) * Vector3.forward) * 0.5f; if (want.sqrMagnitude > 2.2f) want = aside; break;
            }
        aside = Vector3.MoveTowards(aside, want, dt * 1.6f);
        Place();
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.Euler(0f, yaw, 0f), 300f * dt);
        if (citizen.moving || aside.sqrMagnitude > 4f) { actor.Play("walking", "walk", "run"); if (actor.Person != null) actor.Person.Pace(citizen.speed); }
        else if (citizen.Sitting) actor.Play("sit", "idle");
        else if (look > 0.6f && Time.time - greetAt < 1.6f) actor.Play("emote-yes", "interact-right", "idle");
        else if (citizen.act == NpcSim.Act.Work && (Time.time + citizen.id * 1.7f) % 9f < 2f) actor.Play("interact-right", "idle");   // hands busy at the stall
        else actor.Play("idle");
    }
}
