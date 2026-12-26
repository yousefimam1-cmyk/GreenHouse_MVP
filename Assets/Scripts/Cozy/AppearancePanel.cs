using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// C = farmer look panel: 1 thobe/abaya, 2 colour, 3 shemagh/ghutra or headscarf. Applies the look to a third-person
/// player model if present and to the drivers in the vehicles; dresses the other character models (shopkeepers,
/// workers, buyers, villagers) in Saudi clothing too.
/// </summary>
[MazraaSystem(60)]
public class AppearancePanel : MonoBehaviour
{
    public static AppearancePanel Instance;
    public CozyPanel Panel { get; private set; }

    private void Awake() { Instance = this; Appearance.Load(); }

    private void Start()
    {
        Panel = new CozyPanel(transform, "Look UI", 640f);
        Appearance.Changed += OnChanged;
        Loc.OnLanguageChanged += Refresh;
        GameEvents.NewGameStarted += OnNewGame;
        Invoke(nameof(DressEveryone), 2.5f);   // after AmbientLife and the villagers are spawned
    }

    private void OnDestroy()
    {
        Appearance.Changed -= OnChanged;
        Loc.OnLanguageChanged -= Refresh;
        GameEvents.NewGameStarted -= OnNewGame;
        if (Instance == this) Instance = null;
    }

    // The look is a player setting: write it back after the new-game wipe.
    private void OnNewGame() => Appearance.Save();

    private void Update()
    {
        if (Panel == null) return;
        if (Panel.IsOpen)
        {
            if (Panel.CloseRequested || (CozyKeys.Down("c") && Time.frameCount != Panel.OpenedFrame)) { Panel.Close(); return; }
            int d = CozyKeys.Digit();
            if (d == 1) Appearance.ToggleStyle();
            else if (d == 2) Appearance.NextMain();
            else if (d == 3) Appearance.NextHead();
            else if (d == 4) Appearance.NextClothes();
            else if (d == 5) Appearance.NextHat();
            else if (d == 6) Appearance.NextFace();
            else if (d == 7) Appearance.NextSkin();
            else if (d == 8) Appearance.NextBeard();
            else if (d == 9) Appearance.NextHair();
        }
        else if (CozyKeys.Free && Vehicle.Current == null && CozyKeys.Down("c")) Open();   // driving: C is the camera
    }

    public void Open() { Panel.Open(); Refresh(); }

    private void OnChanged() { DressPlayer(); Refresh(); }

    private void Refresh()
    {
        if (Panel == null || !Panel.IsOpen) return;
        bool thobe = Appearance.CurrentStyle == OutfitStyle.Thobe;
        var lines = new List<string>
        {
            "1  " + Loc.Raw("Outfit") + ": " + Loc.Raw(thobe ? "Thobe" : "Abaya"),
            "2  " + Loc.Raw("Colour") + ": " + Loc.Raw(Appearance.MainName),
            "3  " + Loc.Raw(thobe ? "Head cloth" : "Headscarf") + ": " + Loc.Raw(Appearance.HeadName),
            "4  " + Loc.Raw("Clothes") + ": " + Loc.Raw(Appearance.ClothesNames[(int)Appearance.Wears]),
        };
        if (thobe) lines.Add("5  " + Loc.Raw("Headwear") + ": " + Loc.Raw(Appearance.HatNames[(int)Appearance.Headwear]));
        lines.Add("6  " + Loc.Raw("Face") + ": " + (Appearance.Face + 1));
        lines.Add("7  " + Loc.Raw("Skin tone") + ": " + Loc.Raw(PersonLook.SkinToneNames[Appearance.Skin]));
        if (thobe) lines.Add("8  " + Loc.Raw("Beard") + ": " + Loc.Raw(Appearance.BeardNames[Appearance.BeardStyle]));
        if (thobe) lines.Add("9  " + Loc.Raw("Hair colour") + ": " + Loc.Raw(PersonLook.HairColorNames[Appearance.HairColor]));
        Panel.Show(Loc.Raw("Farmer look"), lines, Loc.Raw("[1-9] change   [C/Esc] close"));
    }

    /// <summary>Third-person player model (skinned mesh under the player) and the vehicle drivers get the player's look.</summary>
    public static void DressPlayer()
    {
        var p = CozyFx.Player;
        var tp = ThirdPersonView.Instance;
        if (tp != null && tp.Model != null) Appearance.ApplyTo(tp.Model);
        else if (p != null && People.BodyOf(p.gameObject) == null && p.GetComponentInChildren<SkinnedMeshRenderer>() != null && !People.Available) Appearance.ApplyTo(p.gameObject);
        foreach (var a in FindObjectsByType<Actor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (a.mode == ActorMode.Driver) Appearance.ApplyTo(a.gameObject);
    }

    /// <summary>Dress the character models spawned by AmbientLife (and the villagers) in thobes/shemaghs and abayas.</summary>
    public void DressEveryone()
    {
        DressPlayer();
        int i = 0;
        foreach (var a in FindObjectsByType<Actor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (a.mode == ActorMode.Driver || !a.name.Contains("Characters/") || a.name.StartsWith("Villager")) continue;
            DressNpc(a.gameObject, a.name.Contains("female"), i++);
        }
    }

    /// <summary>Regional clothes: thobe + shemagh / abaya in Najd, galabeya + emma / tarha on the Nile Delta (NpcWardrobe).</summary>
    public static void DressNpc(GameObject go, bool female, int seed) => NpcWardrobe.DressRegional(go, female, seed);
}
