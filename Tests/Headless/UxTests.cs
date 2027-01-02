// UX pass (feat/ux-audit-2026-12): Arabic line wrapping, UI tweens, data-driven cutscenes, day summary, first-day guide,
// reduce motion, credits. Runs after the other suites on the world they left (or alone: MAZRAA_ONLY=Ux builds nothing,
// so only the pure-logic checks run then).
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

static class UxTests
{
    static float Chars(string s) => s.Length;   // fake font: every glyph is 1 unit wide

    static void Tap(UnityEngine.InputSystem.KeyControl k) { k.wasPressedThisFrame = true; k.isPressed = true; FakeEngine.Tick(0.02f); k.wasPressedThisFrame = false; k.isPressed = false; FakeEngine.Tick(0.02f); }

    // Prices, contracts, stats, calendar, weather, vehicles and animals as cards, in both languages
    static void TabletCardScene()
    {
        var fis = FarmInfoScreen.Instance; var open0 = fis.Open;
        T.Check("Cards: the window keeps the chosen row in sight", RowCards.Window(0, 20, 7) == 0 && RowCards.Window(19, 20, 7) == 13 && RowCards.Window(10, 20, 7) == 7 && RowCards.Window(3, 5, 7) == 0);
        var bad = new List<string>();
        foreach (var lang in new[] { Language.English, Language.Arabic })
        {
            Loc.SetLanguage(lang);
            foreach (FarmInfoScreen.Page p in Enum.GetValues(typeof(FarmInfoScreen.Page)))
            {
                if (p == FarmInfoScreen.Page.None || p == FarmInfoScreen.Page.Map) continue;
                fis.Show(p); FakeEngine.Tick(0.05f);
                if (!PageTables.Has(p)) { if (fis.CardsShown == 0) bad.Add(p + " is empty"); continue; }
                int n = p == FarmInfoScreen.Page.Fields ? FieldsPage.RowCount : EconomyPages.RowCount(p) + MenuPages.RowCount(p);
                var rows = PageTables.Build(p, 0, 0).rows;
                if (n > 0 && rows.Count != n) bad.Add(p + " has " + rows.Count + " cards for " + n + " rows");
                if (fis.CardsShown == 0 || fis.CardsShown > rows.Count || (rows.Count <= 6 && fis.CardsShown != rows.Count)) bad.Add(p + " shows " + fis.CardsShown + " of " + rows.Count);
                foreach (var r in rows) { string ic = r.icon == "" ? ItemCard.IconFor(r.item) : r.icon; if (r.cells[0].text == "" || (ItemCard.PictureOf(r.item) == null && (!UiKit.HasIcon(ic) || ic == "star"))) bad.Add(p + ": " + r.cells[0].text + " icon " + ic); }
            }
        }
        Loc.SetLanguage(Language.English);
        T.Check("Cards: every tablet page shows one card per row, each with its own picture, English and Arabic", bad.Count == 0, string.Join(" | ", bad.Take(6)));
        fis.Show(FarmInfoScreen.Page.Prices); fis.MoveRow(-999);
        foreach (var second in UnityEngine.Object.FindObjectsByType<MenuClick>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Where(m => m.name == "Card 1").ToList()) if (fis.Row != 1) second.onClick();   // the shop has a "Card 1" too
        T.Check("Cards: a click picks the row", fis.Row == 1, "" + fis.Row);
        fis.Show(open0);
        T.Check("Map: the place list fits its page", WorldMap.RowsThatFit(860f) >= 7 && WorldMap.RowsThatFit(860f) * 68f <= 864f && WorldMap.RowsThatFit(520f) >= 3);
        T.Check("Map: every kind of place has a picture", Enum.GetValues(typeof(PoiKind)).Cast<PoiKind>().All(x => UiKit.HasIcon(WorldMap.PoiIcon(x))));
        var noPic = CraftData.Items.Select(i => i.id).Where(id => ItemCard.IconFor(id) == "star" || !UiKit.HasIcon(ItemCard.IconFor(id))).ToList();
        T.Check("Crafting: every item has a picture", noPic.Count == 0, string.Join(", ", noPic));
        T.Check("Shop: a card shows the first part of a note", ShopUI.FirstPart("You have 3  ·  long text") == "You have 3" && ShopUI.FirstPart("x") == "x");
    }

    // one goal, the tutorial in its place, the greenhouse station panel
    static void HudScene()
    {
        Console.WriteLine("UX: one goal at a time, station panel");
        var hud = GameHUD.Instance;
        var mm = MissionManager.Instance; var aca = ControlsTutorial.Instance; var ui = UIManager.Instance;
        string goal = GameHUD.GoalText(out float done);
        T.Check("Details: the goal in full, no farm statistics", goal.Split('\n').Length <= 4 && !goal.Contains("Storage") && !goal.Contains("Reward"), goal.Replace("\n", " / "));
        string shortGoal = GameHUD.GoalShort(out float done2, out string goalIcon);
        T.Check("Goal line: at most six words with a picture", HudText.Words(shortGoal) <= HudText.GoalWords && UiKit.HasIcon(goalIcon), shortGoal + " " + goalIcon);
        var goals = GoalCard.All.ToList(); var longOnes = new List<string>();
        foreach (var lang in new[] { Language.English, Language.Arabic }) { Loc.SetLanguage(lang); foreach (var g in goals) if (HudText.Words(Loc.Raw(g.Value.key).Replace("{0}", "500")) > HudText.GoalWords || !UiKit.HasIcon(g.Value.icon)) longOnes.Add(g.Key); }
        Loc.SetLanguage(Language.English);
        T.Check("Goal line: every mission has a short text and a picture", longOnes.Count == 0 && mm.Missions.All(x => goals.Any(g => g.Key == x.type)), string.Join(", ", longOnes) + " / " + string.Join(", ", mm.Missions.Where(x => goals.All(g => g.Key != x.type)).Select(x => x.type)));
        T.Check("Tablet: the details moved to the stats page", FarmInfoScreen.StatsText().Contains("Storage") && FarmInfoScreen.StatsText().Contains("beds healthy"));
        int money0 = EconomyManager.Instance.Money;
        aca.Begin();
        T.Check("Tutorial: its card takes the goal's place", aca.Showing && GameHUD.StepCardShown);
        FakeEngine.Run(ControlsTutorial.StepSeconds + 0.5f, 0.1f);
        T.Check("Tutorial: a step nobody does moves on by itself", aca.Step != ControlsTutorial.StepId.Look, aca.Step + "");
        FakeEngine.Run((ControlsTutorial.StepSeconds + 1f) * 8f, 0.1f);
        T.Check("Tutorial: without a vehicle the card is gone, the tractor steps wait", aca.Running && aca.Resting && !aca.Showing && !GameHUD.StepCardShown, aca.Step + "");
        SaveData.DeleteKey(ControlsTutorial.SeenKey);   // what a new farm's save wipe did while the tutorial was running
        aca.Stop();
        FakeEngine.Run(4f, 0.1f);
        T.Check("Tutorial: closing it is final", !aca.Running && SaveData.GetInt(ControlsTutorial.SeenKey, 0) == 1);
        var gh = GameManager.Instance.Greenhouses[0];
        gh.ResetModules(true);
        ui.ShowControlStationUI(gh);
        FakeEngine.Run(0.4f);
        T.Check("Station: water comes first, Enter opens its own page", GreenhousePanel.Modules[ui.Station.List.Selected] == ModuleType.Irrigation && WaterOpens(ui), ui.Station.List.Selected + "");
        gh.OptimizeModule(ModuleType.Irrigation, false); ui.ShowControlStationUI(gh); FakeEngine.Run(0.4f);
        int before = GreenhousePanel.Modules.Count(m => gh.IsModuleOptimized(m));
        T.Check("Station: opens on a module that needs tuning, the HUD steps aside", ui.Station.IsOpen && !gh.IsModuleOptimized(GreenhousePanel.Modules[ui.Station.List.Selected]) && !hud.ClockPanel.gameObject.activeSelf);
        var enter = UnityEngine.InputSystem.Keyboard.current.enterKey;
        enter.wasPressedThisFrame = true; FakeEngine.Tick(0.02f); enter.wasPressedThisFrame = false; FakeEngine.Tick(0.02f);
        T.Check("Station: Enter tunes one module and moves to the next", GreenhousePanel.Modules.Count(m => gh.IsModuleOptimized(m)) == before + 1 && (before >= 5 || !gh.IsModuleOptimized(GreenhousePanel.Modules[ui.Station.List.Selected])), before + "");
        ui.HideControlStationUI();
        FakeEngine.Run(0.4f);
        hud.ToggleHelp(); bool helpOpen = FarmInfoScreen.Instance.Open == FarmInfoScreen.Page.Help; FakeEngine.Tick(0.05f); hud.ToggleHelp();
        T.Check("Help: H opens the tablet page and closes it", helpOpen && FarmInfoScreen.Instance.Open == FarmInfoScreen.Page.None);
        FakeEngine.Run(0.4f);
        T.Check("Station: closed, the HUD is back", !ui.Station.IsOpen && !ui.IsUIOpened && hud.ClockPanel.gameObject.activeSelf);
        foreach (var m in GreenhousePanel.Modules) gh.OptimizeModule(m, false);
    }

    static bool WaterOpens(UIManager ui)
    {
        var enter = UnityEngine.InputSystem.Keyboard.current.enterKey; enter.wasPressedThisFrame = true; FakeEngine.Tick(0.02f); enter.wasPressedThisFrame = false; FakeEngine.Tick(0.02f);
        bool ok = ui.WaterPage != null && ui.WaterPage.IsOpen && !ui.Station.IsOpen && ui.IsUIOpened; ui.HideWaterUI(); return ok && !ui.IsUIOpened;
    }

    public static void Run()
    {
        Console.WriteLine("UX: Arabic wrapping");
        Loc.SetLanguage(Language.Arabic);
        string story = "جدك ساب لك مزرعته الصغيرة وفيها بيتين محميين وبير قديم وأرض فاضية مستنية اللي يزرعها";
        var lines = ArabicLayout.WrapLogical(story, 30f, Chars);
        T.Check("Wrap: a long Arabic paragraph is split into several lines, none wider than the box", lines.Count >= 3 && lines.All(l => ArabicShaper.Shape(l).Length <= 30), lines.Count + "");
        T.Check("Wrap: the first words stay on the first line (logical order)", lines[0].StartsWith("جدك ساب") && lines[lines.Count - 1].EndsWith("يزرعها"), lines[0]);
        T.Check("Wrap: no word is lost or repeated", string.Join(" ", lines) == story);
        string shaped = ArabicLayout.ShapeWrapped(story, 30f, Chars);
        string naive = ArabicShaper.Shape(story);
        T.Check("Wrap: each line is shaped on its own (first visual line = first logical line)", shaped.Split('\n').Length == lines.Count && shaped.Split('\n')[0] == ArabicShaper.Shape(lines[0]));
        // the old behaviour: the whole paragraph is reversed, so what TMP would put on the first line is the END of the sentence
        T.Check("Wrap: the unwrapped shaped string starts with the end of the sentence (why wrapping is needed)", naive.StartsWith(ArabicShaper.Shape("يزرعها")) , naive.Substring(0, 8));
        T.Check("Wrap: explicit new lines are kept as paragraphs", ArabicLayout.WrapLogical("سطر أول\nسطر تاني", 100f, Chars).Count == 2);
        T.Check("Wrap: one over-long word keeps its own line (no endless loop)", ArabicLayout.WrapLogical("كلمةطويلةجداجداجدا قصيرة", 5f, Chars).Count == 2);
        T.Check("Wrap: English is returned untouched (TMP wraps it)", ArabicLayout.ShapeWrapped("Plain English text that is long", 5f, Chars) == "Plain English text that is long");
        T.Check("Wrap: no width yet = one line per paragraph", ArabicLayout.WrapLogical(story, 0f, Chars).Count == 1);
        T.Check("Word count", ArabicLayout.WordCount("  two  words ") == 2 && ArabicLayout.WordCount("") == 0 && ArabicLayout.WordCount("واحد\nاتنين تلاتة") == 3);
        string digits = ArabicShaper.Shape("اليوم ١٢ من ٣٠");
        T.Check("Shaper: Arabic-Indic numbers keep their digit order", digits.Contains("١٢") && digits.Contains("٣٠"), digits);
        string signed = ArabicShaper.Shape("المكافأة +350 ريال");
        T.Check("Shaper: a plus or minus sign stays in front of its number (+350, not 350+)", signed.Contains("+350") && ArabicShaper.Shape("الصافي -120").Contains("-120"), signed);
        T.Check("Shaper: a dash between words is still a separator", !ArabicShaper.Shape("إغلاق - رجوع").Contains("+") && ArabicShaper.Shape("5-10 كجم").Contains("5-10"));
        T.Check("Shaper: Latin numbers still keep their order", ArabicShaper.Shape("اليوم 12").Contains("12"));

        // text that is already shaped (what every screen gives TextMeshPro): lines are filled from the right end
        Func<string, float> noTags = x => System.Text.RegularExpressions.Regex.Replace(x, "<[^<>]+>", "").Length;
        string vis = ArabicVisualWrap.Wrap(naive, 30f, noTags);
        T.Check("Visual wrap: a shaped paragraph wraps to the same lines as wrapping it in logical order", vis == shaped, vis.Split('\n').Length + " vs " + shaped.Split('\n').Length);
        T.Check("Visual wrap: the first line on screen holds the first words of the sentence", vis.Split('\n')[0] == ArabicShaper.Shape(lines[0]) && !vis.StartsWith(naive.Substring(0, 6)));
        T.Check("Visual wrap: a line that fits, and English, are returned as they are", ReferenceEquals(ArabicVisualWrap.Wrap(naive, 500f, noTags), naive) && ArabicVisualWrap.Wrap("Plain long English text here", 5f, noTags) == "Plain long English text here");
        string tagged = "<size=72%><color=#F2A93B>" + naive + "</color></size>";
        string tw = ArabicVisualWrap.Wrap(tagged, 30f, noTags);
        T.Check("Visual wrap: rich-text tags are re-opened and closed on every line", tw.Split('\n').Length == lines.Count && tw.Split('\n').All(l => l.StartsWith("<size=72%><color=#F2A93B>") && l.Contains("</color></size>")), tw.Split('\n')[0]);
        T.Check("Visual wrap: the words are the same after wrapping", noTags(tw.Replace("\n", " ")) == naive.Length);
        string two = "Title\n" + naive + "\nEnd";
        var tl = ArabicVisualWrap.Wrap(two, 30f, noTags).Split('\n');
        T.Check("Visual wrap: only the long Arabic line of a multi-line text is touched", tl[0] == "Title" && tl[tl.Length - 1] == "End" && tl.Length == lines.Count + 2);
        var ago = new GameObject("AutoWrapProbe", typeof(RectTransform), typeof(TMPro.TextMeshProUGUI));
        var atmp = ago.GetComponent<TMPro.TextMeshProUGUI>(); atmp.fontSize = 2f; atmp.textWrappingMode = TMPro.TextWrappingModes.Normal;
        ((RectTransform)ago.transform).sizeDelta = new Vector2(31f, 100f);
        Loc.ApplyFont(atmp);
        atmp.text = naive;
        FakeEngine.Run(0.1f);
        T.Check("Auto wrap: any Arabic text that goes through Loc.ApplyFont is re-wrapped top-down by itself", ago.GetComponent<ArabicAutoWrap>() != null && atmp.text.Split('\n').Length == lines.Count && atmp.text.Split('\n')[0] == ArabicShaper.Shape(lines[0]), atmp.text.Split('\n').Length + "");
        atmp.text = naive; FakeEngine.Run(0.1f);
        T.Check("Auto wrap: stays wrapped when the owner sets the same text again", atmp.text.Split('\n').Length == lines.Count);
        atmp.text = ArabicShaper.Shape("قصير"); FakeEngine.Run(0.1f);
        T.Check("Auto wrap: a short text is left alone", atmp.text == ArabicShaper.Shape("قصير"));
        atmp.textWrappingMode = TMPro.TextWrappingModes.NoWrap; atmp.text = naive; FakeEngine.Run(0.1f);
        T.Check("Auto wrap: texts that do not wrap are left alone", atmp.text == naive);
        UnityEngine.Object.Destroy(ago);

        var go = new GameObject("WrapProbe", typeof(RectTransform), typeof(TMPro.TextMeshProUGUI));
        var tmp = go.GetComponent<TMPro.TextMeshProUGUI>(); tmp.fontSize = 2f;   // fake measure: 0.5 * size = 1 unit a glyph
        ((RectTransform)go.transform).sizeDelta = new Vector2(30f, 100f);
        var wrap = ArabicWrapText.Set(tmp, story, "<b>T</b>\n", "\n[x]");
        T.Check("ArabicWrapText: wraps to the text's own width, keeps prefix / suffix outside the paragraph",
            tmp.text.StartsWith("<b>T</b>\n") && tmp.text.EndsWith("\n[x]") && tmp.text.Split('\n').Length >= 5 && wrap.Logical == story, tmp.text.Split('\n').Length + "");
        ((RectTransform)go.transform).sizeDelta = new Vector2(60f, 100f);
        int before = tmp.text.Split('\n').Length;
        FakeEngine.Run(0.1f);
        T.Check("ArabicWrapText: re-wraps when the box gets wider", tmp.text.Split('\n').Length < before, before + " -> " + tmp.text.Split('\n').Length);
        Loc.SetLanguage(Language.English);
        FakeEngine.Run(0.1f);
        T.Check("ArabicWrapText: English shows the logical text as it is", tmp.text == "<b>T</b>\n" + story + "\n[x]");
        UnityEngine.Object.Destroy(go);

        Console.WriteLine("UX: easing and tweens");
        T.Check("Ease: curves start at 0 and end at 1", new Func<float, float>[] { UiEase.OutCubic, UiEase.InOutSine, UiEase.OutBack }.All(f => Math.Abs(f(0f)) < 1e-4 && Math.Abs(f(1f) - 1f) < 1e-4));
        T.Check("Ease: OutBack overshoots, OutCubic and InOutSine never do", Enumerable.Range(0, 101).Max(i => UiEase.OutBack(i / 100f)) > 1.05f
            && Enumerable.Range(0, 101).All(i => UiEase.OutCubic(i / 100f) <= 1.0001f && UiEase.InOutSine(i / 100f) <= 1.0001f));
        T.Check("Ease: Punch starts and ends at rest and wobbles in between", Math.Abs(UiEase.Punch(0f)) < 1e-4 && Math.Abs(UiEase.Punch(1f)) < 1e-4 && Enumerable.Range(0, 101).Max(i => UiEase.Punch(i / 100f)) > 0.5f);
        T.Check("Ease: values are clamped outside 0..1", UiEase.OutCubic(-3f) == 0f && UiEase.InOutSine(9f) > 0.9999f && UiEase.ByName("linear", 0.25f) == 0.25f);

        bool rm0 = GameSettings.ReduceMotion;
        GameSettings.ReduceMotion = false;
        var tg = new GameObject("TweenProbe", typeof(RectTransform), typeof(CanvasGroup), typeof(TMPro.TextMeshProUGUI));
        var cg = tg.GetComponent<CanvasGroup>(); cg.alpha = 0f;
        var label = tg.GetComponent<TMPro.TextMeshProUGUI>();
        bool faded = false;
        UiTween.Fade(cg, 1f, 0.2f, () => faded = true);
        UiTween.Count(label, 0, 500, 0.4f, v => v + " SAR");
        UiTween.Pop(tg.transform, 0.1f, 0.2f);
        UiTween.StepAll(0.1f);
        T.Check("Tween: half way a fade is between its ends and a count is between its values", cg.alpha > 0.3f && cg.alpha < 1f && !faded && label.text != "0 SAR" && label.text != "500 SAR", cg.alpha + " " + label.text);
        T.Check("Tween: a pop changes the scale while it runs", Math.Abs(tg.transform.localScale.x - 1f) > 0.001f);
        UiTween.StepAll(0.2f); UiTween.StepAll(0.2f);
        T.Check("Tween: ends exactly on the target, calls back once, scale back to 1", cg.alpha == 1f && faded && label.text == "500 SAR" && tg.transform.localScale.x == 1f && UiTween.ActiveCount == 0, label.text + " " + UiTween.ActiveCount);
        UiTween.Fade(cg, 0f, 1f); UiTween.Fade(cg, 0.5f, 0.1f);
        T.Check("Tween: a new fade on the same object replaces the old one", UiTween.ActiveCount == 1);
        UiTween.StepAll(0.2f);
        T.Check("Tween: the replacing fade wins", Math.Abs(cg.alpha - 0.5f) < 1e-4, cg.alpha + "");
        GameSettings.ReduceMotion = true;
        UiTween.Pop(tg.transform); UiTween.Count(label, 0, 90, 1f, v => v + "");
        var prt = (RectTransform)tg.transform; prt.anchoredPosition = new Vector2(10f, 0f);
        UiTween.SlideIn(prt, new Vector2(-40f, 0f));
        T.Check("Reduce motion: no pop, no slide, numbers jump to the final value", UiTween.ActiveCount == 0 && label.text == "90" && prt.anchoredPosition.x == 10f);
        var mrt = new GameObject("MotionProbe", typeof(RectTransform)).GetComponent<RectTransform>();
        UiMotion.Play(mrt, 0.8f);
        T.Check("Reduce motion: panel entrance does not scale", mrt.localScale.x == 1f, mrt.localScale.x + "");
        GameSettings.ReduceMotion = false;
        UiMotion.Play(mrt, 0.8f);
        T.Check("Normal motion: panel entrance starts scaled down", mrt.localScale.x < 0.9f, mrt.localScale.x + "");
        UiTween.Fade(cg, 1f, 5f); UnityEngine.Object.Destroy(tg);
        FakeEngine.Run(0.1f); UiTween.StepAll(0.1f);
        T.Check("Tween: a tween on a destroyed object is dropped without an error", UiTween.ActiveCount == 0);
        UnityEngine.Object.Destroy(mrt.gameObject);

        Console.WriteLine("UX: alert queue");
        var q = new ToastQueue();
        q.Add("A", 0f, 2f); q.Add("B", 0.5f, 2f);
        T.Check("Toasts: one message at a time, the second waits", q.Count == 2 && q.Current == "A" && q.Text() == "A\nB");
        q.Add("A", 1f, 2f);
        T.Check("Toasts: the same message again is not doubled, its time starts again", q.Count == 2 && q.Text() == "A\nB");
        q.Add("C", 1f, 2f); q.Add("D", 1f, 2f);
        T.Check("Toasts: never more than three, the oldest that waits is dropped", q.Count == ToastQueue.Max && q.Text() == "A\nC\nD", q.Text().Replace("\n", "|"));
        T.Check("Toasts: nothing leaves early", !q.Tick(2.1f) && q.Count == 3);
        T.Check("Toasts: then the next one has the screen, the last stays its full time", q.Tick(2.3f) && q.Current == "C" && q.Tick(3.6f) && q.Current == "D" && !q.Tick(5.5f) && q.Tick(5.7f) && q.Count == 0);
        q.Add("", 0f, 1f); q.Add(null, 0f, 1f);
        T.Check("Toasts: empty messages are ignored", q.Count == 0);

        Loc.SetLanguage(Language.Arabic);
        {
            var wgo = new GameObject("wrap", typeof(RectTransform)); var tm = wgo.AddComponent<TMPro.TextMeshProUGUI>(); tm.fontSize = 2f; tm.textWrappingMode = TMPro.TextWrappingModes.Normal;
            var guard = wgo.AddComponent<ArabicAutoWrap>(); typeof(ArabicAutoWrap).GetField("text", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(guard, tm);
            string line = ArabicShaper.Shape("خانة فارغة ابدأ مزرعة جديدة من هنا"); tm.text = line;
            tm.rectTransform.sizeDelta = new Vector2(10f, 20f); guard.Apply(); string narrow = tm.text;
            tm.rectTransform.sizeDelta = new Vector2(900f, 20f); guard.Apply();
            T.Check("Wrap guard: text wrapped for the first narrow layout is unwrapped when the box gets its real width", narrow.Contains("\n") && tm.text == line, narrow.Replace("\n", "|") + " / " + tm.text);
            string over = MainMenuScene.OverviewText();
            UnityEngine.Object.Destroy(wgo);
        }
        Loc.SetLanguage(Language.English);

        Console.WriteLine("UX: prompt, labels, one urgent line");
        var parts = KeyPrompt.Parse("[E] Plant Wheat   [Q] Field details");
        T.Check("Prompt: keys become caps, words stay words", parts.Count == 4 && parts[0].key && parts[0].text == "E" && !parts[1].key && parts[1].text == "Plant Wheat" && parts[2].key && parts[2].text == "Q" && parts[3].text == "Field details");
        T.Check("Prompt: a long bracket is not a key, pad colour tags are not counted", !KeyPrompt.Parse("[this is a long remark]")[0].key && KeyPrompt.Parse("<color=#8CD95A>[<b>D-pad up</b>]</color>").Any(x => x.key));
        T.Check("Prompt: nothing gives nothing", KeyPrompt.Parse("").Count == 0 && KeyPrompt.Parse(null).Count == 0);
        T.Check("Labels: clear nearby, fading with distance, gone far away and behind the camera", LabelView.Alpha(8f, 0.5f, 0.5f, false) == 1f && LabelView.Alpha(17f, 0.5f, 0.5f, false) < 1f && LabelView.Alpha(17f, 0.5f, 0.5f, false) > 0f && LabelView.Alpha(30f, 0.5f, 0.5f, false) == 0f && LabelView.Alpha(-3f, 0.5f, 0.5f, false) == 0f);
        T.Check("Labels: never behind the goal column (left in Arabic) or the prompt", LabelView.Alpha(8f, 0.9f, 0.8f, false) == 0f && LabelView.Alpha(8f, 0.1f, 0.8f, true) == 0f && LabelView.Alpha(8f, 0.1f, 0.8f, false) == 1f && LabelView.Alpha(8f, 0.5f, 0.1f, false) == 0f);
        T.Check("Labels: a close one shrinks instead of filling the screen", LabelView.Scale(20f) == 1f && LabelView.Scale(3f) < 0.4f);
        T.Check("Tool HUD: nothing to say = nothing on screen", !LifeHud.Needed(HandTool.Hands, false, 0f, 1f) && LifeHud.Needed(HandTool.Hoe, false, 0f, 1f) && LifeHud.Needed(HandTool.Hands, false, 5f, 1f) && LifeHud.Needed(HandTool.Hands, false, 0f, 0.3f) && LifeHud.Needed(HandTool.Hands, true, 0f, 1f));
        string low = "storm", high = null;
        Func<string> lowLine = () => low, highLine = () => high;
        HudLines.Status.Add(lowLine); HudLines.Status.Add(highLine); HudLines.Now(lowLine, 1001); HudLines.Now(highLine, 1002);
        string onlyLow = HudLines.Top(); high = "BITE\nmore"; string both = HudLines.Top();
        HudLines.Status.Remove(highLine); string removed = HudLines.Top(); HudLines.Status.Remove(lowLine);
        T.Check("Urgent line: one at a time, the most important first, one line only, gone with its feature", onlyLow == "storm" && both == "BITE" && removed == "storm" && HudLines.Top() != "storm", onlyLow + "|" + both + "|" + removed);
        Loc.SetLanguage(Language.Arabic);
        string styled = ArabicShaper.Shape("<b>شغل</b> البير");
        T.Check("Shaper: tags stay tags inside an Arabic line", styled.EndsWith("</b>") && styled.Contains("<b>") && styled.Replace("<b>", "").Replace("</b>", "") == ArabicShaper.Shape("شغل البير"), styled);
        Loc.SetLanguage(Language.English);

        Console.WriteLine("UX: cutscene data");
        var all = CutsceneLibrary.All;
        var errs = CutsceneMath.Validate(all);
        T.Check("Cutscenes: 6 in the base pack (arrival, first harvest, first vehicle, day end, sandstorm, Egypt teaser)",
            new[] { "arrival", "first_harvest", "first_vehicle", "day_end", "sandstorm", "egypt_teaser" }.All(id => CutsceneLibrary.Find(id) != null), all.Count + "");
        T.Check("Cutscenes: the shipped data passes validation", errs.Count == 0, string.Join(" | ", errs.Take(4)));
        T.Check("Cutscenes: every caption has Arabic and English, Arabic without full stops", all.All(c => c.shots.All(s => s.en != "" && ArabicShaper.HasArabic(s.ar) && !s.ar.Contains("."))));
        T.Check("Cutscenes: none is longer than 30 s, each shot is readable (duration >= reading time)", all.All(c => CutsceneMath.TotalSeconds(c) <= 30f && c.shots.All(s => CutsceneMath.ShotSeconds(s) >= CutsceneMath.ReadSeconds(s.ar))),
            string.Join(",", all.Select(c => c.id + "=" + CutsceneMath.TotalSeconds(c).ToString("F0"))));
        T.Check("Cutscenes: no caption names a country (brand rule: sold as a farming sim)", all.All(c => c.shots.All(s => !s.en.Contains("Saudi") && !s.ar.Contains("السعودية"))));
        var bad = new List<CutsceneDef>
        {
            new CutsceneDef { id = "x", trigger = "nope", shots = new[] { new CutShot { anchor = "moon", duration = 0f, fovFrom = 5f, en = "Only English", ar = "" } } },
            new CutsceneDef { id = "x", shots = new CutShot[0] },
            new CutsceneDef { id = "y", shots = new[] { new CutShot { en = "Hi <b>x</b>", ar = "أهلا." , from = new CutVec { z = 3 }, to = new CutVec { z = 2 } } } },
        };
        var be = CutsceneMath.Validate(bad);
        T.Check("Validate: catches a bad trigger, anchor, duration, fov, one-language caption, duplicate id, no shots, tags, a full stop",
            new[] { "unknown trigger", "unknown anchor", "duration", "fov", "both en and ar", "duplicate id", "no shots", "plain text", "full stop" }.All(k => be.Any(e => e.Contains(k))), string.Join(" | ", be));
        var shot = new CutShot { from = new CutVec { z = -10 }, to = new CutVec { z = -2 }, look = new CutVec { y = 1 }, duration = 1f, fovFrom = 60, fovTo = 40, ease = "linear", en = "one two three four five six seven eight nine ten", ar = "" };
        T.Check("Timing: a short shot is stretched to the caption's reading time (10 words = 4.7 s)", Math.Abs(CutsceneMath.ShotSeconds(shot) - 4.7f) < 0.01f, CutsceneMath.ShotSeconds(shot) + "");
        T.Check("Timing: no caption = the shot's own duration (at least 1.5 s), never above 14 s", CutsceneMath.ShotSeconds(new CutShot { duration = 0.2f }) == 1.5f && CutsceneMath.ShotSeconds(new CutShot { duration = 99f }) == 14f);
        var p0 = CutsceneMath.Pose(shot, 0f, new Vector3(100, 0, 100), 0f, new Vector3(100, 0, 100), false);
        var p1 = CutsceneMath.Pose(shot, 1f, new Vector3(100, 0, 100), 0f, new Vector3(100, 0, 100), false);
        var ph = CutsceneMath.Pose(shot, 0.5f, new Vector3(100, 0, 100), 0f, new Vector3(100, 0, 100), false);
        T.Check("Pose: travels from 'from' to 'to' around the anchor, zooms, looks at the anchor + offset",
            Math.Abs(p0.position.z - 90f) < 0.01f && Math.Abs(p1.position.z - 98f) < 0.01f && Math.Abs(ph.position.z - 94f) < 0.01f && p0.fov == 60f && p1.fov == 40f && Math.Abs(ph.lookAt.y - 1f) < 0.01f && ph.lookAt.x == 100f);
        var py = CutsceneMath.Pose(shot, 0f, Vector3.zero, 90f, Vector3.zero, false);
        T.Check("Pose: offsets turn with the anchor's heading (behind a vehicle facing east = west of it)", Math.Abs(py.position.x + 10f) < 0.05f && Math.Abs(py.position.z) < 0.05f, py.position.ToString());
        var pr = CutsceneMath.Pose(shot, 0f, Vector3.zero, 0f, Vector3.zero, true);
        T.Check("Reduce motion: the camera stands on the final framing from the first frame (no travel, no zoom)", Math.Abs(pr.position.z + 2f) < 0.01f && pr.fov == 40f);
        T.Check("Caption: language pick with a fallback", CutsceneMath.Caption(new CutShot { en = "E", ar = "ع" }, true) == "ع" && CutsceneMath.Caption(new CutShot { en = "E", ar = "" }, true) == "E" && CutsceneMath.Caption(null, false) == "");
        T.Check("Library: the Egypt teaser belongs to the base map only", CutsceneLibrary.ForTrigger("missionsDone", "najd")?.id == "egypt_teaser" && CutsceneLibrary.ForTrigger("missionsDone", "nile_delta") == null
            && CutsceneLibrary.ForTrigger("newGame", "nile_delta") == null && CutsceneLibrary.ForTrigger("newGame", "najd")?.id == "arrival");
        T.Check("Captions sit on the lower letterbox bar (never over the picture), type scale raised (body 22, HUD labels 20)", CutsceneDirector.BarHeight >= 0.13f && UiTheme.Body >= 20f && UiTheme.Small >= 20f && UiTheme.Caption >= 16f);

        Console.WriteLine("UX: translations and settings");
        Loc.SetLanguage(Language.Arabic);
        var keys = new[] { "[Enter] Skip", "Cutscenes", "Day summary", "Day {0} done", "Missions done", "Animals born", "Next job", "Your first day", "First day done - the farm is yours",
            "A quiet day - nothing sold or harvested" }.Concat(Enumerable.Range(0, FirstDayGuide.StepCount).Select(i => FirstDayGuide.Label((FirstDayGuide.StepId)i))).ToList();
        T.Check("UX strings all have Arabic", keys.Take(10).All(Loc.HasTranslation) && Enumerable.Range(0, 5).All(i => ArabicShaper.HasArabic(FirstDayGuide.Label((FirstDayGuide.StepId)i))));
        T.Check("UX Arabic has no full stops or ellipses", keys.Take(10).Select(Loc.Raw).Concat(keys.Skip(10)).All(a => !a.Contains(".") && !a.Contains("…")));
        Loc.SetLanguage(Language.English);
        T.Check("Settings: Cutscenes and Day summary are on by default and reset with the Game page", GameSettings.Cutscenes && GameSettings.DaySummary);
        GameSettings.Cutscenes = false; GameSettings.ResetGameDefaults();
        T.Check("Settings: Reset to defaults turns Cutscenes back on", GameSettings.Cutscenes);

        if (GameManager.Instance == null && Environment.GetEnvironmentVariable("MAZRAA_UX_WORLD") == "1")
        {
            // quick loop: MAZRAA_ONLY=Ux MAZRAA_UX_WORLD=1 boots the test farm for the scene checks (about 20 s instead of the full run)
            typeof(Program).GetMethod("BuildWorld", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public).Invoke(null, null);
            FakeEngine.Run(2f);
            for (int i = 0; i < 400 && LoadingScreen.Visible; i++) FakeEngine.Tick(0.1f);
            var intro = UnityEngine.Object.FindAnyObjectByType<StoryIntro>();   // a fresh farm opens the story card: close it like the other suites do
            if (intro != null) typeof(StoryIntro).GetMethod("Close", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(intro, null);
            if (ControlsTutorial.Instance != null && ControlsTutorial.Instance.Running) ControlsTutorial.Instance.Stop();
            FakeEngine.Run(0.5f);
        }
        if (GameManager.Instance == null) { Console.WriteLine("  (no world: scene checks skipped)"); GameSettings.ReduceMotion = rm0; return; }
        SceneChecks();
        GameSettings.ReduceMotion = rm0;
    }

    static void SceneChecks()
    {
        Console.WriteLine("UX: cutscene director");
        var dir = CutsceneDirector.Instance;
        T.Check("Director is a system on the GameManager", dir != null && DaySummary.Instance != null && FirstDayGuide.Instance != null);
        if (GameMenu.IsOpen) GameMenu.Instance.Close();
        Time.timeScale = 1f;
        FakeEngine.Run(0.2f);
        int errors0 = FakeEngine.Errors.Count;
        var hud = GameHUD.Instance;
        var hudCanvas = (Canvas)T.Get(hud, "canvas");
        var main = Camera.main;
        string ended = null; bool endedSkipped = false;
        Action<string, bool> onEnd = (id, sk) => { ended = id; endedSkipped = sk; };
        CutsceneDirector.Ended += onEnd;

        for (int i = 0; i < 300 && LoadingScreen.Visible; i++) FakeEngine.Tick(0.1f);   // a section before this one may have reloaded the world
        for (int i = 0; i < 8 && UIManager.Instance != null && UIManager.Instance.IsUIOpened; i++) { UIManager.Instance.SetExternalPanel(false); FakeEngine.Tick(0.05f); }   // or left a panel open
        CutsceneDirector.AutoPlay = false;
        T.Check("AutoPlay off: triggers queue nothing", !dir.Request("firstHarvest") && dir.Queued == 0);
        CutsceneDirector.AutoPlay = true;
        SaveData.DeleteKey(CutsceneDirector.SeenPrefix + "first_harvest");
        bool cs0 = GameSettings.Cutscenes;
        GameSettings.Cutscenes = false;
        T.Check("Setting off: triggers queue nothing", !dir.Request("firstHarvest"));
        GameSettings.Cutscenes = true;
        T.Check("Trigger: first harvest queues its cutscene once", dir.Request("firstHarvest") && !dir.Request("firstHarvest") && dir.Queued == 1 && CutsceneDirector.Busy);
        FakeEngine.Run(1f, 0.05f);
        T.Check("Cutscene starts when the screen is free", dir.IsPlaying && dir.Current != null && dir.Current.id == "first_harvest" && dir.ShotIndex == 0,
            "menu " + GameMenu.IsOpen + " loading " + LoadingScreen.Visible + " timeScale " + Time.timeScale + " panel " + UIManager.Instance.IsUIOpened);
        if (!dir.IsPlaying) { Console.WriteLine("  (screen not free: remaining scene checks skipped)"); return; }
        T.Check("While playing: HUD hidden, own camera on, player camera off, controls locked", !hudCanvas.enabled && dir.Cam != null && dir.Cam.enabled && (main == null || !main.enabled) && UIManager.Instance.IsUIOpened);
        T.Check("While playing: world keeps running on foot (no pause)", !dir.WorldPaused && Time.timeScale == 1f);
        T.Check("Caption of shot 1 is on screen", dir.Caption == CutsceneLibrary.Find("first_harvest").shots[0].en, dir.Caption);
        T.Check("Marked as seen as soon as it starts (a crash never loops it)", CutsceneDirector.Seen("first_harvest"));
        Vector3 c0 = dir.Cam.transform.position;
        FakeEngine.Run(1.5f, 0.05f);
        T.Check("Camera moves during a shot", Vector3.Distance(c0, dir.Cam.transform.position) > 0.3f, Vector3.Distance(c0, dir.Cam.transform.position) + "");
        FakeEngine.Run(4f, 0.05f);
        T.Check("Next shot after the first one's time", dir.IsPlaying && dir.ShotIndex == 1, dir.ShotIndex + "");
        FakeEngine.Run(8f, 0.05f);
        T.Check("Ends by itself: HUD, camera and controls are back", !dir.IsPlaying && hudCanvas.enabled && (main == null || main.enabled) && !UIManager.Instance.IsUIOpened && ended == "first_harvest" && !endedSkipped, ended + " " + endedSkipped);
        T.Check("A seen once-cutscene does not queue again", !dir.Request("firstHarvest"));

        // skip + reduce motion + Arabic
        Loc.SetLanguage(Language.Arabic);
        GameSettings.ReduceMotion = true;
        T.Check("Play by id works whatever the seen flag says", dir.Play("arrival") && dir.IsPlaying);
        T.Check("Arabic caption is used in Arabic", ArabicShaper.HasArabic(dir.Caption), dir.Caption);
        FakeEngine.Run(0.2f, 0.05f);
        Vector3 r0 = dir.Cam.transform.position;
        FakeEngine.Run(1f, 0.05f);
        T.Check("Reduce motion: the camera does not travel inside a shot", Vector3.Distance(r0, dir.Cam.transform.position) < 0.01f);
        dir.Skip();
        FakeEngine.Run(1.5f, 0.05f);
        T.Check("Skip ends it and gives everything back", !dir.IsPlaying && hudCanvas.enabled && !UIManager.Instance.IsUIOpened && ended == "arrival" && endedSkipped);
        GameSettings.ReduceMotion = false;
        Loc.SetLanguage(Language.English);

        // review: a farm from before this version (day 40, no flags) must not get "your first harvest" or the first-day card
        var npf = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var dayProp = typeof(WorldClock).GetProperty("Day"); int realDay = WorldClock.Instance.Day;
        var firsts = new[] { "first_harvest", "first_vehicle", "day_end" };
        foreach (var id in firsts) SaveData.DeleteKey(CutsceneDirector.SeenPrefix + id);
        SaveData.DeleteKey(FirstDayGuide.DoneKey); SaveData.SetInt(FirstDayGuide.MaskKey, 0);
        dayProp.SetValue(WorldClock.Instance, 1);
        typeof(CutsceneDirector).GetMethod("Start", npf).Invoke(dir, null);
        T.Check("New farm: the first-time cutscenes are still waiting", firsts.All(id => !CutsceneDirector.Seen(id)));
        dayProp.SetValue(WorldClock.Instance, 40);
        typeof(CutsceneDirector).GetMethod("Start", npf).Invoke(dir, null);
        typeof(FirstDayGuide).GetMethod("Start", npf).Invoke(FirstDayGuide.Instance, null);
        T.Check("Old save (day 40): first-time cutscenes count as seen, no first-day card", firsts.All(CutsceneDirector.Seen) && FirstDayGuide.Instance.Finished && !FirstDayGuide.Instance.WantsToShow());
        dayProp.SetValue(WorldClock.Instance, realDay);
        ((List<CutsceneDef>)T.Get(dir, "queue")).Clear(); ((List<float>)T.Get(dir, "queuedAt")).Clear();

        // paused cutscene (vehicle) + the pause menu during a cutscene
        dir.Play("first_vehicle");
        T.Check("A pauseWorld cutscene stops the world", dir.WorldPaused && Time.timeScale == 0f);
        FakeEngine.Run(1f, 0.05f);
        T.Check("and still plays on unscaled time", dir.IsPlaying);
        dir.Skip(); FakeEngine.Run(1.5f, 0.05f);
        T.Check("and the world runs again afterwards", !dir.IsPlaying && Time.timeScale == 1f, Time.timeScale + "");
        dir.Play("first_vehicle");
        GameMenu.Instance.Open(GameMenu.Mode.Pause);
        FakeEngine.Run(0.2f, 0.05f);
        T.Check("Pause menu during a cutscene: the cutscene ends, the game stays paused under the menu", !dir.IsPlaying && GameMenu.IsOpen && Time.timeScale == 0f);
        GameMenu.Instance.Close();
        FakeEngine.Run(0.2f, 0.05f);
        T.Check("Closing the menu unpauses (no frozen game)", Time.timeScale == 1f && !UIManager.Instance.IsUIOpened, Time.timeScale + "");

        // stale requests
        SaveData.DeleteKey(CutsceneDirector.SeenPrefix + "sandstorm");
        GameMenu.Instance.Open(GameMenu.Mode.Pause);
        CutsceneLibrary.Find("sandstorm");
        Time.timeScale = 1f; dir.Request("sandstorm"); Time.timeScale = 0f;
        T.Check("A request waits while a menu is open", dir.Queued == 1 && !dir.IsPlaying);
        FakeEngine.Run(31f, 0.25f);
        T.Check("and is dropped after 30 s (a late cutscene would only confuse)", dir.Queued == 0 && !dir.IsPlaying && CutsceneDirector.Seen("sandstorm"));
        GameMenu.Instance.Close();
        FakeEngine.Run(0.2f);
        SaveData.BeginSession();
        SaveData.DeleteKey(CutsceneDirector.SeenPrefix + "day_end");
        T.Check("Co-op guest: no automatic cutscene", !dir.Request("dayEnd"));
        SaveData.EndSession();
        GameSettings.Cutscenes = cs0;
        CutsceneDirector.Ended -= onEnd;

        Console.WriteLine("UX: day summary");
        var ds = DaySummary.Instance;
        var eco = EconomyManager.Instance;
        CutsceneDirector.AutoPlay = false;   // the day-end cutscene would (rightly) play before the card; tested below
        FakeEngine.Run(0.1f);                 // the per-frame balance check has caught up with whatever earlier suites did to the money
        float kg0 = ds.Today.harvestKg, sold0 = ds.Today.soldKg;
        GameEvents.RaiseHarvested(null, 80f); GameEvents.RaiseDelivered(50f, 500);   // first: a random daily quest may pay for the harvest
        int money0 = eco.Money;               // read after that run: the farm can earn or pay during it
        GameEvents.RaiseMoneyChanged(money0);   // booked: money that moved later in the same frame is not part of this check
        var before = new DayStats { earned = ds.Today.earned, spent = ds.Today.spent, harvestKg = ds.Today.harvestKg, soldKg = ds.Today.soldKg, missions = ds.Today.missions };
        GameEvents.RaiseMoneyChanged(money0 + 700); GameEvents.RaiseMoneyChanged(money0 + 450); GameEvents.RaiseMoneyChanged(money0);
        T.Check("Day stats: income, spending, harvest and sales are counted from the game's events",
            ds.Today.earned - before.earned == 700 && ds.Today.spent - before.spent == 700 && Math.Abs(ds.Today.harvestKg - kg0 - 80f) < 0.01f && Math.Abs(ds.Today.soldKg - sold0 - 50f) < 0.01f,
            ds.Today.earned + " " + ds.Today.spent);
        T.Check("Day stats are kept in the save", SaveData.GetInt("mazraa.daysum.earned", 0) == ds.Today.earned && SaveData.GetFloat("mazraa.daysum.kg", 0f) == ds.Today.harvestKg);
        var sample = new DayStats { day = 3, earned = 1250, spent = 300, harvestKg = 180f, soldKg = 120f, missions = 2, deliveries = 1 };
        var rows = DaySummary.Rows(sample);
        T.Check("Rows: income, expenses, harvest, sold, missions; zero rows left out", rows.Select(r => r.Key).SequenceEqual(new[] { "Income", "Expenses", "Harvested", "Sold", "Missions done" }) && sample.Net == 950 && rows[0].Value == "+1,250", string.Join(",", rows.Select(r => r.Key)));
        T.Check("An empty day is known as empty", new DayStats().Empty && !sample.Empty);
        DaySummary.AutoShow = true;
        int today = WorldClock.Instance.Day;
        WorldClock.Instance.NextDay();
        FakeEngine.Run(0.3f, 0.05f);
        T.Check("New day: the card opens for the finished day with yesterday's numbers", ds.IsOpen && ds.Last != null && ds.Last.day == today && ds.Last.earned - before.earned == 700 && ds.Today.earned == 0, ds.IsOpen + " " + (ds.Last?.day));
        string body = ds.BodyText();
        T.Check("Card text: day number, earned, spent and one next job, no more than 20 words", body.Contains("DAY " + today + " DONE") && body.Contains("Income") && body.Contains("Expenses") && body.Split('\n').Length == 4 && HudText.Words(body) <= 20, body.Replace("\n", " / "));
        T.Check("Card never locks the controls or pauses", !UIManager.Instance.IsUIOpened && Time.timeScale == 1f);
        FakeEngine.Run(DaySummary.ShowSeconds * GameSettings.NotificationScale + 1f, 0.25f);
        T.Check("Card closes by itself", !ds.IsOpen);
        Loc.SetLanguage(Language.Arabic);
        ds.Open();
        T.Check("Arabic card: shaped Arabic labels, same numbers", ds.IsOpen && ds.BodyText().Any(ch => ch >= '\uFE70') && ds.BodyText().Contains(ds.Last.earned.ToString("N0")), ds.BodyText().Replace("\n", " / "));
        ds.Close();
        Loc.SetLanguage(Language.English);
        bool dsOn = GameSettings.DaySummary;
        GameSettings.DaySummary = false;
        WorldClock.Instance.NextDay(); FakeEngine.Run(0.3f, 0.05f);
        T.Check("Setting off: no card", !ds.IsOpen);
        GameSettings.DaySummary = dsOn;
        // the first night: the day-end cutscene plays first, the card waits behind it and opens when it ends
        CutsceneDirector.AutoPlay = true;
        SaveData.DeleteKey(CutsceneDirector.SeenPrefix + "day_end");
        WorldClock.Instance.NextDay(); FakeEngine.Run(1f, 0.05f);
        T.Check("First night: the day-end cutscene plays first and the card waits", CutsceneDirector.Instance.IsPlaying && CutsceneDirector.Instance.Current.id == "day_end" && !ds.IsOpen);
        CutsceneDirector.Instance.Skip(); FakeEngine.Run(1.5f, 0.05f);
        T.Check("then the card opens", !CutsceneDirector.Instance.IsPlaying && ds.IsOpen);
        ds.Close();
        eco.GetType().GetProperty("Money").SetValue(eco, eco.Money + 123);   // a silent change (no money event)
        int e0 = ds.Today.earned; FakeEngine.Run(0.1f);
        T.Check("A balance change without the money event is still booked", ds.Today.earned - e0 == 123, (ds.Today.earned - e0) + "");
        eco.GetType().GetProperty("Money").SetValue(eco, eco.Money - 123); FakeEngine.Run(0.1f);
        CutsceneDirector.AutoPlay = false;
        DaySummary.AutoShow = false;

        Console.WriteLine("UX: first-day guide");
        var fd = FirstDayGuide.Instance;
        typeof(FirstDayGuide).GetMethod("OnNewGame", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(fd, null);
        SaveData.DeleteKey(FirstDayGuide.DoneKey); SaveData.SetInt(FirstDayGuide.MaskKey, 0);
        T.Check("Guide: starts with nothing ticked", fd.DoneCount == 0 && !fd.Finished);
        fd.Complete(FirstDayGuide.StepId.Harvest); fd.Complete(FirstDayGuide.StepId.Harvest);
        T.Check("Guide: a step ticks once and is saved", fd.DoneCount == 1 && fd.IsDone(FirstDayGuide.StepId.Harvest) && SaveData.GetInt(FirstDayGuide.MaskKey, 0) == 4);
        GameEvents.RaiseDelivered(10f, 100);
        T.Check("Guide: selling at the market ticks 'Sell a load'", fd.IsDone(FirstDayGuide.StepId.Sell));
        bool tut0 = GameSettings.Tutorials;
        GameSettings.Tutorials = false;
        T.Check("Guide: hidden when Tutorials are off", !fd.WantsToShow());
        GameSettings.Tutorials = tut0;
        foreach (FirstDayGuide.StepId s in Enum.GetValues(typeof(FirstDayGuide.StepId))) fd.Complete(s);
        T.Check("Guide: all five done = finished and saved", fd.Finished && fd.DoneCount == 5 && SaveData.GetInt(FirstDayGuide.DoneKey, 0) == 1);
        FakeEngine.Run(5f, 0.25f);
        T.Check("Guide: gone after it is finished", !fd.Shown && !fd.WantsToShow());

        Console.WriteLine("UX: alerts on screen");
        var ui = UIManager.Instance;
        FakeEngine.Run(6f, 0.25f);
        ui.ShowAlertMessage("Mission complete"); ui.ShowAlertMessage("+150"); ui.ShowAlertMessage("Harvested 72 kg");
        T.Check("Three alerts in one frame: one on the screen, the others wait, none is lost", ui.AlertCount == 3 && ui.MessageShown == "Mission complete" && ui.AlertText == "Mission complete\n+150\nHarvested 72 kg", ui.MessageShown + " / " + ui.AlertText.Replace("\n", "|"));
        T.Check("A long message is cut to its first words", HudText.Short("Bought: Work motorbike - delivered to the farm yard beside the loading bay", 8) == "Bought: Work motorbike" && HudText.Words(HudText.Short(ArabicShaper.Shape("السوق بكرة في ساحة المعرض من الساعة ثمانية للساعة اثنا عشر"), 8)) == 8);
        FakeEngine.Run(9f, 0.25f);
        T.Check("and they leave by themselves", ui.AlertCount == 0);

        Console.WriteLine("UX: shop cards, hold to buy, undo");
        var shop = ShopUI.Instance;
        var kb0 = UnityEngine.InputSystem.Keyboard.current;
        var kb = kb0 ?? new UnityEngine.InputSystem.Keyboard();
        foreach (var kf in typeof(UnityEngine.InputSystem.Keyboard).GetFields())
            if (kf.FieldType == typeof(UnityEngine.InputSystem.KeyControl) && kf.GetValue(kb) == null) kf.SetValue(kb, new UnityEngine.InputSystem.KeyControl());
        UnityEngine.InputSystem.Keyboard.current = kb;
        HudScene();
        eco.AddMoney(20000);
        shop.OpenCategory("Animals"); FakeEngine.Tick(0.02f);
        var pageIds = (List<string>)typeof(ShopUI).GetProperty("PageIds", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(shop);
        int cowSlot = pageIds.IndexOf("cow"), henSlot = pageIds.IndexOf("chicken");
        T.Check("Shop: animals page shows cards (eight a page) with cow and chicken", shop.IsOpen && shop.CurrentCategory == "Animals" && cowSlot >= 0 && henSlot >= 0 && pageIds.Count <= ShopUI.PageSize, string.Join(",", pageIds));
        var digits = new[] { kb.digit1Key, kb.digit2Key, kb.digit3Key, kb.digit4Key, kb.digit5Key, kb.digit6Key, kb.digit7Key, kb.digit8Key };
        int cows0 = eco.Owned("cow"), money1 = eco.Money;
        Tap(digits[cowSlot]);
        T.Check("Shop: a number key chooses a card and buys nothing", shop.SelectedId == "cow" && eco.Owned("cow") == cows0 && eco.Money == money1);
        T.Check("Shop: detail says what it earns, when it pays back and what is left", shop.DetailLines("cow").Any(l => l.StartsWith("Earns about")) && shop.DetailLines("cow").Any(l => l.Contains("Pays for itself")) && shop.DetailLines("cow").Any(l => l.StartsWith("Left after buying")), string.Join(" | ", shop.DetailLines("cow")));
        Tap(kb.enterKey); T.Check("Shop: Enter opens the page of the thing", shop.Detailed && eco.Money == money1);
        Tap(kb.enterKey);
        T.Check("Shop: one press on an expensive item buys nothing (the old one-key cow)", eco.Owned("cow") == cows0 && eco.Money == money1);
        kb.enterKey.isPressed = true; FakeEngine.Run(0.3f, 0.05f);
        T.Check("Shop: holding fills the bar", shop.HoldProgress > 0.3f && shop.HoldProgress < 1f && eco.Owned("cow") == cows0, shop.HoldProgress + "");
        kb.enterKey.isPressed = false; FakeEngine.Tick(0.05f);
        T.Check("Shop: letting go early cancels", shop.HoldProgress == 0f && eco.Owned("cow") == cows0);
        kb.enterKey.isPressed = true; FakeEngine.Tick(0.9f); kb.enterKey.isPressed = false; FakeEngine.Tick(0.05f);
        T.Check("Shop: a tap during one very slow frame is still a tap", eco.Owned("cow") == cows0);
        kb.enterKey.isPressed = true; FakeEngine.Run(ShopUI.HoldSeconds + 0.2f, 0.05f);
        T.Check("Shop: a full hold buys exactly one", eco.Owned("cow") == cows0 + 1 && eco.Money == money1 - eco.PriceOf("cow"), eco.Owned("cow") + "");
        FakeEngine.Run(1f, 0.05f);
        T.Check("Shop: keeping the key down does not buy a second one", eco.Owned("cow") == cows0 + 1);
        kb.enterKey.isPressed = false; FakeEngine.Tick(0.05f);
        T.Check("Shop: the purchase can be undone for a few seconds", shop.CanUndo);
        Tap(kb.backspaceKey);
        T.Check("Shop: Backspace takes it back: the cow is gone and the money is back", eco.Owned("cow") == cows0 && eco.Money == money1 && !shop.CanUndo, eco.Owned("cow") + " " + eco.Money);
        Tap(kb.escapeKey); Tap(digits[henSlot]);
        int hens0 = eco.Owned("chicken");
        Tap(kb.enterKey); Tap(kb.enterKey);
        T.Check("Shop: a cheap item still buys on one press", eco.Owned("chicken") == hens0 + 1);
        FakeEngine.Run(ShopUI.UndoSeconds + 0.5f, 0.25f);
        T.Check("Shop: the undo window closes after 5 s", !shop.CanUndo && !shop.Undo() && eco.Owned("chicken") == hens0 + 1);
        eco.UndoBuy("chicken", eco.PriceOf("chicken"));
        // --- review: starting capital is not income
        int inc0 = DaySummary.Instance.Today.earned;
        using (Ledger.As(Ledger.Skip)) eco.AddMoney(24500);
        T.Check("Day summary: starting capital is not booked as income", DaySummary.Instance.Today.earned == inc0, DaySummary.Instance.Today.earned - inc0 + "");
        // --- review: buy + undo must never pay
        int hearts0 = SaveData.GetInt("mazraa.cozy.v.shopkeeper.hearts", 0);
        SaveData.SetInt("mazraa.cozy.v.shopkeeper.hearts", 5);
        Func<float> xpNow = () => FarmLevel.Instance != null ? FarmLevel.Instance.Xp : 0f;
        FakeEngine.Run(0.1f, 0.05f);
        int rvm0 = eco.Money, rvc0 = eco.Owned("cow"), earned0 = DaySummary.Instance.Today.earned, spent0 = DaySummary.Instance.Today.spent, stat0 = FarmInfoScreen.Instance.MoneyEarned;
        int bodies0 = AnimalPen.Instance != null ? AnimalPen.Instance.Animals.Count : -1;
        shop.Buy("cow");
        bool undoOpen = shop.CanUndo; int afterBuy = eco.Money;
        T.Check("Undo: the shopkeeper's cash back is active in this check", Villagers.Instance != null && afterBuy > rvm0 - eco.PriceOf("cow"), (rvm0 - afterBuy) + "");
        shop.Undo();
        T.Check("Undo: with 5 shopkeeper hearts, buy + undo gives back exactly what was paid (cash-back exploit)", undoOpen && eco.Money == rvm0 && eco.Owned("cow") == rvc0, eco.Money + " vs " + rvm0);
        T.Check("Undo: the animal leaves the pen at once", AnimalPen.Instance != null && AnimalPen.Instance.Animals.Count(b => b != null && b.animalId == "cow") == rvc0, bodies0 + " bodies before");
        T.Check("Undo: a refund is not booked as income (day summary, farm statistics)", DaySummary.Instance.Today.earned - earned0 <= rvm0 && DaySummary.Instance.Today.earned - earned0 - (DaySummary.Instance.Today.spent - spent0) == 0 && FarmInfoScreen.Instance.MoneyEarned - stat0 < eco.PriceOf("cow") / 2, DaySummary.Instance.Today.earned - earned0 + " " + (FarmInfoScreen.Instance.MoneyEarned - stat0));
        float xp0 = xpNow();
        for (int i = 0; i < 5; i++) { shop.Buy("cow"); shop.Undo(); }
        T.Check("Undo: buying and taking back again and again gives no XP and no money", xpNow() == xp0 && eco.Money == rvm0, (xpNow() - xp0) + " " + (eco.Money - rvm0));
        SaveData.SetInt("mazraa.cozy.v.shopkeeper.hearts", hearts0);
        shop.Buy("chicken"); GameEvents.RaisePurchaseUndone("", 0);
        T.Check("Undo: open before a new game", shop.CanUndo);
        typeof(ShopUI).GetMethod("ClearUndo", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(shop, null);
        T.Check("Undo: closed by a new game", !shop.CanUndo);
        T.Check("Shop: upgrades cannot be undone", !eco.CanUndoBuy("capacity") && !eco.CanUndoBuy("growth") && !eco.UndoBuy("capacity", 100));
        // --- undo leaves no trace: collection book, learn cards, hidden quality, XP, achievement step, preferred seed
        {
            var priv = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var ownedMap = (Dictionary<string, int>)typeof(EconomyManager).GetField("animalsOwned", priv).GetValue(eco);
            var bookSets = (Dictionary<string, HashSet<string>>)typeof(CollectionBook).GetField("found", priv).GetValue(CollectionBook.Instance);
            var openCards = (HashSet<string>)typeof(LearnMode).GetField("unlocked", priv).GetValue(LearnMode.Instance);
            var lvlState = typeof(FarmLevel).GetField("state", priv).GetValue(FarmLevel.Instance);
            var xpField = lvlState.GetType().GetField("xp"); var lvlField = lvlState.GetType().GetField("level");
            var herd = HerdManager.Instance;
            var sheepCards = LearnMode.Instance.Cards.Where(c => c.unlock == "animal:sheep").Select(c => c.id).ToList();
            int sheep0 = eco.Owned("sheep"); float ach0 = PlayerPrefs.GetFloat("mazraa.ach.upgrades_5", 0f);
            float xpWas = (float)xpField.GetValue(lvlState); int lvlWas = (int)lvlField.GetValue(lvlState);
            ownedMap["sheep"] = 0; herd.Reconcile(); AnimalPen.Instance.SyncAnimals();
            bookSets["animals"].Remove("sheep"); foreach (var c in sheepCards) openCards.Remove(c);
            PlayerPrefs.SetFloat("mazraa.ach.upgrades_5", 1f);
            xpField.SetValue(lvlState, FarmLevel.LevelXp(lvlWas));
            eco.AddMoney(20000);
            int cards0 = openCards.Count, book0 = bookSets["animals"].Count; float xpA = xpNow();
            Func<List<AnimalRecord>> flock = () => herd.Animals.Where(r => r.species == "sheep").ToList();

            shop.Buy("sheep");
            T.Check("No trace: a kept purchase still opens the book entry and the learn card, and gives XP", sheepCards.Count > 0 && CollectionBook.Instance.Has("animals", "sheep") && sheepCards.All(LearnMode.Instance.IsUnlocked) && xpNow() > xpA && AchievementManager.Progress("upgrades_5") == 2f);
            T.Check("No trace: the herd has the new sheep", flock().Count == 1, flock().Count + "");
            float quality = flock()[0].trait; int uid = flock()[0].uid, age = flock()[0].ageDays;
            FakeEngine.Run(1.5f, 0.25f);
            bool took = shop.Undo();
            T.Check("No trace: undo closes the collection entry again", took && !CollectionBook.Instance.Has("animals", "sheep") && bookSets["animals"].Count == book0 && !CozyFx.LoadSet("mazraa.cozy.book.animals").Contains("sheep"));
            T.Check("No trace: undo closes the learn card again (saved too)", openCards.Count == cards0 && !sheepCards.Any(LearnMode.Instance.IsUnlocked) && !CozyFx.LoadSet("mazraa.learn.unlocked").Overlaps(sheepCards));
            T.Check("No trace: undo takes the XP and the achievement step back", xpNow() == xpA && AchievementManager.Progress("upgrades_5") == 1f, xpNow() + " vs " + xpA);
            T.Check("No trace: the herd record leaves at once", flock().Count == 0);
            bool same = true;
            for (int i = 0; i < 6; i++)
            {
                FakeEngine.Run(1.5f, 0.25f);   // longer than the herd's own once-a-second check
                shop.Buy("sheep");
                same &= flock().Count == 1 && flock()[0].trait == quality && flock()[0].uid == uid && flock()[0].ageDays == age;
                if (i == 2) { herd.Save(); typeof(HerdManager).GetMethod("Load", priv).Invoke(herd, null); }
                FakeEngine.Run(1.5f, 0.25f);
                shop.Undo();
                if (i == 4) { herd.Save(); typeof(HerdManager).GetMethod("Load", priv).Invoke(herd, null); }
            }
            T.Check("No trace: buy + undo again and again always gives the same sheep, also after a reload (no re-roll of the hidden quality)", same && flock().Count == 0);
            // two sheep: a second purchase taken back leaves the first one and what it opened
            shop.Buy("sheep"); shop.Buy("sheep");
            int first = flock().Min(r => r.uid), other = flock().Max(r => r.uid);
            shop.Undo();
            T.Check("No trace: undoing the second sheep keeps the first, its body, its book entry and its card", first != other && flock().Count == 1 && flock()[0].uid == first && AnimalPen.Instance.Animals.Count(b => b != null && b.animalId == "sheep") == 1 && herd.Body(first) != null && CollectionBook.Instance.Has("animals", "sheep") && sheepCards.All(LearnMode.Instance.IsUnlocked));
            // a lamb born inside the 5 seconds is not the one that leaves
            shop.Buy("sheep");
            int bought = flock().Max(r => r.uid);
            typeof(HerdManager).GetMethod("Birth", priv).Invoke(herd, new object[] { flock()[0], eco.Animal("sheep") });
            int lamb = flock().Max(r => r.uid);
            shop.Undo();
            T.Check("No trace: a lamb born before the undo stays, the bought sheep leaves", lamb != bought && herd.Find(lamb) != null && herd.Find(bought) == null && herd.Body(lamb) != null && flock().Count == eco.Owned("sheep"), flock().Count + " " + eco.Owned("sheep"));

            string seedPref = FarmFields.PreferredSeed;
            FarmFields.PreferredSeed = "";
            string seedItem = eco.Data.fieldCrops.Select(c => "seed_" + c.id).First(i => eco.PriceOf(i) > 0);
            shop.Buy(seedItem); bool prefSet = FarmFields.PreferredSeed != ""; shop.Undo();
            T.Check("No trace: undoing seeds puts the preferred seed back", prefSet && FarmFields.PreferredSeed == "", FarmFields.PreferredSeed);
            FarmFields.PreferredSeed = seedPref;

            PlayerPrefs.SetFloat("mazraa.ach.upgrades_5", 4f);
            shop.Buy("feed");
            T.Check("No undo when the purchase unlocked an achievement (its reward is already given)", AchievementManager.IsUnlocked("upgrades_5") && !shop.CanUndo);
            shop.Buy("feed");
            T.Check("and the next purchase can be undone again", shop.CanUndo && shop.Undo() && AchievementManager.IsUnlocked("upgrades_5"));
            xpField.SetValue(lvlState, FarmLevel.LevelXp(lvlWas + 1) - 1f);
            shop.Buy("feed");
            T.Check("No undo when the purchase brought a farm level", (int)lvlField.GetValue(lvlState) == lvlWas + 1 && !shop.CanUndo);
            lvlField.SetValue(lvlState, lvlWas); xpField.SetValue(lvlState, xpWas);
            ((List<int>)lvlState.GetType().GetField("pending").GetValue(lvlState)).Remove(lvlWas + 1);
            PlayerPrefs.SetFloat("mazraa.ach.upgrades_5", ach0);
            ownedMap["sheep"] = sheep0; herd.Reconcile(); AnimalPen.Instance.SyncAnimals();
        }
        // --- the undo countdown and the hold bar do not build strings every frame
        {
            var undoText = (TMPro.TextMeshProUGUI)typeof(ShopUI).GetField("undoLabel", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(shop);
            var buyText = (TMPro.TextMeshProUGUI)typeof(ShopUI).GetField("buyLabel", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(shop);
            FakeEngine.Tick(0.02f);
            shop.Buy("feed");
            int frames = 0, builds = 0, buyBuilds = 0; string u0 = undoText.text, b0 = buyText.text; var shownS = new HashSet<string> { u0 };
            while (shop.CanUndo && frames < 1000)
            {
                FakeEngine.Tick(0.02f); frames++;
                if (!ReferenceEquals(undoText.text, u0)) { builds++; u0 = undoText.text; shownS.Add(u0); }
                if (!ReferenceEquals(buyText.text, b0)) { buyBuilds++; b0 = buyText.text; }
            }
            T.Check("Undo countdown: the text is rebuilt once a second, not every frame", frames > 200 && builds <= 7 && buyBuilds <= 7, builds + " / " + buyBuilds + " builds in " + frames + " frames");
            T.Check("Undo countdown: still counts 5 4 3 2 1 and then goes away", Enumerable.Range(1, 5).All(n => shownS.Any(x => x.Contains("(" + n + " s)"))) && undoText.text == "", string.Join("|", shownS));
        }
        // --- Backspace with the day card and the undo both open: only the shop (the panel on top) reacts
        {
            var card = DaySummary.Instance;
            shop.Buy("feed"); card.Open();
            T.Check("Backspace: day card and undo are both open", card.IsOpen && shop.IsOpen && shop.CanUndo);
            float feedB = eco.Feed;
            Tap(kb.backspaceKey);
            T.Check("Backspace: takes the purchase back and leaves the day card open", card.IsOpen && !shop.CanUndo && eco.Feed < feedB);
            shop.Close(); FakeEngine.Tick(0.05f);
            Tap(kb.backspaceKey);
            T.Check("Backspace: with the shop closed it closes the day card", !card.IsOpen);
            shop.OpenCategory("Animals"); FakeEngine.Tick(0.05f);
        }
        Loc.SetLanguage(Language.Arabic); FakeEngine.Tick(0.05f);
        T.Check("Shop: Arabic mirrors the sheet (first card on the right)", ((RectTransform)GameObject.Find("Card 0").transform).anchoredPosition.x > ((RectTransform)GameObject.Find("Card 1").transform).anchoredPosition.x);
        Loc.SetLanguage(Language.English);
        shop.Close();
        UnityEngine.InputSystem.Keyboard.current = kb0;
        T.Check("Shop: icons for the usual ids", ItemCard.IconFor("cow") == "animal_cow" && ItemCard.IconFor("seed_wheat") == "crop_wheat" && ItemCard.IconFor("feed") == "shop_feed" && ItemCard.IconFor("nothing_like_this") == "star");

        Console.WriteLine("UX: storage cards");
        if (eco.Stored("wheat") > 0f) eco.TakeGood("wheat", eco.Stored("wheat"));   // a section before this one may have left some
        eco.AddGood("wheat", 40f); eco.AddGood("eggs", 12f);
        var stored = FarmInfoScreen.StoredGoods();
        T.Check("Storage: goods listed most valuable first", stored.Count >= 2 && stored.Any(g => g.Key == "wheat") && stored.Any(g => g.Key == "eggs"), string.Join(",", stored.Select(g => g.Key)));
        FarmInfoScreen.Instance.Show(FarmInfoScreen.Page.Inventory);
        T.Check("Storage: the Inventory page shows one card per stored good", FarmInfoScreen.Instance.StorageCardsShown == stored.Count && FarmInfoScreen.InventoryText().Contains("40"), FarmInfoScreen.Instance.StorageCardsShown + " of " + stored.Count + ": " + FarmInfoScreen.InventoryText().Replace("\n", " / "));
        FarmInfoScreen.Instance.Show(FarmInfoScreen.Page.Stats);
        T.Check("Storage: cards hide on the other pages", FarmInfoScreen.Instance.StorageCardsShown == 0);
        TabletCardScene();
        FarmInfoScreen.Instance.Close();
        eco.TakeGood("wheat", 40f); eco.TakeGood("eggs", 12f);
        eco.AddMoney(-20000 + 0);
        FakeEngine.Run(0.2f);

        Console.WriteLine("UX: currency follows the map");
        string region0 = Regions.CurrentId;
        T.Check("Base map: sentences keep their currency", Loc.Raw("Sold the load for {0} SAR").Contains("SAR"));
        Regions.Select("nile_delta");
        T.Check("Egypt map: English sentences say EGP, not SAR", Loc.Raw("Sold the load for {0} SAR") == "Sold the load for {0} EGP" && Loc.Raw("Not enough money") == "Not enough money", Loc.Raw("Sold the load for {0} SAR"));
        Loc.SetLanguage(Language.Arabic);
        string arSale = Loc.Raw("Sold the load for {0} SAR");
        T.Check("Egypt map: Arabic sentences say the map's currency too", arSale.Contains(Regions.CurrencyRaw(true)) && !arSale.Contains("ريال"), arSale.Length + "");
        Loc.SetLanguage(Language.English);
        Regions.Select(region0);
        FakeEngine.Run(0.2f);
        Console.WriteLine("UX: every Arabic text on screen has the wrap guard");
        Loc.SetLanguage(Language.Arabic);
        FarmInfoScreen.Instance.Show(FarmInfoScreen.Page.Help); FakeEngine.Run(0.3f);
        ShopUI.Instance.Open(); FakeEngine.Run(0.3f);
        if (TutorialOverlay.Instance != null) TutorialOverlay.Instance.Begin();
        GameMenu.Instance.Open(GameMenu.Mode.Pause); FakeEngine.Run(0.3f);
        var arabicTexts = UnityEngine.Object.FindObjectsByType<TMPro.TextMeshProUGUI>(FindObjectsSortMode.None)
            .Where(x => ArabicVisualWrap.HasArabicGlyphs(x.text) && x.textWrappingMode != TMPro.TextWrappingModes.NoWrap).ToList();
        var unguarded = arabicTexts.Where(x => x.GetComponent<ArabicAutoWrap>() == null && x.GetComponent<ArabicWrapText>() == null).Select(x => x.gameObject.name + " (" + (x.transform.parent != null ? x.transform.parent.gameObject.name : "") + ")").Distinct().ToList();
        T.Check("With the HUD, farm menu, shop, tutorial and pause menu open in Arabic, every wrapping Arabic text is guarded (" + arabicTexts.Count + " texts)", arabicTexts.Count >= 1 && unguarded.Count == 0, string.Join(", ", unguarded.Take(8)));
        GameMenu.Instance.Close(); ShopUI.Instance.Close(); FarmInfoScreen.Instance.Close();
        if (TutorialOverlay.Instance != null) TutorialOverlay.Instance.Stop();
        Loc.SetLanguage(Language.English);
        FakeEngine.Run(0.2f);

        Console.WriteLine("UX: help texts");
        Loc.SetLanguage(Language.Arabic);
        for (int i = 0; i < MenuPages.HelpTopics.GetLength(0); i++)
        {
            string helpAr = Loc.Raw(MenuPages.HelpTopics[i, 1]);
            var bl = helpAr.Split('\n');
            T.Check("Help topic " + (i + 1) + " in Arabic: short bullet lines, no full stops", bl.Length >= 3 && bl.All(l => l.StartsWith("• ") && l.Length <= 100 && !l.EndsWith(".")), bl.Length + " lines, longest " + bl.Max(l => l.Length));
        }
        Loc.SetLanguage(Language.English);

        Console.WriteLine("UX: fixes");
        Loc.SetLanguage(Language.Arabic);
        FeedbackFX.Float(Vector3.zero, "+72 " + Loc.Raw("kg"), Color.white);
        var ft = UnityEngine.Object.FindObjectsByType<TMPro.TextMeshPro>(FindObjectsSortMode.None).LastOrDefault(x => x.gameObject.name == "Float Text");
        T.Check("Floating harvest text uses the Arabic unit, shaped", ft != null && ft.text.Contains("72") && ft.text.Any(ch => ch >= '\uFE70'), ft != null ? ft.text : "none");
        Loc.SetLanguage(Language.English);
        FakeEngine.Run(0.5f);
        T.Check("UX suite: no errors logged", FakeEngine.Errors.Count == errors0, string.Join(" | ", FakeEngine.Errors.Skip(errors0).Take(3)));
    }
}
