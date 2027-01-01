using System.Collections.Generic;
using UnityEngine;

/// <summary>A station beside a main road: its forecourt opens along the carriageway, so a truck with a trailer pulls in and drives on.</summary>
public class FuelSite
{
    public string id, nameEn, nameAr;
    public Vector3 pos;         // forecourt centre (y = the road's level, set by WorldShape)
    public float yaw;           // +z faces the road
    public int road, idx;       // the road point it stands beside
}

/// <summary>Where the roadside stations are, and the distance to fuel by road.</summary>
public static class FuelStations
{
    public const float PadRadius = 17f, PumpRadius = 13f, FromKerb = 16f;

    private struct Def { public float x, z; public string en, ar; public Def(float x, float z, string en, string ar) { this.x = x; this.z = z; this.en = en; this.ar = ar; } }

    // metres from the world centre; the station snaps to the nearest road, on the side the point lies on
    private static readonly Def[] Najd =
    {
        new Def(-1146f, 915f, "Al Ghada station", "محطة الغضا"),
        new Def(1055f, 1275f, "Al Reem station", "محطة الريم"),
        new Def(-412f, -344f, "Al Sidra station", "محطة السدرة"),
        new Def(82f, -1580f, "Al Talh station", "محطة الطلح"),
        new Def(-209f, 825f, "Al Ghadeer station", "محطة الغدير"),
        new Def(1674f, 750f, "Al Hudhud station", "محطة الهدهد"),
        new Def(-1503f, -841f, "Al Arfaj station", "محطة العرفج"),
        new Def(-1675f, 527f, "Al Samar station", "محطة السمر"),
        new Def(57f, -402f, "Al Nafl station", "محطة النفل"),
    };
    private static readonly Def[] Delta =
    {
        new Def(-462f, 712f, "Al Gemeza station", "محطة الجميزة"),
        new Def(-291f, -1654f, "Al Safsafa station", "محطة الصفصافة"),
        new Def(-1172f, 238f, "Al Karawan station", "محطة الكروان"),
        new Def(1621f, -16f, "Al Sanabel station", "محطة السنابل"),
        new Def(312f, 1291f, "Al Yasmin station", "محطة الياسمين"),
        new Def(-1500f, 21f, "Al Bardi station", "محطة البردي"),
        new Def(248f, -433f, "Al Nawras station", "محطة النورس"),
        new Def(835f, 788f, "Al Tout station", "محطة التوتة"),
        new Def(-456f, 1021f, "Al Fanar station", "محطة الفنار"),
        new Def(-121f, 707f, "Al Qandil station", "محطة القنديل"),
    };

    public static void Place(WorldLayout L)
    {
        L.Fuels.Clear();
        var defs = L.Delta ? Delta : Najd;
        for (int i = 0; i < defs.Length; i++)
        {
            var d = defs[i];
            var s = Beside(L, L.Center + new Vector3(d.x, 0f, d.z));
            if (s == null) continue;
            s.id = "fuel" + (i + 2); s.nameEn = d.en; s.nameAr = d.ar;
            L.Fuels.Add(s);
        }
    }

    /// <summary>The station spot beside the road nearest to p, on p's side of it.</summary>
    public static FuelSite Beside(WorldLayout L, Vector3 p)
    {
        if (!Snap(L, p, out int road, out int idx, out _)) return null;
        var r = L.Roads[road];
        Vector3 q = Flat(r.path[idx]), t = Flat(r.path[Mathf.Min(idx + 1, r.path.Count - 1)] - r.path[Mathf.Max(idx - 1, 0)]).normalized;
        Vector3 n = Vector3.Cross(Vector3.up, t);
        if (Vector3.Dot(n, Flat(p) - q) < 0f) n = -n;
        return new FuelSite { pos = q + n * (r.width * 0.5f + FromKerb), yaw = Mathf.Atan2(-n.x, -n.z) * Mathf.Rad2Deg, road = road, idx = idx };
    }

    private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

    private static bool Snap(WorldLayout L, Vector3 p, out int road, out int idx, out float off)
    {
        road = -1; idx = 0; float best = float.MaxValue;
        for (int r = 0; r < L.Roads.Count; r++)
        {
            if (L.Roads[r].ferry) continue;
            var path = L.Roads[r].path;
            for (int i = 0; i < path.Count; i++)
            {
                float x = path[i].x - p.x, z = path[i].z - p.z, d = x * x + z * z;
                if (d < best) { best = d; road = r; idx = i; }
            }
        }
        off = Mathf.Sqrt(best);
        return road >= 0;
    }

    private static float Along(List<Vector3> path, int from, int to)
    {
        float s = 0f;
        for (int i = Mathf.Min(from, to), end = Mathf.Max(from, to); i < end; i++) s += Flat(path[i + 1] - path[i]).magnitude;
        return s;
    }

    /// <summary>Road distances from a set of fuel spots: built once, then asked for any road position.</summary>
    public class Map
    {
        private readonly WorldLayout L;
        private readonly float[] dist;          // per node
        private readonly int[] from;            // which spot that is
        private readonly List<(int road, int idx, float off)> at = new List<(int, int, float)>();

        public Map(WorldLayout layout, IList<Vector3> spots)
        {
            L = layout;
            dist = new float[L.Nodes.Count]; from = new int[L.Nodes.Count];
            for (int i = 0; i < dist.Length; i++) { dist[i] = float.MaxValue; from[i] = -1; }
            for (int s = 0; s < spots.Count; s++)
            {
                if (!Snap(L, spots[s], out int road, out int idx, out float off)) { at.Add((-1, 0, 0f)); continue; }
                at.Add((road, idx, off));
                var r = L.Roads[road];
                Take(r.a, off + Along(r.path, 0, idx), s); Take(r.b, off + Along(r.path, idx, r.path.Count - 1), s);
            }
            var done = new bool[dist.Length];
            while (true)
            {
                int n = -1;
                for (int i = 0; i < dist.Length; i++) if (!done[i] && dist[i] < float.MaxValue && (n < 0 || dist[i] < dist[n])) n = i;
                if (n < 0) break;
                done[n] = true;
                foreach (int ri in L.Nodes[n].roads)
                {
                    var r = L.Roads[ri];
                    if (!r.ferry) Take(r.a == n ? r.b : r.a, dist[n] + r.Length, from[n]);
                }
            }
        }

        private void Take(int node, float d, int spot) { if (d < dist[node]) { dist[node] = d; from[node] = spot; } }

        /// <summary>The nearest spot by road from the point idx of a road (-1 = none).</summary>
        public int On(int road, int idx, out float metres)
        {
            var r = L.Roads[road];
            float a = dist[r.a] + Along(r.path, 0, idx), b = dist[r.b] + Along(r.path, idx, r.path.Count - 1);
            int spot = a <= b ? from[r.a] : from[r.b]; metres = Mathf.Min(a, b);
            for (int s = 0; s < at.Count; s++)
                if (at[s].road == road) { float d = at[s].off + Along(r.path, idx, at[s].idx); if (d < metres) { metres = d; spot = s; } }
            return spot;
        }

        public int Nearest(Vector3 p, out float metres)
        {
            if (!Snap(L, p, out int road, out int idx, out float off)) { metres = float.MaxValue; return -1; }
            int spot = On(road, idx, out metres);
            metres += off;
            return spot;
        }
    }
}
