using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>The new people: data file, meshes, clips, clothes per region, the player's look in saves, the fallback.</summary>
public static class PeopleTests
{
    public static void Run()
    {
        Console.WriteLine("People");
        T.Check("People: data file loads", PeopleData.Load(), "Resources/People/people.bytes");
        if (!PeopleData.Ok) return;
        T.Check("People: men, women, elders, youth and children", PeopleData.Bodies.Count >= 18 && PeopleData.Bodies.Any(b => b.sex == 1) && PeopleData.Bodies.Any(b => b.sex == 2) && PeopleData.Bodies.Any(b => b.sex == 3), PeopleData.Bodies.Count + "");
        T.Check("People: believable heights", PeopleData.Bodies.All(b => b.height > 1.2f && b.height < 1.95f));
        foreach (var n in new[] { "idle", "walk", "run", "sprint", "sit", "drive", "talk", "work-hoe", "work-sow", "work-pick", "work-water", "walk-woman", "walk-old", "walk-formal", "idle-back", "carry-idle", "kneel-work", "carry-walk", "emote-greet", "emote-wave" })
            T.Check("People: clip " + n, PeopleData.Clips.Any(c => c.name == n));

        // every region / sex / role dresses, with whole meshes at each level
        int worst0 = 0, worst1 = 0, worst2 = 0; bool ok = true; string bad = "";
        foreach (bool egypt in new[] { false, true })
            foreach (bool female in new[] { false, true })
                foreach (var role in new[] { null, "worker", "elder", "sheikh", "child" })
                    for (int seed = 0; seed < 12; seed++)
                    {
                        var look = PersonLook.Regional(egypt, female, seed, role); var set = People.Meshes(look); int bi = PeopleData.BodyIndex(look.body);
                        foreach (var p in look.parts) if (PeopleData.PartIndex(p) < 0 || PeopleData.ShapeOf(bi, PeopleData.PartIndex(p)) == null) { ok = false; bad = look.body + " has no " + p; }
                        for (int l = 0; l < 3; l++) { var m = set.lods[l]; if (m.vertices.Length < 100 || m.boneWeights.Length != m.vertices.Length || m.triangles.Any(t => t < 0 || t >= m.vertices.Length) || m.boneWeights.Any(w => Math.Abs(w.weight0 + w.weight1 + w.weight2 + w.weight3 - 1f) > 0.01f || w.boneIndex0 >= PeopleData.BoneNames.Length)) { ok = false; bad = look.MeshKey + " lod " + l; } }
                        worst0 = Math.Max(worst0, set.lods[0].vertices.Length); worst1 = Math.Max(worst1, set.lods[1].vertices.Length); worst2 = Math.Max(worst2, set.lods[2].vertices.Length);
                        if (female && (look.parts.Contains("thobe") || (role != "child" && !look.parts.Contains("hijab") && !look.parts.Contains("tarha")))) { ok = false; bad = "woman's clothes"; }
                    }
        {   // front faces look outwards (a mirrored mesh shows the inside of the head)
            var m = People.Meshes(PersonLook.Regional(false, false, 5)).lods[0]; int good = 0, all = m.triangles.Length / 3;
            for (int i = 0; i < all; i++) { int a = m.triangles[i * 3], b = m.triangles[i * 3 + 1], c = m.triangles[i * 3 + 2]; if (Vector3.Dot(Vector3.Cross(m.vertices[b] - m.vertices[a], m.vertices[c] - m.vertices[a]), m.normals[a] + m.normals[b] + m.normals[c]) > 0f) good++; }
            T.Check("People: faces and clothes are seen from the outside", good > all * 0.93f, good + " of " + all);
        }
        T.Check("People: every look has its parts and sound meshes", ok, bad);
        T.Check("People: budgets (vertices LOD0 < 11000, LOD1 < 3000, LOD2 < 1000)", worst0 < 11000 && worst1 < 3000 && worst2 < 1000, worst0 + " / " + worst1 + " / " + worst2);
        int crowd = 6 * worst0 + 14 * worst1 + 20 * worst2;
        T.Check("People: 40 people skin under 125k vertices (6 near, 14 middle, 20 far)", crowd < 125000, crowd + "");

        var parent = new GameObject("People test"); var go = Build.TryModelHeight("Characters/character-male-a", parent.transform, 1.75f); var body = People.BodyOf(parent);
        T.Check("People: characters are the new bodies, dressed from the start", go != null && body != null && body.Look.parts.Count > 5);
        T.Check("People: 3 levels of detail, 38 bones, materials per sub-mesh", body.GetComponent<LODGroup>().lodCount == 3 && body.Skin(0).bones.Length == 38 && body.Skin(0).sharedMaterials.Length == body.Skin(0).sharedMesh.subMeshCount && body.Skin(0).sharedMaterials.Length <= 6, body.Skin(0).sharedMaterials.Length + "");
        var other = new GameObject("People test 2"); Build.TryModelHeight("Characters/character-male-a", other.transform, 1.75f); People.BodyOf(other).Wear(body.Look);
        T.Check("People: the same outfit shares its meshes", People.BodyOf(other).Skin(0).sharedMesh == body.Skin(0).sharedMesh);
        var idle = body.GetComponent<Animation>().added["idle"];
        T.Check("People: clips drive the skeleton by path", idle.legacy && idle.curves.ContainsKey("Rig/Hips/Spine:localRotation.x") && idle.curves.ContainsKey("Rig/Hips:localPosition.y") && body.Bone("Spine").parent.name == "Hips" && body.Bone("Hips").parent.name == "Rig");
        T.Check("People: every job has its tool in the hands, idle puts it away", body.Play("work-hoe") && body.Holding == PersonTools.Kind.Hoe && body.Bone("RightHand").Find("Tool Hoe").gameObject.activeSelf && body.Play("work-water") && body.Holding == PersonTools.Kind.Can && !body.Bone("RightHand").Find("Tool Hoe").gameObject.activeSelf && body.Play("work-pick") && body.Bone("LeftHand").Find("Tool Basket") != null && body.Play("work-sow") && body.Bone("LeftHand").Find("Tool SeedBag") != null && body.Play("carry-walk") && body.Bone("Hips").Find("Tool Crate") != null && body.Play("idle") && body.Holding == PersonTools.Kind.None);
        // feet: the walk's own speed, and the standing foot does not slip at that speed
        var paces = new[] { "walk", "walk-woman", "walk-old", "walk-formal", "run", "sprint" }.Select(PeopleData.GroundSpeed).ToArray();
        T.Check("People: walking pace read from the clips (1.1 m/s, women 1.0, old 0.7, faster for running)", Mathf.Abs(paces[0] * 0.862f - 1.10f) < 0.06f && Mathf.Abs(paces[1] * 0.862f - 1.02f) < 0.06f && Mathf.Abs(paces[2] * 0.862f - 0.69f) < 0.06f && paces[4] > paces[0] * 1.3f && paces[5] > paces[4], string.Join(" ", paces.Select(x => (x * 0.862f).ToString("0.00"))));
        body.Play("walk"); body.Pace(1.5f); float natural = body.GroundSpeed("walk");
        T.Check("People: legs keep up with the ground (no sliding)", Mathf.Abs(body.GetComponent<Animation>()[body.Played].speed * natural - 1.5f) < 0.02f, body.Played + " " + natural); body.Play("idle");
        T.Check("People: faces blink, smile and talk", PeopleData.Morphs.Count == 4 && body.Skin(0).sharedMesh.blendShapeCount == 4 && PeopleData.Morphs.All(m => m.parts.Values.Sum(v => v.Key.Length) > 20) && body.GetComponent<PersonFace>() != null);
        var gran = new GameObject("People test 3"); Build.TryModelHeight("Characters/character-female-b", gran.transform, 1.75f); var gb = People.BodyOf(gran); gb.Wear(PersonLook.Regional(true, true, 3, "elder")); gb.Play("walk");
        T.Check("People: the old have their own walk; an old Delta woman wears one gown and one scarf", gb.Played == "walk-old" && gb.Look.parts.Contains("tarha") && !gb.Look.parts.Contains("hijab")); gb.Wear(PersonLook.Regional(true, true, 3)); gb.Play("idle"); gb.Play("walk"); T.Check("People: women walk their own way", gb.Played == "walk-woman"); UnityEngine.Object.Destroy(gran);
        T.Check("People: no Najd head cloth on the Delta, no galabeya in Najd", Enumerable.Range(0, 60).All(i => new[] { null, "worker", "elder", "child" }.All(r => !PersonLook.Regional(true, false, i, r).parts.Any(x => x == "shemagh" || x == "ghutra" || x == "agal" || x == "thobe" || x == "wrap" || x == "bisht") && !PersonLook.Regional(false, false, i, r).parts.Any(x => x == "galabeya" || x == "emma"))));
        Folk();

        NpcWardrobe.Dress(parent, Outfit.Thobe, Appearance.ThobeColors[0], Appearance.ShemaghColors[0]);
        T.Check("People: the wardrobe dresses them (thobe, red shemagh, agal)", new[] { "thobe", "shemagh", "agal" }.All(body.Look.parts.Contains));
        NpcWardrobe.Dress(parent, Outfit.Galabeya, NpcWardrobe.GalabeyaColors[0], NpcWardrobe.EmmaColors[0]);
        T.Check("People: galabeya and emma on the Delta", body.Look.parts.Contains("galabeya") && body.Look.parts.Contains("emma") && !body.Look.parts.Contains("thobe"));

        // the player's choices: saved, loaded, and an old save without them keeps its clothes
        var style = Appearance.CurrentStyle; int main = Appearance.MainIndex, head = Appearance.HeadIndex;
        Appearance.Set(OutfitStyle.Abaya, 1, 0); int face = Appearance.Face; Appearance.NextFace(); Appearance.NextSkin(); int skin = Appearance.Skin; Appearance.Load();
        T.Check("People: the player's face and skin tone are saved", Appearance.Face == (face + 1) % Appearance.MenFaces.Length && Appearance.Skin == skin && Appearance.Woman);
        Appearance.ApplyTo(parent);
        T.Check("People: a woman player wears abaya and hijab", body.Look.body.StartsWith("woman") && body.Look.parts.Contains("abaya") && body.Look.parts.Contains("hijab"));
        foreach (var k in new[] { "face", "skin", "hair", "beard", "wears", "hat" }) SaveData.DeleteKey("mazraa.cozy.look." + k);
        Appearance.Set(OutfitStyle.Thobe, 2, 1); foreach (var k in new[] { "face", "skin", "hair", "beard", "wears", "hat" }) SaveData.DeleteKey("mazraa.cozy.look." + k); Appearance.Load();
        T.Check("People: an old save keeps its thobe, colour and ghutra", Appearance.CurrentStyle == OutfitStyle.Thobe && Appearance.MainIndex == 2 && Appearance.HeadIndex == 1 && Appearance.ToPerson().parts.Contains("ghutra"));
        for (int i = 0; i < 3; i++) { Appearance.NextClothes(); Appearance.NextHat(); Appearance.ApplyTo(parent); }
        T.Check("People: three rounds of clothes and headwear come back to the start", Appearance.Wears == Appearance.Clothes.Classic && Appearance.Headwear == Appearance.Hat.Classic);
        Appearance.Set(style, main, head);

        // a wandering person heading for the player turns away
        var you = CozyFx.Player;
        if (you != null)
        {
            var w = Actor.Spawn("Characters/character-male-a", 1.5f, true, ActorMode.Wander, you.position + new Vector3(6f, 0f, 0f)); w.home = you.position; w.radius = 0.1f; w.speed = 1.5f; float near = 99f;
            for (int i = 0; i < 60; i++) { FakeEngine.Run(0.5f, 0.1f); var g = w.transform.position - you.position; g.y = 0f; near = Mathf.Min(near, g.magnitude); }
            T.Check("People: nobody walks into the player's face (kept 1.7 m)", near > 1.7f && near < 6.1f, near.ToString("0.00"));
            UnityEngine.Object.Destroy(w.gameObject);
        }

        var sit = body.HipsIn("drive"); T.Check("People: seated hips are lower than standing ones, over the feet", sit.y > 0.35f && sit.y < 0.7f && Mathf.Abs(sit.z) < 0.5f, sit.ToString());
        T.Check("People: crowds mix faces and clothes", Enumerable.Range(0, 24).Select(i => PersonLook.Regional(true, i % 2 == 0, i)).Select(l => l.MeshKey + ColorUtility.ToHtmlStringRGB(l.main) + ColorUtility.ToHtmlStringRGB(l.head) + l.printMain + ColorUtility.ToHtmlStringRGB(l.skin)).Distinct().Count() >= 20 && Enumerable.Range(0, 24).Any(i => PersonLook.Regional(true, true, i).printMain), Enumerable.Range(0, 24).Select(i => PersonLook.Regional(true, i % 2 == 0, i)).Select(l => l.MeshKey + ColorUtility.ToHtmlStringRGB(l.main)).Distinct().Count() + "");

        People.Enabled = false; var old = new GameObject("People fallback"); Build.TryModelHeight("Characters/character-male-a", old.transform, 1.75f);
        T.Check("People: switched off, no new body is made (old models stay the fallback)", People.BodyOf(old) == null);
        People.Enabled = true;
        foreach (var g in new[] { parent, other, old }) UnityEngine.Object.Destroy(g);
    }

    /// <summary>Villages: households whose people go from door to door on lanes that never cross a wall, and are home at night.</summary>
    private static void Folk()
    {
        foreach (var v in new[] { (PoiKind.OldVillage, false, 90f), (PoiKind.Ezba, true, 75f), (PoiKind.VillageSouq, true, 34f) })
        {
            var cols = new List<WorldCollider>(); var doors = new List<Vector3>(); var poi = new WorldPoi { id = "t", kind = v.Item1, radius = v.Item3, doors = doors };
            WorldPlaces.Build(new WorldMesh(), cols, poi, v.Item2, 7919);
            var spots = PlaceActions.All.Where(a => a.place == (v.Item1 == PoiKind.OldVillage ? "old_village" : v.Item1 == PoiKind.Ezba ? "ezba" : "village")).Select(a => new Vector3(a.x, 0f, a.z)).ToList();
            var sim = VillageFolk.Make(doors, cols, spots, 9);
            T.Check("People: " + v.Item1 + " has households with doors", sim != null && sim.People.Count >= 5, doors.Count + " doors " + (sim != null ? sim.People.Count + " people" : "none")); if (sim == null) continue;
            var walls = cols.Where(w => w.center.y + w.size.y * 0.5f > 0.45f && w.center.y - w.size.y * 0.5f < 1.6f).ToList(); int inWall = 0, noon = 0, morning = 0, night = 0; string where = "";
            sim.CatchUp(1, 5f); for (float t = 5f; t < 24f; t += 1f / 240f) { sim.Step(1.5f, 1, t); foreach (var c in sim.People) if (c.moving && VillageFolk.Inside(c.pos, walls, 0.05f) && c.leg > 0 && c.leg < c.path.Count - 1) { inWall++; where = c.pos.ToString(); } if (Mathf.Abs(t - 9f) < 0.003f) morning = sim.Outside; if (Mathf.Abs(t - 12.6f) < 0.003f) noon = sim.Outside; if (Mathf.Abs(t - 23.8f) < 0.003f) night = sim.Outside; }
            T.Check("People: " + v.Item1 + ": nobody walks through a wall", inWall == 0, inWall + " " + where);
            T.Check("People: " + v.Item1 + ": out in the morning, home at noon and at night", morning >= 3 && noon < morning && night == 0 && sim.People.Sum(c => c.reached) > sim.People.Count * 3, morning + " / " + noon + " / " + night);
        }
    }
}
