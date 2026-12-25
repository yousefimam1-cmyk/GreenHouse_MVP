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
        T.Check("People: men, women, elders, youth and children", PeopleData.Bodies.Count >= 13 && PeopleData.Bodies.Any(b => b.sex == 1) && PeopleData.Bodies.Any(b => b.sex == 2) && PeopleData.Bodies.Any(b => b.sex == 3), PeopleData.Bodies.Count + "");
        T.Check("People: believable heights", PeopleData.Bodies.All(b => b.height > 1.2f && b.height < 1.95f));
        foreach (var n in new[] { "idle", "walk", "run", "sprint", "sit", "drive", "talk", "work-hoe", "work-sow", "work-pick", "work-water", "kneel-work", "carry-walk", "emote-greet", "emote-wave" })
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
        T.Check("People: a job shows the hoe, idle puts it away", body.Play("work-hoe") && body.Bone("RightHand").Find("Hoe").gameObject.activeSelf && body.Play("idle") && !body.Bone("RightHand").Find("Hoe").gameObject.activeSelf);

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
        T.Check("People: crowds mix faces and clothes", Enumerable.Range(0, 24).Select(i => PersonLook.Regional(true, i % 2 == 0, i)).Select(l => l.MeshKey + l.main + l.printMain).Distinct().Count() >= 20 && Enumerable.Range(0, 24).Any(i => PersonLook.Regional(true, true, i).printMain));

        People.Enabled = false; var old = new GameObject("People fallback"); Build.TryModelHeight("Characters/character-male-a", old.transform, 1.75f);
        T.Check("People: switched off, no new body is made (old models stay the fallback)", People.BodyOf(old) == null);
        People.Enabled = true;
        foreach (var g in new[] { parent, other, old }) UnityEngine.Object.Destroy(g);
    }
}
