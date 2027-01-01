using UnityEngine;

/// <summary>Someone at the wheel: the farmer model that shows while the vehicle is driven (Actor, Driver mode).</summary>
public static class VehicleDriver
{
    public const string Person = "Characters/character-male-a";

    public static Actor Seat(Vehicle v)
    {
        var a = v.Look != null ? v.Look.Anchor("driver") : null;
        var d = v.Def;
        if (d == null) return null;
        // a stand-in car is a closed shell: nobody would be seen, or a head would stick out of the roof
        if (a == null && !d.Open && !v.Look.real) return null;
        Vector3 seat = a != null ? v.transform.InverseTransformPoint(a.position) + new Vector3(0f, -0.42f, 0f)
            : new Vector3(0f, d.wheelRadius + (d.IsBike ? 0.12f : 0.05f) - d.ride, d.IsBike ? -0.3f : 0.1f);
        bool real = People.Available;   // the new people sit at their own size, hips on the seat
        var p = Actor.Spawn(Person, real ? 1.75f : d.Open ? 1.45f : 1.05f, true, ActorMode.Driver, v.transform.TransformPoint(seat), v.transform);
        if (p == null) return null;
        p.vehicle = v; p.transform.localPosition = seat; p.transform.localRotation = Quaternion.identity;
        if (p.Person != null) { p.Person.transform.localScale = Vector3.one * Fit; p.transform.localPosition = HipPoint(a, v.transform, d, d.ride) - p.Person.HipsIn("drive"); }
        return p;
    }

    /// <summary>A little under life size, so nobody's head cloth touches the roof.</summary>
    public const float Fit = 0.94f;

    /// <summary>The seat in the vehicle's own space: the model's driver anchor is the hip point.</summary>
    private static Vector3 HipPoint(Transform anchor, Transform root, VehicleDef d, float ride) => anchor != null ? root.InverseTransformPoint(anchor.position)
        : new Vector3(0f, d.wheelRadius + (d.IsBike ? 0.50f : 0.45f) - ride, d.IsBike ? -0.25f : 0.1f);

    /// <summary>Traffic: a driver, now and then a passenger, a few people in a microbus. They belong to the look and need no update.</summary>
    public static int SeatTraffic(VehicleModel look, VehicleDef d, Transform body, int seed)
    {
        if (!People.Available || look == null || d == null) return 0;
        var a = look.Anchor("driver");
        if (a == null) return 0;   // a stand-in shell: nobody would be seen
        Vector3 hip = HipPoint(a, body, d, 0f); int n = 0;
        Place(body, hip, "drive", false, seed, ref n);
        bool bus = d.id == "microbus" || d.kind == "bus";
        if (!d.Open && Mathf.Abs(hip.x) > 0.2f && (bus || seed % 3 == 0)) Place(body, new Vector3(-hip.x, hip.y, hip.z), "sit", seed % 2 == 0, seed + 3, ref n);
        if (bus) for (int i = 0; i < 2 + seed % 2; i++) Place(body, new Vector3(i % 2 == 0 ? -hip.x : hip.x, hip.y, hip.z - 0.95f - 0.85f * (i / 2)), "sit", (seed + i) % 3 == 0, seed + 7 * (i + 1), ref n);
        return n;
    }

    private static void Place(Transform body, Vector3 hip, string clip, bool female, int seed, ref int n)
    {
        var at = new GameObject(clip == "drive" ? "Traffic driver" : "Passenger").transform; at.SetParent(body, false);
        var go = People.Create(female ? "Characters/character-female-b" : Person, at, 1.75f); var p = People.BodyOf(go);
        if (p == null) { Object.Destroy(at.gameObject); return; }
        p.Wear(PersonLook.Regional(NpcWardrobe.EgyptianRegion, female, seed)); p.transform.localScale = Vector3.one * Fit; at.localPosition = hip - p.HipsIn(clip); p.Play(clip, 0f); p.Small(); n++;
    }
}
