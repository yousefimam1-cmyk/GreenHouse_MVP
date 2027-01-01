using UnityEngine;

/// <summary>
/// A free place for the driver to stand after getting out: the driver's side first, then the other door, the ends, a ring
/// around the vehicle, open ground further away, and as the last resort the roof. Never inside a wall, another vehicle or a
/// person-high prop, never on the other side of a wall, never on a ledge far above or below.
/// </summary>
public static class VehicleExits
{
    public const float Radius = 0.3f, Height = 1.8f, MaxStep = 1.3f;
    /// <summary>Everything a person can be stuck in: all but the player and the outline copies.</summary>
    private const int Solid = ~((1 << 8) | (1 << 6));
    /// <summary>What stands between two places: walls and fences, not the vehicles and stalls on the interaction layer.</summary>
    private const int Walls = ~((1 << 8) | (1 << 6) | (1 << 7));

    public static Vector3 Find(Vehicle v)
    {
        Transform t = v.transform;
        Vector3 e = v.BodyHalfExtents, c = v.BodyCenter;
        float side = e.x + Radius + 0.3f, end = e.z + Radius + 0.35f, door = e.z * 0.2f;
        Vector3 at;
        if (v.exitPoint != null && Try(v, v.exitPoint.position, out at)) return at;
        foreach (var l in new[] { new Vector3(-side, 0f, door), new Vector3(-side, 0f, -e.z * 0.5f), new Vector3(side, 0f, door), new Vector3(side, 0f, -e.z * 0.5f), new Vector3(0f, 0f, -end), new Vector3(0f, 0f, end) })
            if (Try(v, Flat(t, new Vector3(c.x + l.x, 0f, c.z + l.z)), out at)) return at;
        float r0 = Mathf.Sqrt(e.x * e.x + e.z * e.z) + Radius + 0.2f;
        for (float r = r0; r < r0 + 5f; r += 1.2f)
            for (int k = 0; k < 12; k++)
                if (Try(v, t.position + Quaternion.Euler(0f, v.Yaw - 90f + k * 30f, 0f) * Vector3.forward * r, out at)) return at;
        float yaw = v.Yaw;
        if (StuckRescue.FindSpot(t.position, 0.5f, false, out at, ref yaw) && Free(at)) return at;
        return t.position + Vector3.up * (c.y + e.y + 0.1f);
    }

    private static Vector3 Flat(Transform t, Vector3 local) => t.position + Quaternion.Euler(0f, t.eulerAngles.y, 0f) * local;

    private static bool Try(Vehicle v, Vector3 p, out Vector3 at)
    {
        float ground = v.transform.position.y - v.rideHeight;
        at = Build.GroundNear(new Vector3(p.x, ground + 0.2f, p.z), MaxStep, MaxStep + 1f);
        if (Mathf.Abs(at.y - ground) > MaxStep) return false;
        if (!Free(at)) return false;
        Vector3 from = v.transform.position; from.y = ground + 1.1f;
        Vector3 to = at + Vector3.up * 1.1f;
        return !Physics.Linecast(from, to, Walls, QueryTriggerInteraction.Ignore);
    }

    /// <summary>Room for a standing person with the feet at p.</summary>
    public static bool Free(Vector3 p) =>
        !Physics.CheckCapsule(p + Vector3.up * (0.25f + Radius), p + Vector3.up * (Height - Radius), Radius, Solid, QueryTriggerInteraction.Ignore);
}
