#if UNITY_5_3_OR_NEWER
using System.Collections;
using System.Linq;
using UnityEngine;

/// <summary>Scenarios people / people_delta: the region's people close up: a line of them, faces, a walk from the side, every job with its tool, drivers, and villagers where they live.</summary>
public partial class SladePlaytest
{
    private IEnumerator PeopleBody()
    {
        yield return CloseAll(); Pace(0.05f, 4); bool egypt = NpcWardrobe.EgyptianRegion; WorldClock.Instance.ApplyRemote(WorldClock.Instance.Day, 0.12f, Weather.Sunny);
        Vector3 bay = DeliveryZone.LoadingBay.transform.position, at = bay + new Vector3(20f, 0f, -20f);
        for (float r = 14f; r < 120f; r += 8f) { bool ok = false; for (int k = 0; k < 12 && !ok; k++) { var q = bay + Quaternion.Euler(0f, k * 30f, 0f) * Vector3.forward * r; if (StuckRescue.Clear(Build.OnGround(q), 7f)) { at = Build.OnGround(q); ok = true; } } if (ok) break; }
        var roles = new[] { null, null, "worker", "elder", "sheikh", "child", null, null }; var line = new System.Collections.Generic.List<Actor>();
        for (int i = 0; i < 8; i++)
        {
            bool woman = i == 1 || i == 6; var a = Actor.Spawn(woman ? "Characters/character-female-b" : "Characters/character-male-a", 1.75f, true, ActorMode.Stand, Build.OnGround(at + new Vector3((i - 3.5f) * 0.95f, 0f, 0f))); Need(a != null && a.Person != null, "no person made");
            a.Person.Wear(PersonLook.Regional(egypt, woman, i * 13 + 4, roles[i])); line.Add(a);
        }
        yield return Game(1.5f); Vector3 up = Vector3.up;
        yield return Tour("people_line", at + new Vector3(0f, 1.5f, 6.2f), at + up * 0.95f); yield return Tour("people_line_back", at + new Vector3(0f, 1.6f, -6.2f), at + up * 0.95f);
        for (int i = 0; i < 8; i++) { var h = line[i].Person.Bone("Head").position + up * 0.07f; yield return Tour("face_" + i, h + new Vector3(0.12f, 0.02f, 0.85f), h - up * 0.06f); }
        foreach (var a in line) Destroy(a.gameObject); yield return null;
        // walking, seen from the side: three moments of a step, man and woman
        foreach (bool woman in new[] { false, true })
        {
            var a = Actor.Spawn(woman ? "Characters/character-female-b" : "Characters/character-male-a", 1.75f, true, ActorMode.Stand, at); a.enabled = false; a.Person.Wear(PersonLook.Regional(egypt, woman, 17)); a.transform.rotation = Quaternion.Euler(0f, 90f, 0f); a.Person.Play("walk", 0f); a.Person.Pace(a.Person.GroundSpeed("walk"));
            for (int k = 0; k < 3; k++) { yield return Game(0.36f); yield return Tour("walk_" + (woman ? "woman_" : "man_") + k, at + new Vector3(k == 2 ? -2.2f : 0f, 1.0f, k == 2 ? 1.9f : 2.9f), at + up * 0.85f); }
            Destroy(a.gameObject); yield return null;
        }
        // every job with its tool
        var jobs = new[] { "work-hoe", "work-pick", "work-sow", "work-water", "carry-walk", "kneel-work" };
        for (int i = 0; i < jobs.Length; i++) { var a = Actor.Spawn("Characters/character-male-a", 1.75f, true, ActorMode.Stand, Build.OnGround(at + new Vector3((i - 2.5f) * 1.6f, 0f, 0f))); a.enabled = false; a.Person.Wear(PersonLook.Regional(egypt, false, i * 7 + 2, "worker")); a.transform.rotation = Quaternion.Euler(0f, 35f, 0f); a.Person.Play(jobs[i], 0f); line[i] = a; }
        yield return Game(1f); yield return Tour("jobs", at + new Vector3(0f, 1.7f, 6.4f), at + up * 0.8f);
        for (int i = 0; i < jobs.Length; i++) { var p = line[i].transform.position; yield return Tour("job_" + jobs[i], p + new Vector3(0.5f, 1.45f, 2.7f), p + up * 0.8f); }
        for (int i = 0; i < jobs.Length; i++) Destroy(line[i].gameObject); yield return null;
        // people in cabs
        foreach (var id in new[] { "pickup_double", "microbus" })
        {
            var d = VehicleCatalogue.Find(id); var root = new GameObject("street"); root.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, 30f, 0f)); var t = TrafficVehicle.Create(root.transform, d, TrafficVehicle.ColourOf(d, "najd", 5)); yield return Game(0.5f); Expect(t.Seated > 0, id + " drives without a driver");
            yield return Tour("cab_" + id + "_front", Eye(t.transform, 1.6f, 22f) + up * 0.3f + t.transform.forward * d.length * 0.4f, t.transform.position + up * 1.2f); yield return Tour("cab_" + id + "_side", Eye(t.transform, 1.4f, 80f) + up * 0.2f, t.transform.position + up * 1.2f); Destroy(root); yield return null;
        }
    }

    private IEnumerator VillagersBody(string id)
    {
        var ow = OpenWorld.Instance; Need(ow != null && ow.IsBuilt, "the open world is not built"); var p = ow.Layout.Pois.Find(q => id == "town" ? q.kind == PoiKind.Town : q.id == id); if (p == null) { Note(id + " is not on this map"); yield break; }
        WorldClock.Instance.ApplyRemote(WorldClock.Instance.Day, 0.13f, Weather.Sunny); yield return Teleport(ow.OnGround(p.pos), 3f, id); step.helped = false; yield return Game(12f);
        var near = TownWalker.All.Where(w => w != null && w.Visible && Flat(w.transform.position, ow.OnGround(p.pos)) < p.radius + 20f).OrderByDescending(w => w.citizen.moving ? 1 : 0).ThenBy(w => Flat(w.transform.position, Body.position)).ToList(); Note(id + ": " + near.Count + " people out, " + near.Count(w => w.citizen.moving) + " walking");
        Expect(near.Count > 0, "nobody is out in " + id); yield return Tour("village_" + id, ow.OnGround(p.pos) + new Vector3(-16f, 7f, -16f), ow.OnGround(p.pos) + Vector3.up);
        for (int i = 0; i < Mathf.Min(3, near.Count); i++) { var w = near[i].transform; yield return Tour("villager_" + id + "_" + i, w.position + w.forward * 2.6f + w.right * 1.5f + Vector3.up * 1.4f, w.position + Vector3.up * 0.9f); }
    }
}
#endif
