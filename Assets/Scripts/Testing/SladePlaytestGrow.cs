#if UNITY_5_3_OR_NEWER
using System.Collections;
using UnityEngine;

/// <summary>Scenarios grow, grow_delta: a farm that starts small, its beds with every crop rank, a chest, drops, the plot and the pit.</summary>
public partial class SladePlaytest
{
    private IEnumerator SmallFarmBody()
    {
        yield return CloseAll(); EventDirector.RandomEventsEnabled = false; WorldClock.Instance.ApplyRemote(WorldClock.Instance.Day, 0.3f, Weather.Sunny);
        var g = GrowFarm.Instance; g.BeginSmall(); yield return Game(2f);
        var bed = GameObject.Find("Home bed 0"); Expect(bed != null, "no home bed"); if (bed == null) yield break;
        Vector3 b = bed.transform.position, fwd = bed.transform.forward, side = bed.transform.right;
        yield return Teleport(b - fwd * 2f, 0.6f, "the first bed");
        yield return Tour("grow_start", b - fwd * 5f + side * 3f + Vector3.up * 3f, b + fwd);
        for (int i = 0; i < 12; i++) GrowFarm.Do("work", 0);
        var c = g.Core; for (int i = 0; i < 6; i++) { c.grown[i] = 999f; c.rank[i] = Mathf.Min(i, 4); }
        yield return Game(1.5f); yield return Tour("grow_ranks", b - fwd * 2.4f + Vector3.up * 1.7f, b + Vector3.up * 0.2f);
        GrowFarm.Do("work", 0); yield return Game(0.3f); yield return Shot("grow_pick", 2, false);
        GrowFarm.Do("sell"); yield return Game(0.5f);
        g.Menu(); yield return Real(0.6f); yield return Shot("grow_counter", 4, false); yield return CloseAll(); ChoiceCard.Instance.Close();
        EconomyManager.Instance.AddMoney(100000); for (int i = 0; i < 20; i++) { GrowFarm.Do("next"); yield return Game(0.1f); }
        for (int r = 0; r < 4; r++) GrowFarm.Do("hire", r);
        GrowFarm.Do("sweep", 2, 2); GrowFarm.Do("sweep", 7, 4); yield return Game(3f); yield return CloseAll();
        yield return Tour("grow_farm", b - fwd * 7f - side * 6f + Vector3.up * 6f, b + fwd * 4f + side * 3f);
        var chest = GameObject.Find("Chest spot"); c.chests[3] = 1; yield return Game(0.5f);
        yield return Teleport(chest.transform.position - fwd * 2f, 0.4f, "the chest"); GrowFarm.Do("chest"); yield return Game(0.75f);
        yield return Tour("grow_chest", chest.transform.position - fwd * 1.8f + Vector3.up * 1.4f, chest.transform.position + Vector3.up * 0.4f);
        yield return CloseAll();
        var plotAt = GameObject.Find("Buried plot").transform.position; yield return Tour("grow_plot", plotAt - fwd * 7f + Vector3.up * 3.5f, plotAt);
        c.depth = GrowCore.MysteryDepth; c.lamp = true; c.strikes = 74; g.Down(); yield return Game(2f);
        var pit = GameObject.Find("Pit room").transform.position; yield return Tour("grow_pit", pit + new Vector3(-1.5f, 3.2f, -1.9f), pit + new Vector3(0.4f, 0.5f, 1.4f)); g.Up(); yield return Game(0.5f);
    }
}
#endif
