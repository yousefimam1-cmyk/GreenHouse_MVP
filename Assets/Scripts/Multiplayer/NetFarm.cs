using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// The host's farm for a joining player: every save value that belongs to the farm, as text, cut into parts. The guest
/// builds the world from it exactly like loading a save (map, land, buildings, animals, missions, money rules), into a
/// visiting copy that is never written to disk. Personal values (language, settings, look, chat lists) never travel.
/// </summary>
public static class NetFarm
{
    public const int PartChars = 24000;
    /// <summary>Host: characters of farm text sent per second to each joining player (about 40 KB/s once compressed).</summary>
    public const float CharsPerSecond = 240000f;

    private static readonly string[] Personal =
    {
        "mazraa.language", "mazraa.gfx", "mazraa.vol.", "mazraa.settings", "mazraa.ui.", "mazraa.mp.", "mazraa.chat", "mazraa.join.", "mazraa.account.",
        "mazraa.academy.", "mazraa.learn.", "mazraa.cozy.look.", "mazraa.introSeen", "mazraa.firstday.", "mazraa.cut.", "mazraa.campaign.seen", "mazraa.ach.",
        "mazraa.life.tool", "mazraa.life.hydration", "mazraa.playSeconds", "mazraa.save.origin", "mazraa.sponsor.own.",
    };

    public static bool IsFarm(string key)
    {
        if (string.IsNullOrEmpty(key)) return false;
        foreach (var p in Personal) if (key.StartsWith(p, System.StringComparison.Ordinal)) return false;
        return true;
    }

    /// <summary>Host: write the running systems into the save values, then export the farm.</summary>
    public static string Capture()
    {
        if (FarmFields.Instance != null) FarmFields.Instance.SaveAll();
        if (IrrigationSystem.Instance != null) IrrigationSystem.Instance.Save();
        var c = WorldClock.Instance;
        if (c != null) { SaveData.SetInt("mazraa.day", c.Day); SaveData.SetFloat("mazraa.dayProgress", c.DayProgress); SaveData.SetInt("mazraa.weather", (int)c.Weather); }
        return SaveData.Export(IsFarm);
    }

    public static List<string> Parts(string farm, string stamp)
    {
        var cut = new List<string>();
        for (int at = 0; at < farm.Length || cut.Count == 0;)
        {
            int n = Mathf.Min(PartChars, farm.Length - at);
            if (n > 0 && at + n < farm.Length && char.IsHighSurrogate(farm[at + n - 1])) n--;   // never cut one character in two
            cut.Add(farm.Substring(at, n));
            at += n;
            if (n == 0) break;
        }
        string hash = NetWire.Hash(farm).ToString("x8", System.Globalization.CultureInfo.InvariantCulture);
        var list = new List<string>();
        for (int i = 0; i < cut.Count; i++) list.Add(NetProtocol.Make(NetProtocol.World, stamp, NetProtocol.I(i), NetProtocol.I(cut.Count), hash, cut[i]));
        return list;
    }

    /// <summary>Guest: puts the parts together.</summary>
    public class Collector
    {
        private string stamp = "";
        private string[] parts = new string[0];
        private int have;
        public float Progress => parts.Length == 0 ? 0f : have / (float)parts.Length;

        /// <summary>The whole farm when this was the last part, else null. bad = the parts do not add up (ask again).</summary>
        public string Add(string[] p, out string farmStamp, out bool bad)
        {
            farmStamp = NetProtocol.Field(p, 1); bad = false;
            int i = NetProtocol.PI(NetProtocol.Field(p, 2)), n = NetProtocol.PI(NetProtocol.Field(p, 3));
            if (n < 1 || n > 2000 || i < 0 || i >= n) { bad = true; return null; }
            if (stamp != farmStamp || parts.Length != n || i == 0) { stamp = farmStamp; parts = new string[n]; have = 0; }
            if (parts[i] == null) have++;
            parts[i] = NetProtocol.Field(p, 5);
            if (have < n) return null;
            var sb = new StringBuilder();
            foreach (var x in parts) sb.Append(x);
            parts = new string[0]; have = 0;
            string farm = sb.ToString();
            bad = NetWire.Hash(farm).ToString("x8", System.Globalization.CultureInfo.InvariantCulture) != NetProtocol.Field(p, 4);
            return bad ? null : farm;
        }
    }
}

/// <summary>Base game sections: feed, upgrades, animals and seeds; bought land; where vehicles stand.</summary>
public class FarmSection : INetSection
{
    public string Id => "farm";
    public float Every => 1f;

    public string Capture()
    {
        var e = EconomyManager.Instance;
        if (e == null) return "";
        var a = new Dictionary<string, float>(); var s = new Dictionary<string, float>();
        foreach (var x in e.Data.animals) if (e.Owned(x.id) > 0) a[x.id] = e.Owned(x.id);
        foreach (var x in e.Data.fieldCrops) if (e.Seeds(x.id) > 0) s[x.id] = e.Seeds(x.id);
        return NetProtocol.Make(e.Feed.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture), NetText.I(e.CapacityLevel), NetText.I(e.GrowthLevel), NetProtocol.EncodeGoods(a), NetProtocol.EncodeGoods(s));
    }

    public void Apply(string data)
    {
        var e = EconomyManager.Instance;
        var p = NetProtocol.Split(data);
        if (e == null || p.Length < 5) return;
        e.ApplyRemoteFarm(NetText.PF(p[0]), NetText.PI(p[1]), NetText.PI(p[2]), NetProtocol.DecodeGoods(p[3]), NetProtocol.DecodeGoods(p[4]));
        if (AnimalPen.Instance != null) AnimalPen.Instance.SyncAnimals();
    }

    public void OnEvent(string data) { }

    public void RestoreLocal()
    {
        var e = EconomyManager.Instance;
        if (e == null) return;
        var a = new Dictionary<string, float>(); var s = new Dictionary<string, float>();
        foreach (var x in e.Data.animals) a[x.id] = SaveData.GetInt("mazraa.animal." + x.id, 0);
        foreach (var x in e.Data.fieldCrops) s[x.id] = SaveData.GetInt("mazraa.seed." + x.id, x.id == "wheat" ? 2 : 0);
        e.ApplyRemoteFarm(SaveData.GetFloat("mazraa.feed", 5f), SaveData.GetInt("mazraa.capLevel", 0), SaveData.GetInt("mazraa.growLevel", 0), a, s);
        if (AnimalPen.Instance != null) AnimalPen.Instance.SyncAnimals();
    }
}

/// <summary>Greenhouses: what every module gives, how far each bed is, tank, valves and soil water.</summary>
public class GreenhouseSection : INetSection
{
    public string Id => "greenhouse";
    public float Every => 2f;

    private static List<GreenhouseManager> All()
    {
        var l = new List<GreenhouseManager>(Object.FindObjectsByType<GreenhouseManager>(FindObjectsSortMode.None));
        l.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        return l;
    }

    public string Capture()
    {
        var sb = new StringBuilder();
        foreach (var g in All())
        {
            if (sb.Length > 0) sb.Append(NetProtocol.Item);
            sb.Append(g.name).Append(NetProtocol.Pair).Append(g.CaptureModules()).Append(NetProtocol.Pair);
            for (int i = 0; i < g.Cropbeds.Count; i++) { if (i > 0) sb.Append(','); if (g.Cropbeds[i] != null) sb.Append(g.Cropbeds[i].Growth.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)); }
            sb.Append(NetProtocol.Pair).Append(g.Water != null ? g.Water.Capture() : "");
        }
        return sb.ToString();
    }

    public void Apply(string data)
    {
        var all = All();
        foreach (var item in (data ?? "").Split(NetProtocol.Item))
        {
            var p = item.Split(NetProtocol.Pair);
            var g = p.Length == 4 ? all.Find(x => x.name == p[0]) : null;
            if (g == null) continue;
            g.ApplyModules(p[1]); if (g.Water != null) g.Water.Apply(p[3]);
            var beds = p[2].Split(',');
            for (int i = 0; i < beds.Length && i < g.Cropbeds.Count; i++) if (g.Cropbeds[i] != null && beds[i].Length > 0) g.Cropbeds[i].SetRemoteGrowth(NetText.PF(beds[i]));
        }
    }

    public void OnEvent(string data) { }
    public void RestoreLocal() { }
}

/// <summary>Where every vehicle nobody drives stands, so a late joiner finds them in the right place.</summary>
public class ParkedSection : INetSection
{
    public string Id => "parked";
    public float Every => 2f;

    private static bool Free(Vehicle v) => v != null && !v.IsDriving && !v.RemoteDriven;

    public string Capture()
    {
        var list = new List<string>();
        foreach (var v in Object.FindObjectsByType<Vehicle>(FindObjectsSortMode.None))
        {
            if (!Free(v)) continue;
            string id = NetIds.Of(v);
            if (id.Length == 0) continue;
            Vector3 p = v.transform.position;
            // 20 cm steps: settling on the springs is not news
            p = new Vector3(Mathf.Round(p.x * 5f) / 5f, Mathf.Round(p.y * 10f) / 10f, Mathf.Round(p.z * 5f) / 5f);
            list.Add(id + NetProtocol.Pair + NetText.V(p) + NetProtocol.Pair + NetText.A(Mathf.Round(v.transform.eulerAngles.y / 5f) * 5f) + (v is Tractor t ? NetProtocol.Pair + NetProtocol.I(t.ToolCode) : ""));   // with what hangs on it: a tool raised or changed just before getting out stayed wrong for the others
        }
        list.Sort(string.CompareOrdinal);
        return string.Join(NetProtocol.Item.ToString(), list.ToArray());
    }

    public void Apply(string data)
    {
        foreach (var item in (data ?? "").Split(NetProtocol.Item))
        {
            var p = item.Split(NetProtocol.Pair);
            if (p.Length != 3 && p.Length != 4) continue;
            var v = NetIds.Find<Vehicle>(p[0]);
            if (!Free(v)) continue;
            if (p.Length == 4 && v is Tractor tr) tr.FollowTool(NetProtocol.PI(p[3]));
            Vector3 at = NetText.PV(p[1]); float yaw = NetText.PF(p[2]);
            Vector3 d = at - v.transform.position; d.y = 0f;
            if (d.sqrMagnitude < 0.36f && Mathf.Abs(Mathf.DeltaAngle(yaw, v.transform.eulerAngles.y)) < 8f) continue;
            v.RescueTo(at, yaw);
            var body = v.GetComponent<Rigidbody>();   // at the host's height: put down higher it fell asleep in the air
            if (body != null) body.position = at;
            v.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
        }
    }

    public void OnEvent(string data) { }
    public void RestoreLocal() { }
}

/// <summary>
/// Grain from the combine into the truck of a friend who drives (co-op). A guest's load is a claim on the farm's store (what he
/// sells is taken from there), so the host puts the grain into the store and tells the driver what lies on his bed: it exists once.
/// </summary>
public class GuestLoad : INetSection
{
    public string Id => "poured";
    public float Every => 60f;
    private static Vehicle to; private static string good; private static float kg, since;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { to = null; good = null; kg = since = 0f; }

    /// <summary>Host: this much ran into his bed.</summary>
    public static void Give(Vehicle v, string crop, float amount)
    {
        if (to != v || good != crop) Flush();
        to = v; good = crop; kg += amount;
        if (EconomyManager.Instance != null) EconomyManager.Instance.AddGood(crop, amount);
        v.See(crop, amount);
        if (Time.time - since > 0.5f || Time.time < since) Flush();
    }

    /// <summary>Host: tell everyone (twice a second while it runs).</summary>
    public static void Flush()
    {
        if (to != null && kg > 0f) { since = Time.time; NetWorld.Event("poured", NetIds.Of(to) + NetProtocol.Pair + good + NetProtocol.Pair + NetText.F(kg)); }
        kg = 0f; to = null;
    }

    public string Capture() => "";
    public void Apply(string data) { }
    public void OnEvent(string data)
    {
        var p = (data ?? "").Split(NetProtocol.Pair);
        var v = p.Length == 3 ? NetIds.Find<Vehicle>(p[0]) : null; float amount = p.Length == 3 ? NetText.PF(p[2]) : 0f;
        if (v == null || amount <= 0f) return;
        if (!v.IsDriving) { v.See(p[1], amount); return; }
        float have; v.Cargo.TryGetValue(p[1], out have); v.Cargo[p[1]] = have + amount;
    }
    public void RestoreLocal() { }
}

/// <summary>Which trailer hangs on what, and where the free ones stand. The host decides (guests ask with "vehicle.hitch").</summary>
public class BorrowSection : INetSection
{
    public string Id => "borrow";
    public float Every => 0.5f;
    public string Capture() => BorrowedCar.Instance != null ? BorrowedCar.Instance.Record : "";
    public void Apply(string data) { var b = BorrowedCar.Instance; if (b == null) return; b.Remote = data ?? ""; b.Sync(); }
    public void OnEvent(string data) { }
    public void RestoreLocal() { var b = BorrowedCar.Instance; if (b == null) return; b.Remote = ""; b.Sync(); }
}

public class HitchSection : INetSection
{
    public string Id => "hitch";
    public float Every => 0.5f;

    public string Capture()
    {
        var list = new List<string>();
        foreach (var t in VehicleTrailer.All)
        {
            Vector3 p = t.Tow != null ? Vector3.zero : t.transform.position;
            p = new Vector3(Mathf.Round(p.x * 2f) / 2f, Mathf.Round(p.y), Mathf.Round(p.z * 2f) / 2f);
            list.Add(t.Uid + NetProtocol.Pair + (t.Tow != null ? NetIds.Of(t.Tow) : "") + NetProtocol.Pair + NetText.V(p) + NetProtocol.Pair + NetText.A(t.Tow != null ? 0f : Mathf.Round(t.Yaw)));
        }
        list.Sort(string.CompareOrdinal);
        return string.Join(NetProtocol.Item.ToString(), list.ToArray());
    }

    public void Apply(string data)
    {
        foreach (var item in (data ?? "").Split(NetProtocol.Item))
        {
            var p = item.Split(NetProtocol.Pair);
            if (p.Length != 4) continue;
            VehicleTrailer t = null;
            foreach (var x in VehicleTrailer.All) if (x.Uid == p[0]) t = x;
            if (t == null) continue;
            var tow = p[1].Length > 0 ? NetIds.Find<Vehicle>(p[1]) : null;
            if (t.Tow != null && t.Tow != tow) t.Tow.Unhitch(true);
            if (tow != null) { if (t.Tow == null) { tow.Unhitch(true); tow.Hitch(t); } continue; }
            Vector3 at = NetText.PV(p[2]);
            if ((at - t.transform.position).sqrMagnitude > 1f) t.PlaceAt(at, NetText.PF(p[3]));
        }
    }

    public void OnEvent(string data) { }
    public void RestoreLocal() { }
}
