#if UNITY_5_3_OR_NEWER
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Scenario "first_hour": a beginner's first hour, only through keys and mouse. No teleport, no money or goods by script: what cannot be
/// reached or done stops that goal and is reported. Writes a timeline (minute, goal, money) and how long nothing happened: the pacing evidence.</summary>
public partial class SladePlaytest
{
    private bool onlyLikeAPerson;
    private float hourStart, lastReward, longestGap, waited; private int goalsDone; private string gapGoal = "";
    private string Clock => ((Time.time - hourStart) / 60f).ToString("F1") + " min";

    private IEnumerator FirstHour(float minutes)
    {
        startAs = "New farmer"; onlyLikeAPerson = true;
        yield return NewFarm("najd", true);
        hourStart = Time.time; lastReward = Time.time;
        yield return Step("hour_controls_tutorial", 400f, LearnControls());
        yield return Step("hour_play", 2700f, PlayGoals(minutes * 60f));
        yield return Step("hour_save", 120f, SaveBody()); yield return Step("hour_load", 420f, LoadBody());
        onlyLikeAPerson = false; startAs = "Farm manager";
    }

    /// <summary>Does what the controls card asks, with the keys it shows.</summary>
    private IEnumerator LearnControls()
    {
        Fast(); var c = ControlsTutorial.Instance; if (c == null || !c.Running) { Note("no controls tutorial"); yield break; }
        for (int n = 0; n < 26 && c.Running; n++)
        {
            var s = c.Step; float t0 = Time.time;
            yield return Shot("learn_" + s, 2);
            switch (s)
            {
                case ControlsTutorial.StepId.Look: for (int i = 0; i < 40; i++) { MouseMove(new Vector2(Mathf.Sin(i * 0.3f) * 40f, 0f)); yield return null; } break;
                case ControlsTutorial.StepId.Walk: Hold(Key.S, true); yield return Game(2f); ReleaseAll(); Hold(Key.W, true); yield return Game(2f); ReleaseAll(); break;
                case ControlsTutorial.StepId.Sprint: Hold(Key.W, true); Hold(Key.LeftShift, true); yield return Game(2.5f); ReleaseAll(); break;
                case ControlsTutorial.StepId.Jump: yield return Press(Key.Space, 2); break;
                case ControlsTutorial.StepId.View: yield return Press(Key.V); yield return Game(1f); yield return Shot("learn_third_person"); yield return Press(Key.V); break;
                case ControlsTutorial.StepId.Map: yield return Tap(Key.N, 0.6f); yield return Shot("learn_map"); yield return Tap(Key.N, 0.4f); yield return CloseAll(); break;
                case ControlsTutorial.StepId.Interact: yield return Use(Nearest<WellController>(Body.position), "well"); break;
                case ControlsTutorial.StepId.EnterVehicle: yield return Use(Tractor.Instance, "tractor"); yield return Film("first_vehicle"); break;
                case ControlsTutorial.StepId.Drive: Hold(Key.W, true); yield return Game(3f); ReleaseAll(); break;
                case ControlsTutorial.StepId.Brake: Hold(Key.W, true); yield return Game(1.5f); Hold(Key.W, false); Hold(Key.Space, true); yield return Game(2f); ReleaseAll(); break;
                case ControlsTutorial.StepId.ExitVehicle: yield return Press(Key.E); yield return Game(0.5f); break;
            }
            yield return Game(1.5f);
            if (c.Running && c.Step == s && Time.time - t0 > 1f) { yield return Game(3f); if (c.Running && c.Step == s) { Expect(false, "the card stays on '" + s + "' although it was done"); yield return Press(Key.Enter); yield return Game(1f); } }
        }
        if (Vehicle.Current != null) { yield return Press(Key.E); yield return Game(0.5f); }
        Expect(!c.Running, "the controls tutorial did not end"); Note("controls learned after " + Clock);
        yield return Shot("learn_done");
    }

    private static string GoalId() { var m = MissionManager.Instance; return m != null && m.Current != null ? m.Current.id : ""; }

    private IEnumerator PlayGoals(float seconds)
    {
        var m = MissionManager.Instance; Need(m != null, "no missions"); var tries = new Dictionary<string, int>(); int done = m.DoneCount;
        Note(Clock + ": money " + Money + ", goal " + MissionManager.Title(m.Current)); int day = WorldClock.Instance.Day;
        while (Time.time - hourStart < seconds)
        {
            if (WorldClock.Instance.Day != day) { day = WorldClock.Instance.Day; Note(Clock + ": day " + day + ", money " + Money); }
            if (DayNightCycle.Instance != null && DayNightCycle.Instance.IsNight && Vehicle.Current == null) { yield return CloseAll(); yield return Press(Key.Z); yield return Film("night"); yield return Shot("hour_morning", 4); yield return Press(Key.Backspace); yield return Game(1f); }
            // like a player: the first open goal, else one of the "also open" ones; a goal that failed three times is put aside
            MissionDef g = null; foreach (var o in m.Open) { int k; tries.TryGetValue(o.id, out k); if (k < 3) { g = o; break; } }
            if (g == null)
            {
                if (m.AllDone || m.Open.Count == 0) { Note(Clock + ": no goal left"); break; }
                Note(Clock + ": every open goal is stuck: waiting"); yield return Game(60f); waited += 60f; tries.Clear(); continue;
            }
            int t; tries.TryGetValue(g.id, out t); float p0 = m.ProgressOf(g); float t0 = Time.time;
            yield return Guard(DoGoal(g), "goal " + g.id);
            ReleaseAll(); if (UiOpen || GameMenu.IsOpen) yield return CloseAll();
            yield return Game(0.5f);
            if (m.DoneCount > done)
            {
                goalsDone += m.DoneCount - done; done = m.DoneCount; float gap = Time.time - lastReward; if (gap > longestGap) { longestGap = gap; gapGoal = g.id; } lastReward = Time.time;
                Note(Clock + ": done '" + MissionManager.Title(g) + "' in " + ((Time.time - t0) / 60f).ToString("F1") + " min, money " + Money + ", " + done + " goals");
                if (CutsceneDirector.Busy) yield return Film("goal_" + g.id);
                yield return Shot("hour_" + done.ToString("00") + "_" + g.id, 3);
            }
            else if (m.ProgressOf(g) <= p0 + 0.001f) tries[g.id] = t + 1;
            if (m.ProgressOf(g) <= p0 + 0.001f && t == 2) { Note(Clock + ": gave up for now on '" + MissionManager.Title(g) + "' (" + m.ProgressOf(g) + "/" + g.target + "), last trouble: " + trouble); yield return Shot("hour_stuck_" + g.id, 3); }
        }
        Note("first hour: " + goalsDone + " goals in " + Clock + ", money " + Money + ", day " + WorldClock.Instance.Day + ", longest time without a finished goal " + (longestGap / 60f).ToString("F1") + " min (" + gapGoal + "), walked " + (walkedSeconds / 60f).ToString("F1") + " min, waited " + (waited / 60f).ToString("F1") + " min");
        Expect(goalsDone >= 5, "only " + goalsDone + " goals done in the first hour");
        Expect(longestGap < 600f, "nothing was finished for " + (longestGap / 60f).ToString("F0") + " minutes (" + gapGoal + ")");
    }

    /// <summary>Runs a part of a step; its StepFail does not end the step but is kept as the trouble of this try.</summary>
    private string trouble = "";
    private IEnumerator Guard(IEnumerator body, string what)
    {
        var stack = new Stack<IEnumerator>(); stack.Push(body);
        while (stack.Count > 0)
        {
            object cur = null; bool moved;
            try { var top = stack.Peek(); moved = top.MoveNext(); if (moved) cur = top.Current; }
            catch (StepFail e) { trouble = what + ": " + e.Message; Note(trouble); break; }
            if (!moved) { stack.Pop(); continue; }
            var inner = cur as IEnumerator; if (inner != null) { stack.Push(inner); continue; }
            yield return cur;
        }
        ReleaseAll();
    }

    private IEnumerator OnFoot() { if (Vehicle.Current != null) { Hold(Key.Space, true); yield return Game(2f); ReleaseAll(); yield return Press(Key.E); yield return Game(1f); } }
    private IEnumerator WaitABit(float s) { Pace(0.05f, 60); yield return Game(s); waited += s; }

    private IEnumerator DoGoal(MissionDef g)
    {
        Fast();
        switch (g.type)
        {
            case "startWell": yield return OnFoot(); yield return Use(Nearest<WellController>(Body.position, w => !w.IsRunning), "well"); break;
            case "optimize": case "healthyGreenhouse": case "allHealthy":
                yield return OnFoot();
                foreach (var s in FindObjectsByType<ControllStation>(FindObjectsSortMode.None))
                {
                    yield return Guard(Use(s, "control station"), "station"); if (!UiOpen) continue;
                    yield return Real(0.3f); yield return TuneRows(); yield return CloseAll(); yield return Game(1f);
                    var house = s.GetComponentInParent<GreenhouseManager>(); if (house != null && !house.Water.Sim.AllAlive) { yield return Guard(Use(SpotOf(house, WaterPart.Panel, -1), "water panel"), "water"); if (UiOpen) yield return Guard(WaterByHand(null), "water"); yield return CloseAll(); }
                }
                break;
            case "harvestKg":
            {
                yield return OnFoot(); int n = 0;
                for (int i = 0; i < 12; i++)
                {
                    var bed = Nearest<Cropbed>(Body.position, b => b.IsReadyToHarvest); if (bed == null) break;
                    yield return Use(bed, "ripe bed"); yield return Game(0.4f); n++; if (CutsceneDirector.Busy) yield return Film("harvest");
                }
                if (n == 0) yield return WaitABit(20f);
                break;
            }
            case "plantField": yield return OnFoot(); yield return FieldByHand(false); break;
            case "harvestField":
            {
                yield return OnFoot(); bool ripe = false; foreach (var f in FarmFields.Instance.Fields) if (FarmSim.Summarize(f).ripe > 0) ripe = true;
                if (ripe) yield return FieldByHand(true); else yield return WaitABit(40f);
                break;
            }
            case "tractorPlow": case "tractorWork": case "tractorHarvest":
            {
                var tr = Tractor.Instance; Need(tr != null, "no tractor");
                if (Vehicle.Current != tr) { yield return OnFoot(); yield return Use(tr, "tractor"); yield return Until(() => Vehicle.Current == tr, 10f, "sitting in the tractor"); if (CutsceneDirector.Busy) yield return Film("tractor"); }
                foreach (var f in FarmFields.Instance.Fields)
                {
                    Vector3 fw = f.Rotation * Vector3.forward * (f.depth * 0.5f + 3f); int c0 = FarmTools.CellsWorked;
                    yield return Drive(f.center - fw, 4f, 45f); if (!tr.ImplementLowered) { yield return Press(Key.V); yield return Game(0.5f); }
                    yield return Drive(f.center + fw, 4f, 30f, 4f); if (tr.ImplementLowered) yield return Press(Key.V);
                    Note(f.name + ": " + (FarmTools.CellsWorked - c0) + " of " + f.Cells + " cells in one pass" + (FarmTools.LastBlocked != null ? ", " + FarmTools.LastBlocked : ""));
                }
                break;
            }
            case "enterVehicle": yield return OnFoot(); yield return Use(FarmTruck.Instance, "truck"); yield return Game(1f); if (CutsceneDirector.Busy) yield return Film("truck"); break;
            case "loadKg": yield return TruckTo(DeliveryZone.LoadingBay.transform.position, "loading bay"); break;
            case "deliverKg": case "earnMoney": case "completeContract":
                if (g.type == "completeContract" && MarketManager.Instance.Contracts.Count == 0) { yield return OnFoot(); Info.Show(FarmInfoScreen.Page.Contracts); yield return Real(0.4f); yield return Tap(Key.Enter, 0.4f); yield return Shot("hour_contracts"); yield return CloseAll(); }
                if (EconomyManager.Instance.StorageWeight > 5f || FarmTruck.Instance.CargoWeight > 1f) { yield return TruckTo(DeliveryZone.LoadingBay.transform.position, "loading bay"); yield return TruckTo(DeliveryZone.Market.transform.position, "market"); }
                else { MissionDef h = new MissionDef { id = "harvest_for_" + g.id, type = "harvestKg" }; yield return DoGoal(h); }
                break;
            case "buyFeed": yield return BuyLikeAPerson("feed"); break;
            case "buyAnimal": yield return BuyLikeAPerson("chicken"); break;
            case "buyUpgrade": yield return BuyLikeAPerson("truck", "growth", "upgrade"); break;
            case "collectProducts": yield return OnFoot(); yield return Use(Nearest<PenCrate>(Body.position), "pen crate"); yield return WaitABit(15f); break;
            case "cleanPen": yield return OnFoot(); yield return Use(Nearest<PenTask>(Body.position, t => t.kind == PenTaskKind.Clean), "barn door"); break;
            default:
            {   // a goal this robot does not know: go where the orange marker points and press E
                var find = typeof(ObjectiveMarker).GetMethod("FindTarget", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static); Transform to = null;
                if (find != null) { try { to = find.Invoke(null, new object[] { 0f }) as Transform; } catch (Exception) { } }
                if (to == null) { Note("goal type '" + g.type + "' has no marker: a player does not know where to go"); yield return WaitABit(30f); break; }
                yield return OnFoot(); yield return Walk(to.position, 2.5f, 90f); var p = to.position + Vector3.up; yield return Aim(() => p, 2f, 40); yield return Press(Key.E); yield return Game(1f);
                break;
            }
        }
    }

    private IEnumerator TruckTo(Vector3 to, string name)
    {
        var t = FarmTruck.Instance; Need(t != null, "no truck");
        if (Vehicle.Current != t) { yield return OnFoot(); yield return Use(t, "truck"); yield return Until(() => Vehicle.Current == t, 10f, "sitting in the truck"); if (CutsceneDirector.Busy) yield return Film("truck"); }
        yield return Drive(to, 4f, 30f + Flat(t.transform.position, to) * 0.6f, 10f); Need(driveOk, "the truck did not get to the " + name + ", " + Flat(Body.position, to).ToString("F0") + " m left"); yield return Game(2.5f);
    }

    /// <summary>Work patches with [E]: hoe and sow, or harvest what is ripe.</summary>
    private IEnumerator FieldByHand(bool harvest)
    {
        FarmField f = null; foreach (var x in FarmFields.Instance.Fields) { var s = FarmSim.Summarize(x); if (harvest ? s.ripe > 0 : s.sown < s.cells) { f = x; break; } }
        Need(f != null, "no field to work"); int worked = 0;
        for (int i = 0; i < f.Cells && worked < 10; i += harvest ? 1 : 3)
        {
            if (harvest && !FarmSim.Ripe(f, i)) continue; if (!harvest && f.G(i) == Ground.Sown) continue;
            Vector3 p = f.CellCenter(i); yield return Walk(p, 1.8f, 30f); yield return Aim(() => p, 2f, 40); yield return Frames(3);
            for (int e = 0; e < 2; e++) { int v = f.Version; if (InteractionController.CurrentPrompt == null) break; yield return Press(Key.E); yield return Game(0.5f); if (f.Version == v) break; worked++; }
        }
        Need(worked > 0, "no patch of the field answered to [E], prompt: " + (InteractionController.CurrentPrompt ?? "none")); Note(Clock + ": " + worked + " patches by hand");
    }

    private IEnumerator BuyLikeAPerson(params string[] idParts)
    {
        yield return OnFoot(); var shop = ShopUI.Instance; yield return Use(Nearest<ShopStall>(Body.position), "farm shop"); Need(shop != null && shop.IsOpen, "the shop did not open"); yield return Real(0.3f); if (shop.Choosing) yield return Tap(Key.Enter, 0.3f);
        var eco = EconomyManager.Instance;
        for (int p = 0; p < shop.PageCount; p++)
        {
            var ids = ShopIds(shop);
            for (int i = 0; i < ids.Count; i++)
            {
                if (!Array.Exists(idParts, x => ids[i].ToLowerInvariant().Contains(x))) continue;
                for (int n = 0; n < 12 && shop.SelectedRow != i; n++) yield return Press(shop.SelectedRow < i != Loc.IsArabic ? Key.RightArrow : Key.LeftArrow);
                int m0 = Money; float t0 = Time.realtimeSinceStartup; Hold(Key.Enter, true); while (Money == m0 && Time.realtimeSinceStartup - t0 < 1.5f) yield return null; Hold(Key.Enter, false); yield return Real(0.3f);
                if (Money < m0) { Note(Clock + ": bought " + ids[i] + " for " + (m0 - Money)); yield return CloseAll(); yield break; }
                trouble = ids[i] + " cannot be bought with " + Money;
            }
            yield return Tap(Key.PageDown, 0.2f);
        }
        yield return CloseAll(); Fail("could not buy " + string.Join("/", idParts) + ": " + trouble);
    }
}
#endif
