using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The Delta's train: a diesel engine and five coaches of its own design, north or south every six hours, slowing into the
/// halt and waiting there. Cars on the road stop at the crossing while it comes (it is an obstacle for TrafficSim), and it
/// pushes nobody: it stops for the player on the rails.
/// </summary>
public class WorldTrain : MonoBehaviour
{
    public const float TopSpeed = 17f, WaitAtHalt = 30f; public static readonly float[] Hours = { 0f, 6f, 12f, 18f };
    public static WorldTrain Instance { get; private set; }
    private float half, z, speed, wait, haltZ = 280f; private int dir = 1; private float lastHour = -1f; private bool halted;
    private readonly List<Transform> cars = new List<Transform>();
    public bool Running { get; private set; }
    public int Passes { get; private set; }
    public float Speed => speed;
    /// <summary>Nose of the train along the line (world z).</summary>
    public float NoseZ => transform.position.z + z;
    public const float Length = 6 * 15.4f;

    public static WorldTrain Create(Transform parent, Vector3 at, float half)
    {
        var go = new GameObject("Train"); go.transform.SetParent(parent, false); go.transform.position = at; var t = go.AddComponent<WorldTrain>(); t.half = half; Instance = t;
        for (int i = 0; i < 6; i++)
        {
            var c = new GameObject(i == 0 ? "Engine" : "Coach " + i); c.transform.SetParent(go.transform, false); var m = new WorldMesh(); Carriage(m, i == 0); m.Emit(c.transform, "Train", true);
            c.layer = DesertProps.PropLayer; var b = c.AddComponent<BoxCollider>(); b.center = new Vector3(0f, 2f, 0f); b.size = new Vector3(2.9f, 3.8f, 14.8f); var rb = c.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.useGravity = false; t.cars.Add(c.transform); c.SetActive(false);
        }
        return t;
    }

    private static void Carriage(WorldMesh m, bool engine)
    {
        var q = Quaternion.identity; var body = engine ? WorldPlaces.Paint(0.12f, 0.27f, 0.42f, 0.4f) : WorldPlaces.Paint(0.72f, 0.68f, 0.56f, 0.4f); var band = WorldPlaces.Paint(0.55f, 0.16f, 0.1f, 0.4f);
        m.Box(new Vector3(0f, 0.75f, 0f), new Vector3(2.5f, 0.3f, 14.6f), q, WorldPlaces.SteelDark);
        foreach (float b in new[] { -5f, 5f }) foreach (float w in new[] { -1.1f, 1.1f }) foreach (float s in new[] { -0.82f, 0.68f }) m.Cylinder(new Vector3(s, 0.46f, b + w), 0.46f, 0.14f, 14, Quaternion.Euler(0f, 0f, -90f), WorldPlaces.SteelDark);
        if (engine)
        {
            m.Box(new Vector3(0f, 1.05f, -1f), new Vector3(2.2f, 2.3f, 11.4f), q, body); m.Box(new Vector3(0f, 1.05f, 5.6f), new Vector3(2.75f, 2.9f, 2.4f), q, body); m.Box(new Vector3(0f, 2.75f, 6.82f), new Vector3(2.3f, 0.9f, 0.08f), q, WorldPlaces.Glass); m.Box(new Vector3(0f, 1.5f, 6.84f), new Vector3(2.5f, 0.35f, 0.06f), q, band);
            foreach (float s in new[] { -0.8f, 0.8f }) m.Box(new Vector3(s, 2f, 6.86f), new Vector3(0.3f, 0.3f, 0.08f), q, WorldPlaces.Glow(1f, 0.92f, 0.7f)); for (int i = 0; i < 7; i++) foreach (float s in new[] { -1.12f, 1.12f }) m.Box(new Vector3(s, 1.7f, -5.4f + i * 1.4f), new Vector3(0.05f, 1.1f, 1f), q, WorldPlaces.SteelDark); m.Cylinder(new Vector3(0f, 3.3f, -2f), 0.3f, 0.5f, 10, q, WorldPlaces.SteelDark);
            return;
        }
        m.Box(new Vector3(0f, 1.05f, 0f), new Vector3(2.8f, 2.7f, 14.4f), q, body); m.Box(new Vector3(0f, 1.4f, 0f), new Vector3(2.84f, 0.4f, 14.42f), q, band); m.Box(new Vector3(0f, 3.75f, 0f), new Vector3(2.5f, 0.22f, 14.2f), q, WorldPlaces.Steel);
        for (int i = 0; i < 9; i++) foreach (float s in new[] { -1.41f, 1.41f }) m.Box(new Vector3(s, 2.25f, -5.8f + i * 1.45f), new Vector3(0.05f, 0.85f, 1.05f), q, WorldPlaces.Glass); foreach (float z in new[] { -6.7f, 6.7f }) foreach (float s in new[] { -1.42f, 1.42f }) m.Box(new Vector3(s, 1.2f, z), new Vector3(0.05f, 2.1f, 0.8f), q, WorldPlaces.SteelDark);
    }

    private void Awake() => Instance = this;
    private void OnDestroy() { if (Instance == this) Instance = null; }

    /// <summary>Start a run now (the timetable does this every six hours).</summary>
    public void Depart(int direction)
    {
        dir = direction >= 0 ? 1 : -1; z = -dir * half; speed = TopSpeed; Running = true; halted = false; wait = 0f;
        foreach (var c in cars) c.gameObject.SetActive(true); Place();
    }

    private void Update()
    {
        float h = TownLife.Hour;
        if (lastHour >= 0f && !Running) for (int i = 0; i < Hours.Length; i++) if (Crossed(lastHour, h, Hours[i])) Depart(i % 2 == 0 ? 1 : -1);
        lastHour = h;
        if (!Running) return;
        float dt = Mathf.Min(Time.deltaTime, 0.1f), want = TopSpeed;
        if (!halted)
        {   // brake into the halt (the train's middle at the platform)
            float left = (haltZ + dir * Length * 0.5f - z) * dir;
            if (left > -2f) want = Mathf.Min(want, Mathf.Sqrt(2f * 0.7f * Mathf.Max(0f, left)));
            if (left < 1f && left > -6f) { speed = 0f; wait += dt; if (wait > WaitAtHalt) halted = true; return; }
        }
        var p = Minimap.Anchor();
        if (p != null) { float ahead = (p.position.z - NoseZ) * dir; if (Mathf.Abs(p.position.x - transform.position.x) < 2.6f && ahead > -1f && ahead < speed * speed / 5f + 12f && p.position.y < transform.position.y + 3f) want = 0f; }
        speed = Mathf.MoveTowards(speed, want, (want < speed ? 2.6f : 0.8f) * dt); z += dir * speed * dt; Place();
        if (z * dir > half + Length) { Running = false; Passes++; foreach (var c in cars) c.gameObject.SetActive(false); }
    }
    private static bool Crossed(float a, float b, float t) => b >= a ? t > a && t <= b : t > a || t <= b;

    private void Place()
    {
        for (int i = 0; i < cars.Count; i++) { float at = z - dir * (7.6f + i * 15.4f); cars[i].localPosition = new Vector3(0f, 0f, at); cars[i].localRotation = Quaternion.Euler(0f, dir > 0 ? 0f : 180f, 0f); bool on = Mathf.Abs(at) < half; if (cars[i].gameObject.activeSelf != on) cars[i].gameObject.SetActive(on); }
    }

    /// <summary>Is the crossing at world z closed (train near or on it)?</summary>
    public bool Closed(float crossingZ) { if (!Running) return false; float ahead = (crossingZ - NoseZ) * dir; return ahead < 130f && ahead > -Length - 8f; }
}
