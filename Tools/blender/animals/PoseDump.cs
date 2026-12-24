// Runs the game's own AnimalPoser on the rigs from bake.py and writes the bone poses for the still far meshes and for the
// review sheets: mono PoseDump.exe /tmp/an camel ...   (compiled against Tests/Headless/FakeUnity.cs, see build.sh)
using System; using System.Collections.Generic; using System.Globalization; using System.IO; using System.Linq; using System.Text; using UnityEngine; using Newtonsoft.Json.Linq;
public static class PoseDump
{
    public static int Main(string[] a)
    {
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        foreach (string id in a.Skip(1)) One(a[0], id); return 0;
    }
    static void One(string dir, string id)
    {
        var sp = AnimalSpecies.Get(id); string json = File.ReadAllText(dir + "/" + id + ".rig.json"); var sb = new StringBuilder("{"); bool first = true;
        Action<string, Action<AnimalPoser>, float, float> pose = (name, set, phase, run) =>
        {
            var root = new GameObject("r").transform; Dictionary<string, Vector3> rest; var map = AnimalRigs.Build(json, root, out rest); var restRot = map.ToDictionary(k => k.Key, k => k.Value.rotation);
            var q = new AnimalPoser(root, sp, 5); set(q); q.Snap(); q.SetPhase(phase); q.Tick(0f); for (float t = 0; t < run; t += 1 / 30f) q.Tick(1 / 30f);
            sb.Append(first ? "" : ",").Append("\"" + name + "\":{"); first = false; bool f2 = true;
            foreach (var kv in map) { var p = root.InverseTransformPoint(kv.Value.position); var r = kv.Value.rotation * Quaternion.Inverse(restRot[kv.Key]); sb.Append(f2 ? "" : ",").Append($"\"{kv.Key}\":[{p.x:F5},{p.y:F5},{p.z:F5},{r.x:F6},{r.y:F6},{r.z:F6},{r.w:F6}]"); f2 = false; }
            sb.Append("}");
        };
        pose("rest0", q => { }, 0f, 0f); pose("far_stand", q => { }, 0f, 0f);
        if (sp.kind != AnimalKind.Fish) for (int i = 0; i < 4; i++) { int k = i; pose("far_walk" + k, q => q.Speed = sp.walk, k / 4f + 0.125f, 0f); }
        if (sp.kind != AnimalKind.Fish) { pose("far_graze", q => { q.Graze = 1f; q.FeedHeight = 0.02f * q.LegLength; }, 0f, 0f); if (sp.id != "eagle") pose("far_lie", q => q.Lie = 1f, 0f, 0f); }
        if (sp.kind == AnimalKind.Bird) for (int i = 0; i < 3; i++) { float ph = i == 0 ? 0.25f : i == 1 ? 0f : 0.75f; pose("far_fly" + i, q => { q.Fly = 1f; q.Speed = sp.run * 0.7f; }, ph, 0f); }
        for (int i = 0; i < 6; i++) { float ph = i / 6f; pose("walk" + i, q => q.Speed = sp.walk, ph, 0f); pose("run" + i, q => q.Speed = sp.run, ph, 0f); pose("trot" + i, q => q.Speed = 0.95f * Mathf.Sqrt(9.81f * q.LegLength), ph, 0f); }
        pose("sleep", q => { q.Lie = 1f; q.Sleep = 1f; }, 0f, 0f); pose("sit", q => q.Sit = 1f, 0f, 0f); pose("drink", q => { q.Graze = 1f; q.FeedHeight = 0.5f; }, 0f, 0f); pose("look", q => { q.LookYaw = 60f; q.Alert = 1f; }, 0f, 0f); pose("halflie", q => q.Lie = 0.5f, 0f, 0f);
        File.WriteAllText(dir + "/" + id + ".poses.json", sb.Append("}").ToString()); Console.WriteLine(id + " leg " + new Func<float>(() => { var root = new GameObject("r").transform; Dictionary<string, Vector3> r; AnimalRigs.Build(json, root, out r); return new AnimalPoser(root, sp).LegLength; })().ToString("F3"));
    }
}
