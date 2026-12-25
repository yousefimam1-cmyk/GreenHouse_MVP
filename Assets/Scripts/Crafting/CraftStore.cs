using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

/// <summary>
/// The farm's material shed: everything gathered and crafted, shared by the farm. Kept apart from EconomyManager's storage
/// on purpose, so the truck never sells the wood you saved for a kiln. Recipes and buildings may use both: ids that are not
/// craft items are farm storage goods (wool, flour, dates). Also counts what was gathered and crafted (unlocks by doing).
/// Co-op: the host owns it; guests see a copy (CraftNet) and ask.
/// </summary>
public static class CraftStore
{
    private static readonly Dictionary<string, int> items = new Dictionary<string, int>();
    private static readonly Dictionary<string, float> uses = new Dictionary<string, float>();   // tool id -> uses left
    private static readonly Dictionary<string, int> done = new Dictionary<string, int>();       // "g:wood" gathered, "c:rope" crafted
    public static event Action<string> Changed;
    /// <summary>Goes up with every change: a page redraws when it differs.</summary>
    public static int Version { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { items.Clear(); uses.Clear(); done.Clear(); Changed = null; Version = 0; }

    public static IEnumerable<KeyValuePair<string, int>> All => items;
    private static void Touch(string id) { Version++; Changed?.Invoke(id); }

    // ------------------------------------------------------------ amounts
    private static float Amount(string id) => CraftData.Item(id) != null ? (items.TryGetValue(id, out var n) ? n : 0) : EconomyManager.Instance != null ? EconomyManager.Instance.Stored(id) : 0f;
    public static int Have(string id) => Mathf.FloorToInt(Amount(id) + 1e-3f);
    public static bool Has(string id, int n) => Have(id) >= n;
    public static int Have(CraftCost c) { int n = 0; if (c != null && c.any != null) foreach (var id in c.any) n += Have(id); return n; }
    public static string Name(string id) => Loc.Display(CraftData.Name(id));

    /// <summary>Put items in (host / single player only). Tools come with full wear.</summary>
    public static void Add(string id, int n)
    {
        if (n <= 0 || NetSession.IsClient) return;
        var it = CraftData.Item(id);
        if (it == null) { if (EconomyManager.Instance != null) EconomyManager.Instance.AddGood(id, n); }
        else if (it.IsTool) { items[id] = 1; uses[id] = it.uses; }
        else items[id] = Mathf.Min(99999, Have(id) + n);
        Touch(id);
    }

    /// <summary>Take n of one id, all or nothing. On a guest this asks the host and answers from the last known store.</summary>
    public static bool Take(string id, int n)
    {
        if (n <= 0) return true;
        if (!Has(id, n)) return false;
        if (NetSession.IsClient) return CraftNet.Do("craft.use", id, CraftNet.I(n));
        if (CraftData.Item(id) == null) EconomyManager.Instance.TakeGood(id, n);
        else if (Have(id) == n) items.Remove(id);
        else items[id] = Have(id) - n;
        Touch(id);
        return true;
    }

    public static bool CanPay(CraftCost[] cost, int times = 1)
    {
        if (cost != null) foreach (var c in cost) if (Have(c) < Mathf.CeilToInt(c.n * times)) return false;
        return true;
    }

    /// <summary>Pay a whole cost or nothing. 'paid' (optional) lists what really went, for a refund.</summary>
    public static bool TryPay(CraftCost[] cost, int times = 1, Dictionary<string, int> paid = null)
    {
        if (!CanPay(cost, times)) return false;
        if (cost != null) foreach (var c in cost)
        {
            int left = Mathf.CeilToInt(c.n * times);
            foreach (var id in c.any)
            {
                int k = Mathf.Min(left, Have(id));
                if (k <= 0) continue;
                Take(id, k); left -= k;
                if (paid != null) paid[id] = (paid.TryGetValue(id, out var p) ? p : 0) + k;
                if (left <= 0) break;
            }
        }
        return true;
    }

    public static void Refund(CraftCost[] cost, float share)
    {
        if (cost != null) foreach (var c in cost) Add(c.any[0], Mathf.FloorToInt(c.n * Mathf.Clamp01(share) + 1e-3f));
    }

    // ------------------------------------------------------------ tools
    public static bool Owns(string toolId) => items.ContainsKey(toolId);
    public static float UsesLeft(string toolId) => uses.TryGetValue(toolId, out var u) ? u : 0f;
    public static bool Worn(CraftItem t) => t != null && Owns(t.id) && UsesLeft(t.id) <= 0f;

    /// <summary>The best tool of a kind that still has an edge, or null. A worn tool stays yours: sharpening is cheap.</summary>
    public static CraftItem BestTool(string kind)
    {
        CraftItem best = null;
        if (!string.IsNullOrEmpty(kind)) foreach (var i in CraftData.Items) if (i.IsTool && i.tool == kind && Owns(i.id) && UsesLeft(i.id) > 0f && (best == null || i.tier > best.tier)) best = i;
        return best;
    }

    /// <summary>One use of a tool. True when that was its last (time to sharpen).</summary>
    public static bool Wear(CraftItem t, float amount)
    {
        if (t == null || NetSession.IsClient || !uses.ContainsKey(t.id)) return false;
        uses[t.id] = Mathf.Max(0f, UsesLeft(t.id) - amount);
        Touch(t.id);
        return uses[t.id] <= 0f;
    }
    public static void Sharpen(CraftItem t) { if (t == null || !Owns(t.id)) return; uses[t.id] = t.uses; Touch(t.id); }

    // ------------------------------------------------------------ learning by doing
    public static int Done(string type, string id)
    {
        int n = 0;
        foreach (var x in (id ?? "").Split('|')) n += done.TryGetValue((type == "gather" ? "g:" : "c:") + x, out var v) ? v : 0;
        return n;
    }
    public static void Count(string type, string id, int n) { string k = (type == "gather" ? "g:" : "c:") + id; done[k] = Mathf.Min(9999999, (done.TryGetValue(k, out var v) ? v : 0) + n); }
    public static bool Known(CraftUnlock u) => u == null || string.IsNullOrEmpty(u.type) || Done(u.type, u.id) >= u.count;

    // ------------------------------------------------------------ text form (save and co-op use the same)
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    public static string Capture()
    {
        var sb = new StringBuilder();
        Write(sb, items); sb.Append('/');
        bool first = true;
        foreach (var kv in uses) { if (!first) sb.Append(','); first = false; sb.Append(kv.Key).Append('=').Append(kv.Value.ToString("0.#", Inv)); }
        sb.Append('/'); Write(sb, done);
        return sb.ToString();
    }
    private static void Write(StringBuilder sb, Dictionary<string, int> d)
    {
        bool first = true;
        foreach (var kv in d) { if (!first) sb.Append(','); first = false; sb.Append(kv.Key).Append('=').Append(kv.Value.ToString(Inv)); }
    }

    public static void Apply(string s)
    {
        items.Clear(); uses.Clear(); done.Clear();
        var p = (s ?? "").Split('/');
        Each(p, 0, (k, v) =>
        {   // straw is one thing now: the farm's own (sickle, combine and bales fill the same heap); cooked ful has its own name
            if (k == "ful") k = "ful_medames";
            if (k == "straw") { if (!NetSession.IsClient && EconomyManager.Instance != null) EconomyManager.Instance.AddGood("straw", v); return; }
            if (CraftData.Item(k) != null && v >= 1f) items[k] = Mathf.RoundToInt(v);
        });
        Each(p, 1, (k, v) => { var t = CraftData.Item(k); if (t != null && t.IsTool && items.ContainsKey(k)) uses[k] = Mathf.Clamp(v, 0f, t.uses); });
        Each(p, 2, (k, v) => { if (v >= 1f) done[k] = Mathf.RoundToInt(v); });
        foreach (var k in new List<string>(items.Keys)) { var t = CraftData.Item(k); if (t.IsTool && !uses.ContainsKey(k)) uses[k] = t.uses; }
        Touch("");
    }
    private static void Each(string[] p, int i, Action<string, float> f)
    {
        if (i >= p.Length || p[i].Length == 0) return;
        foreach (var e in p[i].Split(','))
        {
            int q = e.IndexOf('=');
            if (q > 0 && float.TryParse(e.Substring(q + 1), NumberStyles.Float, Inv, out var v) && !float.IsNaN(v) && v < 1e8f) f(e.Substring(0, q), v);
        }
    }
}
