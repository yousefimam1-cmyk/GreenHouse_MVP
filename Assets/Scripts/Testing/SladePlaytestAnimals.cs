#if UNITY_5_3_OR_NEWER
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Scenarios "animals" and "animals_delta": the pets at heel, faces from close by, the pen, riding (first and third person), the camel market, wild herds, egrets and buffalo in the fields.</summary>
public partial class SladePlaytest
{
    private IEnumerator Portrait(string name, AnimalBody b, float yaw = 38f, float far = 1.5f)
    {
        if (b == null) { Note("nobody for " + name); yield break; }
        var s = b.Species; Vector3 head = b.transform.TransformPoint(new Vector3(0f, s.leg * 1.25f, s.halfLength * 0.55f)), side = Quaternion.Euler(0f, b.transform.eulerAngles.y + yaw, 0f) * Vector3.forward;
        yield return Tour(name, head + side * Mathf.Max(0.8f, s.halfLength * far * 1.6f) + Vector3.up * 0.15f * s.leg, head);
    }

    private IEnumerator KeyFor(Key k, float seconds, string shot) { Hold(k, true); yield return Game(seconds); yield return Shot(shot); Hold(k, false); yield return Frames(3); }

    private IEnumerator AnimalsBody(bool delta)
    {
        var p = Body; var eco = EconomyManager.Instance; eco.AddMoney(120000);
        // pets at heel
        yield return KeyFor(Key.W, 2.5f, "walk_with_the_dog"); yield return Game(1.5f); yield return Shot("standing");
        p.rotation = Quaternion.Euler(0f, p.eulerAngles.y + 180f, 0f); yield return Game(0.2f); yield return Shot("turned_round_at_once"); yield return Game(4f); yield return Shot("turned_round_after_4s");
        var pets = PetSystem.Instance; yield return Portrait("saluki_face", pets.Saluki.GetComponent<AnimalBody>()); yield return Portrait("cat_face", pets.Cat.GetComponent<AnimalBody>());
        var dl = p.InverseTransformPoint(pets.Saluki.transform.position); Note("dog at " + dl.x.ToString("F1") + " right, " + dl.z.ToString("F1") + " ahead");
        // the pen
        var pen = AnimalPen.Instance;
        foreach (string a in delta ? new[] { "buffalo", "buffalo", "donkey", "chicken", "chicken", "sheep", "goat" } : new[] { "camel", "sheep", "sheep", "sheep", "goat", "goat", "cow", "chicken", "chicken", "chicken" }) if (!eco.TryBuy(a)) Note("could not buy " + a);
        yield return Teleport(pen.transform.position + pen.transform.forward * 11f, 1f, "pen"); yield return Game(6f);
        Vector3 c = pen.transform.position; yield return Tour("pen_1", c + pen.transform.rotation * new Vector3(-9f, 2.2f, 8f), c + Vector3.up * 0.8f); yield return Game(5f); yield return Tour("pen_2", c + pen.transform.rotation * new Vector3(4f, 1.9f, 8.5f), c + new Vector3(-2f, 0.7f, 0f));
        foreach (string id in new[] { "sheep", "goat", delta ? "buffalo" : "cow", delta ? "donkey" : "camel" }) { var one = pen.Animals.FirstOrDefault(x => x.animalId == id); yield return Portrait(id + "_face", one != null ? one.Body : null, 40f, id == "sheep" || id == "goat" ? 1.2f : 1f); }
        Note("bodies bound: " + pen.Animals.Count(x => x.Body != null && x.Body.Pose.Bound) + " of " + pen.Animals.Count);
        // riding
        var horse = FindObjectsByType<Actor>(FindObjectsSortMode.None).FirstOrDefault(x => x.Body != null && x.Body.Species.id == "horse");
        if (horse != null)
        {
            yield return Teleport(horse.transform.position, 2.5f, "horse"); Note("robot help: got on by script " + AnimalRide.Mount(horse)); yield return Game(1f); yield return Shot("ride_first_person");
            ThirdPersonView.SetMode(true); yield return Game(1f); yield return Shot("ride_third_person"); yield return KeyFor(Key.W, 2f, "ride_moving");
            Vector3 h = horse.transform.position; yield return Tour("rider_from_the_side", h + horse.transform.right * 3.6f + horse.transform.forward * 1.2f + Vector3.up * 1.8f, h + Vector3.up * 1.4f); yield return Tour("rider_from_the_front", h + horse.transform.forward * 4f + horse.transform.right * 0.8f + Vector3.up * 1.7f, h + Vector3.up * 1.4f);
            AnimalRide.Instance.Dismount(); yield return Game(1f); ThirdPersonView.SetMode(false); yield return Game(0.5f); yield return Shot("got_off");
        }
        var w = OpenWorld.Instance;
        if (!delta)
        {
            var m = w.Layout.Pois.First(x => x.id == "camel_market"); var t = w.Places["camel_market"]; yield return Teleport(t.TransformPoint(new Vector3(-20f, 0f, 7f)), 1f, "camel market"); yield return Game(14f);
            yield return Tour("camel_market_pens", t.TransformPoint(new Vector3(-14f, 2.2f, 6f)), t.TransformPoint(new Vector3(-24f, 1f, -4f))); yield return Tour("camel_market_above", t.TransformPoint(new Vector3(2f, 9f, 8f)), t.TransformPoint(new Vector3(-18f, 0f, -14f)));
        }
        foreach (string id in delta ? new[] { "egret", "buffalo", "donkey" } : new[] { "camel", "goat" })
        {
            // the first cell around the farm where they live
            Vector3 at = Vector3.zero; bool ok = false; int cx = Mathf.FloorToInt(w.Layout.Center.x / Wildlife.Cell), cz = Mathf.FloorToInt(w.Layout.Center.z / Wildlife.Cell);
            for (int r = 1; r < 8 && !ok; r++) for (int x = -r; x <= r && !ok; x++) for (int z = -r; z <= r && !ok; z++)
            {
                if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) != r || Wildlife.Resident(cx + x, cz + z, delta, out int n, out float rad, out bool wet) != id) continue;
                ok = Wildlife.Site(w, cx + x, cz + z, id, rad, wet, out at);
            }
            if (!ok) { Note("no " + id + " cell found"); continue; }
            yield return Teleport(at + new Vector3(85f, 0f, 0f), 1f, id + " herd"); yield return Game(8f);
            var g = Wildlife.Instance.Groups.Where(q => q.species == id && !q.kept).OrderBy(q => (q.origin - at).sqrMagnitude).FirstOrDefault(); Note(id + ": " + (g != null ? g.members.Count + " at " + (g.origin - at).magnitude.ToString("F0") + " m from the site" : "none awake") + ", alive " + Wildlife.Instance.Alive);
            if (g == null) continue;
            yield return Teleport(g.origin + new Vector3(g.sim.Radius + 11f, 0f, 0f), 1f, id + " close"); yield return Game(3f);
            Vector3 mid = g.members[0].t.position; Vector3 off = (p.position - mid); off.y = 0f; off = off.normalized;
            yield return Tour("wild_" + id, mid + off * (id == "egret" ? 6f : 12f) + Vector3.up * 1.7f, mid + Vector3.up * 0.4f);
        }
    }
}
#endif
