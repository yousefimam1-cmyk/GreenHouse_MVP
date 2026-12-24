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
        transform.position = p + aside;
    }

    private void Update()
    {
        if (actor == null || citizen == null || root == null) return;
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
                if (Time.time - greetAt > GreetAgain) { greetAt = Time.time; Greetings++; WorldBark.Say(transform, WorldBark.Greeting(citizen.id, citizen.female)); }
                if (m < 0.9f && m > 0.01f) want = -d / m * (0.9f - m);     // makes room instead of being walked through
            }
            if (look > 0f && m > 0.01f && !citizen.moving && !citizen.Sitting) yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        }
        look = Mathf.Max(0f, look - dt * 0.5f);
        aside = Vector3.MoveTowards(aside, want, dt * 1.6f);
        Place();
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.Euler(0f, yaw, 0f), 300f * dt);
        if (citizen.moving) actor.Play("walking", "walk", "run");
        else if (citizen.Sitting) actor.Play("sit", "idle");
        else if (look > 0.6f && Time.time - greetAt < 1.6f) actor.Play("emote-yes", "interact-right", "idle");
        else actor.Play("idle");
    }
}

/// <summary>Runs a town's people (on the town's life object: only while the town is near).</summary>
public class TownLife : MonoBehaviour
{
    public NpcSim sim; private bool fresh = true; private int lastDay; private float lastHour;
    public static float Hour => WorldClock.Instance != null ? (6f + WorldClock.Instance.DayProgress * 24f) % 24f : 10f;
    /// <summary>The calendar day at this hour (WorldClock's day starts at 06:00).</summary>
    public static int Day { get { var c = WorldClock.Instance; return c == null ? 1 : c.Day + (c.DayProgress >= 0.75f ? 1 : 0); } }

    private void OnEnable() => fresh = true;
    private void Update()
    {
        if (sim == null) return;
        int day = Day; float hour = Hour, gone = (day - lastDay) * 24f + hour - lastHour;
        if (fresh || gone < -0.01f || gone > 1.5f) { sim.CatchUp(day, hour); fresh = false; } else sim.Step(Time.deltaTime, day, hour);
        lastDay = day; lastHour = hour;
    }
}

/// <summary>A short line over somebody's head (one at a time), in the region's own dialect.</summary>
public static class WorldBark
{
    private static readonly (string en, string ar)[] Najd =
    {
        ("Peace be upon you!", "السلام عليكم!"), ("Welcome, welcome!", "يا هلا ومرحبا!"), ("How is the farm?", "وش علوم المزرعة؟"), ("Come, have coffee!", "أقلط، القهوة جاهزة!"), ("God give you strength!", "الله يعطيك العافية!"),
        ("You brought dates?", "معك تمر؟"),
    };
    private static readonly (string en, string ar)[] Delta =
    {
        ("Peace be upon you!", "السلام عليكم!"), ("Good morning, neighbour!", "صباح الفل يا جار!"), ("How are the crops?", "أخبار الزرع إيه؟"), ("Come drink tea!", "اتفضل اشرب شاي!"), ("You lit up the place!", "نوّرت البلد!"),
        ("Is that mud or cologne?", "دي طينة ولا ريحة؟"),
    };
    public static IEnumerable<(string en, string ar)> All { get { foreach (var l in Najd) yield return l; foreach (var l in Delta) yield return l; } }
    private static GameObject bubble; private static TMPro.TextMeshPro text; private static float until;
    public static string Last { get; private set; } = "";
    public static int Said { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { bubble = null; text = null; until = 0f; Last = ""; Said = 0; }

    public static (string en, string ar) Greeting(int id, bool female)
    {
        var l = Regions.CurrentId == "nile_delta" ? Delta : Najd; int day = WorldClock.Instance != null ? WorldClock.Instance.Day : 0;
        return female ? l[(id + day) % 3] : l[(id + day) % l.Length];
    }

    public static void Say(Transform who, (string en, string ar) line)
    {
        if (who == null || Time.time < until) return;
        until = Time.time + 2.6f; Last = line.en; Said++;
        if (bubble == null)
        {
            bubble = new GameObject("Bark"); text = bubble.AddComponent<TMPro.TextMeshPro>(); text.alignment = TMPro.TextAlignmentOptions.Center; text.fontSize = 2.2f; text.color = new Color(1f, 0.97f, 0.88f); text.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
            Loc.ExcludeFromScene(text); bubble.AddComponent<Billboard>().keepText = true; bubble.AddComponent<BarkTimer>();
        }
        bubble.transform.SetParent(who, false); bubble.transform.localPosition = new Vector3(0f, 2.15f, 0f);
        if (Loc.IsArabic) { var f = Loc.ArabicFont; if (f != null) text.font = f; text.text = ArabicShaper.Shape(line.ar); } else text.text = line.en;
        bubble.SetActive(true);
    }
    private class BarkTimer : MonoBehaviour { private void Update() { if (Time.time >= until) gameObject.SetActive(false); } }
}
