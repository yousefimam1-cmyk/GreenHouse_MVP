using System.Collections.Generic;
using UnityEngine;

/// <summary>The breakable scenery of the villages and roads (WorldBreak): what is broken today, who did it, the fence fee.</summary>
public partial class Party
{
    private readonly HashSet<string> worldGone = new HashSet<string>();
    private string worldText = "";
    private float feeAt;
    public const int FenceFee = 15;

    public bool Gone(string key) => worldGone.Contains(key);

    private void SyncWorld()
    {
        WorldBreak.All.RemoveAll(b => b == null);
        foreach (var b in WorldBreak.All) b.Set(worldGone.Contains(b.Key));
    }

    private void SetWorld(string list)
    {
        if (list == worldText) return;
        worldText = list; worldGone.Clear();
        foreach (var k in list.Split(',')) if (k.Length > 0) worldGone.Add(k);
        SyncWorld();
    }

    private void SaveWorld()
    {
        worldText = string.Join(",", worldGone);
        SaveData.SetString("mazraa.smashworld", Today + ";" + worldText);
    }

    private void LoadWorld()
    {
        var p = SaveData.GetString("mazraa.smashworld", "").Split(';');
        SetWorld(p.Length == 2 && NetText.PI(p[0]) == Today ? p[1] : "");
    }

    /// <summary>The host (or a lone player) breaks a thing of the world; everybody else is told.</summary>
    public bool BreakWorld(WorldBreak b, Vector3 vel)
    {
        if (NetSession.IsOnline && !NetSession.IsHost) return false;
        if (b == null || b.broken || !worldGone.Add(b.Key)) return false;
        SaveWorld();
        ShatterWorld(b, vel);
        if (b.kind == Smash.Kind.Fence && Time.time >= feeAt)
        {   // one crash, one fee
            feeAt = Time.time + 10f;
            var eco = EconomyManager.Instance;
            if (eco != null) eco.AddMoney(-Mathf.Min(eco.Money, Prices.Reward(FenceFee)));
        }
        NetWorld.Event("party", "wsmash;0;" + b.Key + ";" + S(vel));
        NetWorld.MarkDirty("party");
        return true;
    }

    private void ShatterWorld(WorldBreak b, Vector3 vel)
    {
        var t = b.transform; Vector3 at = t.position;
        b.Set(true);
        Smash.Burst(b.kind, b.kind == Smash.Kind.Jar ? at + Vector3.up * 0.3f : at, t.rotation, vel);
        if (b.kind == Smash.Kind.Crate) Smash.Burst(b.kind, at + t.right * 0.6f, t.rotation, vel);   // a whole stack
        React(at);
        if (b.kind != Smash.Kind.Fence || !FindPlayer() || Flat(at, player.position) > 25f) return;
        CozyFx.Alert(Loc.Display(string.Format(Loc.Raw("Easy there, neighbour, that was my fence! Repair: {0} SAR"), Prices.Reward(FenceFee))));
    }

    private void RemoteWorld(string key, Vector3 vel)
    {
        var b = WorldBreak.All.Find(x => x != null && x.Key == key);
        worldGone.Add(key);
        if (b != null && !b.broken) ShatterWorld(b, vel);
    }

    /// <summary>A thrown thing near a jar, crate or fence of the world.</summary>
    private bool HitsWorld(Vector3 q, Vector3 v)
    {
        foreach (var b in WorldBreak.All)
        {
            if (b == null || b.broken) continue;
            Vector3 d = q - b.transform.position;
            float r = b.kind == Smash.Kind.Fence ? 1f : 0.8f;
            if (d.y < -0.4f || d.y > 1.6f || d.x * d.x + d.z * d.z > r * r || !b.gameObject.activeInHierarchy) continue;
            return BreakWorld(b, v);
        }
        return false;
    }

    /// <summary>A moving vehicle over the scenery: a little ahead of it too, so it breaks before the vehicle is stopped.</summary>
    private void DrivesWorld(Vehicle v, Vector3 now, Vector3 step, float speed, float dt)
    {
        var back = Quaternion.Inverse(v.transform.rotation);
        float ahead = (back * step).z >= 0f ? 1f : -1f, reach = speed * 0.15f;
        for (int i = WorldBreak.All.Count - 1; i >= 0; i--)
        {
            var b = WorldBreak.All[i];
            if (b == null) { WorldBreak.All.RemoveAt(i); continue; }
            Vector3 p = b.transform.position - now;
            if (b.broken || p.x * p.x + p.z * p.z > 64f || Mathf.Abs(p.y) > 2.5f || !b.gameObject.activeInHierarchy) continue;
            Vector3 d = back * p;
            float wide = b.kind == Smash.Kind.Fence ? 0.9f : 0.45f, front = d.z * ahead;
            if (Mathf.Abs(d.x) <= v.BodyHalfExtents.x + wide && front <= v.BodyHalfExtents.z + 0.4f + reach && front >= -v.BodyHalfExtents.z - 0.4f) BreakWorld(b, step / dt);
        }
    }
}
