using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// People and animals take up room: whoever walks (or rides) into one without a collider of its own is held off and slides round it, no jolt.
/// Nobody is ever shut in: who gets no further for a second and a half is let through for a moment. Hens and cats run between the feet.
/// The list of who is about comes from NpcBump (once a second).
/// </summary>
[MazraaSystem(83)]
public class BodyRoom : MonoBehaviour
{
    public static BodyRoom Instance { get; private set; }
    public const float Feet = 0.35f, Small = 0.3f, Yield = 0.35f, LetGo = 1.5f, Through = 2f;
    public int Held { get; private set; }
    private CharacterController cc; private Transform who; private float pinned; private Vector3 pinnedAt; private Transform ghost; private float ghostUntil;
    private readonly Dictionary<Transform, bool> own = new Dictionary<Transform, bool>(); private float forget;
    private void Awake() => Instance = this;
    private void OnDestroy() { if (Instance == this) Instance = null; }

    /// <summary>How far to step so that two round bodies no longer overlap (zero when they do not).</summary>
    public static Vector3 Apart(Vector3 me, Vector3 other, float room, Vector3 fallback)
    {
        Vector3 d = me - other; d.y = 0f; float m = d.magnitude; if (m >= room) return Vector3.zero;
        return (m > 0.02f ? d / m : fallback) * (room - m);
    }

    private void LateUpdate()
    {
        var bump = NpcBump.Instance; var p = CozyFx.Player; if (bump == null || p == null || !p.gameObject.activeInHierarchy || Vehicle.Current != null || CutsceneDirector.Busy || Time.deltaTime <= 0f) return;
        if (who != p) { who = p; cc = p.GetComponent<CharacterController>(); } if (cc == null || !cc.enabled) return;
        if ((forget -= Time.deltaTime) <= 0f) { forget = 3f; own.Clear(); }
        float mine = AnimalRide.Riding ? 0.6f : Feet; bool stuck = false; var list = bump.Targets; Vector3 at = p.position;
        for (int i = 0; i < list.Count; i++)
        {
            var t = list[i]; if (t == null) continue; Vector3 q = t.position; float dx = q.x - at.x, dz = q.z - at.z; if (dx * dx + dz * dz > 4f || Mathf.Abs(q.y - at.y) > 1.7f || !t.gameObject.activeInHierarchy || AnimalRide.IsMount(t)) continue;
            float r = NpcBump.Radius(t.gameObject); var body = t.GetComponent<Actor>(); if (body != null && body.Body != null && body.Body.Species.radius < 0.25f) r = 0f; if (r < Small || (ghost == t && Time.time < ghostUntil) || Solid(t)) continue;
            var react = t.GetComponent<BumpReaction>(); if (react != null && react.Busy) continue; var w = t.GetComponent<TownWalker>(); if (w != null && !w.Visible) continue;
            bool animal = NpcBump.IsAnimal(t.gameObject); if (animal && r < 0.5f && AnimalRide.Riding) continue; var act = t.GetComponent<Actor>(); if (act != null && act.mode == ActorMode.FollowPlayer) continue;   // the own dog runs along and dodges; small ones get out of a horse's way
            r = Mathf.Min(r, 0.55f) * (animal ? 1f : 0.7f); Vector3 off = Apart(p.position, q, mine + r, -p.forward); if (off.sqrMagnitude < 1e-6f) continue;
            cc.Move(off); Held++; stuck = true; Vector3 m = p.position - pinnedAt; m.y = 0f; if (m.sqrMagnitude > 0.16f) { pinnedAt = p.position; pinned = 0f; }
            pinned += Time.deltaTime; if (pinned > Yield) StepAside(t, q - p.position, p.forward); if (pinned > LetGo) { ghost = t; ghostUntil = Time.time + Through; pinned = 0f; }
        }
        if (!stuck) pinned = 0f;
    }

    /// <summary>After a moment they step out of the way, to the side they are already on.</summary>
    private static void StepAside(Transform t, Vector3 to, Vector3 forward)
    {
        Vector3 side = Vector3.Cross(Vector3.up, forward).normalized; if (Vector3.Dot(side, to) < 0f) side = -side;
        Vector3 step = side * (1.1f * Time.deltaTime), at = t.position + Vector3.up * 0.9f;
        if (Physics.CheckCapsule(at + side * 0.4f, at + side * 0.4f + Vector3.up * 0.4f, 0.2f, ~((1 << 6) | (1 << 7) | (1 << 8)), QueryTriggerInteraction.Ignore)) step = -step;   // a wall that way: the other one
        var w = t.GetComponent<TownWalker>(); if (w != null && w.enabled) w.Shove(step); else t.position += step;
    }

    private bool Solid(Transform t)
    {
        bool s; if (own.TryGetValue(t, out s)) return s;
        foreach (var c in t.GetComponentsInChildren<Collider>()) if (c.enabled && !c.isTrigger) { s = true; break; }
        own[t] = s; return s;
    }
}
