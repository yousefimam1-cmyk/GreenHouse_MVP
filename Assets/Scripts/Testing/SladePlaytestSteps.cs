#if UNITY_5_3_OR_NEWER
using System;
using System.Collections;
using System.Collections.Generic;
using StarterAssets;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>What the robot plays. Add a scenario: a case in Scenario(). See SladePlaytest for the runner.</summary>
public partial class SladePlaytest
{
    private IEnumerator Scenario(string s)
    {
        StartPlots.On = s == "smoke" || s == "start" || s.StartsWith("tour") || s.StartsWith("ui");   // the other scenarios work the fields from bare soil
        switch (s)
        {
            case "start":      // the first ten minutes on the prepared plots
                startAs = "New farmer"; yield return ToMainMenu(false); yield return NewFarm("najd", false); yield return Step("first_day_card", 120f, CardBody()); yield return Step("first_ten_minutes", 1500f, StartBody()); break;
            case "fieldlook": case "fieldlook_delta":   // a hectare in strips of every state, the combine and the plough at work, dry and wet wheel marks
                Dlc.Provider = id => true; yield return ToMainMenu(false); yield return NewFarm(s == "fieldlook" ? "najd" : "nile_delta", false); yield return Step("first_day_card", 120f, CardBody()); yield return Step("field_look", 1500f, FieldLookBody()); break;
            case "look8": case "look8_delta": if (s == "look8_delta") Dlc.Provider = id => true; yield return ToMainMenu(false); yield return NewFarm(s == "look8" ? "najd" : "nile_delta", false); yield return Step("first_day_card", 120f, CardBody()); yield return Step(s, 1500f, Look8Body()); break;
            case "light": case "light_delta": if (s == "light_delta") Dlc.Provider = id => true; yield return ToMainMenu(false); yield return NewFarm(s == "light" ? "najd" : "nile_delta", false); yield return Step("first_day_card", 120f, CardBody()); yield return Step(s, 3600f, LightBody()); break;
            case "look": yield return Step("look", 300f, LookBody()); break;
            case "lookdiag":   // what materials, lights and volumes really are (look_*.txt) + lighting A/B pictures
                yield return Step("lookdiag_title", 420f, LookDiagTitle()); yield return Step("main_menu", 120f, MainMenuBody()); yield return NewFarm("najd", false); yield return Step("lookdiag", 900f, LookDiagBody()); break;
            case "grounddiag": yield return ToMainMenu(false); yield return NewFarm("najd", false); yield return Step("grounddiag", 900f, GroundDiagBody()); break;
            case "loaddiag2": yield return ToMainMenu(false); yield return NewFarm("najd", false); yield return Step("loaddiag2", 1500f, LoadDiag2Body()); break;
            case "loaddiag3": yield return ToMainMenu(false); yield return NewFarm("najd", false); yield return Step("loaddiag3", 900f, LoadDiag3Body()); break;
            case "loaddiag4": yield return ToMainMenu(false); yield return NewFarm("najd", false); yield return Step("loaddiag4", 900f, LoadDiag4Body()); break;
            case "loaddiag": yield return ToMainMenu(false); yield return NewFarm("najd", false); yield return Step("loaddiag", 900f, LoadDiagBody()); break;
            case "probe": case "probe_fields": yield return Step("probe", 900f, ProbeBody()); break;
            case "perf":       // cost of every script in the real engine, memory, mornings
                yield return ToMainMenu(false); yield return NewFarm("najd", false); if (UiOpen) yield return CloseAll();
                yield return Step("first_day_card", 120f, CardBody()); yield return Step("perf", 900f, PerfBody()); break;
            case "smoke":      // menus, arrival film, first day, save + load
                yield return ToMainMenu(true); yield return NewFarm("najd", true); yield return FirstDay(); yield return SaveLoad(); yield return Step("greenhouse_look", 600f, GreenhouseLookBody()); break;
            case "farm":       // well, greenhouse, hand and tractor field work, harvest, sell
                yield return ToMainMenu(false); yield return NewFarm("najd", false); yield return FirstDay(); yield return FieldWorkSteps(); yield return DriveAndSell(); yield return Step("combine_full_field", 1500f, CombineFullBody()); break;
            case "ui":         // shop, panels, every farm tab, every settings page, the other language
                yield return ToMainMenu(true); yield return NewFarm("najd", false); yield return Shop(); yield return Panels(); yield return MenuPagesAll();
                yield return Step("other_language", 600f, LanguageBody()); break;
            case "ui_delta":   // the same pages on the Egypt map (Arabic there is Egyptian)
                Dlc.Provider = id => true; yield return ToMainMenu(true); yield return NewFarm("nile_delta", false); yield return Shop(); yield return Panels(); yield return MenuPagesAll(); break;
            case "world":      // animals, day / night, weather, places, object checks
                yield return ToMainMenu(false); yield return NewFarm("najd", false); yield return Step("animals", 420f, AnimalBody());
                yield return Step("day_night", 400f, NightBody()); yield return Step("weather", 420f, WeatherBody()); yield return Step("places", 1200f, PlacesBody()); break;
            case "delta":      // the Egypt map
                Dlc.Provider = id => true;   // the paid map, unlocked for this test process only
                yield return ToMainMenu(false); yield return NewFarm("nile_delta", true); yield return Step("delta_currency", 240f, DeltaBody()); yield return Step("places", 1200f, PlacesBody()); break;
            case "clip_walk": case "clip_greenhouse": case "clip_tractor": case "clip_day": case "clip_night": case "clip_rain": case "clip_storm": case "clip_truck":   // 60 fps gameplay footage
                yield return ToMainMenu(false); yield return NewFarm("najd", false); if (UiOpen) yield return CloseAll();
                yield return Step("first_day_card", 120f, CardBody()); yield return Clips(s); break;
            case "load_save": yield return ToMainMenu(false); yield return NewFarm("najd", false); yield return Step("first_day_card", 120f, CardBody()); yield return Step("start_the_well", 240f, WellBody()); yield return Step("load_and_save", 1500f, LoadSaveBody()); break;
            case "first_hour": yield return ToMainMenu(false); yield return FirstHour(60f); break;
            case "farm7": yield return ToMainMenu(false); yield return NewFarm("najd", false); yield return Step("first_day_card", 120f, CardBody()); yield return Step("map_and_pallet", 900f, MapPalletBody()); break;
            case "fields": yield return ToMainMenu(false); yield return NewFarm("najd", false); yield return Step("first_day_card", 120f, CardBody()); yield return Step("field_chain", 2400f, FieldsBody()); break;
            case "combine": yield return ToMainMenu(false); yield return NewFarm("najd", false); yield return Step("first_day_card", 120f, CardBody()); yield return Step("combine_field", 900f, CombineBody()); break;
            case "cars": yield return ToMainMenu(false); yield return NewFarm("najd", false); yield return Step("first_day_card", 120f, CardBody()); yield return Step("combine_field", 900f, CombineBody()); yield return Step("car_park", 1500f, CarParkBody()); break;
            case "people": yield return ToMainMenu(false); yield return NewFarm("najd", false); yield return Step("first_day_card", 120f, CardBody()); yield return Step("people_close", 1500f, PeopleBody()); yield return Step("villagers", 500f, VillagersBody("old_village")); yield return Step("townspeople", 500f, VillagersBody("town")); break;
            case "people_delta": Dlc.Provider = id => true; yield return ToMainMenu(false); yield return NewFarm("nile_delta", false); yield return Step("first_day_card", 120f, CardBody()); yield return Step("people_close", 1500f, PeopleBody()); yield return Step("villagers", 500f, VillagersBody("ezba")); yield return Step("village_souq", 500f, VillagersBody("village")); yield return Step("townspeople", 500f, VillagersBody("town")); break;
            case "borrow": yield return ToMainMenu(false); yield return NewFarm("najd", false); yield return Step("first_day_card", 120f, CardBody()); yield return Step("borrow", 900f, BorrowBody()); break;
            case "fuel": yield return ToMainMenu(false); yield return NewFarm("najd", false); yield return Step("first_day_card", 120f, CardBody()); yield return Step("fuel_najd", 600f, FuelBody()); break;
            case "fuel_delta": Dlc.Provider = id => true; yield return ToMainMenu(false); yield return NewFarm("nile_delta", false); yield return Step("first_day_card", 120f, CardBody()); yield return Step("fuel_delta", 600f, FuelBody()); break;
            case "vehicles": yield return ToMainMenu(false); yield return NewFarm("najd", false); yield return Step("first_day_card", 120f, CardBody()); yield return Step("drive_route_truck", 900f, RouteBody(FarmTruck.Instance, 12f)); yield return Step("drive_route_tractor", 900f, RouteBody(Tractor.Instance, 8f)); yield return Vehicles(false); break;
            case "tour": yield return ToMainMenu(false); yield return NewFarm("najd", false); yield return Step("first_day_card", 120f, CardBody()); yield return TourAll(); break;
            case "tour_delta": Dlc.Provider = id => true; yield return ToMainMenu(false); yield return NewFarm("nile_delta", false); yield return Step("first_day_card", 120f, CardBody()); yield return TourAll(); break;
            case "delta_views": Dlc.Provider = id => true; yield return ToMainMenu(false); yield return NewFarm("nile_delta", false); yield return Step("first_day_card", 120f, CardBody()); yield return Step("delta_views", 900f, DeltaViewsBody()); break;   // the barrage from the water, fields from the air, wheat in the low sun
            case "ride_play": yield return ToMainMenu(false); yield return NewFarm("najd", false); yield return Step("first_day_card", 120f, CardBody()); yield return Step("ride_play", 6000f, RidePlayBody()); yield return Step("ride_lost", 300f, RideLostBody()); yield return SaveLoad(); yield return Step("ride_loaded", 300f, RideLoadedBody()); break;
            case "unstuck": yield return ToMainMenu(false); yield return NewFarm("najd", false); yield return Step("first_day_card", 120f, CardBody()); yield return Step("unstuck", 2400f, UnstuckBody()); yield return Step("get_out", 120f, OnFoot()); yield return Step("trees", 2400f, TreeBody(false)); break;
            case "trees_delta": Dlc.Provider = id => true; yield return ToMainMenu(false); yield return NewFarm("nile_delta", false); yield return Step("first_day_card", 120f, CardBody()); yield return Step("trees", 2400f, TreeBody(true)); break;
            case "riding": case "riding_clips": yield return ToMainMenu(false); yield return NewFarm("najd", false); yield return Step("first_day_card", 120f, CardBody()); yield return Step(s, 6000f, RidingBody(s == "riding_clips")); break;
            case "loop": yield return ToMainMenu(false); yield return NewFarm("najd", false); yield return Step("first_day_card", 120f, CardBody()); yield return Loop(); break;   // reasons to come back (SladePlaytestLoop.cs)
            case "audit": case "audit_delta": if (s == "audit_delta") Dlc.Provider = id => true; yield return ToMainMenu(false); yield return NewFarm(s == "audit" ? "najd" : "nile_delta", false); yield return Step("first_day_card", 120f, CardBody()); yield return Step(s, 1500f, AuditBody()); if (s == "audit_delta") yield return Step("borrow", 900f, BorrowBody()); break;   // SladePlaytestAudit.cs
            case "smash": yield return ToMainMenu(false); yield return NewFarm("najd", false); yield return Step("first_day_card", 120f, CardBody()); yield return Step("smash", 900f, SmashBody()); break;   // fracture and soft body (SladePlaytestSmash.cs)
            case "party": yield return ToMainMenu(false); yield return NewFarm("najd", false); yield return Step("first_day_card", 120f, CardBody()); yield return Step("party_board", 300f, PartyBoard()); yield return Step("party_games", 3000f, PartyGames()); yield return Step("party_fun", 900f, PartyFun()); break;
            case "talk": case "talk_delta": if (s == "talk_delta") Dlc.Provider = id => true; yield return ToMainMenu(false); yield return NewFarm(s == "talk" ? "najd" : "nile_delta", false); yield return Step("first_day_card", 120f, CardBody()); yield return Talk(s == "talk_delta"); break;   // people and small meetings (SladePlaytestTalk.cs)
            case "houses_perf": case "houses_perf_delta": if (s == "houses_perf_delta") Dlc.Provider = id => true; yield return ToMainMenu(false); yield return NewFarm(s == "houses_perf" ? "najd" : "nile_delta", false); yield return Step("first_day_card", 120f, CardBody()); yield return Step(s, 1500f, HousePerf(s == "houses_perf" ? "najd" : "delta")); break;
            case "houses": case "houses_delta": if (s == "houses_delta") Dlc.Provider = id => true; yield return ToMainMenu(false); yield return NewFarm(s == "houses" ? "najd" : "nile_delta", false); yield return Step("first_day_card", 120f, CardBody()); yield return Step(s, 900f, HouseViews(s == "houses" ? "najd" : "delta")); break;
            case "homes": case "homes_delta": if (s == "homes_delta") Dlc.Provider = id => true; yield return ToMainMenu(false); yield return NewFarm(s == "homes" ? "najd" : "nile_delta", false); yield return Step("first_day_card", 120f, CardBody()); yield return Homes(s == "homes_delta"); break;   // a family in every house (SladePlaytestHomes.cs)
            case "walk_into": case "walk_into_delta": if (s == "walk_into_delta") Dlc.Provider = id => true; yield return ToMainMenu(false); yield return NewFarm(s == "walk_into" ? "najd" : "nile_delta", false); yield return Step("first_day_card", 120f, CardBody()); yield return Step("walk_into", 3600f, WalkIntoBody()); yield return Step("walk_people", 900f, WalkPeopleBody()); yield return Step("solid_reach", 2400f, SolidReachBody()); yield return Step("moves", 900f, MovesBody()); break;
            case "props7": case "props7_delta": if (s == "props7_delta") Dlc.Provider = id => true; yield return ToMainMenu(false); yield return NewFarm(s == "props7" ? "najd" : "nile_delta", false); yield return Step("first_day_card", 120f, CardBody()); yield return Step(s, 900f, PropsBody(s == "props7" ? "najd" : "delta")); break;
            case "moves_player": case "moves_people": yield return ToMainMenu(false); yield return NewFarm("najd", false); yield return Step("first_day_card", 120f, CardBody()); yield return Step(s, 2400f, MovesSeqBody(s == "moves_player")); break;   // people from the side (SladePlaytestMoves.cs)
            case "solid_dump": yield return ToMainMenu(false); yield return NewFarm("najd", false); yield return Step("solid_dump", 900f, SolidDumpBody()); break;
            case "solid": case "solid_delta": if (s == "solid_delta") Dlc.Provider = id => true; yield return ToMainMenu(false); yield return NewFarm(s == "solid" ? "najd" : "nile_delta", false); yield return Step("first_day_card", 120f, CardBody()); yield return Step("solid", 3600f, SolidBody()); yield return Step("solid_push", 2400f, SolidPushBody()); yield return Step("solid_reach", 2000f, SolidReachBody()); break;
            case "animals": yield return ToMainMenu(false); yield return NewFarm("najd", false); yield return Step("first_day_card", 120f, CardBody()); yield return Step("animals", 1500f, AnimalsBody(false)); break;
            case "animals_delta": Dlc.Provider = id => true; yield return ToMainMenu(false); yield return NewFarm("nile_delta", false); yield return Step("first_day_card", 120f, CardBody()); yield return Step("animals_delta", 1500f, AnimalsBody(true)); break;
            case "roadside": case "roadside_delta": if (s == "roadside_delta") Dlc.Provider = id => true; yield return ToMainMenu(false); yield return NewFarm(s == "roadside" ? "najd" : "nile_delta", false); yield return Step("first_day_card", 120f, CardBody()); yield return Step("roadside_things", 900f, RoadsideBody()); break;   // something to do everywhere (SladePlaytestRoadside.cs)
            case "sponsors": case "sponsors_delta": if (s == "sponsors_delta") Dlc.Provider = id => true; yield return ToMainMenu(false); yield return NewFarm(s == "sponsors" ? "najd" : "nile_delta", false); yield return Step("first_day_card", 120f, CardBody()); yield return Step("sponsor_places", 1500f, SponsorBody()); break;
            case "storm": yield return ToMainMenu(false); yield return NewFarm("najd", false); yield return Step("first_day_card", 120f, CardBody()); yield return Step("storm_and_rain", 700f, StormBody()); break;
            case "fx": case "fx_black": case "fx_black_a": case "fx_black_b": case "fx_black_c": case "fx_black_d": case "fx_black_e": case "fx_black_f": case "fx_black_g": case "fx_black_h": case "fx_delta":   // weather and effects close up; black frames counted with effects on and off
                Dlc.Provider = id => true; yield return ToMainMenu(false); yield return NewFarm(s == "fx_delta" ? "nile_delta" : "najd", false); yield return Step("first_day_card", 120f, CardBody());
                yield return Step(s, 1500f, s == "fx" ? FxBody() : s.StartsWith("fx_black") ? FxBlackBody() : FxDeltaBody()); break;
            case "night": yield return ToMainMenu(false); yield return NewFarm("najd", false); yield return Step("first_day_card", 120f, CardBody()); yield return Step("night", 700f, NightWalkBody()); break;
            case "build": yield return ToMainMenu(false); yield return NewFarm("najd", false); yield return Step("first_day_card", 120f, CardBody()); yield return Step("build_a_house", 1200f, BuildBody()); yield return Step("sample_houses", 500f, HousesBody()); break;
            case "craft": yield return ToMainMenu(false); yield return NewFarm("najd", false); yield return Step("first_day_card", 120f, CardBody()); yield return Step("gather_and_craft", 1200f, CraftBody()); break;
            case "trailer_najd_a": case "trailer_najd_b": case "trailer_najd_c": case "trailer_najd_d": case "trailer_najd_e": case "trailer_delta_a": case "trailer_delta_b": case "trailer_najd_f": case "trailer_najd_g": case "trailer_najd_h": case "trailer_najd_i": case "trailer_najd_j": case "trailer_delta_d": case "trailer_delta_e": case "trailer_delta_f": case "trailer_delta_c": yield return TrailerBody(s); break;   // planned camera moves for the trailer
            case "film_ride": case "film_dunes": case "film_soil": case "film_harvest": case "film_harvest2": case "film_farm": case "film_storm": case "film_najd": case "film_delta": case "film_delta2": case "film_ui": yield return FilmBody(s); break;   // trailer 2 (SladePlaytestFilm.cs)
            case "care": case "care_delta": Dlc.Provider = id => true; yield return ToMainMenu(false); yield return NewFarm(s.EndsWith("_delta") ? "nile_delta" : "najd", false); yield return Step("greenhouse_care", 2400f, CareBody(s.EndsWith("_delta"))); break;
            case "water": case "water_delta": case "signs": case "signs_delta": Dlc.Provider = id => true; yield return ToMainMenu(false); yield return NewFarm(s.EndsWith("_delta") ? "nile_delta" : "najd", false); yield return Step("first_day_card", 120f, CardBody());
                if (s.StartsWith("water")) yield return Step("greenhouse_water", 2400f, WaterBody(s.EndsWith("_delta"))); else yield return Step("signs", 2400f, SignsBody()); break;
            case "press_najd": case "press_delta": yield return PressBody(s == "press_delta"); break;   // release pictures and things to look at (SladePlaytestPress.cs)
            case "coop_host": case "coop_guest": yield return Coop(s.Substring(5)); break;   // started in pairs by Tests/playtest/coop.sh
            default: if (s.StartsWith("shot_")) { yield return FilmBody(s); break; } AddIssue("rig", "unknown scenario " + s); break;
        }
    }

    // ------------------------------------------------------------------ helpers: player

    private Transform walker;
    /// <summary>The player on foot, or the vehicle being driven.</summary>
    private Transform Body
    {
        get
        {
            if (Vehicle.Current != null) return Vehicle.Current.transform;
            if (walker == null) { var p = FindAnyObjectByType<StarterAssetsInputs>(FindObjectsInactive.Include); if (p != null) walker = p.transform; }
            return walker;
        }
    }
    private static float Flat(Vector3 a, Vector3 b) { a.y = b.y = 0f; return Vector3.Distance(a, b); }
    private static bool UiOpen => UIManager.Instance != null && UIManager.Instance.IsUIOpened;
    private static int Money => EconomyManager.Instance != null ? EconomyManager.Instance.Money : 0;

    private float gainYaw = 0.1f, gainPitch = -0.1f;   // degrees per mouse pixel, learned while turning

    /// <summary>Turn the view to a point with mouse movement.</summary>
    private IEnumerator Aim(Func<Vector3> point, float tolerance = 1.5f, int maxTurns = 80)
    {
        for (int i = 0; i < maxTurns; i++)
        {
            var cam = Camera.main; if (cam == null) yield break;
            Vector2 e = AimError(cam, point());
            if (Mathf.Abs(e.x) < tolerance && Mathf.Abs(e.y) < tolerance) yield break;
            Vector2 px = new Vector2(Mathf.Clamp(e.x * 0.7f / gainYaw, -300f, 300f), Mathf.Clamp(e.y * 0.7f / gainPitch, -300f, 300f));
            MouseMove(px);
            yield return Frames(2);
            cam = Camera.main; if (cam == null) yield break;
            Vector2 after = AimError(cam, point());
            Learn(ref gainYaw, e.x - after.x, px.x); Learn(ref gainPitch, e.y - after.y, px.y);
        }
    }
    private static void Learn(ref float gain, float turned, float px)
    {
        if (Mathf.Abs(px) < 4f || Mathf.Abs(turned) < 0.05f || Mathf.Abs(turned) > 170f) return;
        float g = turned / px;
        if (Mathf.Abs(g) > 0.002f && Mathf.Abs(g) < 5f) gain = Mathf.Lerp(gain, g, 0.6f);
        if (Mathf.Abs(gain) < 0.002f) gain = 0.002f * Mathf.Sign(g);
    }
    /// <summary>x: degrees to the right, y: degrees up.</summary>
    private static Vector2 AimError(Camera cam, Vector3 p)
    {
        Vector3 d = p - cam.transform.position, f = cam.transform.forward;
        float yaw = Mathf.DeltaAngle(Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg);
        float pitch = (Mathf.Asin(Mathf.Clamp(d.normalized.y, -1f, 1f)) - Mathf.Asin(Mathf.Clamp(f.y, -1f, 1f))) * Mathf.Rad2Deg;
        return new Vector2(yaw, pitch);
    }

    /// <summary>Walk with W (Shift = run) and the mouse to within reach, around what is in the way; sidesteps and jumps when blocked. Sets walkOk, wayExists.</summary>
    private bool walkOk, wayExists;
    private float walkedSeconds;
    private IEnumerator Walk(Vector3 to, float reach, float gameSeconds = 25f)
    {
        walkOk = false; Fast();
        float t0 = Time.time, lastMove = Time.time; Vector3 lastPos = Body.position, startPos = lastPos; int side = 1, wedged = 0;
        List<Vector3> way = FindPath(Body.position, to, reach, out wayExists); int at = 0;
        while (Time.time - t0 < gameSeconds)
        {
            var b = Body; float dist = Flat(b.position, to);
            if (dist <= reach) { walkOk = true; break; }
            var cam = Camera.main; if (cam == null) break;
            while (at < way.Count && Flat(b.position, way[at]) < (at < way.Count - 1 ? 0.9f : 0.35f)) at++;
            if (at >= way.Count && !wayExists) break;   // as near as one can get
            Vector3 next = at < way.Count ? way[at] : to;
            Vector2 e = AimError(cam, new Vector3(next.x, cam.transform.position.y - 0.4f, next.z));
            MouseMove(new Vector2(Mathf.Clamp(e.x * 0.35f / gainYaw, -200f, 200f), Mathf.Clamp(e.y * 0.2f / gainPitch, -80f, 80f)));
            Hold(Key.W, Mathf.Abs(e.x) < 40f); Hold(Key.LeftShift, dist > 8f && Mathf.Abs(e.x) < 15f);
            if (Flat(b.position, lastPos) > 0.25f) { lastPos = b.position; lastMove = Time.time; }
            else if (Time.time - lastMove > 1.2f)
            {
                StuckAt(b.position, "on foot");
                if (++wedged > 6) { AddIssue("wedged", "cannot get away on foot from " + V(b.position)); break; }
                Key k = side > 0 ? Key.D : Key.A; side = -side;
                Hold(k, true); Hold(Key.Space, true); yield return Frames(2); Hold(Key.Space, false); yield return Game(0.9f); Hold(k, false);
                lastMove = Time.time; lastPos = b.position; way = FindPath(Body.position, to, reach, out wayExists); at = 0;
            }
            yield return null;
        }
        Hold(Key.W, false); Hold(Key.LeftShift, false);
        walkedSeconds += Time.time - t0;
        yield return Frames(3);
    }

    /// <summary>Put the player on a free spot near a point (robot help, noted).</summary>
    private IEnumerator Teleport(Vector3 near, float ring, string why)
    {
        var b = Body; if (b == null) Fail("no player");
        if (onlyLikeAPerson) Fail("cannot be reached on foot: " + why + " from " + V(b.position));
        Vector3 best = near; bool found = false; float bestScore = float.MaxValue; RaycastHit hit;
        for (int r = 0; r < 3 && !found; r++)
            for (int i = 0; i < 16; i++)
            {
                float a = i * Mathf.PI / 8f; Vector3 q = near + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (ring + r * 1.5f);
                if (!Physics.Raycast(q + Vector3.up * 2.2f, Vector3.down, out hit, 8f, ~0, QueryTriggerInteraction.Ignore)) continue;
                Vector3 feet = hit.point;
                if (Physics.CheckCapsule(feet + Vector3.up * 0.55f, feet + Vector3.up * 1.6f, 0.35f, ~0, QueryTriggerInteraction.Ignore)) continue;
                bool wall = Physics.Linecast(feet + Vector3.up * 1.4f, near + Vector3.up * 0.8f, out hit, ~0, QueryTriggerInteraction.Ignore) && Flat(hit.point, near) > 1.5f;
                float score = Mathf.Abs(feet.y - near.y) * 3f + Flat(feet, b.position) * 0.05f + (wall ? 5f : 0f);
                if (score < bestScore) { bestScore = score; best = feet; found = true; }
            }
        if (!found) { best = Physics.Raycast(near + Vector3.up * 30f, Vector3.down, out hit, 80f, ~0, QueryTriggerInteraction.Ignore) ? hit.point : near; Note("no free spot near " + why); }
        var cc = b.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        b.position = best + Vector3.up * 0.1f; Physics.SyncTransforms();
        if (cc != null) cc.enabled = true;
        Note("robot help: moved to " + why);
        yield return Game(0.5f);
    }

    /// <summary>Walk up to a thing and look at it until the game offers its prompt. Sets canUse.</summary>
    private bool canUse;
    private IEnumerator GoTo(Component target, string name)
    {
        canUse = false; Need(target != null, name + " does not exist"); Fast();
        var col = target.GetComponentInChildren<Collider>();
        Vector3 c = col != null ? col.bounds.center : target.transform.position + Vector3.up;
        if (Flat(Body.position, c) > 90f && !onlyLikeAPerson) yield return Teleport(c, 6f, name);
        for (int attempt = 0; attempt < 4 && !canUse; attempt++)
        {
            if (attempt == 0) yield return Walk(c, 2.3f, 15f + Flat(Body.position, c) * 0.6f);
            else if (attempt == 1) { yield return Walk(c, 1.3f, 15f); if (!wayExists) Note("no way on foot closer than " + Flat(Body.position, c).ToString("F1") + " m to " + name); }
            else yield return Teleport(c, 1.6f + attempt * 0.5f, name + " (not reached on foot, try " + attempt + ")");
            foreach (Vector3 off in new[] { Vector3.zero, Vector3.up * 0.5f, Vector3.down * 0.5f, Vector3.right * 0.5f, Vector3.left * 0.5f, Vector3.forward * 0.5f, Vector3.back * 0.5f })
            {
                Vector3 p = c + off;
                yield return Aim(() => p, 1.5f, 40); yield return Frames(3);
                if (Targeted(target)) { canUse = true; break; }
            }
        }
    }
    private static bool Targeted(Component target)
    {
        var t = target as Interactable;
        return InteractionController.HasTarget && t != null && InteractionController.CurrentPrompt == t.InteractionPrompt;
    }
    private IEnumerator Use(Component target, string name, string shotName = null)
    {
        yield return GoTo(target, name);
        if (shotName != null) { yield return Shot(shotName); Vector3 c = target.transform.position + Vector3.up; yield return Tour(shotName + "_from_outside", c + new Vector3(4f, 1.8f, -4f), c); }
        CheckVisible(target, name);
        if (!canUse) Fail("no [E] prompt at " + name + " (prompt: " + (InteractionController.CurrentPrompt ?? "none") + ")");
        Note("prompt: " + Snip(InteractionController.CurrentPrompt));
        yield return Press(Key.E); yield return Frames(4);
    }
    private static T Nearest<T>(Vector3 p, Func<T, bool> ok = null) where T : Component
    {
        T best = null; float d = float.MaxValue;
        foreach (var c in FindObjectsByType<T>(FindObjectsSortMode.None))
        {
            if (ok != null && !ok(c)) continue;
            float x = Vector3.Distance(c.transform.position, p);
            if (x < d) { d = x; best = c; }
        }
        return best;
    }

    // ------------------------------------------------------------------ helpers: menus

    private static MenuList Menu => GameMenu.Instance != null ? GameMenu.Instance.List : null;
    private static FarmInfoScreen Info => FarmInfoScreen.Instance;

    /// <summary>Choose a menu row by its English text with the arrow keys and Enter.</summary>
    private IEnumerator Pick(string english, bool confirm = true)
    {
        Need(Menu != null && GameMenu.IsOpen, "menu is not open (for " + english + ")");
        string want = UiText.T(english); int idx = -1;
        for (int i = 0; i < Menu.Rows.Count; i++) if (Menu.Rows[i].label != null && Menu.Rows[i].label().Contains(want)) { idx = i; break; }
        Need(idx >= 0, "no menu row '" + english + "' on page " + GameMenu.Instance.PageName);
        for (int n = 0; n < 40 && Menu.Selected != idx; n++) yield return Press(Menu.Columns > 1 ? (Menu.Selected < idx != Loc.IsArabic ? Key.RightArrow : Key.LeftArrow) : Menu.Selected < idx ? Key.DownArrow : Key.UpArrow);   // the pause menu has tiles: one by one along the lines
        Need(Menu.Selected == idx, "arrow keys do not reach '" + english + "'");
        if (confirm) { yield return Press(Key.Enter); yield return Real(0.4f); }
    }
    private IEnumerator WaitPage(string page) { return Until(() => GameMenu.IsOpen && GameMenu.Instance.PageName == page, 20f, "menu page " + page); }
    private IEnumerator Tap(Key k, float wait = 0.4f) { yield return Press(k); yield return Real(wait); }

    /// <summary>Close every panel the way a player does: Esc.</summary>
    private IEnumerator CloseAll()
    {
        for (int i = 0; i < 8 && (GameMenu.IsOpen || UiOpen || (Info != null && Info.Open != FarmInfoScreen.Page.None)); i++) yield return Tap(Key.Escape, 0.3f);
        if (GameMenu.IsOpen || UiOpen) Note("a panel stayed open after Esc");
    }

    // ------------------------------------------------------------------ start

    private IEnumerator LookBody() { for (int n = 0; n < 6; n++) { yield return Real(15f); yield return Shot("look_" + n); } }

    private IEnumerator ToMainMenu(bool pages)
    {
        yield return Step("loading_and_title", 420f, TitleBody());
        yield return Step("main_menu", 120f, MainMenuBody());
        if (pages) yield return Step("main_menu_pages", 240f, MainPagesBody());
    }
    private IEnumerator TitleBody()
    {
        RealTime(); yield return Real(3f);
        if (LoadingScreen.Visible) yield return Shot("loading", 2);
        yield return Until(() => !LoadingScreen.Visible, 240f, "the loading screen to end");
        yield return Until(() => GameMenu.IsOpen, 60f, "the title screen");
        yield return Real(2f); yield return Shot("title");
        Expect(GameMenu.Instance.PageName == "Title", "first page is " + GameMenu.Instance.PageName + ", not Title");
    }
    private IEnumerator MainMenuBody()
    {
        if (GameMenu.Instance.PageName == "Title") yield return Press(Key.Enter);
        yield return WaitPage("Root");
        if (lang != "ar" && Loc.IsArabic) { yield return Tap(Key.L); if (Loc.IsArabic) Loc.SetLanguage(Language.English); }   // the game starts in Arabic
        if (lang == "ar" && !Loc.IsArabic) { yield return Tap(Key.L); if (!Loc.IsArabic) { Note("key L does not work in the main menu"); Loc.SetLanguage(Language.Arabic); } }
        yield return Real(1f); yield return Shot("main_menu");
    }
    private IEnumerator MainPagesBody()
    {
        foreach (string p in new[] { "Career", "Multiplayer", "Achievements", "Settings", "Credits" })
        {
            yield return Pick(p); yield return Shot("menu_" + p.ToLowerInvariant()); yield return Tap(Key.Escape, 0.3f);
            Expect(GameMenu.Instance.PageName == "Root", "Esc from " + p + " went to " + GameMenu.Instance.PageName);
        }
    }
    private IEnumerator NewFarm(string region, bool watch)
    {
        yield return Step("new_career_wizard", 240f, WizardBody(region));
        yield return Step(watch ? "arrival_film_watched" : "arrival_film_skipped", 400f, ArrivalBody(watch));
        yield return Step("standing_on_the_farm", 240f, StandBody());
        yield return Step("feel", 300f, FeelBody());
    }
    private string startAs = "Farm manager";
    private IEnumerator WizardBody(string region)
    {
        RealTime();
        if (GameMenu.Instance.PageName == "Title") { yield return Press(Key.Enter); yield return WaitPage("Root"); }
        yield return Pick("Career"); yield return WaitPage("Career");
        yield return Press(Key.Enter); yield return WaitPage("GameModePick"); yield return Shot("wizard_mode");
        yield return Press(Key.Enter); yield return WaitPage("Map"); yield return Shot("wizard_map");   // campaign is the first row
        string name = Loc.Display(Regions.Name(Regions.Find(region))); int idx = -1;
        for (int i = 0; i < Menu.Rows.Count; i++) if (Menu.Rows[i].label().Contains(name)) idx = i;
        Need(idx >= 0, "map " + region + " is not in the list");
        Need(Menu.Rows[idx].IsEnabled, "map " + region + " cannot be chosen: " + (Menu.Rows[idx].value != null ? Menu.Rows[idx].value() : ""));
        for (int n = 0; n < 12 && Menu.Selected != idx; n++) yield return Press(Key.DownArrow);
        yield return Press(Key.Enter); yield return WaitPage("Start"); yield return Shot("wizard_start");
        yield return Pick(startAs); yield return WaitPage("Economy"); yield return Shot("wizard_economy");
        yield return Press(Key.Enter); yield return WaitPage("FarmName"); yield return Shot("wizard_name");
        yield return Pick("Start farming");
        yield return Until(() => !GameMenu.IsOpen, 60f, "the menu to close");
        Expect(Regions.CurrentId == region, "map is " + Regions.CurrentId);
        yield return Real(1f);
        if (LoadingScreen.Visible) yield return Shot("loading_farm", 2);
    }
    private IEnumerator ArrivalBody(bool watch)
    {
        Pace(0.05f, 2);
        yield return Until(() => !LoadingScreen.Visible, 200f, "the loading screen to end");
        yield return Until(() => CutsceneDirector.Instance != null && CutsceneDirector.Instance.IsPlaying, 60f, "the arrival film");
        var d = CutsceneDirector.Instance; int shot = -1; float t0 = Time.time;
        while (d.IsPlaying && Time.time - t0 < 120f)
        {
            if (d.ShotIndex != shot)
            {
                shot = d.ShotIndex; yield return Game(1.2f);
                if (!d.IsPlaying) break;
                yield return Shot("arrival_" + (shot + 1), 2); CheckFilmShot(d.Cam, "arrival film, shot " + (shot + 1));
                Vector3 p = d.Cam.transform.position; float g;
                Expect(!Physics.CheckSphere(p, 0.25f, ~0, QueryTriggerInteraction.Ignore), "film camera of shot " + (shot + 1) + " is inside something at " + V(p));
                Expect(!TerrainHeight(p, out g) || p.y > g + 0.2f, "film camera of shot " + (shot + 1) + " is under the ground");
                if (string.IsNullOrEmpty(d.Caption)) Note("no caption on shot " + (shot + 1));
                if (!watch) { yield return Press(Key.Enter); yield return Until(() => !d.IsPlaying, 40f, "the film to stop after [Enter]"); break; }
            }
            yield return null;
        }
        Expect(!d.IsPlaying, "the film never ended");
        if (watch) Note("film: " + (shot + 1) + " shots, " + (Time.time - t0).ToString("F0") + " game seconds");
    }
    private IEnumerator StandBody()
    {
        Fast(); yield return Game(4f);
        Need(Body != null, "no player object");
        if (UiOpen) { yield return Shot("story_card"); yield return Press(Key.Enter); yield return Game(1f); if (UiOpen) yield return CloseAll(); }   // a chapter card (Nile Delta)

        Need(Camera.main != null && Camera.main.isActiveAndEnabled, "no player camera after the film");
        yield return Shot("farm_first_view", 8);
        Vector3 a = Body.position;
        Hold(Key.W, true); yield return Game(1.5f); Hold(Key.W, false);
        Expect(Flat(a, Body.position) > 1f, "W moved the player only " + Flat(a, Body.position).ToString("F2") + " m");
        Vector3 f = Camera.main.transform.forward;
        MouseMove(new Vector2(200f, 0f)); yield return Frames(3);
        Expect(Vector3.Angle(f, Camera.main.transform.forward) > 0.5f, "mouse movement does not turn the view");
        for (int i = 1; i <= 3; i++)
        {
            Vector3 dir = Quaternion.Euler(0f, 90f, 0f) * Vector3.ProjectOnPlane(Camera.main.transform.forward, Vector3.up).normalized;
            Vector3 look = Camera.main.transform.position + dir * 20f;
            yield return Aim(() => look, 3f, 50); yield return Shot("farm_turn_" + i * 90);
        }
        Note("player at " + V(Body.position) + ", money " + Money + ", day " + WorldClock.Instance.Day);
    }

    // ------------------------------------------------------------------ first day

    private IEnumerator FirstDay()
    {
        yield return Step("first_day_card", 120f, CardBody());
        yield return Step("start_the_well", 240f, WellBody());
        yield return Step("greenhouse_station", 240f, StationBody());
        yield return Step("greenhouse_harvest", 300f, BedBody());
        yield return Step("missions", 60f, MissionBody());
    }
    private IEnumerator CardBody()
    {
        Fast(); var g = FirstDayGuide.Instance; Need(g != null, "no FirstDayGuide");
        if (ControlsTutorial.Instance != null && ControlsTutorial.Instance.Showing)
        {
            yield return Shot("controls_tutorial"); Note("the first-day card waits behind the controls tutorial; closed with Backspace");
            yield return Tap(Key.Backspace, 0.5f); yield return Frames(20);
            if (ControlsTutorial.Instance.Running) { Expect(false, "the controls tutorial starts again from step 1 after Backspace"); yield return Shot("controls_tutorial_again"); yield return Tap(Key.Backspace, 0.5f); }
        }
        yield return Real(0.5f); yield return Shot("hud_calm"); Expect(!g.Shown, "the first-day list is on screen without being asked for");
        Hold(Key.LeftAlt, true); yield return Until(() => g.Shown, 30f, "the first-day card", false);
        yield return Shot("first_day_card"); Expect(g.Shown, "the first-day card is not on screen while Alt is held"); Hold(Key.LeftAlt, false); yield return Frames(4);
    }
    private IEnumerator WellBody()
    {
        var w = Nearest<WellController>(Body.position);
        yield return Use(w, "well", "well_before");
        Expect(w.IsRunning, "the well did not start");
        yield return Game(1f); yield return Shot("well_running");
        Expect(FirstDayGuide.Instance == null || FirstDayGuide.Instance.IsDone(FirstDayGuide.StepId.Well), "the well line of the card is not ticked");
    }
    private IEnumerator StationBody()
    {
        yield return Use(Nearest<ControllStation>(Body.position), "control station", "station_before");
        Need(UiOpen, "the station panel did not open");
        yield return Real(0.5f); yield return Shot("station_panel");
        yield return TuneRows();   // each press tunes a module and moves to the next one
        yield return Shot("station_tuned"); yield return CloseAll();
        Expect(FirstDayGuide.Instance == null || FirstDayGuide.Instance.IsDone(FirstDayGuide.StepId.Tune), "the tune line of the card is not ticked");
    }
    private IEnumerator BedBody()
    {
        Fast(); var bed = Nearest<Cropbed>(Body.position, b => b.IsReadyToHarvest);
        if (bed == null)
        {
            Note("no ripe bed at the start: waiting up to 180 game seconds"); float t0 = Time.time; Pace(0.1f, 60);
            while (bed == null && Time.time - t0 < 180f) { yield return Game(5f); bed = Nearest<Cropbed>(Body.position, b => b.IsReadyToHarvest); }
        }
        Need(bed != null, "no greenhouse bed became ripe");
        float before = EconomyManager.Instance.StorageWeight;
        yield return Use(bed, "ripe bed", "bed_ripe"); yield return Game(0.5f); yield return Shot("bed_harvested");
        Expect(EconomyManager.Instance.StorageWeight > before, "storage did not grow after the harvest");
        yield return Film("first_harvest");
    }
    /// <summary>A film may start by itself (first harvest, first vehicle, night): picture, then skip it.</summary>
    private IEnumerator Film(string name)
    {
        var d = CutsceneDirector.Instance; yield return Game(2f);
        if (d == null || !CutsceneDirector.Busy) { Note("no film for " + name); yield break; }
        yield return Until(() => d.IsPlaying, 15f, "film " + name, false);
        if (!d.IsPlaying) yield break;
        Note("film " + (d.Current != null ? d.Current.id : "?")); yield return Real(1f);
        yield return Shot("film_" + name, 3); CheckFilmShot(d.Cam, "film " + name);
        // the film counts at most 0.1 s per frame, so its 0.6 s "no skipping yet" lasts longer here: press Enter again
        for (int i = 0; i < 12 && d.IsPlaying; i++) { yield return Frames(10); yield return Press(Key.Enter); yield return Real(1.5f); }
        yield return Until(() => !d.IsPlaying, 20f, "film " + name + " to end after [Enter]");
        yield return Until(() => Time.timeScale > 0f, 10f, "time to run again after the film");
    }
    private IEnumerator MissionBody()
    {
        var m = MissionManager.Instance; Need(m != null && m.Current != null, "no mission");
        Note("mission " + m.Index + "/" + m.Missions.Length + ": " + MissionManager.Title(m.Current) + " " + m.Progress + "/" + m.Current.target);
        yield return Shot("mission_hud");
    }

    // ------------------------------------------------------------------ fields

    private IEnumerator FieldWorkSteps()
    {
        yield return Step("field_by_hand", 300f, HandFieldBody());
        yield return Step("enter_tractor", 240f, EnterBody(true));
        yield return Step("tractor_plow", 420f, ImplementBody(Implement.Plow));
        yield return Step("tractor_seeder", 420f, ImplementBody(Implement.Seeder));
        yield return Step("grow_the_crop", 420f, GrowBody());
        yield return Step("tractor_harvester", 420f, ImplementBody(Implement.Harvester));
        yield return Step("leave_tractor", 60f, LeaveBody());
    }
    private static FarmField FieldNo(int i) { var ff = FarmFields.Instance; return ff != null && ff.Fields.Count > i ? ff.Fields[i] : null; }

    private IEnumerator HandFieldBody()
    {
        var f = FieldNo(0); Need(f != null, "no field"); Fast();
        yield return Walk(f.center, 3f, 60f);
        yield return Shot("field_before");
        for (int i = 0; i < 3; i++)
        {
            Vector3 p = Body.position + Vector3.ProjectOnPlane(Camera.main.transform.forward, Vector3.up).normalized * 1.6f; p.y = f.center.y;
            yield return Aim(() => p, 2f, 50); yield return Frames(3);
            string prompt = InteractionController.CurrentPrompt; Note("field prompt " + (i + 1) + ": " + Snip(prompt));
            Need(prompt != null, "no [E] prompt on the field");
            if (i > 0 && !prompt.Contains("[E]") && !prompt.Contains(">E<")) { Note("nothing left to do by hand here"); break; }
            int v = f.Version; yield return Press(Key.E); yield return Game(0.6f);
            Expect(f.Version != v, "E on the field changed nothing (" + Snip(prompt) + ")");
            yield return Shot("field_hand_" + (i + 1));
        }
    }
    private IEnumerator EnterBody(bool tractor)
    {
        Vehicle v = tractor ? (Vehicle)Tractor.Instance : FarmTruck.Instance; string n = tractor ? "tractor" : "truck";
        yield return Use(v, n, n); yield return Until(() => Vehicle.Current == v, 10f, "sitting in the vehicle");
        yield return Film("vehicle_" + n); yield return Game(1.5f); yield return Shot("in_" + n);
        // step 9 of TEST_IN_UNITY: pause menu and back, the game still runs
        yield return Tap(Key.P); Expect(GameMenu.IsOpen, "P does not open the pause menu in a vehicle");
        yield return Shot("pause_in_" + n);
        if (GameMenu.IsOpen) yield return Tap(Key.P, 0.3f);
        yield return CloseAll();
        Expect(Time.timeScale > 0f, "time stands still after closing the pause menu");
        Expect(Vehicle.Current == v, "closing the menu threw the player out of the vehicle");
    }

    /// <summary>Drive to a point with W / A / D / Space. Sets driveOk.</summary>
    private bool driveOk;
    private IEnumerator Drive(Vector3 to, float reach, float gameSeconds, float topSpeed = 7f)
    {
        driveOk = false; Pace(0.05f, 15);
        float t0 = Time.time, lastMove = Time.time; Vector3 lastPos = Body.position; int stuck = 0;
        while (Time.time - t0 < gameSeconds && Vehicle.Current != null)
        {
            var v = Vehicle.Current; Vector3 d = to - v.transform.position; d.y = 0f;
            if (d.magnitude <= reach) { driveOk = true; break; }
            float err = Vector3.SignedAngle(Vector3.ProjectOnPlane(v.transform.forward, Vector3.up), d, Vector3.up);
            Hold(Key.D, err > 4f); Hold(Key.A, err < -4f);
            float want = Mathf.Abs(err) > 35f ? 2.5f : Mathf.Min(topSpeed, 1.5f + d.magnitude * 0.5f);
            Hold(Key.W, v.Speed < want); Hold(Key.Space, v.Speed > want + 2f);
            if (Flat(v.transform.position, lastPos) > 0.4f) { lastPos = v.transform.position; lastMove = Time.time; }
            else if (Time.time - lastMove > 4f)
            {
                StuckAt(v.transform.position, "driving, last obstacle " + (v.LastObstacle != null ? PathOf(v.LastObstacle.transform) : "none"));
                if (++stuck > 4) break;
                ReleaseAll(); Hold(Key.S, true); Hold(stuck % 2 == 0 ? Key.A : Key.D, true); yield return Game(2.5f); ReleaseAll();
                lastMove = Time.time; lastPos = v.transform.position;
            }
            yield return null;
        }
        ReleaseAll(); Hold(Key.Space, true); yield return Game(1.5f); Hold(Key.Space, false); yield return Frames(3);
    }
    /// <summary>Along a row: the eyes on a point six metres ahead on it, not on its far end.</summary>
    private IEnumerator DriveLane(Vector3 a, Vector3 b, float gameSeconds)
    {
        Vector3 dir = b - a; dir.y = 0f; float len = dir.magnitude, t0 = Time.time; dir /= len; Vector3 right = Vector3.Cross(Vector3.up, dir);
        // like a person: not straight at the edge of the field yet? Back out and come again
        for (int k = 0; k < 4 && Vehicle.Current != null; k++)
        {
            var v = Vehicle.Current; float till = Time.time + 9f; bool back = k % 2 == 1; ReleaseAll();
            while (Time.time < till)
            {
                Vector3 p = v.transform.position - a, f = Vector3.ProjectOnPlane(v.transform.forward, Vector3.up); p.y = 0f; float s = Vector3.Dot(p, dir); if (back ? s < 0f : s > 7.5f) break;
                Vector3 to = a + dir * (s + (back ? -5f : 5f)) - v.transform.position; to.y = 0f; float err = Vector3.SignedAngle(back ? -f : f, to, Vector3.up) * (back ? -1f : 1f);
                Hold(Key.D, err > 1.5f); Hold(Key.A, err < -1.5f); Hold(back ? Key.S : Key.W, Mathf.Abs(v.Speed) < 1.8f); yield return null;
            }
            ReleaseAll(); Vector3 q = v.transform.position - a; q.y = 0f;
            if (!back && Mathf.Abs(Vector3.Dot(q, right)) < 0.3f && Vector3.Angle(Vector3.ProjectOnPlane(v.transform.forward, Vector3.up), dir) < 5f) break;
            Hold(Key.Space, true); yield return Game(0.8f); ReleaseAll();
        }
        t0 = Time.time;
        while (Time.time - t0 < gameSeconds && Vehicle.Current != null)
        {
            var v = Vehicle.Current; Vector3 p = v.transform.position - a; p.y = 0f; float s = Vector3.Dot(p, dir); if (s >= len) break;
            Vector3 to = a + dir * (s + 6f) - v.transform.position; to.y = 0f; float err = Vector3.SignedAngle(Vector3.ProjectOnPlane(v.transform.forward, Vector3.up), to, Vector3.up);
            Hold(Key.D, err > 1.5f); Hold(Key.A, err < -1.5f); Hold(Key.W, v.Speed < 3f); Hold(Key.Space, v.Speed > 5f);
            if (s > 7f && s < len - 4f) laneOff = Mathf.Max(laneOff, Mathf.Abs(Vector3.Dot(p, right))); laneEnd = s; yield return null;
        }
        laneEnd = len - laneEnd; ReleaseAll(); yield return Game(0.3f);
    }
    private float laneOff, laneEnd;   // furthest beside the row while on the field; metres not driven at its end
    private static bool CellDone(FarmField f, int i, Implement kind) { var g = (Ground)f.ground[i]; return kind == Implement.Seeder ? g == Ground.Sown : kind == Implement.Harvester ? !FarmSim.Ripe(f, i) : g != Ground.Untilled && g != Ground.Stubble; }
    /// <summary>The field from above, far end first: # = not done.</summary>
    private static string CellMap(FarmField f, Implement kind)
    {
        var b = new System.Text.StringBuilder(); for (int z = f.rows - 1; z >= 0; z--) { for (int x = 0; x < f.cols; x++) b.Append(CellDone(f, z * f.cols + x, kind) ? '.' : '#'); b.Append('/'); } return b.ToString();
    }
    /// <summary>The self-propelled combine over a whole field, row beside row at the width of its header, with the keys.</summary>
    private IEnumerator CombineFullBody()
    {
        yield return CloseAll(); var ow = OpenWorld.Instance; var ff = FarmFields.Instance; var land = ow.Layout.Parcels.Find(q => q.id == "land_north"); Need(land != null, "no open land");
        var f = ff.CreateField(970, "Field 97", ow.OnGround(land.center), land.rot, 18f, 24f, "farm"); Sow(f, "wheat", 1f); ff.Tank.kg = 0f; Note("robot help: a ripe field of 18 x 24 m on open land");
        Vector3 fw = f.Rotation * Vector3.forward, side = f.Rotation * Vector3.right; float half = f.depth * 0.5f, w = CombineVehicle.Width; int lanes = Mathf.CeilToInt(f.width / w), dir = 1;
        Vector3 first = f.center - side * (f.width * 0.5f - w * 0.5f) - fw * (half + 12f); yield return Teleport(ow.OnGround(first - side * 4f), 0.5f, "the combine");
        var c = (CombineVehicle)CatalogueVehicle.Create(VehicleCatalogue.Find("combine"), "park_combine_full", ow.OnGround(first), f.yaw); yield return Game(1.5f);
        yield return Use(c, "combine"); yield return Until(() => Vehicle.Current == c, 10f, "sitting in the combine"); if (CutsceneDirector.Busy) yield return Film("combine");
        yield return Press(Key.V); yield return Game(2f); Expect(c.HeaderDown, "V does not lower the header"); int ripe = 0; for (int i = 0; i < f.Cells; i++) if (FarmSim.Ripe(f, i)) ripe++;
        for (int n = 0; n < lanes; n++, dir = -dir)
        {
            Vector3 mid = f.center + side * (-f.width * 0.5f + w * (n + 0.5f)), along = fw * dir, a = mid - along * (half + 12f); int cut = c.CellsCut;
            if (n > 0)
            {   // a wide loop on the open land behind the field, so the header comes in straight like with a person who takes the room
                Vector3 back = side * (n * 2 < lanes ? 1f : -1f); a = mid - along * (half + 20f);
                yield return Drive(mid - along * (half + 14f) + back * 12f, 3f, 40f, 4f); yield return Drive(mid - along * (half + 27f) + back * 10f, 3f, 40f, 4f); yield return Drive(mid - along * (half + 30f) + back * 1f, 3f, 40f, 3f);
            }
            laneOff = 0f; yield return DriveLane(a, mid + along * (half + 2f), 60f);
            if (CutsceneDirector.Busy) yield return Film("first_harvest");
            Note("combine row " + n + ": " + (c.CellsCut - cut) + " cells, reached " + driveOk + ", beside the row " + laneOff.ToString("F2") + " m, header " + c.HeaderDown + ", tank " + ff.Tank.kg.ToString("F0") + "/" + ff.Tank.capacity.ToString("F0"));
            if (n == 1) yield return Tour("combine_full_half", f.center - fw * 20f - side * 14f + Vector3.up * 16f, f.center);
        }
        int left = 0; for (int i = 0; i < f.Cells; i++) if (FarmSim.Ripe(f, i)) left++;
        Note("combine full field: " + left + " of " + ripe + " cells left " + CellMap(f, Implement.Harvester)); yield return Tour("combine_full_done", f.center - fw * 20f - side * 14f + Vector3.up * 16f, f.center);
        Expect(ripe == f.Cells && left == 0, "the combine left " + left + " of " + ripe + " cells"); if (Vehicle.Current == c) { yield return Press(Key.V); yield return Press(Key.E); yield return Game(1f); } Destroy(c.gameObject); ff.RemoveField(f, true);
    }
    private IEnumerator ImplementBody(Implement kind)
    {
        var t = Tractor.Instance; Need(t != null && Vehicle.Current == t, "not in the tractor");
        var ff = FarmFields.Instance; var f = kind == Implement.Harvester && ripeField != null ? ripeField : FieldNo(1) ?? FieldNo(0); Need(f != null, "no field");
        Pace(0.05f, 15);
        if (t.ActiveImplement != kind)
        {
            if (t.ActiveImplement != Implement.None) { Hold(Key.Space, true); yield return Until(() => Mathf.Abs(t.Speed) < 0.2f, 6f, "standing still", false); Hold(Key.Space, false); yield return Frames(3); yield return Press(Key.Q); yield return Game(0.5f); Expect(t.ActiveImplement == Implement.None, "Q does not detach the " + t.ActiveImplement); }
            Need(!ImplementYard.IsSold(kind), kind + " is not owned");
            t.Attach(kind); Note("robot help: " + kind + " attached without reversing up to it"); yield return Game(0.5f);
        }
        if (kind == Implement.Seeder)
        {
            int seeds = 0; foreach (var c in EconomyManager.Instance.AvailableFieldCrops()) seeds += EconomyManager.Instance.Seeds(c.id);
            Note("seeds owned: " + seeds + ", sowing " + ff.SowCrop);
            if (seeds < 20) { foreach (var c in EconomyManager.Instance.AvailableFieldCrops()) { for (int i = 0; i < 12; i++) EconomyManager.Instance.TryBuy("seed_" + c.id); break; } int now = 0; foreach (var c in EconomyManager.Instance.AvailableFieldCrops()) now += EconomyManager.Instance.Seeds(c.id); Note("robot help: seeds bought by script, now " + now); }
        }
        if (kind == Implement.Harvester && ripeField == null) { Sow(f, "wheat", 1f); Note("robot help: the field set ripe by script"); }
        Vector3 fw = f.Rotation * Vector3.forward; float half = f.depth * 0.5f; Vector3 start = f.center - fw * (half + 5f);
        yield return Drive(start, 5f, 60f);
        if (!driveOk) { Note("robot help: tractor placed at the field"); t.transform.SetPositionAndRotation(Build.OnGround(start) + Vector3.up * t.rideHeight, f.Rotation); Physics.SyncTransforms(); yield return Game(1f); }
        if (!t.ImplementLowered) { yield return Press(Key.V); yield return Game(0.5f); }
        Expect(t.ImplementLowered, "V does not lower the " + kind);
        yield return Shot("work_" + kind + "_start");
        int cells = FarmTools.CellsWorked; float stored = EconomyManager.Instance.StorageWeight + ff.Tank.kg;
        yield return Drive(f.center, 3f, 40f, 4f); yield return Shot("work_" + kind + "_middle");
        yield return Drive(f.center + fw * (half + 3f), 4f, 40f, 4f); yield return Shot("work_" + kind + "_end");
        // the rest of the field, lane by lane like a player: a crop has to stand on all of it for the harvest to prove anything
        Vector3 side = f.Rotation * Vector3.right; float width = FarmTools.Width(kind); int dir = -1, lanes = Mathf.CeilToInt(f.width / width);
        for (int n = 0; n < lanes; n++, dir = -dir)
        {
            float x = lanes == 1 ? 0f : -f.width * 0.5f + width * 0.5f + n * (f.width - width) / (lanes - 1);   // side by side at the width the strip shows
            Vector3 c = f.center + side * x, along = fw * dir;
            yield return Drive(c - along * (half + 9f), 2.5f, 60f, 4f); bool there = driveOk; int before = FarmTools.CellsWorked; laneOff = 0f; yield return DriveLane(c - along * (half + 9f), c + along * (half + 4f), 50f);
            Note(kind + " row " + n + " at " + x.ToString("F1") + ": " + (FarmTools.CellsWorked - before) + " cells, start reached " + there + ", beside the row " + laneOff.ToString("F2") + " m, not driven " + laneEnd.ToString("F1") + " m, lowered " + t.ImplementLowered + "/" + t.ToolDown + ", tank " + ff.Tank.kg.ToString("F0") + "/" + ff.Tank.capacity.ToString("F0") + ", blocked " + FarmTools.LastBlocked + ", hit " + (t.LastObstacle != null && Time.time - t.LastObstacleTime < 30f ? PathOf(t.LastObstacle.transform) : "-"));
        }
        int done = FarmTools.CellsWorked - cells;
        Note(kind + ": " + done + " cells worked" + (FarmTools.LastBlocked != null ? ", blocked: " + FarmTools.LastBlocked : ""));
        int need = f.Cells * 2 / 3, have = 0;
        for (int i = 0; i < f.Cells; i++) { var g = (Ground)f.ground[i]; if (kind == Implement.Seeder ? g == Ground.Sown : kind == Implement.Harvester ? g == Ground.Stubble : g != Ground.Untilled && g != Ground.Stubble) have++; }
        Note(kind + ": " + have + " of " + f.Cells + " cells are done"); Note(kind + " map " + CellMap(f, kind));
        Expect(have >= need, kind + " left " + (f.Cells - have) + " of " + f.Cells + " cells");
        if (kind == Implement.Harvester) { float now = EconomyManager.Instance.StorageWeight + ff.Tank.kg; Note("harvested " + (now - stored).ToString("F0") + " kg"); Expect(now > stored, "no crop came in"); }
        if (t.ImplementLowered) yield return Press(Key.V);
    }
    private FarmField ripeField;
    private IEnumerator GrowBody()
    {
        Pace(0.05f, 40); var ff = FarmFields.Instance; ripeField = null;
        int sownCells = 0; foreach (var f in ff.Fields) { int k = 0; for (int i = 0; i < f.Cells; i++) if (f.G(i) == Ground.Sown) k++; sownCells = Mathf.Max(sownCells, k); }
        Note("biggest sown field: " + sownCells + " cells"); yield return Shot("crop_sown");
        for (int day = 0; day < 40 && ripeField == null; day++)
        {
            ff.SimulateLong(WorldClock.Instance.DayProgress * 24f); WorldClock.Instance.NextDay();   // NextDay keeps the time of day and grows only the rest of today; this adds tomorrow up to the same hour
            foreach (var f in ff.Fields) for (int i = 0; i < f.Cells; i++) if (f.Get(FieldLayer.Moisture, i) < 0.6f) f.Set(FieldLayer.Moisture, i, 0.8f);
            yield return Game(1f);
            if (CutsceneDirector.Busy) yield return Film("day_end");
            if (day == 0 && DaySummary.Instance != null && DaySummary.Instance.IsOpen) { yield return Shot("day_summary"); yield return Press(Key.Backspace); }
            foreach (var f in ff.Fields) { int ripe = 0; for (int i = 0; i < f.Cells; i++) if (FarmSim.Ripe(f, i)) ripe++; if (ripe > 0 && ripe >= sownCells * 0.6f) ripeField = f; }
            if (day == 4) yield return Shot("crop_growing");
        }
        Note("robot help: days skipped with WorldClock.NextDay, fields watered by script; now day " + WorldClock.Instance.Day);
        Need(ripeField != null, "nothing ripe after 40 days"); yield return Shot("crop_ripe");
    }
    private IEnumerator LeaveBody()
    {
        Pace(0.05f, 10); Need(Vehicle.Current != null, "not in a vehicle");
        Hold(Key.Space, true); yield return Game(2f); Hold(Key.Space, false);
        yield return Press(Key.E); yield return Game(1f);
        Expect(Vehicle.Current == null, "E does not leave the vehicle"); yield return Shot("out_of_vehicle");
    }

    // ------------------------------------------------------------------ truck, selling

    private IEnumerator DriveAndSell()
    {
        yield return Step("enter_truck", 240f, EnterBody(false));
        yield return Step("load_and_sell", 600f, SellBody());
        yield return Step("leave_truck", 60f, LeaveBody());
    }
    private IEnumerator SellBody()
    {
        var truck = FarmTruck.Instance; Need(truck != null && Vehicle.Current == truck, "not in the truck");
        if (EconomyManager.Instance.StorageWeight < 5f && truck.CargoWeight < 1f) { EconomyManager.Instance.AddGood("tomato", 50f); Note("robot help: storage was empty, 50 kg tomato added"); }
        yield return Drive(DeliveryZone.LoadingBay.transform.position, 4f, 40f, 4f); yield return Game(2.5f); yield return Shot("loading_bay");
        Expect(truck.CargoWeight > 0f, "nothing was loaded at the loading bay");
        int before = Money; Vector3 m = DeliveryZone.Market.transform.position;
        Note("market is " + Flat(truck.transform.position, m).ToString("F0") + " m away");
        yield return Drive(m, 4f, 90f, 12f); yield return Shot("on_the_way");
        if (!driveOk)
        {
            Note("robot help: truck placed near the market (the robot drives straight, not by road)");
            truck.transform.position = Build.OnGround(m - truck.transform.forward * 14f) + Vector3.up * truck.rideHeight; Physics.SyncTransforms(); yield return Game(1f);
            yield return Drive(m, 4f, 40f, 5f);
        }
        yield return Game(2.5f); yield return Shot("market_sold");
        Expect(Money > before, "money did not grow at the market (" + before + " -> " + Money + ")"); Note("sold for " + (Money - before));
    }

    // ------------------------------------------------------------------ shop and panels

    private IEnumerator Shop() { yield return Step("shop_buy_undo", 400f, ShopBody()); yield return Step("shop_pages", 300f, ShopPagesBody()); }
    private IEnumerator ShopBody()
    {
        yield return Use(Nearest<ShopStall>(Body.position), "farm shop", "shop_stall");
        var shop = ShopUI.Instance; Need(shop != null && shop.IsOpen, "the shop did not open");
        yield return Real(0.5f); yield return Shot("shop_categories"); Expect(shop.Choosing, "the shop does not start with its categories");
        yield return Tap(Key.Enter, 0.4f); Expect(!shop.Choosing, "Enter does not open a category"); yield return Shot("shop_open");
        int m0 = Money; yield return Tap(Key.Digit2, 0.3f); Expect(Money == m0, "a number key bought something");
        yield return Tap(Key.Enter, 0.4f); Expect(shop.Detailed && Money == m0, "Enter does not open the page of a thing"); yield return Shot("shop_thing"); yield return Tap(Key.Escape, 0.3f);
        yield return BuyTest(shop, "chicken", false); yield return BuyTest(shop, "cow", true);
        yield return CloseAll(); Expect(!shop.IsOpen, "Esc does not close the shop");
    }
    private IEnumerator BuyTest(ShopUI shop, string id, bool big)
    {
        var eco = EconomyManager.Instance; int slot = -1;
        for (int p = 0; p < shop.PageCount && slot < 0; p++)
        {
            for (int i = 0; i < ShopIds(shop).Count; i++) if (ShopIds(shop)[i] == id || ShopIds(shop)[i].EndsWith(":" + id) || ShopIds(shop)[i].EndsWith("." + id)) slot = i;
            if (slot < 0) yield return Tap(Key.PageDown, 0.2f);
        }
        if (slot < 0) { Expect(false, "no " + id + " in the shop (ids like " + (ShopIds(shop).Count > 0 ? ShopIds(shop)[0] : "none") + ")"); yield break; }
        for (int n = 0; n < 12 && shop.SelectedRow != slot; n++) yield return Press(shop.SelectedRow < slot != Loc.IsArabic ? Key.RightArrow : Key.LeftArrow);
        int m0 = Money, owned = eco.Owned(id);
        yield return Tap(Key.Enter, 0.4f); Expect(shop.Detailed && Money == m0, "Enter does not open the page of the " + id); yield return Shot("shop_thing_" + id);
        yield return Tap(Key.Enter, 0.3f);
        if (big)
        {
            Expect(Money == m0, "a quick Enter already bought the " + id);
            float t0 = Time.realtimeSinceStartup; Hold(Key.Enter, true);
            while (eco.Owned(id) == owned && Time.realtimeSinceStartup - t0 < 6f) yield return null;
            yield return Real(0.7f); Hold(Key.Enter, false); yield return Frames(2);
        }
        int got = eco.Owned(id) - owned; Expect(got == 1, "bought " + got + " " + id + " instead of 1"); Note(id + ": " + m0 + " -> " + Money);
        yield return Press(Key.Backspace); yield return Frames(3);   // the take-back window is 5 real seconds: no picture before it
        bool undone = eco.Owned(id) == owned;
        if (undone) Expect(Money == m0, "undo gave back " + Money + " instead of " + m0);
        else Note("no undo for the " + id + " (allowed only when the buy finished a mission or achievement)");
        yield return Shot("shop_" + id + (undone ? "_undone" : "_bought")); if (shop.Detailed) yield return Tap(Key.Escape, 0.3f);
    }
    /// <summary>Item ids on the open shop page (private in ShopUI; read only).</summary>
    private static IList<string> ShopIds(ShopUI shop)
    {
        var p = typeof(ShopUI).GetProperty("PageIds", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
        return p != null && p.GetValue(shop, null) is IEnumerable<string> ids ? new List<string>(ids) : new List<string>();
    }
    private IEnumerator ShopPagesBody()
    {
        var shop = ShopUI.Instance; if (!shop.IsOpen) shop.Open(); yield return Real(0.4f); if (shop.Choosing) yield return Tap(Key.Enter, 0.3f);
        for (int i = 0, n = shop.PageCount; i < n; i++) { yield return Shot("shop_page_" + (i + 1)); yield return Tap(Key.PageDown, 0.3f); }
        yield return CloseAll();
    }
    private IEnumerator Panels() { yield return Step("inventory_and_farm_tabs", 500f, TabsBody()); yield return Step("other_panels", 300f, PanelsBody()); }
    private IEnumerator TabsBody()
    {
        yield return CloseAll();
        if (EconomyManager.Instance.StorageWeight < 1f) { EconomyManager.Instance.AddGood("tomato", 40f); EconomyManager.Instance.AddGood("milk", 12f); Note("robot help: goods added so the inventory shows cards"); }
        yield return Tap(Key.I); Need(Info != null && Info.Open == FarmInfoScreen.Page.Inventory, "I does not open the inventory");
        for (int i = 0; i < FarmInfoScreen.PageCount; i++)
        {
            yield return Shot("tab_" + Info.Open);
            var mm = MarketManager.Instance;
            if (Info.Open == FarmInfoScreen.Page.Contracts && mm != null)
            {
                int c = mm.Contracts.Count, offers = mm.Offers.Count; yield return Tap(Key.Enter, 0.3f);
                Note("contracts " + c + " -> " + mm.Contracts.Count + " (offers " + offers + ")");
                if (offers > 0) { Expect(mm.Contracts.Count == c + 1, "Enter on the first offer did not accept it"); yield return Shot("contract_accepted"); }
            }
            var was = Info.Open; yield return Tap(Key.E, 0.3f);
            for (int k = 0; k < 24 && (Info.Open == FarmInfoScreen.Page.None || Info.Open == was); k++)
            {   // farm life, the pages of the menu itself and the big map stand between the farm pages
                yield return Shot(Minimap.Instance.FullOpen ? "tab_Map" : GameMenu.IsOpen ? "tab_menu_" + GameMenu.Instance.PageName + (GameMenu.Instance.OnSettingsPage ? "_" + GameMenu.Instance.CurrentSettingsTab : "") : FarmLifeScreen.Instance.IsOpen ? "tab_life_" + FarmLifeScreen.Instance.Current : "tab_unknown");
                yield return Tap(Key.E, 0.3f);
            }
            Need(Info.Open != was && Info.Open != FarmInfoScreen.Page.None, "E does not turn the page from " + was);
        }
        yield return CloseAll();
    }
    private IEnumerator PanelsBody()
    {
        yield return CloseAll();
        foreach (Key k in new[] { Key.H, Key.N, Key.M, Key.U, Key.K, Key.J })
        {
            yield return Tap(k, 0.5f); yield return Shot("panel_key_" + k);
            if (k == Key.H || k == Key.N || k == Key.M) yield return Tap(k, 0.2f);
            yield return CloseAll();
        }
        yield return Press(Key.V); yield return Game(1f); yield return Shot("third_person", 6); yield return Press(Key.V); yield return Game(0.5f);
    }

    // ------------------------------------------------------------------ pause menu, settings, bank, saves

    private IEnumerator MenuPagesAll()
    {
        yield return Step("pause_menu", 120f, PauseBody()); yield return Step("settings_pages", 300f, SettingsBody());
        yield return Step("finance", 120f, FinanceBody()); yield return SaveLoad();
    }
    private IEnumerator PauseBody()
    {
        yield return CloseAll(); yield return Tap(Key.P, 0.5f); Need(GameMenu.IsOpen, "P does not open the pause menu");
        yield return Shot("pause_top"); yield return Pick("Quit", false); yield return Shot("pause_bottom"); yield return CloseAll();
    }
    private IEnumerator SettingsBody()
    {
        yield return CloseAll(); yield return Tap(Key.P);
        yield return Pick("Settings"); yield return Shot("settings_hub"); yield return Pick("Game");
        Need(GameMenu.Instance.OnSettingsPage, "the Game settings page did not open");
        foreach (var name in GameMenu.SettingsTabNames)
        {
            string tab = "settings_" + GameMenu.Instance.CurrentSettingsTab; yield return Shot(tab);
            int rows = Menu.Rows.Count;
            if (rows > MenuList.MaxVisible) { for (int i = 0; i < rows + 4 && Menu.Selected < rows - 1; i++) yield return Press(Key.DownArrow); yield return Shot(tab + "_end"); }
            yield return Tap(Key.PageDown, 0.3f);
        }
        yield return CloseAll();
    }
    private IEnumerator FinanceBody()
    {
        var bank = BankManager.Instance; Need(bank != null, "no bank"); yield return CloseAll();
        ShopUI.Instance.OpenCategory("Bank"); yield return Real(0.5f);   // what [E] on the bank sign does
        int m0 = Money, debt = bank.Debt, size = BankManager.LoanSizes[0]; yield return Shot("bank");
        bool ok = bank.TakeLoan(size); Expect(ok && bank.Debt > debt && Money > m0, "a loan of " + size + " was refused: " + bank.LoanBlock(size));
        yield return Real(0.3f); yield return Shot("bank_after_loan");
        bank.RepayWhatYouCan(size); Expect(bank.Debt <= debt, "repaying left debt " + bank.Debt); yield return CloseAll();
    }
    private IEnumerator SaveLoad() { yield return Step("save_game", 120f, SaveBody()); yield return Step("load_game", 420f, LoadBody()); }

    private int savedMoney, savedDay; private Vector3 savedPos; private float savedBright;
    private IEnumerator SaveBody()
    {
        yield return CloseAll(); savedMoney = Money; savedDay = WorldClock.Instance.Day; savedPos = Body.position;
        yield return Shot("before_save"); savedBright = lastBrightness;
        yield return Tap(Key.P); yield return Pick("Save game"); yield return WaitPage("Save"); yield return Shot("save_page");
        yield return Press(Key.DownArrow); yield return Tap(Key.Enter, 0.6f); yield return Shot("saved");   // slot 2
        Expect(SaveSlots.HasSlot(2), "slot 2 is empty after saving"); yield return CloseAll();
    }
    private IEnumerator LoadBody()
    {
        Need(SaveSlots.HasSlot(2), "no save in slot 2"); EconomyManager.Instance.AddMoney(777);   // must be gone after loading
        yield return Tap(Key.P); yield return Pick("Load game"); yield return WaitPage("Load"); yield return Shot("load_page");
        yield return Press(Key.DownArrow); yield return Press(Key.Enter); RealTime(); walker = null; yield return Real(4f);
        yield return Until(() => !LoadingScreen.Visible && !GameMenu.IsOpen && EconomyManager.Instance != null && WorldClock.Instance != null && Body != null, 240f, "the loaded farm");
        Fast(); yield return Game(3f); yield return Shot("loaded_farm", 8);
        Expect(Mathf.Abs(lastBrightness - savedBright) <= 0.25f * Mathf.Max(40f, savedBright), "picture after loading differs from before saving: brightness " + savedBright.ToString("F0") + " -> " + lastBrightness.ToString("F0"));
        Note("money " + savedMoney + " -> " + Money + ", day " + savedDay + " -> " + WorldClock.Instance.Day + ", player moved " + Flat(savedPos, Body.position).ToString("F1") + " m");
        Expect(Flat(savedPos, Body.position) < 5f, "after loading the player stands " + Flat(savedPos, Body.position).ToString("F0") + " m from where the game was saved");
        Expect(Money == savedMoney, "money after loading is " + Money + ", saved " + savedMoney); Expect(WorldClock.Instance.Day == savedDay, "wrong day after loading");
    }
    private IEnumerator LanguageBody()
    {
        yield return CloseAll(); bool was = Loc.IsArabic; yield return Tap(Key.L, 0.5f); Expect(Loc.IsArabic != was, "L does not switch the language");
        string p = Loc.IsArabic ? "ar_" : "en_"; yield return Shot(p + "hud");
        ShopUI.Instance.Open(); yield return Real(0.4f); yield return Shot(p + "shop"); yield return CloseAll();
        yield return Tap(Key.H); yield return Shot(p + "help"); yield return Press(Key.H);
        yield return Tap(Key.P); yield return Shot(p + "pause"); yield return CloseAll(); yield return Tap(Key.I);
        for (int i = 0; i < FarmInfoScreen.PageCount; i++) { yield return Shot(p + "tab_" + Info.Open); for (int k = 0; k < 24 && (k == 0 || Info.Open == FarmInfoScreen.Page.None); k++) { if (k > 0 && (k < 9 || k == 23)) yield return Shot(p + "tab_other_" + (GameMenu.IsOpen ? GameMenu.Instance.PageName : Minimap.Instance.FullOpen ? "Map" : "life") + k); yield return Tap(Key.E, 0.2f); } }
        yield return CloseAll(); GameMenu.Instance.OpenSettings(GameMenu.SettingsTab.Game); yield return Real(0.4f);
        for (int i = 0; i < 6; i++) { yield return Shot(p + "settings_" + GameMenu.Instance.CurrentSettingsTab); yield return Tap(Key.PageDown, 0.2f); }
        yield return CloseAll(); yield return Tap(Key.L, 0.1f);
    }

    // ------------------------------------------------------------------ animals, world, weather

    private IEnumerator AnimalBody()
    {
        var pen = AnimalPen.Instance; Need(pen != null, "no animal pen"); var eco = EconomyManager.Instance;
        eco.AddMoney(20000); foreach (string a in new[] { "chicken", "chicken", "sheep", "goat", "cow", "camel" }) if (eco.Animal(a) != null) eco.TryBuy(a);
        Note("robot help: money added, animals bought by script: " + pen.AnimalCount); float w0 = pen.WaterLevel;
        yield return Use(Nearest<PenTask>(pen.transform.position, t => t.kind == PenTaskKind.Water), "water trough", "pen_trough"); yield return Game(0.5f);
        Note("water " + w0.ToString("F2") + " -> " + pen.WaterLevel.ToString("F2")); yield return Shot("pen_watered");
        yield return Use(Nearest<PenBoard>(pen.transform.position), "records board"); yield return Real(0.4f); yield return Shot("animal_records"); yield return CloseAll();
        Vector3 c = pen.transform.position + Vector3.up; yield return Tour("animals_close", c + new Vector3(7f, 3f, 7f), c);
        CheckWorld(pen.transform.position, 25f, "animal pen");
    }
    private Camera tourCam;
    /// <summary>A free camera for one picture of a place (the player stays where they are).</summary>
    private IEnumerator Tour(string name, Vector3 from, Vector3 at)
    {
        Pace(0.05f, 1); var main = Camera.main;
        if (tourCam == null)
        {
            var go = new GameObject("Playtest Camera"); DontDestroyOnLoad(go); tourCam = go.AddComponent<Camera>();
            tourCam.nearClipPlane = 0.2f; tourCam.farClipPlane = 2600f; tourCam.fieldOfView = 60f; tourCam.depth = 40f; GraphicsEnhancer.ConfigureCamera(tourCam);
        }
        float g; if (TerrainHeight(from, out g) && from.y < g + 1.7f) from.y = g + 1.7f;
        tourCam.transform.position = from; tourCam.transform.rotation = Quaternion.LookRotation(at - from);
        tourCam.enabled = true; if (main != null) main.enabled = false;
        var hud = new List<Canvas>(); foreach (var cv in FindObjectsByType<Canvas>(FindObjectsSortMode.None)) if (cv.enabled && cv.isRootCanvas && cv.renderMode != RenderMode.WorldSpace) { cv.enabled = false; hud.Add(cv); }
        yield return Frames(8); yield return RawShot(name);
        foreach (var cv in hud) if (cv != null) cv.enabled = true;
        tourCam.enabled = false; if (main != null) main.enabled = true; Fast();
    }
    private IEnumerator NightBody()
    {
        var c = WorldClock.Instance; Vector3 at = FarmFields.Instance.GridCenter; Fast();
        foreach (float h in new[] { 0f, 0.25f, 0.5f, 0.58f, 0.75f })
        {
            c.ApplyRemote(c.Day, h, Weather.Sunny); yield return Game(3f); int pct = Mathf.RoundToInt(h * 100f);
            yield return Tour("time_" + pct + "pct", at + new Vector3(-26f, 9f, -26f), at); Note(pct + "% of the day = clock " + c.TimeText());
        }
        yield return Shot("night_from_the_player");
    }
    private IEnumerator WeatherBody()
    {
        var c = WorldClock.Instance; Fast();
        foreach (Weather w in Enum.GetValues(typeof(Weather))) { c.ApplyRemote(c.Day, 0.2f, w); yield return Game(4f); Expect(c.Weather == w, "weather is " + c.Weather); yield return Shot("weather_" + w, 6); }
        c.ApplyRemote(c.Day, 0.2f, Weather.Sunny);
        string storm = null; foreach (var e in EventDirector.Instance.AllEvents) if (e.type == "haboob") storm = e.id;
        if (storm != null && EventDirector.Instance.StartNow(storm)) { yield return Film("sandstorm"); yield return Game(4f); yield return Shot("dust_storm", 6); EventDirector.Instance.EndActive(); }
        else Note("no dust storm on this map now");
    }
    /// <summary>The barrage from the river, the fields from the air and ripe wheat, at noon and with the sun low.</summary>
    private IEnumerator DeltaViewsBody()
    {
        var ow = OpenWorld.Instance; Need(ow != null && ow.IsBuilt, "the open world is not built"); var c = WorldClock.Instance; Vector3 mid = ow.Layout.Center + new Vector3(-1652f, 0f, 200f), wheat = Vector3.zero;
        var home = ow.Layout.Poi("n_hassan"); Vector3 h = ow.OnGround(home != null ? home.pos : ow.Layout.Pois[0].pos); float edge;
        for (float r = 60f; r < 400f && wheat == Vector3.zero; r += 12f) for (int a = 0; a < 24 && wheat == Vector3.zero; a++) { Vector3 q = h + Quaternion.Euler(0f, a * 15f, 0f) * Vector3.forward * r; if (ow.Shape.FieldAt(q.x, q.z, out edge) == WorldShape.Wheat && edge > 6f && WorldShape.Early(q.x, q.z) && ow.CropGround(q)) wheat = ow.OnGround(q); }
        foreach (float t in new[] { 0.2f, 0.46f, 0.5f })
        {
            c.ApplyRemote(c.Day, t, Weather.Sunny); int pct = Mathf.RoundToInt(t * 100f); Note(pct + "% = " + c.TimeText()); ow.StreamNow(mid); yield return Game(2f);
            yield return Tour("barrage_side_" + pct, mid + new Vector3(6f, 1.5f, -34f), mid + new Vector3(0f, 0f, 0f)); yield return Tour("barrage_far_" + pct, mid + new Vector3(60f, 6f, -90f), mid);
            ow.StreamNow(h); yield return Game(2f); yield return Tour("fields_air_" + pct, h + new Vector3(-30f, 22f, -60f), h + new Vector3(60f, 0f, 60f));
            if (wheat != Vector3.zero) { ow.StreamNow(wheat); yield return Game(1f); foreach (int s in new[] { 0, 180 }) yield return Tour("wheat_" + pct + (s == 0 ? "_a" : "_b"), wheat + Quaternion.Euler(0f, 40f + s, 0f) * new Vector3(0f, 2.2f, -9f), wheat + Vector3.up * 0.7f); }
        }
    }
    private IEnumerator PlacesBody()
    {
        var ow = OpenWorld.Instance; Need(ow != null && ow.IsBuilt, "the open world is not built"); WorldClock.Instance.ApplyRemote(WorldClock.Instance.Day, 0.2f, Weather.Sunny);
        Vector3 farm = FarmFields.Instance.GridCenter;
        yield return Tour("place_farm_from_above", farm + new Vector3(-60f, 45f, -60f), farm); CheckWorld(farm, 90f, "farm");
        Note(ow.Layout.Pois.Count + " places, " + ow.Trees + " trees, " + ow.Signs + " signs");
        foreach (var p in ow.Layout.Pois)
        {
            Vector3 c = ow.OnGround(p.pos); float r = Mathf.Clamp(p.radius, 12f, 45f);
            yield return Tour("place_" + p.id, c + new Vector3(-r, r * 0.45f, -r), c + Vector3.up * 2f); CheckWorld(c, r + 15f, p.id);
        }
        if (ow.Layout.Pois.Count > 0) { var p = ow.Layout.Pois[0]; yield return Teleport(ow.OnGround(p.pos), 5f, p.id); yield return Game(3f); yield return Shot("on_foot_" + p.id, 6); }
    }
    private IEnumerator DeltaBody()
    {
        ShopUI.Instance.Open(); yield return Real(0.5f); yield return Shot("delta_shop");
        foreach (var t in FindObjectsByType<TMPro.TextMeshProUGUI>(FindObjectsSortMode.None))
            if (t.isActiveAndEnabled && t.text != null && System.Text.RegularExpressions.Regex.IsMatch(t.text, @"\bSAR\b")) AddIssue("wrong-currency", "SAR on the Egypt map: " + Snip(t.text));
        yield return CloseAll(); yield return Tap(Key.I); yield return Shot("delta_inventory"); yield return CloseAll();
        Info.Show(FarmInfoScreen.Page.Prices); yield return Real(0.4f); yield return Shot("delta_prices"); yield return CloseAll();
    }
}
#endif
