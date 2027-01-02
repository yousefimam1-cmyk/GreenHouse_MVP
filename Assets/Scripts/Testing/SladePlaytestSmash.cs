#if UNITY_5_3_OR_NEWER
using System.Collections;
using UnityEngine;

/// <summary>Scenario "smash": the yard of breakable things, a melon smashing and a chicken squashing as picture sequences,
/// then a jar, a bale, crates and the weak fence. Throws are sent as the game sends them, with a short arc for the camera.</summary>
public partial class SladePlaytest
{
    private int SmashFind(Party.Thing k) { var p = Party.Instance; for (int i = 0; i < p.PropCount; i++) if (p.PropKind(i) == k && !p.PropBroken(i)) return i; return -1; }

    private IEnumerator SmashThrow(Party.Thing kind, Vector3 v, float fromX, string name, float first, float step, int shots)
    {
        var p = Party.Instance; int i = SmashFind(kind); Need(i >= 0, "no " + kind);
        yield return Teleport(p.PropPosition(i) + new Vector3(0f, 0f, -1f), 0f, "the " + kind);
        NetActions.Do("party", "grab", "p" + i); yield return Game(0.3f); Expect(p.HandsFull, "cannot pick up the " + kind);
        // the camera looks level across the field, the throw crosses the picture from the left
        yield return Teleport(p.Arena + new Vector3(0f, 0f, -5f), 0f, "open ground");
        yield return Aim(() => p.Arena + new Vector3(0f, 0.9f, 1f), 2f, 40); yield return Game(0.5f);
        Vector3 from = p.Arena + new Vector3(fromX, 1.1f, -1.5f);
        NetActions.Do("party", "throw", Num(from.x) + "," + Num(from.y) + "," + Num(from.z), Num(v.x) + "," + Num(v.y) + "," + Num(v.z));
        yield return Game(first);
        for (int k = 1; k <= shots; k++) { yield return Shot(name + "_" + k, 1, false); if (step > 0f) yield return Game(step); }
        Note(kind + ": broken " + p.PropBroken(i) + ", pieces " + Smash.Alive);
    }

    private static string Num(float f) => f.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);

    private IEnumerator SmashBody()
    {
        var p = Party.Instance; Need(p != null && p.PropCount > Party.Melons + Party.Hens, "no yard");
        EventDirector.RandomEventsEnabled = false; RandomMeets.Enabled = false; GameSettings.Tumble = false;
        var c = WorldClock.Instance; c.ApplyRemote(c.Day, 0.35f, Weather.Sunny);
        ThirdPersonView.SetMode(true);
        yield return Teleport(p.Arena + new Vector3(0f, 0f, -8f), 0f, "the yard"); yield return Aim(() => p.Arena + new Vector3(-1f, 0.2f, -13f), 2f, 40); yield return Game(1f); yield return Shot("smash_yard");
        yield return SmashThrow(Party.Thing.Melon, new Vector3(6f, 1f, 0f), -2.5f, "smash_melon", 0.2f, 0f, 7);
        yield return Game(1.5f); yield return Shot("smash_melon_settled", 2, false);
        yield return Game(8f); Expect(Smash.Alive == 0, "pieces stayed");
        yield return SmashThrow(Party.Thing.Hen, new Vector3(2.5f, 1f, 0f), -1.5f, "smash_hen", 0.5f, 0f, 8);
        yield return SmashThrow(Party.Thing.Jar, new Vector3(6f, 1f, 0f), -2.5f, "smash_jar", 0.55f, 0f, 1); Expect(Smash.Alive > 0, "the jar did not break");
        yield return Game(8.5f);
        foreach (var k in new[] { Party.Thing.Fence, Party.Thing.Pumpkin })
        { int i = SmashFind(k); Need(i >= 0, "no " + k); Vector3 at = p.PropPosition(i);
          yield return Teleport(at + new Vector3(0f, 0f, 3.5f), 0f, "the " + k); yield return Aim(() => at + Vector3.up * 0.6f, 3f, 40);
          Expect(p.Break(i, at, new Vector3(0f, 0f, -5f)), "no break " + k); yield return Game(0.2f); yield return Shot("smash_break_" + k, 1, false); }
        GameSettings.Tumble = true;
    }
}
#endif
