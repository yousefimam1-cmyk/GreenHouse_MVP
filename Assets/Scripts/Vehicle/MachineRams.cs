using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Hydraulic cylinders of the machine models: "Ram_x_Barrel" and "Ram_x_Rod" hang on two different parts by their pins. After
/// the parts have moved both are turned so that they point at each other again.
/// </summary>
public sealed class MachineRams
{
    private struct Ram { public Transform barrel, rod; public Quaternion barrelRot, rodRot; public Vector3 barrelDir, rodDir; }
    private readonly List<Ram> rams = new List<Ram>();
    public int Count => rams.Count;

    /// <summary>Find the pairs; call it with the machine in its rest pose.</summary>
    public MachineRams(Transform root)
    {
        var all = root.GetComponentsInChildren<Transform>(true);
        foreach (var b in all)
        {
            if (!b.name.StartsWith("Ram_") || !b.name.EndsWith("_Barrel")) continue;
            string other = b.name.Substring(0, b.name.Length - 7) + "_Rod";
            foreach (var r in all)
            {
                if (r.name != other) continue;
                Vector3 bd = Seen(b, r), rd = Seen(r, b);
                if (bd.sqrMagnitude > 1e-6f && rd.sqrMagnitude > 1e-6f) rams.Add(new Ram { barrel = b, rod = r, barrelRot = b.localRotation, rodRot = r.localRotation, barrelDir = bd, rodDir = rd });
                break;
            }
        }
    }

    /// <summary>From one pin to the other, in the space of the part it hangs on.</summary>
    private static Vector3 Seen(Transform from, Transform to) => from.parent.InverseTransformPoint(to.position) - from.localPosition;

    public void Aim()
    {
        for (int i = 0; i < rams.Count; i++)
        {
            var r = rams[i];
            r.barrel.localRotation = Quaternion.FromToRotation(r.barrelDir, Seen(r.barrel, r.rod)) * r.barrelRot;
            r.rod.localRotation = Quaternion.FromToRotation(r.rodDir, Seen(r.rod, r.barrel)) * r.rodRot;
        }
    }
}
