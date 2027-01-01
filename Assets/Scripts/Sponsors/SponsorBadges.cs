using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Puts the sponsor marks on a vehicle or machine model: grille, tailgate, steering wheel (positions per model in
/// sponsor_slots.json "badges", metres from the model's root) and the name on the water tanker's sides. Called by
/// VehicleSkin.Dress; the models themselves stay as they are.
/// </summary>
public static class SponsorBadges
{
    /// <summary>The tanker's side from the wave line up: height, half width (measured on the model). The sign follows the round.</summary>
    private static readonly Vector2[] TankSide = { new Vector2(1.72f, 1.006f), new Vector2(1.81f, 1.012f), new Vector2(1.88f, 0.994f), new Vector2(1.95f, 0.976f), new Vector2(2.02f, 0.955f), new Vector2(2.09f, 0.909f), new Vector2(2.16f, 0.852f) };

    public static List<Renderer> Put(GameObject root, string model)
    {
        var made = new List<Renderer>();
        foreach (var b in SponsorSlots.Data.badges)
        {
            if (b.model != model) continue;
            var mat = SponsorSlots.Picture(b.slot);
            if (mat == null) continue;
            var node = string.IsNullOrEmpty(b.node) ? null : Find(root.transform, b.node);
            if (node == null && b.node == "SteeringWheel") continue;
            var holder = new GameObject("Sponsor " + b.slot);
            holder.transform.SetParent(root.transform, false);
            holder.transform.localPosition = new Vector3(b.x, b.y, b.z);
            var n = new Vector3(b.nx, b.ny, b.nz);
            holder.transform.localRotation = Quaternion.LookRotation(n, Mathf.Abs(n.y) > 0.95f ? Vector3.forward : Vector3.up);
            if (node != null) holder.transform.SetParent(node, true);   // turns with the wheel, opens with the tailgate
            var m = new SponsorMesh();
            m.Badge(mat, new Vector3(0f, 0f, -0.006f), Quaternion.identity, b.size, 0.012f);
            made.AddRange(m.Emit(holder.transform, "Badge", false));
        }
        if (model == "TruckTanker") Tank(root.transform, made);
        foreach (var r in made) r.gameObject.layer = root.layer;
        return made;
    }

    private static void Tank(Transform root, List<Renderer> made)
    {
        var mat = SponsorSlots.Picture("water.tanker"); var row = SponsorSlots.Active("water.tanker");
        if (mat == null) return;
        var m = new SponsorMesh();
        float y0 = TankSide[0].x, y1 = TankSide[TankSide.Length - 1].x, zc = 0.2f, hw = row.w * 0.5f;
        foreach (float s in new[] { 1f, -1f })
            for (int i = 0; i + 1 < TankSide.Length; i++)
            {
                Vector2 a = TankSide[i], b = TankSide[i + 1]; float va = (a.x - y0) / (y1 - y0), vb = (b.x - y0) / (y1 - y0);
                // the reader's left: the rear on the truck's right side, the front on its left side
                System.Func<Vector2, float, Vector3> P = (q, side) => new Vector3(s * (q.y + 0.008f), q.x, zc - s * side * hw);
                m.Quad(mat, P(a, 1f), P(b, 1f), P(b, -1f), P(a, -1f), new Vector2(0f, va), new Vector2(0f, vb), new Vector2(1f, vb), new Vector2(1f, va));
            }
        made.AddRange(m.Emit(root, "Sponsor water.tanker", false));
    }

    private static Transform Find(Transform t, string name)
    {
        foreach (var c in t.GetComponentsInChildren<Transform>(true)) if (c.name == name) return c;
        return null;
    }
}
