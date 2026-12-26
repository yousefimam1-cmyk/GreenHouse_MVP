using System;
using System.Globalization;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Three save slots on top of the single SaveData file: saving copies persistentDataPath/mazraa_save.json to
/// mazraa_slotN.json; loading copies it back and reloads the scene so every system reads the slot's values.
/// Slot summaries ("Day 4 - 1,250 SAR - date") and the active slot live in PlayerPrefs ("mazraa.ui.*"),
/// so a New Game does not erase them. Autosave (each in-game day) writes the save file and the active slot.
/// </summary>
public static class SaveSlots
{
    public const int Count = 3;
    private const string InfoKey = "mazraa.ui.slot";
    private const string ActiveKey = "mazraa.ui.activeSlot";

    private static int pendingSlot;
    private static Action pendingSwap;
    private static bool pendingBootstrap;

    /// <summary>Set when a slot is being loaded through a scene reload (the main menu is skipped once).</summary>
    public static bool JustLoaded { get; set; }

    public static string SlotPath(int slot) => Path.Combine(Application.persistentDataPath, "mazraa_slot" + slot + ".json");
    public static bool HasSlot(int slot) { if (slot < 1 || slot > Count) return false; SaveData.WaitForWrite(); return File.Exists(SlotPath(slot)); }   // an autosave may still be writing it

    /// <summary>Slot the game autosaves into (0 = none: only the main save file is written).</summary>
    public static int ActiveSlot
    {
        get => Mathf.Clamp(PlayerPrefs.GetInt(ActiveKey, 0), 0, Count);
        set { PlayerPrefs.SetInt(ActiveKey, Mathf.Clamp(value, 0, Count)); PlayerPrefs.Save(); }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Hook()
    {
        pendingSlot = 0; pendingSwap = null; pendingOwn = null; pendingBootstrap = false; JustLoaded = false;
        SceneManager.sceneUnloaded -= OnSceneUnloaded;
        SceneManager.sceneUnloaded += OnSceneUnloaded;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    /// <summary>Write the current game into a slot (1-3).</summary>
    public static bool Save(int slot)
    {
        if (slot < 1 || slot > Count || SaveData.InSession || SingleInstance.IsSecondCopy) return false;   // visiting a friend: their farm never goes into your slots
        GameModes.FlushPlayTime();
        try
        {
            SaveData.Flush(true);
            if (!File.Exists(SaveData.Path)) return false;
            File.Copy(SaveData.Path, SlotPath(slot), true);
        }
        catch (Exception e) { Debug.LogWarning("[SaveSlots] Could not save slot " + slot + ": " + e.Message); return false; }
        WriteInfo(slot);
        ActiveSlot = slot;
        return true;
    }

    private static void WriteInfo(int slot)
    {
        int day = WorldClock.Instance != null ? WorldClock.Instance.Day : SaveData.GetInt("mazraa.day", 1);
        int money = EconomyManager.Instance != null ? EconomyManager.Instance.Money : 0;
        // day | money | saved | map | mode | play seconds | farm name (en) | farm name (ar)  (the first three are the old format)
        PlayerPrefs.SetString(InfoKey + slot, day + "|" + money + "|" + DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)
            + "|" + Regions.CurrentId + "|" + (int)GameModes.Current + "|" + Mathf.RoundToInt(GameModes.PlaySeconds).ToString(CultureInfo.InvariantCulture)
            + "|" + Clean(SaveData.GetString(GameModes.FarmKey, "")) + "|" + Clean(SaveData.GetString(GameModes.FarmArKey, "")));
    }

    /// <summary>Raw slot info for the main-menu farm cards. False when the slot is empty.</summary>
    public static bool Info(int slot, out int day, out int money, out string saved)
    {
        day = 0; money = 0; saved = "";
        if (!HasSlot(slot)) return false;
        string[] p = PlayerPrefs.GetString(InfoKey + slot, "").Split('|');
        if (p.Length >= 1) int.TryParse(p[0], out day);
        if (p.Length >= 2) int.TryParse(p[1], out money);
        if (p.Length >= 3) saved = p[2];
        return true;
    }

    private static string Clean(string s) => (s ?? "").Replace("|", " ");

    /// <summary>Everything the Career slot cards show about a saved farm.</summary>
    public struct Summary
    {
        public int day, money;
        public string saved, region, farmEn, farmAr;
        public float playSeconds;
        public GameModes.Mode mode;
        public RegionDef Map => Regions.Find(string.IsNullOrEmpty(region) ? Regions.DefaultId : region) ?? Regions.All[0];
        /// <summary>Farm name for display (shaped Arabic).</summary>
        public string FarmName => GameModes.FarmName(farmEn, farmAr);
        /// <summary>Farm name before shaping (to build a longer line that is shaped once).</summary>
        public string FarmNameRaw => Loc.Pick(!string.IsNullOrEmpty(farmEn) ? farmEn : Loc.Raw("My farm"), farmAr);
    }

    /// <summary>Full slot info (map, mode, farm name, play time as well). False when the slot is empty. Old saves default to Najd / Campaign.</summary>
    public static bool Info(int slot, out Summary info)
    {
        info = new Summary { saved = "", region = Regions.DefaultId, farmEn = "", farmAr = "" };
        if (!HasSlot(slot)) return false;
        string[] p = PlayerPrefs.GetString(InfoKey + slot, "").Split('|');
        if (p.Length >= 1) int.TryParse(p[0], out info.day);
        if (p.Length >= 2) int.TryParse(p[1], out info.money);
        if (p.Length >= 3) info.saved = p[2];
        if (p.Length >= 4 && p[3].Length > 0) info.region = p[3];
        int m;
        if (p.Length >= 5 && int.TryParse(p[4], out m)) info.mode = (GameModes.Mode)Mathf.Clamp(m, 0, 2);
        float play;
        if (p.Length >= 6 && float.TryParse(p[5], NumberStyles.Float, CultureInfo.InvariantCulture, out play)) info.playSeconds = play;
        if (p.Length >= 7) info.farmEn = p[6];
        if (p.Length >= 8) info.farmAr = p[7];
        return true;
    }

    /// <summary>Delete a saved farm (Career > slot > Delete). The running game is not touched.</summary>
    public static bool Delete(int slot)
    {
        if (!HasSlot(slot) || SingleInstance.IsSecondCopy) return false;
        try { File.Delete(SlotPath(slot)); }
        catch (Exception e) { Debug.LogWarning("[SaveSlots] Could not delete slot " + slot + ": " + e.Message); return false; }
        PlayerPrefs.DeleteKey(InfoKey + slot);
        if (ActiveSlot == slot) ActiveSlot = 0;
        PlayerPrefs.Save();
        return true;
    }

    /// <summary>Translated summary of a slot, or "Empty".</summary>
    public static string Describe(int slot)
    {
        if (!HasSlot(slot)) return UiText.Raw("Empty");
        string[] p = PlayerPrefs.GetString(InfoKey + slot, "").Split('|');
        if (p.Length < 3) return UiText.Raw("Saved game");
        int money; int.TryParse(p[1], out money);
        Summary info;
        if (p.Length >= 7 && Info(slot, out info))
            return info.FarmNameRaw + " - " + Regions.Name(info.Map) + " - " + Loc.Raw("Day") + " " + p[0] + " - " + money.ToString("N0") + " " + Loc.Raw("SAR") + " - " + p[2];
        return Loc.Raw("Day") + " " + p[0] + " - " + money.ToString("N0") + " " + Loc.Raw("SAR") + " - " + p[2];
    }

    /// <summary>Copy a slot over the save file and re-read it (no scene change). Used by Load() and tests.</summary>
    public static bool CopySlotToSave(int slot)
    {
        if (!HasSlot(slot) || SingleInstance.IsSecondCopy) return false;
        // A damaged slot file must not be copied over the current save (that used to lose both farms).
        if (!SaveData.IsReadable(SlotPath(slot))) { Debug.LogWarning("[SaveSlots] Slot " + slot + " is damaged; not loaded."); return false; }
        try { File.Copy(SlotPath(slot), SaveData.Path, true); }
        catch (Exception e) { Debug.LogWarning("[SaveSlots] Could not load slot " + slot + ": " + e.Message); return false; }
        SaveData.Reload();
        ActiveSlot = slot;
        return true;
    }

    /// <summary>Load a slot: reload the scene, swapping the save file once the old scene is gone (so it can't write over it).</summary>
    public static bool Load(int slot)
    {
        if (!HasSlot(slot) || !SaveData.IsReadable(SlotPath(slot))) return false;   // damaged slot: stay in the current game
        if (SaveData.InSession) return false;   // visiting a friend: leave their farm first
        if (NetSession.IsOnline && MultiplayerManager.Instance != null) MultiplayerManager.Instance.Leave(false);   // guests go home, this farm is saved
        pendingSlot = slot;
        Reload();
        return true;
    }

    /// <summary>Co-op: build the world again from other save values. swap changes SaveData once the old scene is gone, so
    /// nothing of the old world can write into it.</summary>
    public static void ReloadWorld(Action swap)
    {
        pendingSwap = swap;
        Reload();
    }

    /// <summary>
    /// Back from a friend's farm: load our own farm again through a fresh scene. Every system then starts from our save;
    /// before, only money, goods, fields and the market were put back and the rest (animals, seeds, quests) kept the friend's values.
    /// </summary>
    public static bool ReloadOwn()
    {
        if (!ReloadAfterCoop || pendingBootstrap || SaveData.InSession) return false;
        SaveData.Flush(true);
        try { pendingOwn = File.Exists(SaveData.Path) ? File.ReadAllText(SaveData.Path) : null; }
        catch (Exception e) { Debug.LogWarning("[SaveSlots] Could not read the save: " + e.Message); pendingOwn = null; }
        if (pendingOwn == null) return false;
        Reload();
        return true;
    }

    /// <summary>Headless tests share one world and switch this off.</summary>
    public static bool ReloadAfterCoop = true;

    private static string pendingOwn;   // our save as it was when leaving; the old scene may still write to the file until it is gone
    private static void RestoreOwn()
    {
        if (pendingOwn == null) return;
        string own = pendingOwn; pendingOwn = null;
        try { File.WriteAllText(SaveData.Path, own); } catch (Exception e) { Debug.LogWarning("[SaveSlots] Could not put the save back: " + e.Message); }
        SaveData.Reload();
    }

    private static void Reload()
    {
        pendingBootstrap = true;
        JustLoaded = true;
        Time.timeScale = 1f;
        if (Vehicle.Current != null) Vehicle.Current.Exit();   // fuel and wear are saved; the old scene's player is not left hidden
        // Feature registries are refilled by the systems of the new scene.
        HudLines.Clear();
        ShopCatalog.Entries.Clear();
        LoadingScreen.Show();
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    private static void OnSceneUnloaded(Scene s)
    {
        RunSwap();
        RestoreOwn();
        if (pendingSlot == 0) return;
        int slot = pendingSlot; pendingSlot = 0;
        CopySlotToSave(slot);
    }

    private static void RunSwap() { var a = pendingSwap; pendingSwap = null; if (a != null) a(); }

    // GameManager bootstraps only on the first scene load; recreate it after a slot reload.
    private static void OnSceneLoaded(Scene s, LoadSceneMode mode)
    {
        if (!pendingBootstrap) return;
        pendingBootstrap = false;
        RunSwap();
        RestoreOwn();
        if (pendingSlot != 0) { int slot = pendingSlot; pendingSlot = 0; CopySlotToSave(slot); }
        if (GameManager.Instance == null && UnityEngine.Object.FindAnyObjectByType<GreenhouseManager>() != null)
            new GameObject("GameManager (auto)").AddComponent<GameManager>();
    }

    /// <summary>Daily autosave: the save file, plus the active slot if the player uses one.</summary>
    public static void Autosave()
    {
        // on a worker thread: this ran twice on the main thread (save file, then slot) and froze a frame every morning
        int slot = ActiveSlot;
        if (slot > 0) GameModes.FlushPlayTime();
        SaveData.FlushInBackground(slot > 0 ? SlotPath(slot) : null);
        if (slot > 0) WriteInfo(slot);
    }
}
