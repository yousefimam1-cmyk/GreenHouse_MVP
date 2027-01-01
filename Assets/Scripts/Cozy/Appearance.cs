using System;
using UnityEngine;

public enum OutfitStyle { Thobe, Abaya }

/// <summary>
/// The farmer's look (thobe + shemagh/ghutra, or abaya + headscarf, with colours). Saved under mazraa.cozy.look.*
/// and kept on a new game (it is a player setting). Other features can read it and call ApplyTo on any character model;
/// Changed fires when the player edits it in the look panel (C).
/// </summary>
public static class Appearance
{
    public static readonly Color[] ThobeColors =
    {
        new Color(0.97f, 0.96f, 0.93f), new Color(0.93f, 0.88f, 0.76f), new Color(0.62f, 0.63f, 0.64f),
        new Color(0.48f, 0.37f, 0.27f), new Color(0.16f, 0.2f, 0.32f),
    };
    public static readonly string[] ThobeColorNames = { "White", "Cream", "Grey", "Brown", "Navy" };
    public static readonly Color[] AbayaColors =
    {
        new Color(0.06f, 0.06f, 0.07f), new Color(0.1f, 0.12f, 0.26f), new Color(0.35f, 0.25f, 0.18f),
        new Color(0.42f, 0.08f, 0.15f), new Color(0.08f, 0.22f, 0.16f),
    };
    public static readonly string[] AbayaColorNames = { "Black", "Navy", "Brown", "Burgundy", "Dark green" };
    // Head cloth: thobe -> red shemagh / white ghutra; abaya -> headscarf colours
    public static readonly Color[] ShemaghColors = { new Color(0.78f, 0.1f, 0.12f), new Color(0.97f, 0.97f, 0.95f) };
    public static readonly string[] ShemaghNames = { "Red shemagh", "White ghutra" };
    public static readonly Color[] ScarfColors = { new Color(0.06f, 0.06f, 0.07f), new Color(0.45f, 0.45f, 0.48f), new Color(0.9f, 0.85f, 0.74f) };
    public static readonly string[] ScarfNames = { "Black", "Grey", "Cream" };

    public static OutfitStyle Style { get; private set; }
    public static int MainIndex { get; private set; }
    public static int HeadIndex { get; private set; }
    public static event Action Changed;

    // ---- the new people: face, skin tone, hair, beard and what is worn over the classic choice (all optional keys: old saves keep their look)
    public enum Clothes { Classic, Delta, Work }
    public enum Hat { Classic, Taqiyah, Bare }
    public static readonly string[] MenFaces = { "man_young", "man_broad", "man_lean", "man_old" }, WomenFaces = { "woman_young", "woman_mid", "woman_strong", "woman_old" };
    public static readonly string[] ClothesNames = { "Najdi", "Delta", "Work clothes" }, HatNames = { "Head cloth", "Taqiyah", "No head cloth" }, BeardNames = { "None", "Moustache", "Short beard", "Full beard" };
    public static int Face { get; private set; }
    public static int Skin { get; private set; } = 1;
    public static int HairColor { get; private set; }
    public static int BeardStyle { get; private set; } = 2;
    public static Clothes Wears { get; private set; }
    public static Hat Headwear { get; private set; }
    public static bool Woman { get { EnsureLoaded(); return Style == OutfitStyle.Abaya; } }

    /// <summary>Man or woman, keeping the other choices that fit.</summary>
    public static void SetWoman(bool woman) { EnsureLoaded(); if (woman != (Style == OutfitStyle.Abaya)) Set(woman ? OutfitStyle.Abaya : OutfitStyle.Thobe, 0, 0); }
    private static int Turn(int v, int d, int n) => ((v + d) % n + n) % n;
    public static void NextFace(int d = 1) { EnsureLoaded(); Face = Turn(Face, d, MenFaces.Length); Changes(); }
    public static void NextSkin(int d = 1) { EnsureLoaded(); Skin = Turn(Skin, d, PersonLook.SkinTones.Length); Changes(); }
    public static void NextHair(int d = 1) { EnsureLoaded(); HairColor = Turn(HairColor, d, PersonLook.HairColors.Length); Changes(); }
    public static void NextBeard(int d = 1) { EnsureLoaded(); BeardStyle = Turn(BeardStyle, d, BeardNames.Length); Changes(); }
    public static void NextClothes(int d = 1) { EnsureLoaded(); Wears = (Clothes)Turn((int)Wears, d, Woman ? 2 : 3); Changes(); }
    public static void NextHat(int d = 1) { EnsureLoaded(); Headwear = (Hat)Turn((int)Headwear, d, 3); Changes(); }
    private static void Changes() { Save(); if (Changed != null) Changed(); }

    /// <summary>The player as one of the new people.</summary>
    public static PersonLook ToPerson()
    {
        EnsureLoaded(); bool w = Woman;
        var l = PersonLook.Base((w ? WomenFaces : MenFaces)[Face]);
        l.skin = PersonLook.SkinTones[Skin]; l.hair = PersonLook.HairColors[HairColor];
        if (w) { l.Wear(Wears == Clothes.Delta ? Outfit.Tarha : Outfit.Abaya, MainColor, HeadColor); return l; }
        l.Beard(BeardStyle);
        if (Wears == Clothes.Work) { l.WearWork(MainIndex); l.head = Color.white; }
        else l.Wear(Wears == Clothes.Delta ? Outfit.Galabeya : Outfit.Thobe, MainColor, Wears == Clothes.Delta ? NpcWardrobe.EmmaColors[0] : HeadColor);
        if (Headwear != Hat.Classic)
        {
            l.parts.RemoveAll(p => p == "shemagh" || p == "ghutra" || p == "agal" || p == "emma" || p == "emmacap" || p == "wrap");
            l.head = Color.white; l.parts.Add(Headwear == Hat.Taqiyah ? "taqiyah" : "short04");
        }
        return l;
    }

    private static bool loaded;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { loaded = false; Changed = null; Style = OutfitStyle.Thobe; MainIndex = 0; HeadIndex = 0; Face = 0; Skin = 1; HairColor = 0; BeardStyle = 2; Wears = Clothes.Classic; Headwear = Hat.Classic; }

    public static void Load()
    {
        loaded = true;
        Style = (OutfitStyle)Mathf.Clamp(SaveData.GetInt("mazraa.cozy.look.style", 0), 0, 1);
        MainIndex = SaveData.GetInt("mazraa.cozy.look.main", 0);
        HeadIndex = SaveData.GetInt("mazraa.cozy.look.head", 0);
        Face = Mathf.Clamp(SaveData.GetInt("mazraa.cozy.look.face", 0), 0, MenFaces.Length - 1);
        Skin = Mathf.Clamp(SaveData.GetInt("mazraa.cozy.look.skin", 1), 0, PersonLook.SkinTones.Length - 1);
        HairColor = Mathf.Clamp(SaveData.GetInt("mazraa.cozy.look.hair", 0), 0, PersonLook.HairColors.Length - 1);
        BeardStyle = Mathf.Clamp(SaveData.GetInt("mazraa.cozy.look.beard", 2), 0, BeardNames.Length - 1);
        Wears = (Clothes)Mathf.Clamp(SaveData.GetInt("mazraa.cozy.look.wears", 0), 0, 2);
        Headwear = (Hat)Mathf.Clamp(SaveData.GetInt("mazraa.cozy.look.hat", 0), 0, 2);
        Clamp();
    }

    private static void EnsureLoaded() { if (!loaded) Load(); }

    public static Color MainColor { get { EnsureLoaded(); return Style == OutfitStyle.Thobe ? ThobeColors[MainIndex] : AbayaColors[MainIndex]; } }
    public static Color HeadColor { get { EnsureLoaded(); return Style == OutfitStyle.Thobe ? ShemaghColors[HeadIndex] : ScarfColors[HeadIndex]; } }
    public static string MainName { get { EnsureLoaded(); return Style == OutfitStyle.Thobe ? ThobeColorNames[MainIndex] : AbayaColorNames[MainIndex]; } }
    public static string HeadName { get { EnsureLoaded(); return Style == OutfitStyle.Thobe ? ShemaghNames[HeadIndex] : ScarfNames[HeadIndex]; } }
    public static OutfitStyle CurrentStyle { get { EnsureLoaded(); return Style; } }

    public static void Set(OutfitStyle style, int main, int head)
    {
        loaded = true;
        Style = style; MainIndex = main; HeadIndex = head;
        Clamp();
        Save();
        if (Changed != null) Changed();
    }

    public static void ToggleStyle() { EnsureLoaded(); Set(Style == OutfitStyle.Thobe ? OutfitStyle.Abaya : OutfitStyle.Thobe, 0, 0); }
    public static void NextMain() { EnsureLoaded(); Set(Style, MainIndex + 1, HeadIndex); }
    public static void NextHead() { EnsureLoaded(); Set(Style, MainIndex, HeadIndex + 1); }

    private static void Clamp()
    {
        int mains = Style == OutfitStyle.Thobe ? ThobeColors.Length : AbayaColors.Length;
        int heads = Style == OutfitStyle.Thobe ? ShemaghColors.Length : ScarfColors.Length;
        MainIndex = ((MainIndex % mains) + mains) % mains;
        HeadIndex = ((HeadIndex % heads) + heads) % heads;
        if (Style == OutfitStyle.Abaya && Wears == Clothes.Work) Wears = Clothes.Classic;
    }

    /// <summary>Write to the save (also called after a new game wipes the save, so the look is kept).</summary>
    public static void Save()
    {
        SaveData.SetInt("mazraa.cozy.look.style", (int)Style);
        SaveData.SetInt("mazraa.cozy.look.main", MainIndex);
        SaveData.SetInt("mazraa.cozy.look.head", HeadIndex);
        SaveData.SetInt("mazraa.cozy.look.face", Face);
        SaveData.SetInt("mazraa.cozy.look.skin", Skin);
        SaveData.SetInt("mazraa.cozy.look.hair", HairColor);
        SaveData.SetInt("mazraa.cozy.look.beard", BeardStyle);
        SaveData.SetInt("mazraa.cozy.look.wears", (int)Wears);
        SaveData.SetInt("mazraa.cozy.look.hat", (int)Headwear);
        SaveData.Save();
    }

    /// <summary>Apply the player's look to a character model (tint + head cloth).</summary>
    public static void ApplyTo(GameObject character) 
    {
        EnsureLoaded();
        var person = People.BodyOf(character);
        if (person != null) { person.Wear(ToPerson()); return; }
        ApplyOutfit(character, CurrentStyle, MainColor, HeadColor);
    }

    public const string HeadwearName = "CozyHeadwear";

    /// <summary>Dress any character model: tints its materials towards the robe colour, adds a draped thobe / abaya and a
    /// shemagh/ghutra with agal or a headscarf (graphics makeover: real cloth meshes and fabric, see NpcWardrobe).</summary>
    public static void ApplyOutfit(GameObject character, OutfitStyle style, Color robe, Color head)
    {
        if (character == null) return;
        NpcWardrobe.Dress(character, style == OutfitStyle.Abaya ? Outfit.Abaya : Outfit.Thobe, robe, head);
    }
}
