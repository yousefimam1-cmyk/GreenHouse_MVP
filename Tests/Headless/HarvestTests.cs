// A full pass cuts the whole field: the hired driver, the tractor's harvester and the combine, with the small mistakes a player makes.
using System;
using System.Linq;
using System.Reflection;
using UnityEngine;

static class HarvestTests
{
    const float Dt = 0.02f;

    public static void Run()
    {
        Program.BuildWorld(); FakeEngine.Run(3f);
        for (int i = 0; i < 400 && LoadingScreen.Visible; i++) FakeEngine.Tick(0.1f);
        var intro = UnityEngine.Object.FindAnyObjectByType<StoryIntro>();
        if (intro != null) typeof(StoryIntro).GetMethod("Close", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(intro, null);
        Loc.SetLanguage(Language.English); int e0 = FakeEngine.Errors.Count;
        Console.WriteLine("Harvest: nothing is left standing");
        var ff = FarmFields.Instance; var home = ff.Fields[0]; EconomyManager.Instance.AddMoney(100000);
        var c = CatalogueVehicle.Create(VehicleCatalogue.Find("combine"), "test_cut", new Vector3(1200f, 0f, 1200f), 0f) as CombineVehicle;
        T.Check("Tractor harvester: the model is as wide as what it cuts", Math.Abs(FarmTools.Width(Implement.Harvester) - Wide(Tractor.Instance.Visual(Implement.Harvester))) < 0.8f, FarmTools.Width(Implement.Harvester) + " m, model " + Wide(Tractor.Instance.Visual(Implement.Harvester)));

        // a player's passes: side by side at the width of the header, 0.25 m off to either side, slowing down on the way
        foreach (var size in Environment.GetEnvironmentVariable("MAZRAA_PROF") != null ? new Vector2[0] : new[] { new Vector2(10f, 14f), new Vector2(40f, 30f), new Vector2(90f, 70f) })
        {
            var f = ff.CreateField(960, "Cut", home.center + new Vector3(0f, 0f, 260f), Quaternion.Euler(0f, 20f, 0f), size.x, size.y, "farm");
            Ready(ff, f); int all = FC.Ripe(f); Passes(c, f, CombineVehicle.Width, 0.25f);
            T.Check("Combine: " + size.x + " x " + size.y + " m (" + f.cellSize + " m cells), passes side by side leave no crop", all == f.Cells && FC.Ripe(f) == 0, FC.Ripe(f) + " of " + all + Map(f));
            // but one pass takes only its own width out of the standing crop
            Ready(ff, f); One(c, f, 0f, 1, CombineVehicle.Width, 0f, 0f); float took = (all - FC.Ripe(f)) * f.CellArea / f.depth;
            T.Check("Combine: one pass through standing crop takes its own width", took > 1.9f && took < CombineVehicle.Width + f.cellSize + 0.35f, took + " m");
            ff.RemoveField(f, true);
        }

        // the hired driver on the farm's own field and on open land
        var t = Tractor.Instance; var d = FieldDriver.Ensure();
        foreach (int k in Environment.GetEnvironmentVariable("MAZRAA_PROF") != null ? new[] { 1 } : new[] { 0, 2 })
        {
            var f = k == 0 ? home : ff.CreateField(961, "Hired", home.center + new Vector3(0f, 0f, 260f), Quaternion.Euler(0f, 25f, 0f), 24f, 18f, "farm");
            Ready(ff, f); T.Set(t, "<Fuel>k__BackingField", 100f);
            if (k > 0) t.RescueTo(f.center + f.Rotation * new Vector3(-19f, 0f, -12f), 0f); else t.RescueTo(f.center - f.Rotation * Vector3.forward * (f.depth * 0.5f + 6f), f.yaw);
            if (k == 0)
            {   // a plough hangs on the tractor, half of the crop is cut: the driver you call goes for the rest of the crop, not for the stubble
                t.Attach(Implement.Plow); for (int i = 0; i < f.Cells / 2; i++) { f.ground[i] = (byte)Ground.Stubble; f.crop[i] = 0; } FarmField on;
                T.Check("Hired driver: ripe crop comes before ploughing the part that is cut", FieldDriver.Offer(t, out on) == FieldTool.Harvester && on == f, FieldDriver.Offer(t, out on) + "");
                Ready(ff, f);
            }
            GameObject block = null; var you = CozyFx.Player; Vector3 stood = you.position;
            // his lane, not the centre line between two lanes: the tractor really has to come at you, and no farm hand stands there
            var row = f.center + f.Rotation * new Vector3(-f.width * 0.25f, 0f, 0f);
            if (k == 0) { you.position = row; var skin = new GameObject("Capsule"); skin.transform.SetParent(you, false); var bc = skin.AddComponent<BoxCollider>(); bc.center = Vector3.up; bc.size = new Vector3(0.6f, 1.8f, 0.6f); block = skin; }
            if (k == 2) { block = GameObject.CreatePrimitive(PrimitiveType.Cube); block.name = "Block"; block.transform.position = f.center + f.Rotation * new Vector3(4f, 1f, 3f); block.transform.localScale = new Vector3(2f, 2f, 2f); }
            FakeEngine.Tick(Dt); string why = d.Hire(f, FieldTool.Harvester); bool ended = false;
            if (Environment.GetEnvironmentVariable("MAZRAA_PROF") != null) { var pr = FakeEngine.Profile = new System.Collections.Generic.Dictionary<string, double[]>(); for (int i = 0; i < 1000; i++) FakeEngine.Tick(Dt); FakeEngine.Profile = null; Console.WriteLine(string.Join("\n", pr.OrderByDescending(x => x.Value[0]).Take(12).Select(x => x.Key + " " + (x.Value[0] / 1000).ToString("F2") + " ms worst " + x.Value[3].ToString("F1")))); }
            for (float s = 0; s < 700f && !ended; s += Dt) { FakeEngine.Tick(Dt); ended = !d.Active; if (Environment.GetEnvironmentVariable("MAZRAA_MAP") != null && (int)(s / 10f) != (int)((s + Dt) / 10f)) Console.WriteLine("    " + s.ToString("F0") + " s " + d.Now + " left " + FC.Ripe(f) + " lines " + d.LinesLeft + " at " + (t.transform.position - f.center) + " v " + t.Speed.ToString("F1") + " waits " + d.Waiting + " rescues " + d.Rescues + " tank " + ff.Tank.kg.ToString("F0") + "/" + ff.Tank.capacity); if (ff.Tank.kg > ff.Tank.capacity * 0.6f) ff.Tank.kg = 0f; }   // someone empties the tank
            int left = FC.Ripe(f);
            string info = why + " ended " + ended + ", left " + left + " of " + f.Cells + ", rescues " + d.Rescues + " " + d.LastRescue + " waits " + d.Waiting + Map(f);
            if (k == 2) T.Check("Hired driver: something stands in the field: he cuts all round it and comes to an end", why == null && ended && left * f.CellArea < 45f, info);
            else T.Check("Hired driver: you stood in the row and stepped aside, he did not have to be put back", d.Rescues == 0 && Vector3.Distance(you.position, row) > 1f, d.Rescues + " " + d.LastRescue + " you " + (you.position - row));
            you.position = stood;
            if (k != 2) T.Check("Hired driver: " + (k == 0 ? "the farm field" : "open land") + " is cut to the last plant", why == null && ended && left == 0, info);
            FieldDriver.Dismiss(null);
            if (block != null) UnityEngine.Object.Destroy(block);
            if (k > 0) ff.RemoveField(f, true);
        }
        UnityEngine.Object.Destroy(c.gameObject);
        Growth(ff, home);
        T.Check("Harvest: no errors", FakeEngine.Errors.Count == e0, string.Join(" | ", FakeEngine.Errors.Skip(e0).Take(3)));
    }

    // the look of a field: no jump from stage to stage, and a full hectare that costs less from far away
    static void Growth(FarmFields ff, FarmField home)
    {
        float worst = 0f, jump = 0f; var was = new int[400]; float part;
        for (int step = 0; step <= 100; step++)
        {
            int changed = 0;
            for (int k = 0; k < was.Length; k++) { int s = FarmFieldRenderer.Shown(step / 100f, (k + 0.5f) / was.Length, out part); if (step > 0 && s != was[k]) changed++; if (s < was[k]) jump++; was[k] = s; }
            worst = Mathf.Max(worst, changed / (float)was.Length);
        }
        T.Check("Growth: plants change their stage one after another (at most 15 % of a field for 1 % of growth), never back", worst < 0.15f && jump == 0, worst + " " + jump);
        T.Check("Growth: a field at 100 % shows only ripe plants, one at 80 % none", was.All(s => s == 3) && Enumerable.Range(0, 100).All(k => FarmFieldRenderer.Shown(0.8f, k / 100f, out part) < 3));
        // grain: colour goes over the whole field, never two kinds of plants side by side
        float spread = 0f, back = 0f, mean0 = -1f, slowest = 1f;
        for (int step = 85; step <= 100; step++)
        {
            float g = step / 100f, lo = 1f, hi = 0f, mean = 0f; int n = 0;
            for (float w = -0.8f; w <= 0.81f; w += 0.2f) for (float o = 0f; o <= 1f; o += 0.25f) { float q = FarmFieldRenderer.Ripeness(g, w, o); lo = Math.Min(lo, q); hi = Math.Max(hi, q); mean += q; n++; }
            mean /= n; spread = Math.Max(spread, hi - lo); if (mean0 >= 0f) { back = Math.Max(back, mean0 - mean); slowest = Math.Min(slowest, mean - mean0); } mean0 = mean;
        }
        T.Check("Grain: from 85 to 100 % the field turns a little with every percent, plants differ by less than a third of the way", spread < 0.34f && back <= 0f && slowest > 0.02f && mean0 == 1f, spread + " " + back + " " + slowest);
        Color a3 = FarmFieldRenderer.TurnTint(false, false, false, 0.5f), a4 = FarmFieldRenderer.TurnTint(false, false, true, 0.5f);
        T.Check("Grain: where the model changes both models have the same colour", Math.Abs(a3.r * 0.149f - a4.r * 0.368f) < 0.002f && Math.Abs(a3.g * 0.242f - a4.g * 0.25f) < 0.002f && FarmFieldRenderer.TurnTint(true, true, false, 0f).r == 1f && FarmFieldRenderer.TurnTint(true, true, true, 1f).g == 1f, a3 + " " + a4);
        int preset = GraphicsEnhancer.Preset; GraphicsEnhancer.SetPreset(GraphicsEnhancer.PresetHigh);
        var f = ff.CreateField(962, "Hectare", home.center + new Vector3(0f, 0f, 260f), Quaternion.identity, 100f, 100f, "farm"); Ready(ff, f);
        var r = FarmFieldRenderer.Instance; int before = r.InstanceCount; FakeEngine.Run(1.5f, 0.05f); int plants = r.InstanceCount - before; if (plants < f.Cells) plants = r.InstanceCount;
        var cam = FoliageGrass.ViewCamera(); Vector3 p0 = cam.transform.position; var q0 = cam.transform.rotation;
        Func<float, int> Look = away => { cam.transform.position = f.center + new Vector3(0f, 30f, -50f - away); cam.transform.rotation = Quaternion.LookRotation(f.center - cam.transform.position); typeof(FarmFieldRenderer).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(r, null); return r.DrawnLastFrame; };
        int close = Look(5f), far = Look(200f); cam.transform.position = p0; cam.transform.rotation = q0;
        T.Check("Hectare: seen from 200 m it is still drawn, with a quarter of the plants", far > plants / 6 && far < plants / 3 && close > far, plants + " plants, near " + close + ", far " + far);
        ff.RemoveField(f, true); GraphicsEnhancer.SetPreset(preset);
    }

    static float Wide(GameObject g) { float w = 0f; if (g != null) foreach (var m in g.GetComponentsInChildren<MeshFilter>(true)) if (m.sharedMesh != null) foreach (var v in m.sharedMesh.vertices) w = Mathf.Max(w, Mathf.Abs(g.transform.InverseTransformPoint(m.transform.TransformPoint(v)).x) * 2f); return w; }

    static void Ready(FarmFields ff, FarmField f)
    {
        FC.Whole(f, FieldTool.Plough); FC.Whole(f, FieldTool.Seeder, true, "wheat"); byte wheat = FcData.CropIndex("wheat");
        for (int i = 0; i < f.Cells; i++) { f.ground[i] = (byte)Ground.Sown; f.crop[i] = wheat; f.Set(FieldLayer.Growth, i, 1f); f.SetFlag(i, CellFlags.Withered, false); f.Touch(i); }
        ff.Tank.kg = 0f; ff.Tank.crop = "";
    }

    static void Passes(Vehicle v, FarmField f, float width, float off)
    {
        int n = Mathf.CeilToInt(f.width / width);
        for (int k = 0; k < n; k++) One(v, f, -f.width * 0.5f + width * (k + 0.5f), k % 2 == 0 ? 1 : -1, width, off, k);
    }

    // down half a metre inside the field's edge, up half a metre before the other one; stops once on the way
    static void One(Vehicle v, FarmField f, float x, int dir, float width, float off, float phase)
    {
        FarmTools.ResetPass(v); float half = f.depth * 0.5f - 0.5f; Vector3 p = Vector3.zero;
        for (float z = -half; z <= half; z += 0.05f)
        {
            float speed = z > 2f && z < 2.6f ? 0.2f : 2.4f;
            p = f.center + f.Rotation * new Vector3(x + off * Mathf.Sin(z * 0.35f + phase * 2.1f), 0f, z * dir);
            FarmTools.Stroke(v, FieldTool.Harvester, p, width, speed, true); if (FarmFields.Instance.Tank.kg > 1000f) FarmFields.Instance.Tank.kg = 0f;
        }
        FarmTools.Stroke(v, FieldTool.Harvester, p, width, 2.4f, false);
    }

    static string Map(FarmField f)
    {
        if (FC.Ripe(f) == 0 || Environment.GetEnvironmentVariable("MAZRAA_MAP") == null) return "";
        var s = new System.Text.StringBuilder("\n"); for (int z = f.rows - 1; z >= 0; z--) { for (int x = 0; x < f.cols; x++) s.Append(FarmSim.Ripe(f, z * f.cols + x) ? '#' : '.'); s.Append('\n'); } return s.ToString();
    }
}
