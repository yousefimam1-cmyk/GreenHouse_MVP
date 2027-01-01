using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The farm's silo with its tipping pad beside the loading bay: stop on the pad with a load and it is tipped into the farm store
/// in a few seconds, kg by kg (nothing appears, nothing is lost). The heap in the pit grows and runs away while it lasts.
/// </summary>
public class GrainSilo : MonoBehaviour
{
    public static GrainSilo Instance { get; private set; }
    public const float Radius = 4.2f, TipSeconds = 8f;

    private Transform heap;
    private float stood, tipped, heapSize;
    private Vehicle load;
    private readonly List<string> goods = new List<string>();
    public bool Tipping { get; private set; }

    public static void Ensure()
    {
        if (Instance != null || DeliveryZone.LoadingBay == null) return;
        var bay = DeliveryZone.LoadingBay.transform;
        if (!Free(bay, out Vector3 at, out Quaternion turn)) return;
        var go = new GameObject("Grain silo");
        go.transform.SetPositionAndRotation(at, turn);
        Instance = go.AddComponent<GrainSilo>(); go.AddComponent<PalletYard>();
        Instance.Make();
    }

    private static readonly Collider[] hits = new Collider[24];
    /// <summary>Middle of the pad to middle of the planned bin (m).</summary>
    public const float PadFromBin = 5f;
    private static bool planned;
    private static float triedAt = -100f;
    private static int tries;
    private static Interactable[] things = new Interactable[0];

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { triedAt = -100f; tries = 0; things = new Interactable[0]; }

    /// <summary>Where the farm plan wants it (an object "GrainSiloSpot"), else the nearest empty ground round the loading bay: off the
    /// fields with their headland, clear of everything built. No room: no silo (the loading bay still takes the harvest).</summary>
    private static bool Free(Transform bay, out Vector3 at, out Quaternion turn)
    {
        at = bay.position; turn = bay.rotation;
        planned = FarmPlan.On && FarmPlan.Has("silo");
        if (planned)
        {   // the farm's own bin stands on the yard's edge: only the tipping pad lies before it, driven over along the yard
            at = FarmPlan.Pos("silo", at) + new Vector3(0f, 0f, PadFromBin); at = Build.OnGround(at); turn = Quaternion.Euler(0f, 90f, 0f);
            return true;
        }
        var spot = GameObject.Find("GrainSiloSpot");
        if (spot != null) { at = Build.OnGround(spot.transform.position); turn = spot.transform.rotation; return true; }
        if (Time.time - triedAt < 20f && Time.time >= triedAt) return false;
        if (tries++ >= 3) return false;
        triedAt = Time.time;
        things = FindObjectsByType<Interactable>(FindObjectsSortMode.None);   // once per search, not per spot
        float first = DeliveryZone.LoadingBay.radius + 7f;
        for (float r = first; r <= first + 24f; r += 3f)
            for (int k = 0; k < 12; k++)
            {
                turn = bay.rotation * Quaternion.Euler(0f, (k % 2 == 0 ? 0f : 90f), 0f);
                at = Build.OnGround(bay.position + bay.rotation * Quaternion.Euler(0f, 270f + (k + 1) / 2 * (k % 2 == 0 ? 30f : -30f), 0f) * Vector3.forward * r);
                if (Clear(at, turn)) return true;
            }
        return false;
    }

    private static bool Clear(Vector3 at, Quaternion turn)
    {
        var ff = FarmFields.Instance;
        // pad, silos and a trailer's length to drive on and off
        for (float x = -6.5f; x <= 3f; x += 3f) for (float z = -9f; z <= 9f; z += 3f)
        {
            Vector3 p = at + turn * new Vector3(x, 0f, z);
            if (ff != null && ff.FieldAt(p, 3f) != null || Buildings.OnRoad(p, 0.5f)) return false;
            if (Mathf.Abs(Build.GroundY(p) - at.y) > 0.6f) return false;
        }
        // trees, stalls and beds you can use have no solid collider everywhere
        foreach (var it in things)
        {
            if (it == null || it is Vehicle) continue;
            Vector3 l = Quaternion.Inverse(turn) * (it.transform.position - at);
            if (l.x > -8f && l.x < 4.5f && Mathf.Abs(l.z) < 9.5f) return false;
        }
        int n = Physics.OverlapBoxNonAlloc(at + turn * new Vector3(-1.8f, 2.6f, 0f), new Vector3(5.2f, 2.2f, 8.5f), hits, turn, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            if (hits[i] is TerrainCollider || hits[i] is CharacterController) continue;
            if (hits[i].GetComponentInParent<Vehicle>() != null || hits[i].GetComponentInParent<Actor>() != null) continue;   // they drive and walk away
            return false;
        }
        return true;
    }

    private void OnDestroy() { if (Instance == this) Instance = null; }

    private void Make()
    {
        var t = transform;
        var steel = Build.Mat(new Color(0.72f, 0.74f, 0.75f), 0.55f, 0.7f); var rib = Build.Mat(new Color(0.58f, 0.6f, 0.62f), 0.5f, 0.7f); var concrete = Build.Mat(new Color(0.6f, 0.58f, 0.54f), 0.1f); var dark = Build.Mat(new Color(0.12f, 0.12f, 0.12f), 0.3f, 0.5f);
        Loose(Build.Part(PrimitiveType.Cube, t, new Vector3(0f, 0.03f, 0f), new Vector3(5f, 0.06f, 6.5f), concrete, "Pad"));
        Loose(Build.Part(PrimitiveType.Cube, t, new Vector3(0f, 0.065f, -2.2f), new Vector3(2.6f, 0.02f, 1.2f), dark, "Pit grate"));
        for (int k = 0; k < 2 && !planned; k++)
        {
            Vector3 at = new Vector3(-4.6f, 0f, -1.7f + k * 3.4f);
            Build.Part(PrimitiveType.Cylinder, t, at + Vector3.up * 2.4f, new Vector3(2.9f, 2.4f, 2.9f), steel, "Silo");
            for (int r = 0; r < 6; r++) Loose(Build.Part(PrimitiveType.Cylinder, t, at + Vector3.up * (0.4f + r * 0.8f), new Vector3(2.96f, 0.03f, 2.96f), rib, "Ring"));
            for (int r = 0; r < 4; r++) Loose(Build.Part(PrimitiveType.Cylinder, t, at + Vector3.up * (4.88f + r * 0.18f), new Vector3(2.9f - r * 0.7f, 0.1f, 2.9f - r * 0.7f), steel, "Roof"));
        }
        if (!planned) Loose(Build.Part(PrimitiveType.Cylinder, t, new Vector3(-2.3f, 2.9f, -1.95f), new Vector3(0.22f, 3.3f, 0.22f), rib, "Elevator", new Vector3(0f, 0f, 38f)));
        else
        {   // from the pit up to the lid of the bin
            Vector3 a = new Vector3(1.4f, 0.1f, -2.2f), b = new Vector3(PadFromBin - 0.6f, 8.1f, 0f), d = b - a;
            var e = Build.Part(PrimitiveType.Cylinder, t, (a + b) * 0.5f, new Vector3(0.24f, d.magnitude * 0.5f, 0.24f), rib, "Elevator");
            e.transform.localRotation = Quaternion.FromToRotation(Vector3.up, d); Loose(e);
        }
        heap = new GameObject("Heap").transform; heap.SetParent(t, false); heap.localPosition = new Vector3(0f, 0.05f, -2.2f);
        var grain = Build.Mat(new Color(0.83f, 0.68f, 0.36f), 0.05f);
        for (int k = 0; k < 5; k++) Loose(Build.Part(PrimitiveType.Cylinder, heap, new Vector3(0f, 0.06f + k * 0.12f, 0f), new Vector3(2.4f - k * 0.48f, 0.06f, 1.6f - k * 0.32f), grain, "Grain"));
        heap.gameObject.SetActive(false);
        foreach (var r in GetComponentsInChildren<Renderer>(true)) r.gameObject.layer = 7;
        MinimapIcon.Add(gameObject, MinimapIconKind.Custom, new Color(0.85f, 0.7f, 0.35f), "", 14f);
    }

    private static void Loose(GameObject g) { var c = g.GetComponent<Collider>(); if (c != null) Destroy(c); }

    private void Update() => Tick(Time.deltaTime);

    /// <summary>The mill (or gin, huller, press) this load is standing at and that takes some of it, or null.</summary>
    private static ProcessingYard.Plant MillAt(Vehicle v)
    {
        var y = ProcessingYard.Instance;
        if (y == null) return null;
        var bay = DeliveryZone.LoadingBay;
        if (bay != null && (bay.transform.position - v.transform.position).magnitude < bay.radius + 1f) return null;   // here you load
        foreach (var p in y.Plants)
        {
            if (!p.owned || p.visual == null) continue;
            Vector3 d = p.visual.transform.position - (v.Trailer != null ? v.Trailer.transform.position : v.transform.position); d.y = 0f;
            Vector3 d2 = p.visual.transform.position - v.transform.position; d2.y = 0f;
            if (Mathf.Min(d.magnitude, d2.magnitude) > MillReach) continue;
            foreach (var g in ProcessingYard.Inputs(p)) if (v.Cargo.ContainsKey(g)) return p;
        }
        return null;
    }
    public const float MillReach = 6.5f;
    private ProcessingYard.Plant mill;

    public void Tick(float dt)
    {
        var v = Vehicle.Current;
        bool here = v != null && v.Cargo.Count > 0 && Mathf.Abs(v.Speed) < 0.6f && Flat(v.transform.position) < Radius && !NetSession.IsClient;
        if (!here && v != null && v.Trailer != null) here = v.Cargo.Count > 0 && Mathf.Abs(v.Speed) < 0.6f && Flat(v.Trailer.transform.position) < Radius && !NetSession.IsClient;
        if (!here && v != null && v.Cargo.Count > 0 && Mathf.Abs(v.Speed) < 0.6f && !NetSession.IsClient) { mill = MillAt(v); here = mill != null; } else mill = null;
        stood = here ? stood + dt : 0f;
        if (here && stood > 1f) Tip(v, dt);
        else if (tipped > 0f) End();
        Tipping = here && stood > 1f && tipped > 0f;
        float want = Tipping && mill == null ? 1f : 0f;
        if (heapSize == want && want == 0f) return;
        heapSize = Mathf.MoveTowards(heapSize, want, dt * (want > 0f ? 0.8f : 0.35f));
        heap.gameObject.SetActive(heapSize > 0.02f);
        heap.localScale = new Vector3(heapSize, heapSize, heapSize);
    }

    private float Flat(Vector3 p) { Vector3 d = p - transform.position; d.y = 0f; return d.magnitude; }

    private void Tip(Vehicle v, float dt)
    {
        var eco = EconomyManager.Instance;
        if (eco == null) return;
        load = v;
        float kg = Mathf.Max(20f, v.CargoCapacity / TipSeconds) * dt;
        goods.Clear();
        foreach (var k in v.Cargo.Keys) goods.Add(k);
        for (int i = 0; i < goods.Count && kg > 0f; i++)
        {
            float have = v.Cargo[goods[i]], take = Mathf.Min(have, kg);
            if (mill != null) { take = ProcessingYard.Instance.Deliver(mill, goods[i], take); if (take <= 0f) continue; atMill = true; }
            if (have - take < 0.001f) { if (mill == null) take = have; v.Cargo.Remove(goods[i]); } else v.Cargo[goods[i]] = have - take;
            if (mill == null) { eco.AddGood(goods[i], take); FieldBales.Arrived(goods[i], take, have); }
            kg -= take; tipped += take;
        }
        if (v.Cargo.Count == 0) End();
    }

    private bool atMill;

    private void End()
    {
        float kg = tipped; tipped = 0f; bool milled = atMill; atMill = false;
        if (milled && ProcessingYard.Instance != null) ProcessingYard.Instance.SaveStores();
        if (load != null) load.SaveCargo();
        load = null;
        if (kg < 0.5f) return;
        GameEvents.RaiseCustom("siloTip", kg);
        FcText.Say(FcText.R(milled ? "Tipped at the mill" : "Tipped into the silo") + ": " + kg.ToString("F0") + " " + FcText.R("kg"));
    }
}
