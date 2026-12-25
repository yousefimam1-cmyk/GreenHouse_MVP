// The farm's own yard: on free ground, gate toward the fields, the first view, a house that grows with the project.
using System;
using System.Linq;
using UnityEngine;

static class FarmYardTests
{
    public static void Run()
    {
        Console.WriteLine("Farm yard: place, first view, growing house, Delta home");
        if (OpenWorld.Instance == null) { Program.BuildWorld(); FakeEngine.Run(3f); }
        int e0 = FakeEngine.Errors.Count;
        foreach (var region in new[] { "najd", "nile_delta" })
        {
            GameMenu.Instance.StartCareer(region, Career.Start.NewFarmer, Career.Economy.Normal); FakeEngine.Run(4f, 0.05f);
            DesertDressing.Instance.BuildAll(); FakeEngine.Run(0.5f);
            var y = FarmYard.Instance; string N = region == "najd" ? "Najd" : "Delta";
            T.Check($"{N}: the farm has a yard with a house", y != null && DesertDressing.Instance.HasHouse && y.Stage == 0, y == null ? "none: " + DesertDressing.Instance.YardWhy : "stage " + y.Stage + " house " + DesertDressing.Instance.HasHouse);
            if (y == null) continue;
            Vector3 c = y.transform.position; c.y = 0f; float R = FarmYard.HalfDepth;
            Func<Vector3, float> d = p => { p.y = 0f; return (p - c).magnitude; };
            var ff = FarmFields.Instance; string bad = "";
            foreach (var f in ff.Fields) if (d(f.center) < R + Mathf.Max(f.width, f.depth) * 0.5f) bad += f.name + " ";
            foreach (var g in GameManager.Instance.Greenhouses) if (d(g.transform.position) < R + 8f) bad += g.name + " ";
            if (AnimalPen.Instance != null && d(AnimalPen.Instance.transform.position) < R + 7f) bad += "pen "; if (d(DeliveryZone.LoadingBay.transform.position) < R + 6f) bad += "bay "; if (d(DeliveryZone.Market.transform.position) < R + 6f) bad += "market ";
            for (int k = 0; k < 4; k++) { float z = 7f + k * 8f + 4f; if (d(ff.GridCenter + ff.GridRotation * new Vector3(0f, 0f, z)) < R + 8f) bad += "office" + k + " "; }
            T.Check($"{N}: the yard is on free ground", bad == "", bad + c);
            string inGh = ""; foreach (var g in GameManager.Instance.Greenhouses) { Vector3 q = g.transform.position - y.View; q.y = 0f; if (q.magnitude < 12f) inGh += g.name + " " + q.magnitude; }
            T.Check($"{N}: a new farmer does not start inside a greenhouse", inGh == "", inGh);
            Vector3 v = y.View - y.transform.position; T.Check($"{N}: the first view is outside the gate, looking in", Vector3.Dot(v.normalized, y.transform.forward) > 0.9f && Vector3.Dot((y.LookAt - y.View).normalized, y.transform.forward) < -0.8f && OpenWorld.Instance.RoadNear(y.transform.position, 6f) == false);
            float h0 = Height(y); y.SetStage(3); FakeEngine.Tick(0.02f); float h3 = Height(y);
            T.Check($"{N}: the house grows with the project", y.Stage == 3 && h3 > h0 + 1f, h0 + " -> " + h3);
            var inside = y.GetComponentsInChildren<BoxCollider>(true).Where(b => b.transform.parent != null && b.transform.parent.name == "Farmhouse").Select(b => y.transform.InverseTransformPoint(b.transform.position)).ToList();
            T.Check($"{N}: the grown house stays inside the yard", inside.Count > 0 && inside.All(p => Math.Abs(p.x) < FarmYard.HalfWidth && Math.Abs(p.z) < FarmYard.HalfDepth));
            y.SetStage(0);
            T.Check($"{N}: lamps at the door, the tree and the gate", WorldLamps.Home.Count >= 3 && WorldLamps.Home.Count < 12, WorldLamps.Home.Count + "");
            DesertDressing.Instance.BuildAll(); FakeEngine.Run(0.2f);
            T.Check($"{N}: one yard after a rebuild", UnityEngine.Object.FindObjectsByType<FarmYard>(FindObjectsSortMode.None).Length == 1);
        }
        GameMenu.Instance.StartCareer("najd", Career.Start.NewFarmer, Career.Economy.Normal); FakeEngine.Run(0.5f);
        T.Check("Farm yard: no errors", FakeEngine.Errors.Count == e0, string.Join(" | ", FakeEngine.Errors.Skip(e0).Take(3)));
    }
    static float Height(FarmYard y) => y.transform.Find("Farmhouse").GetComponentsInChildren<BoxCollider>(true).Max(b => b.size.y);
}
