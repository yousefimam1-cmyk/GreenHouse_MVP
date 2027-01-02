#if UNITY_5_3_OR_NEWER
using System.Collections;
using UnityEngine;

/// <summary>Scenario "smash": the yard of breakable things, a melon smashing and a chicken squashing as picture sequences,
/// then a jar, a bale, crates and the weak fence. Throws are sent as the game sends them, with a short arc for the camera.</summary>
public partial class SladePlaytest
{
    private int SmashFind(Party.Thing k) { var p = Party.Instance; for (int i = 0; i < p.PropCount; i++) if (p.PropKind(i) == k && !p.PropBroken(i)) return i; return -1; }

    private IEnumerator SmashThrow(Party.Thing kind, Vector3 v, string name, float first, float step, int shots)
    {
        var p = Party.Instance; int i = SmashFind(kind); Need(i >= 0, "no " + kind);
        yield return Teleport(p.PropPosition(i) + new Vector3(0f, 0f, -1f), 0f, "the " + kind);
        NetActions.Do("party", "grab", "p" + i); yield return Game(0.3f); Expect(p.HandsFull, "cannot pick up the " + kind);
        yield return Teleport(p.Arena + new Vector3(0f, 0f, -6f), 0f, "open ground");
        Vector3 land = p.Arena + new Vector3(0f, 0.3f, -2.8f);
        yield return Aim(() => land, 2f, 40); yield return Game(0.5f); yield return Shot(name + "_0_hold", 2, false);
        Vector3 from = p.Arena + new Vector3(0f, 1.1f, -5.4f);
        NetActions.Do("party", "throw", from.x.ToString(System.Globalization.CultureInfo.InvariantCulture) + "," + from.y.ToString(System.Globalization.CultureInfo.InvariantCulture) + "," + from.z.ToString(System.Globalization.CultureInfo.InvariantCulture), v.x + ",1," + (int)v.z);
        yield return Game(first);
        for (int k = 1; k <= shots; k++) { yield return Shot(name + "_" + k, 1, false); yield return Game(step); }
        Note(kind + ": broken " + p.PropBroken(i) + ", pieces " + Smash.Alive);
    }

    private IEnumerator SmashBody()
    {
        var p = Party.Instance; Need(p != null && p.PropCount > Party.Melons + Party.Hens, "no yard");
        EventDirector.RandomEventsEnabled = false; RandomMeets.Enabled = false; GameSettings.Tumble = false;
        var c = WorldClock.Instance; c.ApplyRemote(c.Day, 0.35f, Weather.Sunny);
        ThirdPersonView.SetMode(true);
        yield return Teleport(p.Arena + new Vector3(0f, 0f, -8f), 0f, "the yard"); yield return Aim(() => p.Arena + new Vector3(-1f, 0.2f, -13f), 2f, 40); yield return Game(1f); yield return Shot("smash_yard");
        yield return SmashThrow(Party.Thing.Melon, new Vector3(0f, 1f, 7f), "smash_melon", 0.2f, 0.1f, 6);
        yield return Game(2f); yield return Shot("smash_melon_settled", 2, false);
        yield return Game(8f); Expect(Smash.Alive == 0, "pieces stayed");
        yield return SmashThrow(Party.Thing.Hen, new Vector3(0f, 1f, 4f), "smash_hen", 0.45f, 0.07f, 7);
        yield return SmashThrow(Party.Thing.Jar, new Vector3(0f, 1f, 7f), "smash_jar", 0.35f, 0.15f, 3); Expect(Smash.Alive > 0, "the jar did not break");
        yield return Game(8.5f);
        foreach (var k in new[] { Party.Thing.Bale, Party.Thing.Crate, Party.Thing.Fence, Party.Thing.Pumpkin })
        { int i = SmashFind(k); Need(i >= 0, "no " + k); Vector3 at = p.PropPosition(i);
          yield return Teleport(at + new Vector3(0f, 0f, 3.5f), 0f, "the " + k); yield return Aim(() => at + Vector3.up * 0.3f, 3f, 40);
          Expect(p.Break(i, at, new Vector3(0f, 0f, -5f)), "no break " + k); yield return Game(0.25f); yield return Shot("smash_break_" + k, 1, false); }
        GameSettings.Tumble = true;
    }
}
#endif
