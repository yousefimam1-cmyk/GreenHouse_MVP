#if UNITY_5_3_OR_NEWER
using System.Collections;
using UnityEngine;

/// <summary>Scenario "smash": the yard of breakable things, a melon smashing and a chicken squashing as picture sequences,
/// then a jar, a bale, crates and the weak fence. Throws are sent as the game sends them, with a short arc for the camera.</summary>
public partial class SladePlaytest
{
    private int SmashFind(Party.Thing k) { var p = Party.Instance; for (int i = 0; i < p.PropCount; i++) if (p.PropKind(i) == k && !p.PropBroken(i)) return i; return -1; }

    private Camera closeCam;
    private void Close(Vector3 look, Vector3 from, float fov = 40f)
    {
        if (closeCam == null) { closeCam = new GameObject("Close camera").AddComponent<Camera>(); closeCam.depth = 50f; closeCam.nearClipPlane = 0.05f; }
        closeCam.enabled = true; closeCam.fieldOfView = fov; closeCam.transform.position = look + from; closeCam.transform.LookAt(look);
    }
    private void Wide() { if (closeCam != null) closeCam.enabled = false; }

    private IEnumerator SmashBody()
    {
        var p = Party.Instance; Need(p != null && p.PropCount > Party.Melons + Party.Hens, "no yard");
        EventDirector.RandomEventsEnabled = false; RandomMeets.Enabled = false; GameSettings.Tumble = false;
        var c = WorldClock.Instance; c.ApplyRemote(c.Day, 0.35f, Weather.Sunny);
        ThirdPersonView.SetMode(true);
        yield return Teleport(p.Arena + new Vector3(0f, 0f, -8f), 0f, "the yard"); yield return Aim(() => p.Arena + new Vector3(-1f, 0.2f, -13f), 2f, 40); yield return Game(1f); yield return Shot("smash_yard");
        int melon = SmashFind(Party.Thing.Melon); Need(melon >= 0, "no melon");
        Close(p.PropPosition(melon) + Vector3.up * 0.2f, new Vector3(0.5f, 0.6f, -1.1f)); yield return Shot("melon_close", 3, false); Wide();

        // a real throw across the normal camera, then close by the splat
        yield return Teleport(p.PropPosition(melon) + new Vector3(0f, 0f, -1f), 0f, "the melon");
        NetActions.Do("party", "grab", "p" + melon); yield return Game(0.3f); Expect(p.HandsFull, "cannot pick up");
        yield return Teleport(p.Arena + new Vector3(0f, 0f, -5f), 0f, "open ground");
        yield return Aim(() => p.Arena + new Vector3(0f, 0.5f, 0f), 2f, 40); yield return Game(0.5f);
        Vector3 from = p.Arena + new Vector3(-2.5f, 1.1f, -1.5f);
        NetActions.Do("party", "throw", Num(from.x) + "," + Num(from.y) + "," + Num(from.z), "6,1,0");
        yield return Until(() => p.PropBroken(melon), 30f, "the smash");
        yield return Shot("smash_normal_1", 1, false); yield return Game(0.15f); yield return Shot("smash_normal_2", 1, false);
        Vector3 splat = p.Arena + new Vector3(1.2f, 0.1f, -1.5f);
        Close(splat, new Vector3(0f, 1.8f, -3.2f), 50f); yield return Shot("smash_near_1", 1, false); yield return Game(1f); yield return Shot("smash_near_2", 1, false); Wide();
        yield return Shot("smash_normal_3", 1, false);
        yield return Game(7f); Expect(Smash.Alive == 0, "pieces stayed");

        // the chicken: as it is, squashed, stretched
        int hen = SmashFind(Party.Thing.Hen); Need(hen >= 0, "no hen"); var body = p.PropBody(hen);
        Vector3 look = body.position + Vector3.up * 0.22f;
        Close(look, new Vector3(1.4f, 0.25f, -0.3f), 35f); yield return Shot("hen_0_normal", 3, false);
        Smash.Squash(body, 0.55f); yield return Shot("hen_1_squash", 1, false);
        yield return Game(2f); Smash.Squash(body, -0.5f); yield return Shot("hen_2_stretch", 1, false);
        Note("hen scale " + body.localScale); Wide();

        // out in the world: a wooden fence and a jar or crates
        foreach (var k in new[] { Smash.Kind.Fence, Smash.Kind.Jar, Smash.Kind.Crate })
        {
            var b = WorldBreak.All.Find(x => x != null && x.kind == k && !x.broken);
            if (b == null) { Note("no " + k + " on this map"); continue; }
            Vector3 at = b.transform.position;
            yield return Teleport(at + new Vector3(3f, 0f, 3f), 0f, "a " + k + " in the world"); yield return Game(1.5f);
            Close(at + Vector3.up * 0.4f, new Vector3(2.6f, 1.6f, 2.6f), 50f); yield return Shot("world_" + k + "_before", 3, false);
            Expect(p.BreakWorld(b, new Vector3(0f, 0f, 5f)), "no break " + k); yield return Game(0.15f); yield return Shot("world_" + k + "_broken", 1, false); Wide();
        }
        Note("world breakables " + WorldBreak.All.Count);
        GameSettings.Tumble = true;
    }

    private static string Num(float f) => f.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
}
#endif
