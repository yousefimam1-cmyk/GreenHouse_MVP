using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

public enum Language { English, Arabic }

/// <summary>Which Arabic the player hears: the one of the map (Najd: Saudi, Nile Delta: Egyptian) or always the same.</summary>
public enum ArabicDialect { FollowMap, Egyptian, Saudi }

/// <summary>
/// English/Arabic localization. English strings are the keys, so scene texts translate automatically.
/// Arabic text is shaped (letters joined, right-to-left) and rendered with the Tajawal font.
/// </summary>
public static class Loc
{
    private const string PrefKey = "mazraa.language", DialectKey = "mazraa.dialect";
    private const string ArabicFontPath = "Fonts/Tajawal-Bold";

    public static event Action OnLanguageChanged;
    public static Language Current { get; private set; } = Language.English;
    public static bool IsArabic => Current == Language.Arabic;

    private static readonly Dictionary<string, string> arabic = new Dictionary<string, string>
    {
        // Scene UI
        { "Climate Control", "التحكم في المناخ" },
        { "Crop Stats", "بيانات المحصول" },
        { "Energy", "الطاقة" },
        { "Health", "الصحة" },
        { "Nutrient", "التسميد" },
        { "Nutrients", "التسميد" },
        { "Water", "المياه" },
        { "Climate", "المناخ" },
        { "Optimize", "تحسين" },
        { "Satisfied", "مستوفى" },
        { "Not Satisfied", "غير مستوفى" },
        { "Statistics", "الإحصائيات" },
        { "Value", "القيمة" },
        { "Yield Projection", "الإنتاج المتوقع" },
        { "Start well to optimize the modules!", "شغّل البئر لتحسين الوحدات!" },
        { "Start the well first to optimize modules!", "شغّل البئر أولاً لتحسين الوحدات!" },

        // Prompts
        { "[E] Greenhouse screen", "[E] شاشة البيت المحمي" },
        { "[E] Inspect", "[E] فحص" },
        { "[E] Start Well", "[E] تشغيل البئر" },
        { "[E] Use", "[E] استخدام" },
        { "[E] Harvest", "[E] حصاد" },

        // HUD / gameplay
        { "Mazraa Greenhouse", "البيت المحمي" },
        { "Greenhouse", "البيت المحمي" },
        { "Training", "التدريب" },
        { "[T] Start   [N] Next scenario", "[T] ابدأ   [N] السيناريو التالي" },
        { "[T] Stop training", "[T] إيقاف التدريب" },
        { "Training stopped", "تم إيقاف التدريب" },
        { "Time's up - training failed", "انتهى الوقت - لم ينجح التدريب" },
        { "Harvested {0}/{1} kg", "الحصاد {0}/{1} كجم" },
        { "Healthy beds {0}/{1}", "الأحواض السليمة {0}/{1}" },
        { "Time left {0}s", "الوقت المتبقي {0} ث" },
        { "Best: {0}s", "الأفضل: {0} ث" },
        { "Training complete: {0}", "اكتمل التدريب: {0}" },
        { "Optimizations: {0}", "عدد التحسينات: {0}" },
        { "Gold", "ذهبي" },
        { "Silver", "فضي" },
        { "Bronze", "برونزي" },
        { "Partners", "الشركاء" },
        { "Mazraa", "المزرعة" },
        { "[Enter] Start   [L] Arabic / English", "[Enter] ابدأ   [L] عربي / إنجليزي" },
        { "A new animal was born", "انولد حيوان جديد" },
        { "Water trough filled", "تعبّى حوض الماء" },
        { "Pen cleaned", "تنظّفت الحظيرة" },
        { "Healthy", "صحته زينة" },
        { "Weak", "ضعيف" },
        { "Sick", "مريض" },
        { "Animals", "الحيوانات" },
        { "Clean", "النظافة" },
        { "No feed", "ما فيه علف" },
        { "[E] Fill water trough", "[E] عبّي حوض الماء" },
        { "[E] Clean the pen", "[E] نظّف الحظيرة" },
        { "[E] Drive tractor", "[E] سُق الجرار" },
        { "Implement", "المعدّة" },
        { "No implement", "بدون معدّة" },
        { "Plow", "محراث" },
        { "Seeder", "بذّارة" },
        { "Harvester", "حصّادة" },
        { "[Q] Change implement   [E] Exit   [R] Reset", "[Q] غيّر المعدّة   [E] انزل   [R] تعديل" },
        { "Fuel {0}%", "الوقود {0}%" },
        { "Out of fuel - press R to tow (150 SAR)", "خلص الوقود - اضغط R للسحب (150 ريال)" },
        { "Refuelled {0} L for {1} SAR", "تم التموين {0} لتر بـ {1} ريال" },
        { "Towed to the loading bay for {0} SAR", "انسحبت لمنطقة التحميل بـ {0} ريال" },
        { "Contract complete", "العقد اكتمل" },
        { "Contract expired", "العقد انتهى" },
        { "New contract", "عقد جديد" },
        { "Market prices today", "أسعار السوق اليوم" },
        { "Contracts", "العقود" },
        { "due day", "آخر يوم" },
        { "[M] close", "[M] إغلاق" },
        { "[G] Graphics   [P] Pause   [M] Prices", "[G] الجرافيكس   [P] إيقاف   [M] الأسعار" },
        { "Day", "اليوم" },
        { "Spring", "الربيع" },
        { "Summer", "الصيف" },
        { "Autumn", "الخريف" },
        { "Winter", "الشتاء" },
        { "Sunny", "مشمس" },
        { "Cloudy", "غائم" },
        { "Rain", "مطر" },
        { "Heatwave", "موجة حر" },
        { "[E] Plow field", "[E] احرث الأرض" },
        { "[E] Plant", "[E] ازرع" },
        { "[E] Water", "[E] اسقِ" },
        { "No seeds - buy them at a Farm Shop", "ما فيه بذور - اشترها من محل المزرعة" },
        { "In season", "في موسمه" },
        { "Out of season - slow", "مو موسمه - بطيء" },
        { "Field plowed", "تم حرث الأرض" },
        { "Planted", "تمت زراعة" },
        { "Start the well first to get water", "شغّل البئر أول عشان الماء" },
        { "Field watered", "تم ري الحقل" },
        { "Harvested", "تم حصاد" },
        { "kg", "كجم" },
        { "Seeds", "بذور" },
        { "[0-9] or click to buy   [Esc] close", "[0-9] أو اضغط للشراء   [Esc] إغلاق" },
        { "All missions complete - free play", "كل المهمات اكتملت - لعب حر" },
        { "Bigger truck bed", "صندوق وانيت أكبر" },
        { "Bought", "تم الشراء" },
        { "Bump!", "صدمة!" },
        { "Cargo {0}/{1} kg", "الحمولة {0}/{1} كجم" },
        { "Collected", "تم الجمع" },
        { "SAR", "ريال" },
        { "Farm Shop", "محل المزرعة" },
        { "Farm storage is empty - harvest first", "مخزن المزرعة فاضي - احصد أول" },
        { "Faster growth", "نمو أسرع" },
        { "Fully upgraded", "تمت الترقية بالكامل" },
        { "Graphics: High", "الجرافيكس: عالي" },
        { "Graphics: Low", "الجرافيكس: منخفض" },
        { "Loaded {0} kg onto the truck", "تم تحميل {0} كجم على الوانيت" },
        { "Loading bay", "منطقة التحميل" },
        { "Market", "السوق" },
        { "Mission", "مهمة" },
        { "Mission complete", "المهمة اكتملت" },
        { "Money: {0} SAR", "الرصيد: {0} ريال" },
        { "Money: {0} SAR   Feed: {1}", "الرصيد: {0} ريال   العلف: {1}" },
        { "New game started", "بدأت لعبة جديدة" },
        { "No feed - buy feed at the shop", "ما فيه علف - اشترِ علف من المحل" },
        { "Not enough money", "الفلوس ما تكفي" },
        { "Nothing to collect yet", "ما فيه شي تجمعه للحين" },
        { "Paused", "إيقاف مؤقت" },
        { "Reward", "المكافأة" },
        { "Sold the load for {0} SAR", "انباعت الحمولة بـ {0} ريال" },
        { "Storage: {0} kg   Feed: {1}", "المخزن: {0} كجم   العلف: {1}" },
        { "The pen is full for this animal", "الحظيرة مليانة من هالحيوان" },
        { "Truck is full - drive to the market", "الوانيت مليان - رح السوق" },
        { "[Backspace] New game (clears saved progress)", "[Backspace] لعبة جديدة (يمسح التقدم المحفوظ)" },
        { "[E] Collect animal products", "[E] اجمع منتجات الحيوانات" },
        { "[E] Drive truck", "[E] سُق الوانيت" },
        { "[E] Exit   [Space] Brake   [R] Reset truck", "[E] انزل   [Space] فرامل   [R] عدّل الوانيت" },
        { "[E] Open shop", "[E] افتح المحل" },
        { "[P] Resume", "[P] استكمال" },
        { "{0} km/h", "{0} كم/س" },
        { "Animal products", "منتجات الحيوانات" },
        { "Harvested: {0} kg", "المحصول: {0} كجم" },
        { "{0}: {1}/{2} beds healthy", "{0}: {1}/{2} أحواض سليمة" },
        { "[H] Help   [L] Arabic   [T] Training", "[H] مساعدة   [L] English   [T] تدريب" },
        { "Harvested {0} kg of {1}", "تم حصاد {0} كجم من {1}" },
        { "All crop beds are healthy!", "كل الأحواض سليمة!" },
        { "Growing {0}%", "النمو {0}%" },
        { "Ready to harvest", "جاهز للحصاد" },
        { "Dead - optimize modules", "ميت - حسّن الوحدات" },
        { "Ideal growing conditions", "الظروف المثالية للنمو" },
        { "Day temp", "حرارة النهار" },
        { "Night temp", "حرارة الليل" },
        { "Humidity", "الرطوبة" },
        { "EC", "EC" },
        { "pH", "pH" },
        { "Water / plant", "مياه / نبات" },
        { "Crop cycle", "دورة المحصول" },
        { "Reference ranges - confirm with your agronomist.", "قيم مرجعية - راجعها مع المهندس الزراعي" },
        { "HELP", "مساعدة" },
    };

    // Long English texts that are keyed by an id instead of their own text
    private static readonly Dictionary<string, string> englishLong = new Dictionary<string, string>
    {
        { "STORY_BODY",
            "Your grandfather left you his small farm in Al-Qassim: two greenhouses, an old well and empty land.\n\n" +
            "Get the water running, bring the greenhouses back to life, plow and plant the fields, raise animals " +
            "and drive your harvest to the market. Follow the orange marker for your next task.\n\n" +
            "Make Mazraa the finest farm in Al-Qassim." },
        { "HELP_BODY",
            "WASD - move    Mouse - look    E - interact\n" +
            "Start the well and water the beds, then care for the greenhouse on its screen:\n" +
            "air, light, bees and sick plants. More stars, a better harvest.\n" +
            "Watered beds grow - press E on a grown bed to harvest.\n" +
            "Esc - close panels    H - help    L - Arabic/English\n" +
            "T - start/stop a timed training scenario    N - next scenario\n" +
            "Truck: E get in/out, WASD drive, Space brake, R reset. Green pad loads, gold pad sells.\n" +
            "Shops sell feed, animals and upgrades. Collect eggs, milk and wool at the pen crate.\n" +
            "G - graphics quality    P - pause / new game\n" +
            "Fields: E to plow, plant (buy seeds), water (well must run), harvest. Seasons and weather change growth.\n" +
            "M - market prices and buyer contracts (contracts pay a bonus when you sell at the market)\n" +
            "Tractor: reverse up to an implement in the yard, Q attaches / detaches it, V lowers / raises it - drive it over a field. Tab switches vehicles. Park on the green pad to refuel.\n" +
            "Animals need feed, a full water trough and a clean pen (barn door). Happy pairs have young." },
    };

    private static TMP_FontAsset arabicFont;
    private static bool fontLoadFailed;
    private static readonly Dictionary<TMP_Text, TMP_FontAsset> originalFonts = new Dictionary<TMP_Text, TMP_FontAsset>();
    private static readonly Dictionary<TMP_Text, string> sceneOriginals = new Dictionary<TMP_Text, string>();
    private static readonly HashSet<TMP_Text> excluded = new HashSet<TMP_Text>();

    /// <summary>Texts whose owner sets them in code (alerts, values) are skipped by LocalizeScene.</summary>
    public static void ExcludeFromScene(TMP_Text text) { if (text != null) { excluded.Add(text); PruneIfLarge(); } }

    // Floating texts (harvest numbers, labels) come and go all session; drop destroyed ones so these tables don't grow forever.
    private static int pruneAt = 512;
    private static readonly List<TMP_Text> deadTexts = new List<TMP_Text>();
    private static void PruneIfLarge()
    {
        if (excluded.Count + originalFonts.Count + sceneOriginals.Count < pruneAt) return;
        Prune();
        pruneAt = Mathf.Max(512, (excluded.Count + originalFonts.Count + sceneOriginals.Count) * 2);
    }

    /// <summary>Forget texts that have been destroyed. Returns how many entries were removed.</summary>
    public static int Prune()
    {
        int removed = excluded.RemoveWhere(t => t == null);
        deadTexts.Clear();
        foreach (var t in originalFonts.Keys) if (t == null) deadTexts.Add(t);
        foreach (var t in sceneOriginals.Keys) if (t == null) deadTexts.Add(t);   // (a key in both lists twice: Remove is a no-op the second time)
        foreach (var t in deadTexts) { if (originalFonts.Remove(t)) removed++; if (sceneOriginals.Remove(t)) removed++; }
        deadTexts.Clear();
        return removed;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        OnLanguageChanged = null;
        originalFonts.Clear();
        sceneOriginals.Clear();
        excluded.Clear();
        Current = Language.English;
        DialectChoice = ArabicDialect.FollowMap;
        // numbers and dates look the same on every computer: 1,250 and 2026-12-25, also where Windows is set to Arabic
        System.Globalization.CultureInfo.DefaultThreadCurrentCulture = System.Threading.Thread.CurrentThread.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
    }

    /// <summary>Restore the language the player chose last time. First start: Arabic, in the dialect of the map.</summary>
    public static void LoadSaved()
    {
        DialectChoice = (ArabicDialect)Mathf.Clamp(SaveData.GetInt(DialectKey, 0), 0, 2);
        SetLanguage((Language)Mathf.Clamp(SaveData.GetInt(PrefKey, (int)Language.Arabic), 0, 1));
    }

    // ---- dialects

    public static ArabicDialect DialectChoice { get; private set; }

    /// <summary>Egyptian wording now? (false: Saudi)</summary>
    public static bool Egyptian => DialectChoice == ArabicDialect.Egyptian || (DialectChoice == ArabicDialect.FollowMap && Regions.IsEgypt);

    /// <summary>0 English, 1 Saudi, 2 Egyptian. Compare this, not IsArabic, to know whether a kept text is still right.</summary>
    public static int Voice => !IsArabic ? 0 : Egyptian ? 2 : 1;

    public static void SetDialect(ArabicDialect d)
    {
        DialectChoice = d;
        SaveData.SetInt(DialectKey, (int)d);
        SetLanguage(Language.Arabic);
    }

    /// <summary>Settings row: Arabic by map, Egyptian, Saudi, English.</summary>
    public static void Cycle(int dir)
    {
        int at = (((IsArabic ? (int)DialectChoice : 3) + (dir < 0 ? -1 : 1)) % 4 + 4) % 4;
        if (at == 3) SetLanguage(Language.English); else SetDialect((ArabicDialect)at);
    }

    /// <summary>The chosen language for the settings row (shaped).</summary>
    public static string ChoiceName => !IsArabic ? "English" : Display(Raw(DialectChoice == ArabicDialect.Egyptian ? "Arabic: Egyptian" : DialectChoice == ArabicDialect.Saudi ? "Arabic: Saudi" : "Arabic: like the map"));

    // Stored Arabic text -> its Saudi / Egyptian wording (Resources/Data/Dialect/*.txt; only texts that differ are kept)
    private static Dictionary<string, string> saudiOf, egyptianOf;

    private static void LoadDialects()
    {
        saudiOf = new Dictionary<string, string>(2048); egyptianOf = new Dictionary<string, string>(4096);
        foreach (var file in DataPacks.Load("Dialect"))
            foreach (var row in file.text.Split('\n'))
            {
                if (row.Length == 0 || row[0] == '#') continue;
                string[] c = row.TrimEnd('\r').Split('\t');
                if (c.Length != 3) continue;
                string key = Unescape(c[0]);
                if (c[1] != "=") saudiOf[key] = Unescape(c[1]);
                if (c[2] != "=") egyptianOf[key] = Unescape(c[2]);
            }
    }

    private static string Unescape(string s) => s.IndexOf('\\') < 0 ? s : s.Replace("\\n", "\n");

    /// <summary>A stored Arabic text in the dialect of the player.</summary>
    public static string Of(string arabicText)
    {
        if (string.IsNullOrEmpty(arabicText)) return arabicText;
        if (saudiOf == null) LoadDialects();
        return (Egyptian ? egyptianOf : saudiOf).TryGetValue(arabicText, out var t) ? t : arabicText;
    }

    /// <summary>The right one of a pair from the data files (nameEn / nameAr), in the dialect of the player.
    /// egyptianText: a wording the file brings itself. Every place that reads an "...Ar" field goes through here.</summary>
    public static string Pick(string en, string ar, string egyptianText = null)
    {
        if (!IsArabic) return en;
        if (Egyptian && !string.IsNullOrEmpty(egyptianText)) return egyptianText;
        return string.IsNullOrEmpty(ar) ? en : Of(ar);
    }

    public static void SetLanguage(Language lang)
    {
        Current = lang;
        SaveData.SetInt(PrefKey, (int)lang);
        SaveData.Save();
        LocalizeScene();
        OnLanguageChanged?.Invoke();
    }

    public static void Toggle() => SetLanguage(IsArabic ? Language.English : Language.Arabic);

    /// <summary>Translate an English key (unshaped). Unknown keys are returned as-is.</summary>
    private static bool packsLoaded;
    private static readonly Dictionary<string, string> egyptian = new Dictionary<string, string>();
    /// <summary>Load feature translations from Resources/Data/Loc/*.json once (never overrides built-in keys).</summary>
    private static void LoadPacks()
    {
        packsLoaded = true;
        foreach (var p in DataPacks.LoadAs<LocPack>("Loc"))
            if (p.entries != null)
                foreach (var e in p.entries)
                {
                    if (!string.IsNullOrEmpty(e.en) && !string.IsNullOrEmpty(e.eg)) egyptian[e.en] = e.eg;
                    if (!string.IsNullOrEmpty(e.en) && !string.IsNullOrEmpty(e.ar) && !arabic.ContainsKey(e.en)) arabic[e.en] = e.ar;
                }
    }

    public static string Raw(string english)
    {
        if (english == null) return "";
        if (english == "SAR") return Regions.CurrencyRaw(IsArabic);   // the region's currency (Egypt: EGP / جنيه)
        if (!packsLoaded) LoadPacks();
        string text;
        if (!IsArabic) text = englishLong.TryGetValue(english, out var e) ? e : english;
        else if (Egyptian && egyptian.TryGetValue(english, out var g)) text = g;
        else text = arabic.TryGetValue(english, out var a) ? Of(a) : Miss(english);
        return MapCurrency(text);
    }

    /// <summary>English keys that were asked for in Arabic and are in no table (tests and the robot read this; at most 200).</summary>
    public static readonly HashSet<string> Missing = new HashSet<string>();
    private static string Miss(string english)
    {
        if (Missing.Count < 200 && !ArabicShaper.HasArabic(english) && System.Text.RegularExpressions.Regex.IsMatch(english, "[A-Za-z]{3}")) Missing.Add(english);
        return english;
    }

    /// <summary>
    /// The currency is a property of the map (regions.json: currency / currencyAr), not of the game: sentences written
    /// with "SAR" / "ريال" show the current map's currency (EGP / جنيه on the Nile Delta map).
    /// </summary>
    private static string MapCurrency(string text)
    {
        string cur = Regions.CurrencyRaw(false);
        if (cur == "SAR" || text.Length < 3) return text;
        if (text.IndexOf("SAR", StringComparison.Ordinal) >= 0) text = text.Replace("SAR", cur);
        if (IsArabic && text.IndexOf("ريال", StringComparison.Ordinal) >= 0) text = text.Replace("ريال", Regions.CurrencyRaw(true));
        return text;
    }

    /// <summary>The Arabic of an English key, shaped, whatever the language: for signs that show both.</summary>
    public static string Arabic(string english)
    {
        if (!packsLoaded) LoadPacks();
        string g; if (Egyptian && egyptian.TryGetValue(english, out g)) return ArabicShaper.Shape(g);
        return arabic.TryGetValue(english, out g) ? ArabicShaper.Shape(Of(g)) : english;
    }

    /// <summary>Translate (and shape for display).</summary>
    public static string T(string english) => Display(Raw(english));

    public static string T(string english, params object[] args) => Display(string.Format(Raw(english), args));

    /// <summary>Shape already-translated text for display when Arabic is active.</summary>
    public static string Display(string text) => IsArabic ? ArabicShaper.Shape(ArabicCount.Fix(text)) : text;

    public static bool HasTranslation(string english) => english != null && arabic.ContainsKey(english.Trim());

    public static TMP_FontAsset ArabicFont
    {
        get
        {
            if (arabicFont == null && !fontLoadFailed)
            {
                Font f = Resources.Load<Font>(ArabicFontPath);
                if (f != null) arabicFont = TMP_FontAsset.CreateFontAsset(f);
                if (arabicFont == null)
                {
                    fontLoadFailed = true;
                    Debug.LogWarning("[Loc] Arabic font could not be loaded from Resources/" + ArabicFontPath);
                }
                else arabicFont.name = "Tajawal-Bold (runtime)";
            }
            return arabicFont;
        }
    }

    /// <summary>Switch a text component to the Arabic font when needed (and back).</summary>
    public static void ApplyFont(TMP_Text text)
    {
        if (text == null) return;
        if (!originalFonts.ContainsKey(text)) { originalFonts[text] = text.font; PruneIfLarge(); }
        TMP_FontAsset target = ArabicFont != null ? ArabicFont : originalFonts[text];   // Tajawal has Latin and Arabic: one typeface in both languages
        if (target != null && text.font != target) text.font = target;
        NoKerning(text);
        // every Arabic UI text gets the wrap guard here, so a new screen cannot forget it (wrapped Arabic used to read bottom-up)
        if (IsArabic) ArabicAutoWrap.Ensure(text);
    }

    /// <summary>
    /// Kerning off: our Arabic is handed to TextMeshPro in screen order, so the font's right-to-left pairs were applied the
    /// wrong way round and pushed every kerned reh / zain onto its neighbour (the letter seemed to be missing).
    /// </summary>
    public static void NoKerning(TMP_Text text)
    {
        var on = text != null ? text.fontFeatures : null;
        if (on != null && on.Count > 0) text.fontFeatures = on.GetRange(0, 0);   // a new empty list: the default one is shared
    }

    /// <summary>Set a text component from an English key, translated + correct font.</summary>
    public static void Set(TMP_Text text, string english, params object[] args)
    {
        if (text == null) return;
        ApplyFont(text);
        text.text = args != null && args.Length > 0 ? T(english, args) : T(english);
    }

    public static void SetDisplay(TMP_Text text, string alreadyTranslated)
    {
        if (text == null) return;
        ApplyFont(text);
        text.text = Display(alreadyTranslated);
    }

    /// <summary>Translate every static text in the loaded scenes whose English text has a translation.</summary>
    public static void LocalizeScene()
    {
        foreach (var t in UnityEngine.Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (excluded.Contains(t)) continue;
            if (!sceneOriginals.ContainsKey(t))
            {
                if (!HasTranslation(t.text)) { ApplyFont(t); continue; }   // numbers and texts filled in later: the game's typeface too, not the scene's stand-in
                sceneOriginals[t] = t.text.Trim();
            }
            Set(t, sceneOriginals[t]);
        }
    }

    /// <summary>Crop name in the current language (unshaped).</summary>
    public static string CropName(CropProfile p) => p == null ? "" : Pick(p.nameEn, p.nameAr);
}
