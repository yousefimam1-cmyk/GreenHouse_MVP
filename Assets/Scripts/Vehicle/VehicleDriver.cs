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
        var p = Actor.Spawn(Person, d.Open ? 1.45f : 1.05f, true, ActorMode.Driver, v.transform.TransformPoint(seat), v.transform);
        if (p == null) return null;
        p.vehicle = v; p.transform.localPosition = seat; p.transform.localRotation = Quaternion.identity;
        return p;
    }
}
