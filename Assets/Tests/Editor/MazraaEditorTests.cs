using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// Window > General > Test Runner > EditMode > Run All.
/// Data/text tests run instantly; PlaysTheMainScene enters Play mode on Blak_Pulse_Main and checks the farm boots.
/// </summary>
public class MazraaEditorTests
{
    [Test]
    public void ArabicShaper_JoinsLettersAndKeepsNumbers()
    {
        string s = ArabicShaper.Shape("الصوبة 1: 3/4");
        Assert.IsTrue(s.Contains("3/4"), s);
        Assert.IsTrue(s.Any(c => c >= 'ﹰ'), "letters should use joined presentation forms");
    }

    [Test]
    public void DataFiles_LoadFromResources()
    {
        foreach (var n in new[] { "crop_profiles", "economy", "missions", "scenarios", "sponsors" })
            Assert.IsNotNull(Resources.Load<TextAsset>("Data/" + n), n);
        Assert.IsNotNull(CropDatabase.GetBed("GreenHouse/CropA"));
        Assert.IsNotNull(CropDatabase.GetCrop("tomato"));
    }

    [Test]
    public void Models_AndFont_Import()
    {
        foreach (var n in new[] { "Truck", "Tractor", "cow", "sheep", "chicken", "dog", "cat", "eagle", "horse", "Characters/character-male-a", "Crops/crop_melon" })
            Assert.IsNotNull(Resources.Load<GameObject>("Models/" + n), n);
        Assert.IsNotNull(Resources.Load<Font>("Fonts/Tajawal-Bold"));
        var cow = Resources.Load<GameObject>("Models/cow");
        Assert.IsNotNull(cow.GetComponentInChildren<Animation>(), "animal models should import with legacy Animation");
    }

    /// <summary>Our animals in the real importer: bones found, size and facing right, all levels of detail there, coats linked, poses move the feet.</summary>
    [Test]
    public void Animals_ImportWithBonesLevelsAndCoats()
    {
        var wrong = new System.Collections.Generic.List<string>();
        foreach (var sp in AnimalSpecies.All)
        {
            var host = new GameObject("test " + sp.id);
            try { CheckAnimal(sp, host); } catch (System.Exception e) { wrong.Add(sp.id + ": " + e.Message.Trim()); }
            Object.DestroyImmediate(host);
        }
        if (wrong.Count > 0) throw new System.Exception(string.Join(" || ", wrong));   // (a caught assertion would still count)
    }

    private static void CheckAnimal(AnimalSpecies sp, GameObject host)
    {
            var b = AnimalBody.TryAttach(host, sp.id, 3);
            Need(b != null, sp.id + " model");
            Need(b.Pose.Bound, sp.id + " bones");
            if (sp.kind != AnimalKind.Fish) Need(Mathf.Abs(b.Pose.LegLength / sp.leg - 1f) < 0.05f, sp.id + " size, legs " + b.Pose.LegLength);
            var rs = b.GetComponentsInChildren<Renderer>(true);
            Need(rs.Count(r => r.enabled) == (sp.kind == AnimalKind.Bird ? 2 : 1), sp.id + ": only the near level is shown");
            Need(rs.Any(r => r.name.EndsWith("_mid")) && rs.Any(r => r.name.Contains("_farstand")), sp.id + " levels of detail");
            var near = rs.First(r => r.name.EndsWith("_near")) as SkinnedMeshRenderer; Need(near != null, sp.id + " skinned to its bones");
            Need(near.sharedMaterials.Length == 2, sp.id + " coat and eyes");
            Need(Rp.GetBaseMap(near.sharedMaterials[0]) != null, sp.id + " coat"); Need(Rp.GetNormalMap(near.sharedMaterials[0]) != null, sp.id + " normal map");
            // the drawn mesh itself: stands on the ground, looks along +z, and stays whole in a pose
            for (int k = 0; k < 2; k++)
            {
                if (k == 1) { b.Pose.Speed = sp.walk; b.Pose.Snap(); b.Pose.SetPhase(0.3f); b.Pose.Tick(0f); }
                var m = new Mesh(); near.BakeMesh(m, true); var w = m.vertices.Select(v => near.transform.TransformPoint(v)).ToArray();
                float lo = w.Min(v => v.y), hi = w.Max(v => v.y), front = w.Max(v => v.z), back = w.Min(v => v.z); string at = sp.id + (k == 0 ? " at rest" : " walking") + ": y " + lo + " to " + hi + ", z " + back + " to " + front;
                if (sp.kind != AnimalKind.Fish) Need(Mathf.Abs(lo) < 0.09f * Mathf.Max(sp.leg, 0.1f) && hi > sp.leg && hi < sp.leg * 3.8f, at);
                Need(front - back > sp.halfLength * 1.1f && front - back < sp.halfLength * 3.2f, at);
                Object.DestroyImmediate(m);
            }
    }

    private static void Need(bool ok, string what) { if (!ok) throw new System.Exception(what); }

    [Test]
    public void Controls_GamepadBindingsAndGlyphs()
    {
        Assert.AreEqual("<Gamepad>/buttonSouth", GameInput.GamepadPath(GameAction.Interact));
        Assert.AreEqual(2, GameInput.Get(GameAction.Interact).bindings.Count, "keyboard + gamepad binding");
        GameInput.ForceDevice(true, true);
        StringAssert.Contains("\u2715", Glyphs.Apply("[E] Use"));
        GameInput.ForceDevice(true, false);
        StringAssert.Contains(">A<", Glyphs.Apply("[E] Use"));
        GameInput.ForceDevice(false, false);
        Assert.AreEqual("[E] Use", Glyphs.Apply("[E] Use"));
        Loc.Raw("x");
        Assert.IsTrue(Loc.HasTranslation("Farm map"), "UI translations (Data/Loc/50_ui.json)");
    }

    [Test]
    public void FarmCrops_StageModels_ImportWithMaterials()
    {
        foreach (var crop in CropVisuals.Crops)
            for (int i = 0; i < 4; i++)
            {
                float g = i / 3f;
                Assert.IsNotNull(CropVisuals.Prefab(crop, g), crop + " stage " + i + " (" + CropVisuals.Get(crop, g) + ")");
                Mesh mesh; Material[] mats;
                Assert.IsTrue(CropVisuals.TryGetMesh(crop, g, out mesh, out mats), crop + " stage " + i + " mesh");
                Assert.IsTrue(mats.Length > 0 && mats.All(m => m != null && m.shader != null), crop + " stage " + i + " materials");
            }
    }

    [Test]
    public void ProceduralSounds_Create()
    {
        foreach (var n in new[] { "engine", "wind", "crickets", "birds", "step0", "cow", "sheep", "chicken", "camel", "goat" })
        {
            var clip = ProceduralAudio.Get(n);
            Assert.IsNotNull(clip, n);
            Assert.Greater(clip.length, 0.1f, n);
        }
    }

    [UnityTest]
    public IEnumerator PlaysTheMainScene()
    {
        // The CI runner has only OpenGL, which HDRP refuses: its render loop then logs a NullReferenceException every frame.
        // Those must not fail this logic test (the real picture is checked by .github/workflows/playtest.yml).
        bool noHdrp = SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.OpenGLCore || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null;
        if (noHdrp) LogAssert.ignoreFailingMessages = true;
        EditorSceneManager.OpenScene("Assets/Scenes/Blak_Pulse_Main.unity");
        yield return new EnterPlayMode();
        noHdrp = SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.OpenGLCore || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null;
        if (noHdrp) LogAssert.ignoreFailingMessages = true;   // entering play mode reloads the scripts and resets it
        for (int i = 0; i < 20; i++) yield return null;
        if (GameMenu.Instance != null) GameMenu.Instance.Close();   // the main menu pauses the game at start
        for (int i = 0; i < 240 || (i < 20000 && Time.timeSinceLevelLoad < 4f); i++) yield return null;   // 4 seconds of game time: the animals and people arrive after 1.2 s, and a fast runner is through 240 frames before that
        Assert.IsNotNull(GameManager.Instance, "GameManager");
        Assert.IsNotNull(FarmTruck.Instance, "truck");
        Assert.IsNotNull(Tractor.Instance, "tractor");
        Assert.AreEqual(2, FarmFields.Instance.Fields.Count, "FarmCore fields");
        Assert.AreEqual(2, GameManager.Instance.Greenhouses.Count, "greenhouses");
        Assert.Greater(Object.FindObjectsByType<Actor>(FindObjectsSortMode.None).Length, 5, "animated actors");
        Assert.AreEqual(4, GameManager.Instance.Greenhouses.First(g => g.name == "GreenHouse").HealthyCount, "greenhouse 1 healthy");
        yield return new ExitPlayMode();
    }
}
