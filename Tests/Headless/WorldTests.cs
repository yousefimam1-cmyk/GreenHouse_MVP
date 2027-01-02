// Open world (Assets/Scripts/World): terrain tiles around the scene terrain, road graph, places, selling at a place,
// expansion land, map + waypoint + fast travel, signposts, culling, the Delta layout and the open-world missions.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;

static class WorldTests
{
    static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

    public static void Run()
    {
        TownCar.All.Clear();   // cars of the worlds of earlier sections: nothing switches them off here, and they would hold up the new ones
        Console.WriteLine("Open world: terrain, roads, places, selling, land, map, fast travel");
        Program.BuildWorld();
        FakeEngine.Run(3f);
        for (int i = 0; i < 400 && LoadingScreen.Visible; i++) FakeEngine.Tick(0.1f);
        Loc.SetLanguage(Language.English);
        int e0 = FakeEngine.Errors.Count;
        var w = OpenWorld.Instance;
        T.Check("World: built at scene start", w != null && w.IsBuilt && w.BuiltRegion == "najd", w == null ? "null" : w.BuiltRegion);
        var L = w.Layout;
        w.CoreRect(out var cmin, out var cmax);
        float coreArea = (cmax.x - cmin.x) * (cmax.z - cmin.z), worldArea = (L.Half * 2f) * (L.Half * 2f);
        T.Check("World: at least 2.4 x 2.4 km, > 25x the old playable area", L.Half >= 1200f && worldArea > coreArea * 25f, $"half {L.Half} core {coreArea} world {worldArea}");
        T.Check("World: 24 terrain tiles around the scene terrain, low-res heightmaps", w.Tiles.Count == 24 && w.HeightmapResolution <= 257
            && w.Tiles.All(t => t.terrainData != null && !t.drawTreesAndFoliage && t.basemapDistance <= 300f));
        var tileArea = w.Tiles.Sum(t => t.terrainData.size.x * t.terrainData.size.z);
        T.Check("World: tiles cover the world minus the scene terrain", Math.Abs(tileArea + coreArea - worldArea) < worldArea * 0.001f, tileArea + "");
        T.Check("World: tiles are neighbours of each other (seamless LOD)", w.Tiles.Count(t => t.rightNeighbor != null || t.leftNeighbor != null) >= 20);
        // soft edge: ground rises at the rim, invisible walls at the very edge
        float mid = w.Shape.Final(L.Center.x + L.Half * 0.3f, L.Center.z - L.Half * 0.8f);
        float rim = w.Shape.Final(L.Center.x + L.Half * 0.3f, L.Center.z - L.Half + 5f);
        T.Check("World: soft edge rises at the rim, 4 edge walls far away", rim > mid + 15f && w.EdgeWalls.Count == 4
            && w.EdgeWalls.All(e => Math.Abs(Math.Abs(e.transform.position.x - L.Center.x) - L.Half) < 10f || Math.Abs(Math.Abs(e.transform.position.z - L.Center.z) - L.Half) < 10f), mid + " -> " + rim);
        // terrain heights come from the shape (sample a tile)
        var probe = new Vector3(L.Center.x + L.Half * 0.75f, 0f, L.Center.z + L.Half * 0.75f);
        var tile = w.Tiles.First(t => probe.x >= t.transform.position.x && probe.x <= t.transform.position.x + t.terrainData.size.x && probe.z >= t.transform.position.z && probe.z <= t.transform.position.z + t.terrainData.size.z);
        float th = tile.SampleHeight(probe) + tile.transform.position.y, sh = w.BaseY + w.Shape.Final(probe.x, probe.z);
        T.Check("World: terrain tiles hold the generated ground", Math.Abs(th - sh) < 1.5f, th + " vs " + sh);
        T.Check("World: surface layers painted (at least 3 textured layers, one alphamap channel each)", tile.terrainData.terrainLayers.Length >= 3 && tile.terrainData.alphamaps != null
            && tile.terrainData.alphamaps.GetLength(2) == tile.terrainData.terrainLayers.Length && tile.terrainData.terrainLayers.All(l => l != null && l.diffuseTexture != null));

        // ---- roads
        var reach = L.Reachable();
        var unreachable = L.Pois.Where(p => !reach.Contains(p.node)).Select(p => p.id).ToList();
        T.Check("Roads: every place is connected to the farm (graph search)", unreachable.Count == 0 && L.Pois.Count >= 12, string.Join(",", unreachable));
        T.Check("Roads: all places within driving distance by road", L.Pois.All(p => p.kind == PoiKind.Farm || L.RoadDistance(L.Pois[L.FarmPoi].node, p.node) < L.Half * 6f));
        var farmRoad = L.Roads.First(r => r.inCore);
        T.Check("Roads: the farm road starts at the farm gate and leaves the scene terrain", Flat(farmRoad.path[0] - FarmPlan.Flat("gate")).magnitude < 1f
            && L.CoreDistance(farmRoad.path[farmRoad.path.Count - 1]) < 1f);
        T.Check("Roads: an asphalt ring highway with dirt tracks to farms and land", L.Roads.Count(r => r.asphalt && r.highway && r.width == WorldLayout.HighwayWidth) >= 6 && L.Roads.Any(r => !r.asphalt) && L.Ring.Count > 100);
        var ring = L.Roads.First(r => r.highway);
        var rp = ring.path[ring.path.Count / 2];
        T.Check("Roads: ground flattened under the road (profile)", Math.Abs(w.Shape.Final(rp.x, rp.z) - ring.profile[ring.path.Count / 2]) < 0.3f);
        float maxGrade = 0f;
        foreach (var r in L.Roads.Where(r => !r.inCore)) for (int i = 1; i < r.path.Count; i++) { float d = Flat(r.path[i] - r.path[i - 1]).magnitude; if (d > 1f) maxGrade = Math.Max(maxGrade, Math.Abs(r.profile[i] - r.profile[i - 1]) / d); }
        T.Check("Roads: drivable grades (< 20%)", maxGrade < 0.2f, maxGrade + "");
        T.Check("Roads: asphalt on the highway, sand off-road (Najd)", DriveSurfaces.At(rp) == DriveSurface.Asphalt
            && DriveSurfaces.At(new Vector3(L.Center.x - L.Half * 0.85f, 0f, L.Center.z + L.Half * 0.85f)) == DriveSurface.Sand);
        T.Check("Roads: the farm road is asphalt on the scene terrain too", DriveSurfaces.At(farmRoad.path[farmRoad.path.Count / 2]) == DriveSurface.Asphalt);
        var mine = (Transform)typeof(OpenWorld).GetField("root", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(w);   // only this world's boards: a world an earlier section built can still stand
        int boards = SignBoard.All.Count(b => b != null && b.transform.IsChildOf(mine) && b.transform.parent.parent.name == "Signposts" && b.texts.Count == 2 && !string.IsNullOrEmpty(b.texts[0].text));
        T.Check("Roads: signposts at junctions (EN + AR)", w.Signs >= 6 && boards == w.Signs, w.Signs + " signs, " + boards + " boards");
        int gateNode = L.Nodes.FindIndex(n => n.roads.Any(ri => L.Roads[ri].inCore) && n.poi < 0);
        var gateLines = w.SignLines(gateNode);
        T.Check("Roads: the farm gate sign lists the town and the nearest places by road", gateLines.Any(g => g.poi.id == "town") || gateLines.Count == 5, string.Join(",", gateLines.Select(g => g.poi.id)));

        // ---- places
        string[] najd = { "town", "fuel", "dealer", "silo", "dairy", "fodder", "port" };
        T.Check("Places (Najd): town, fuel, dealership, silo, dairy co-op, fodder traders, dry port, 3 neighbour farms, 3 land parcels",
            najd.All(id => L.Poi(id) != null && w.Places.ContainsKey(id)) && L.Pois.Count(p => p.kind == PoiKind.Neighbour) == 3 && L.Parcels.Count == 3);
        var badPlaces = L.Pois.Where(p => p.kind != PoiKind.Farm && (L.InCore(p.pos, p.radius * 0.5f) || !L.InWorld(p.pos, WorldShape.EdgeBand))).Select(p => p.id + p.pos).ToList();
        T.Check("Places: outside the scene terrain, inside the world", badPlaces.Count == 0, string.Join(" ", badPlaces));
        T.Check("Places: selling points are market points of this map", L.Pois.Where(p => p.Sells).All(p => MarketManager.Instance.Point(p.sellPoint) != null));
        var townVisual = w.Places["town"].Find("Visual");
        T.Check("Places: merged meshes (one per material) + cheap box colliders (one per building)", townVisual != null && townVisual.GetComponentsInChildren<BoxCollider>().Length >= 40 && townVisual.GetComponentsInChildren<BoxCollider>().Length < 260
            && townVisual.gameObject.layer == DesertProps.PropLayer && townVisual.GetComponentsInChildren<MeshRenderer>(true).Length <= 60,
            townVisual == null ? "null" : townVisual.GetComponentsInChildren<BoxCollider>().Length + " cols " + townVisual.GetComponentsInChildren<MeshRenderer>(true).Length + " renderers");
        T.Check("Places: each has a map icon", L.Pois.Where(p => p.kind != PoiKind.Farm).All(p => w.Places[p.id].GetComponent<MinimapIcon>() != null));
        T.Check("Places: neighbour farms have workers (when models exist) and trees are scattered", w.Trees > 50, w.Trees + "");

        // ---- culling
        var player = GameObject.Find("PlayerCapsule").transform;
        FakeEngine.Run(0.5f);
        var portVisual = w.Places["port"].Find("Visual").gameObject;
        var fuelLabel = w.Places["fuel"].Find("Name").gameObject;
        T.Check("Culling: far places switched off (labels too)", !fuelLabel.activeSelf && w.ActiveCulled < w.CulledCount, w.ActiveCulled + "/" + w.CulledCount);
        Vector3 home = player.position;
        player.position = w.OnGround(L.Poi("fuel").arrival, 1f);
        FakeEngine.Run(0.5f);
        T.Check("Culling: places come back when you get near", fuelLabel.activeSelf);

        // ---- discovery + missions hooks
        T.Check("Discovery: getting near a place unlocks it for fast travel", w.Seen(L.Poi("fuel")) && !w.Seen(L.Poi("port")));
        var mm = MissionManager.Instance;
        int wRoad = Array.FindIndex(mm.Missions, m => m.id == "w_road");
        var camp = CampaignManager.Instance;
        T.Check("Campaign (Najd): chapter 8 'The Open Road' starts with the open-world missions", wRoad == mm.PlaceOf(45) && camp.Chapters.Length == 8 && mm.PlaceOf(camp.Chapters[7].fromMission - 1) == wRoad
            && new[] { "w_road", "w_town_sell", "w_dealer", "w_land", "w_travel" }.All(id => mm.Missions.Any(m => m.id == id)), wRoad + "");
        T.Set(mm, "<Index>k__BackingField", wRoad); T.Set(mm, "<Progress>k__BackingField", 0f);
        var target = typeof(ObjectiveMarker).GetMethod("FindTarget", BindingFlags.NonPublic | BindingFlags.Static);
        object[] args = { 0f };
        var tt = (Transform)target.Invoke(null, args);
        T.Check("Missions: the objective marker points at the town", tt == w.Places["town"], tt == null ? "null" : tt.name);
        int money0 = EconomyManager.Instance.Money;
        player.position = w.OnGround(L.Poi("town").pos, 1f);
        FakeEngine.Run(0.5f);
        T.Check("Missions: reaching the town completes 'The road to town'", mm.Current?.id == "w_town_sell" && EconomyManager.Instance.Money >= money0 + 300, mm.Current?.id);

        // ---- selling at a specific place uses that place's prices
        var eco = EconomyManager.Instance; var market = MarketManager.Instance;
        var silo = L.Poi("silo");
        float g0 = market.Glut("mill", "wheat"), gSouq = market.Glut("souq", "wheat");
        float unit = market.Price("wheat", "mill") / (1f - g0);
        var millPt = market.Point("mill");
        float g1 = MarketMath.GlutAfter(millPt, g0, 100f);
        float mul = Career.SellMultiplier * (Regions.Current.market > 0f ? Regions.Current.market : 1f);
        int expected = Mathf.RoundToInt(MarketMath.SaleValue(unit, g0, g1, 100f) * MarketManager.DirectSaleBonus * mul);
        var cargo = new Dictionary<string, float> { { "wheat", 100f }, { "onion", 20f } };
        int before = eco.Money;
        var notes = new List<string>();
        int earned = w.SellHere(silo, cargo, notes);
        T.Check("Selling: the silo pays its own wheat price (+ direct bonus, no haul)", Math.Abs(earned - expected) <= Math.Max(2, expected * 0.02f) && eco.Money - before >= earned, earned + " vs " + expected + " (money +" + (eco.Money - before) + ")");
        T.Check("Selling: only that point's market moves (silo glut up, souq unchanged)", market.Glut("mill", "wheat") > g0 && Math.Abs(market.Glut("souq", "wheat") - gSouq) < 1e-5f);
        T.Check("Selling: goods the place doesn't buy stay loaded", cargo.Count == 1 && cargo.ContainsKey("onion") && notes.Any(n => n.Contains("doesn't buy")), string.Join(" | ", notes));
        // truck parked on the town pad sells the load there (and counts for the mission)
        var truck = FarmTruck.Instance;
        truck.transform.position = w.OnGround(L.Poi("town").pos, 0.6f);
        truck.Interact();
        truck.Cargo.Clear(); truck.Cargo["wheat"] = 1600f;
        T.SetProp(truck, "Speed", 0f);
        int m1 = eco.Money;
        FakeEngine.Run(1f);
        T.Check("Selling: the truck sells at the town pad it is parked on", truck.Cargo.Count == 0 && eco.Money > m1, eco.Money - m1 + "");
        T.Check("Missions: 1,500 kg sold in town completes 'Sell in town'", mm.Current?.id == "w_dealer", mm.Current?.id);
        // workshop and fuel
        truck.transform.position = w.OnGround(L.Poi("dealer").pos, 0.6f);
        FakeEngine.Run(0.5f);
        T.Check("Workshop: parked in the dealership yard counts as a workshop, visit completes the mission", truck.AtWorkshop && mm.Current?.id == "w_land", mm.Current?.id);
        T.SetProp(truck, "Fuel", 10f);
        truck.transform.position = w.OnGround(L.Poi("fuel").pos, 0.6f);
        int m2 = eco.Money;
        FakeEngine.Run(2f);
        T.Check("Fuel station refuels the parked vehicle for money", truck.Fuel > 10f && eco.Money < m2, truck.Fuel + "");
        T.SetProp(truck, "Speed", 0f); truck.Exit();

        // ---- expansion land
        var land = WorldLand.Instance;
        var parcel = L.Parcels[0];
        var ff = FarmFields.Instance;
        int plots0 = ff.Fields.Count;
        eco.AddMoney(200000);
        int m3 = eco.Money;
        var sign = UnityEngine.Object.FindObjectsByType<WorldLandSign>(FindObjectsSortMode.None).First(s => s.Parcel == parcel);
        T.Check("Land: for-sale sign with price", sign.InteractionPrompt.Contains(parcel.price.ToString("N0")), sign.InteractionPrompt);
        var targetLand = (Transform)target.Invoke(null, new object[] { 0f });
        T.Check("Missions: the land mission points at a for-sale sign", targetLand != null && targetLand.GetComponent<WorldLandSign>() != null);
        sign.Interact();
        var bought = land.FieldOf(parcel);
        T.Check("Land: buying adds one FarmCore field over the parcel (own id / saved cells)", ff.Fields.Count == plots0 + 1 && eco.Money == m3 - parcel.price + mm.Missions.First(m => m.id == "w_land").reward
            && bought != null && bought.id >= FarmFields.WorldFieldBase && L.InWorld(bought.center) && bought.Area >= parcel.Plots * parcel.plotSize * parcel.plotSize, ff.Fields.Count + " " + eco.Money);
        T.Check("Land: owned, sign gone, map icon turns green, mission done", land.Owned(parcel) && sign == null && mm.Current?.id == "w_travel"
            && w.Places[L.Pois.First(x => x.parcel == parcel).id].GetComponent<MinimapIcon>().color.g > 0.8f, mm.Current?.id);
        var newPlot = bought;
        eco.AddSeeds("wheat", (int)(newPlot.Area / 100f) + 2); ff.SetSowCrop("wheat");
        FC.Prepare(newPlot); FC.Sow(newPlot, "wheat");
        T.Check("Land: the new field works like the farm's (cultivate + sow by tractor)", FC.Sown(newPlot) == newPlot.Cells, FC.Sown(newPlot) + " / " + newPlot.Cells);
        T.Check("Land: can't buy twice", !land.Buy(parcel));
        w.BuildWorld();
        FakeEngine.Run(0.2f);
        T.Check("Land: owned field comes back once after a rebuild (no duplicates, its crop kept)", ff.Fields.Count == plots0 + 1 && ff.Fields.Count(f => f.id >= FarmFields.WorldFieldBase) == 1
            && FC.Sown(ff.Fields.First(f => f.id >= FarmFields.WorldFieldBase)) == newPlot.Cells, ff.Fields.Count + "");
        L = w.Layout;
        T.Check("Land: the farm and land office fields keep their own ids", ff.Fields.Where(f => f.source != "farm" && !f.source.StartsWith("world")).All(f => f.id < FarmFields.WorldFieldBase) && ff.Fields.Where(f => f.source == "farm").All(f => f.id < 10));

        // ---- map, waypoint, fast travel
        var map = WorldMap.Instance; var mini = Minimap.Instance;
        T.Check("Map: lists every place of the world", map.Entries.Count == L.Pois.Count && map.Entries.Any(e => e.id == "port"));
        player.position = home;
        mini.SetFull(true);
        FakeEngine.Run(0.6f);
        T.Check("Map: the full map frames the whole world with the places list", mini.FullRange > 900f && map.PanelVisible && map.ListText != "" && map.Entries.Any(e => e.nameEn == "Town market") && map.Entries.Any(e => e.nameEn == "Farmland for sale"), mini.FullRange + "");
        var town = L.Poi("town");
        float k = mini.fullSize * 0.5f / mini.FullRange;
        Vector2 px = new Vector2((town.pos.x - mini.Center.x) * k + 3f, (town.pos.z - mini.Center.z) * k - 2f);
        map.MapClick(px, k, mini.Center, map.Entries);
        T.Check("Waypoint: a click near the town on the map snaps to it", map.WaypointPoi == town);
        float wd = map.WaypointDistance(player.position);
        T.Check("Waypoint: distance from the player", Math.Abs(wd - Flat(town.pos - player.position).magnitude) < 0.5f, wd + "");
        mini.SetFull(false);
        FakeEngine.Tick(0.1f);
        string hud = string.Join("\n", HudLines.Status.Select(f => f()).Where(s => !string.IsNullOrEmpty(s)));
        T.Check("Waypoint: HUD line with name, distance and direction", hud.Contains("Waypoint: Town market") && hud.Contains(" m") && hud.Contains("north"), hud);
        T.Check("Waypoint: beam marker and a W on the minimap", MinimapIcon.All.Any(i => i.letter == "W" && i.isActiveAndEnabled));
        // fast travel
        var port = L.Poi("port");
        T.Check("Fast travel: only to visited places", map.FastTravelBlock(port) == "Visit it first to unlock fast travel" && !map.FastTravel(port));
        int fee = map.Fee(town, player.position);
        int m4 = eco.Money;
        bool moved = map.FastTravel(town);
        T.Check("Fast travel: moves the player to the place and charges the fee", moved && Flat(player.position - town.arrival).magnitude < 2f && eco.Money == m4 - fee + mm.Missions.First(m => m.id == "w_travel").reward + camp.Chapters[7].reward && fee > WorldMap.FeeBase,
            moved + " fee " + fee + " money " + (m4 - eco.Money));
        T.Check("Fast travel: completes the open-world chapter", mm.Current == null || mm.Index > Array.FindIndex(mm.Missions, m => m.id == "w_travel"));
        T.Check("Fast travel: not to where you already are", map.FastTravelBlock(town) == "You are already here");
        player.position = home;

        // ---- every play mode gets the world (not gated by campaign progress)
        SaveData.SetInt(GameModes.ModeKey, (int)GameModes.Mode.FreePlay);
        T.Set(mm, "<Index>k__BackingField", 0);
        w.BuildWorld();
        T.Check("Modes: free play at mission 1 builds the same world", w.IsBuilt && w.Layout.Pois.Count == L.Pois.Count && w.Tiles.Count == 24);
        SaveData.SetInt(GameModes.ModeKey, (int)GameModes.Mode.Campaign);

        // ---- the farm opens onto the world (no berm ring), roads without kerbs, view distance
        var core = OpenWorld.CoreTerrain;
        T.Check("Rim: the scene terrain is opened at world build", core == null || WorldRim.IsOpen(core));   // the headless scene has no terrain
        {
            // a scene-like terrain: 200 m, farm ground at 2 m, an 8 m berm 4-30 m inside the edge
            var bgo = new GameObject("Berm Test Terrain"); var bt = bgo.AddComponent<Terrain>(); bgo.AddComponent<TerrainCollider>();
            bt.terrainData = new TerrainData { heightmapResolution = 65, size = new Vector3(200f, 50f, 200f) };
            var hb = new float[65, 65];
            for (int z = 0; z < 65; z++) for (int x = 0; x < 65; x++) { float e = Math.Min(Math.Min(x, 64 - x), Math.Min(z, 64 - z)) * 200f / 64f; hb[z, x] = (2f + (e > 4f && e < 30f ? 8f : 0f)) / 50f; }
            bt.terrainData.SetHeights(0, 0, hb);
            bool opened = WorldRim.Open(bt);
            var core0 = bt;
            var cd = core0.terrainData; Vector3 co = core0.transform.position;
            T.Check("Rim: the edge berms are eased down to the farm level", opened && WorldRim.Changed > 0 && Math.Abs(WorldRim.RimHeight - 2f) < 0.05f && Math.Abs(core0.SampleHeight(new Vector3(100f, 0f, 100f)) - 2f) < 0.01f,
                WorldRim.Changed + " rim " + WorldRim.RimHeight);
            float worst = 0f;
            for (float u = 0.1f; u < 0.95f; u += 0.1f)
                foreach (var e in new[] { new Vector3(co.x + cd.size.x * u, 0f, co.z + 1f), new Vector3(co.x + cd.size.x - 1f, 0f, co.z + cd.size.z * u), new Vector3(co.x + cd.size.x * u, 0f, co.z + cd.size.z - 1f), new Vector3(co.x + 1f, 0f, co.z + cd.size.z * u) })
                    worst = Math.Max(worst, Math.Abs(core0.SampleHeight(e) - WorldRim.RimHeight));
            T.Check("Rim: flat at the rim level all round the edge (no wall between farm and world)", worst < 0.05f, worst + "");
            T.Check("Rim: the TerrainData asset is not changed (runtime copy)", ReferenceEquals(cd, bt.GetComponent<TerrainCollider>().terrainData) && cd.name.Contains("(runtime)"));
            UnityEngine.Object.Destroy(bgo);
        }
        T.Check("Roads: carriageway widths highway 8 / asphalt 6 / farm 5 / dirt 3.5 m", L.Roads.Where(r => r.highway).All(r => r.width == 8f) && L.Roads.First(r => r.inCore).width == 5f
            && L.Roads.Where(r => !r.asphalt).All(r => r.width == WorldLayout.DirtWidth));
        var onRoad = ring.path[ring.path.Count / 3];
        T.Check("Roads: the road surface sits just on the drawn ground (no kerb)", Math.Abs(w.RoadSurfaceY(onRoad) - w.TerrainY(onRoad) - OpenWorld.RoadLift) < 1e-3f && OpenWorld.RoadLift < 0.1f);
        T.Check("Roads: the ground beside the carriageway is level with it (shoulder + flat pad)", Math.Abs(w.Shape.Final(onRoad.x, onRoad.z) - w.Shape.Final(onRoad.x + WorldLayout.HighwayWidth * 0.5f + 1.5f, onRoad.z)) < 0.25f);
        T.Check("View: game cameras see the whole world (far clip), haze capped", Camera.main.farClipPlane >= w.ViewDistance && w.ViewDistance >= 2000f && OpenWorld.FogCap < 0.003f, Camera.main.farClipPlane + "");
        T.Check("Edge dunes: the closed ring of dunes is gone (the open world is the horizon)", DesertDressing.Instance == null || DesertDressing.Instance.Dunes == 0);
        GroundChecks(w);

        // ---- the town
        var tn = w.Town;
        T.Check("Town: built with a street grid and 40+ buildings", tn != null && tn.plan.Buildings >= 40 && tn.plan.streets.Count == 5, tn == null ? "null" : tn.plan.Buildings + "");
        T.Check("Town: no building stands on a street", tn.plan.lots.All(l => !tn.plan.streets.Any(a => a.Contains(l.c, -0.5f))));
        T.Check("Town: mosque, fuel station, dealership, animal market, bank, cafe, seed shop, general store", new[] { WorldTown.Use.Mosque, WorldTown.Use.Fuel, WorldTown.Use.Dealer, WorldTown.Use.AnimalMarket, WorldTown.Use.Bank, WorldTown.Use.Cafe, WorldTown.Use.SeedShop, WorldTown.Use.GeneralStore }.All(u => tn.plan.lots.Any(l => l.use == u)));
        T.Check("Town: working shops (Seeds, Supplies, Animals, Vehicles, Cafe, Bank)", new[] { "Seeds", "Supplies", "Animals", "Vehicles", "Cafe" }.All(c => tn.shops.OfType<TownShop>().Any(x => x.category == c)) && tn.shops.Any(x => x is BankSign)
            && tn.shops.All(x => x.gameObject.layer == 7));
        T.Check("Town: shop signs in English and Arabic", tn.plan.signs.Count >= 6 && tn.plan.lots.Count(x => SponsorSlots.On(x.slot)) >= 8 && tn.plan.signs.All(x => !string.IsNullOrEmpty(x.en) && !string.IsNullOrEmpty(x.ar)) && tn.plan.signs.All(x => Loc.HasTranslation(x.en)),
            string.Join(",", tn.plan.signs.Where(x => !Loc.HasTranslation(x.en)).Select(x => x.en)));
        T.Check("Town: people on the sidewalks, cars on the streets, trees", tn.walkers.Count >= 10 && tn.cars.Count >= 4 && tn.trees >= 20 && tn.parked >= 4, $"walkers {tn.walkers.Count} cars {tn.cars.Count} trees {tn.trees} parked {tn.parked}");
        {
            var player0 = GameObject.FindGameObjectWithTag("Player").transform; Vector3 back = player0.position;
            player0.position = L.Poi("town").pos + Vector3.up * 200f;   // close enough that the town is not culled
            T.Set(WorldClock.Instance, "<DayProgress>k__BackingField", 0.075f); FakeEngine.Run(1f);   // 07:48: everybody is on the way to work
            float walked0 = tn.walkers.Sum(x => x.Travelled), drove0 = tn.cars.Sum(x => x.Travelled);
            FakeEngine.Run(6f);
            T.Check("Town: pedestrians walk and cars drive", tn.walkers.Sum(x => x.Travelled) > walked0 + 5f && tn.cars.Sum(x => x.Travelled) > drove0 + 10f,
                "walked " + (tn.walkers.Sum(x => x.Travelled) - walked0) + " drove " + (tn.cars.Sum(x => x.Travelled) - drove0) + " cars yielding " + tn.cars.Count(x => x.Yielding) + "/" + tn.cars.Count);
            var car = tn.cars[0];
            player0.position = car.transform.position + car.transform.forward * 4f;
            T.Check("Town: a car stops for the player in front of it", car.Blocked());
            player0.position = back;
        }
        var cafe = tn.shops.OfType<TownShop>().First(x => x.category == "Cafe");
        int teaMoney = eco.Money;
        T.Check("Town: tea at the cafe costs 5", cafe.Tea() && eco.Money == teaMoney - TownShop.TeaPrice && Loc.HasTranslation("[E] Tea - {0} SAR"));
        T.Check("Town: the town fuel station refuels", tn.fuel != null && w.AtFuel(tn.fuel.position) && !w.AtFuel(L.Poi("town").pos + Vector3.right * 300f));

        // ---- never stuck
        var sr = StuckRescue.Instance;
        T.Check("Stuck: rescue system running, step offset raised", sr != null && GameObject.FindGameObjectWithTag("Player").GetComponent<CharacterController>().stepOffset >= StuckRescue.StepOffset - 0.01f);
        {
            var pl = GameObject.FindGameObjectWithTag("Player").transform; Vector3 back = pl.position;
            float yaw = 0f;
            T.Check("Stuck: an open spot on a nearby road is found", StuckRescue.FindSpot(ring.path[5] + Vector3.right * 6f, 0.6f, false, out var spot, ref yaw) && Flat(spot - ring.path[5]).magnitude < 12f);
            var intro = UnityEngine.Object.FindAnyObjectByType<StoryIntro>();   // no panel open (pushing in a menu is not walking)
            if (intro != null) typeof(StoryIntro).GetMethod("Close", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(intro, null);
            // nor a film or a card left over from a section run before this one: rescue rightly waits for those
            bool auto = CutsceneDirector.AutoPlay; CutsceneDirector.AutoPlay = false;
            for (int i = 0; i < 600 && CutsceneDirector.Busy; i++) { CutsceneDirector.Instance.Skip(); FakeEngine.Tick(0.1f); }
            for (int i = 0; i < 8 && UIManager.Instance.IsUIOpened; i++) { UIManager.Instance.SetExternalPanel(false); FakeEngine.Tick(0.1f); }
            CutsceneDirector.AutoPlay = auto;
            FakeEngine.Tick(0.1f);
            int r0 = sr.PlayerRescues;
            StuckRescue.ForceInput = true;
            FakeEngine.Run(StuckRescue.StuckSeconds + 0.6f);
            StuckRescue.ForceInput = false;
            T.Check("Stuck: pushing without moving for 3 s moves the player to open ground", sr.PlayerRescues == r0 + 1, sr.PlayerRescues + $" busy {CutsceneDirector.Busy} open {string.Join(",", UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None).Where(c => c.gameObject.activeInHierarchy && c.sortingOrder > 45).Select(c => c.name))} ext {T.Get(UIManager.Instance, "externalCount")} ui {UIManager.Instance?.IsUIOpened} wall {StuckRescue.AgainstWall(pl, new Vector2(0, 1))} drive {Vehicle.Current?.IsDriving} ts {Time.timeScale} pos {pl.position}");
            // asked for by the player: nearest safe ground, free of charge, every 5 seconds
            var cage = new List<GameObject>(); Vector3 at = Build.OnGround(back); foreach (var o in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right }) { var g = new GameObject("Cage"); g.transform.position = at + o * 0.8f + Vector3.up; var bc = g.AddComponent<BoxCollider>(); bc.size = new Vector3(1.8f, 2f, 0.3f); g.transform.rotation = Quaternion.LookRotation(o); cage.Add(g); }
            pl.position = at; FakeEngine.Run(StuckRescue.Cooldown + 0.5f); int money = eco.Money, u0 = sr.Unstucks; bool went = StuckRescue.Unstuck(); Vector3 spot2 = pl.position;
            T.Check("Unstuck: out of a cage to the nearest open ground, no money lost", went && sr.Unstucks == u0 + 1 && eco.Money == money && Flat(spot2 - at).magnitude > 1.2f && Flat(spot2 - at).magnitude < 12f && StuckRescue.Clear(spot2, 0.4f) && Math.Abs(spot2.y - w.TerrainY(spot2)) < 0.6f, Flat(spot2 - at).magnitude.ToString("F1") + " m");
            T.Check("Unstuck: not again within 5 seconds", !StuckRescue.Unstuck() && pl.position == spot2); foreach (var g in cage) UnityEngine.Object.Destroy(g);
            pl.position = spot2 + Vector3.down * 6f; FakeEngine.Run(1.2f); T.Check("Unstuck: fallen under the ground: back up by itself", pl.position.y > w.TerrainY(pl.position) - 0.5f, (pl.position.y - w.TerrainY(pl.position)).ToString("F1"));
            var tr = Tractor.Instance; Vector3 parked = tr.transform.position; float py = tr.Yaw; tr.Interact(); FakeEngine.Run(StuckRescue.Cooldown + 0.5f); if (Vehicle.Current == tr) { money = eco.Money; Vector3 v0 = tr.transform.position; bool vw = StuckRescue.Unstuck(); FakeEngine.Run(0.5f); T.Check("Unstuck: with the vehicle, upright, still at the wheel, free", vw && Vehicle.Current == tr && eco.Money == money && Flat(tr.transform.position - v0).magnitude > 2f && Vector3.Angle(tr.transform.up, Vector3.up) < 25f, Flat(tr.transform.position - v0).magnitude.ToString("F1") + " m"); tr.Exit(); FakeEngine.Run(0.3f); } else T.Check("Unstuck: tractor entered for the test", false);
            tr.RescueTo(parked, py);
            pl.position = back;
        }
        // ---- what tree is that
        {
            T.Check("Trees: the name comes from the model that stands there", TreeMark.Species("Trees/Sidr_1") == "Sidr" && TreeMark.Species("DatePalm/DatePalm_Mid") == "DatePalm" && TreeMark.Species("NajdHouse/NajdHouse_1") == null && TreeNames.Kinds.All(kn => Loc.HasTranslation(TreeNames.Key(kn))));
            Vector3 foot = L.Center + new Vector3(0f, 500f, 0f); var tree = new GameObject("Sidr"); tree.transform.position = foot; TreeMark.Put(tree, "Sidr"); tree.AddComponent<BoxCollider>(); typeof(TreeMark).GetField("size", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(tree.GetComponent<TreeMark>(), new Vector2(5f, 2.5f));
            Vector3 eye = foot + new Vector3(0f, 1.6f, -8f); Func<Vector3, string> look = p => TreeNames.Find(new Ray { origin = eye, direction = (p - eye).normalized });
            T.Check("Trees: trunk and crown answer, the air beside the trunk and far trees do not", look(foot + Vector3.up) == "Sidr" && look(foot + new Vector3(1.5f, 3.5f, 0f)) == "Sidr" && look(foot + new Vector3(1.8f, 1f, 0f)) == null && TreeNames.Find(new Ray { origin = foot + new Vector3(0f, 1.6f, -18f), direction = Vector3.forward }) == null);
            TreeMark.Put(new GameObject("Ficus"), "Ficus"); T.Check("Trees: a kind without a model of its own stays unnamed", !TreeNames.Known("Ficus") && TreeMark.All.All(m => TreeNames.Known(m.species))); UnityEngine.Object.Destroy(tree);
        }
        T.Check("Vehicles: roads and terrain are never obstacles", VehicleObstacles.IsWalkable(new GameObject("T").AddComponent<TerrainCollider>()) && Vehicle.CrestClearance(0.5f) > 0.1f);

        // ---- texts
        var missing = new List<string>();
        foreach (var f in Directory.GetFiles(Path.Combine(FakeEngine.ResourcesRoot, "..", "Scripts", "World"), "*.cs"))
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(f), "Loc\\.(?:T|Raw)\\(\"((?:[^\"\\\\]|\\\\.)*)\""))
                if (!Loc.HasTranslation(m.Groups[1].Value)) missing.Add(m.Groups[1].Value);
        foreach (var region in new[] { "najd", "nile_delta" }) foreach (var d in WorldLayout.PoiDefs(region)) if (!Loc.HasTranslation(d.nameEn) || string.IsNullOrEmpty(d.nameAr)) missing.Add(d.nameEn);
        foreach (var key in new[] { "Farmland for sale", "Your farm", "north-east", "Not for sale", "You already own this land", "Not available", "Visit it first to unlock fast travel", "You are already here" })
            if (!Loc.HasTranslation(key)) missing.Add(key);
        T.Check("Texts: every open-world text has Arabic (Loc/99_world.json)", missing.Count == 0, string.Join(" | ", missing.Distinct()));

        // ---- Nile Delta layout
        GameMenu.Instance.StartCareer("nile_delta", Career.Start.NewFarmer, Career.Economy.Normal);
        FakeEngine.Run(0.5f);
        L = w.Layout;
        T.Check("Delta: region switch rebuilds the world for the Nile Delta", w.BuiltRegion == "nile_delta" && L.Delta && w.Tiles.Count == 24);
        T.Check("Delta: cotton gin, rice mill, village souq, town, Damietta port, fuel, dealership", new[] { "gin", "ricemill", "village", "town", "port", "fuel", "dealer" }.All(id => L.Poi(id) != null) && L.Poi("silo") == null
            && L.Poi("port").nameEn.Contains("Damietta"));
        T.Check("Delta: canals and fields (off-road is field, not sand)", w.Shape.Canals.Count >= 3 && DriveSurfaces.At(new Vector3(L.Center.x - L.Half * 0.85f, 0f, L.Center.z + L.Half * 0.3f)) == DriveSurface.Field);
        T.Check("Delta: all places reachable from the farm", L.Pois.All(x => L.Reachable().Contains(x.node)));
        T.Check("Delta: own open-world missions and chapter 6", mm.Missions.Length == 38 && mm.Missions.Skip(mm.PlaceOf(20)).Take(5).All(m => m.id.StartsWith("eg_w_")) && camp.Chapters.Length == 6 && camp.Chapters[5].fromMission == 21);
        T.Check("Delta: land bought in Najd stays in Najd", WorldLand.Instance.OwnedCount == 0 && ff.Fields.Count(f => f.id >= FarmFields.WorldFieldBase) == 0);
        GameMenu.Instance.StartCareer("najd", Career.Start.NewFarmer, Career.Economy.Normal);
        FakeEngine.Run(0.5f);
        T.Check("New game: land sold back, places undiscovered", w.BuiltRegion == "najd" && WorldLand.Instance.OwnedCount == 0 && !w.Seen(w.Layout.Poi("town")));
        T.Check("Open world: no errors", FakeEngine.Errors.Count == e0, string.Join(" | ", FakeEngine.Errors.Skip(e0).Take(3)));
    }

    /// <summary>Props on the drawn ground (no floating / sunk trees, signs, places), ground everywhere to the horizon, far clip per preset.</summary>
    static void GroundChecks(OpenWorld w)
    {
        var L = w.Layout;
        // ---- GroundSnap: the terrain under the point (not Terrain.activeTerrain), raycast, then 0
        var ta = new GameObject("Snap Test A").AddComponent<Terrain>(); var tb = new GameObject("Snap Test B").AddComponent<Terrain>();
        ta.terrainData = new TerrainData { heightmapResolution = 33, size = new Vector3(100f, 100f, 100f) };
        tb.terrainData = new TerrainData { heightmapResolution = 33, size = new Vector3(100f, 100f, 100f) };
        var ha = new float[33, 33]; var hb = new float[33, 33];
        for (int z = 0; z < 33; z++) for (int x = 0; x < 33; x++) { ha[z, x] = 0.2f; hb[z, x] = 0.5f + 0.3f * x / 32f; }   // A flat at 20 m, B a 30 % slope from 50 m
        ta.terrainData.SetHeights(0, 0, ha); tb.terrainData.SetHeights(0, 0, hb);
        ta.transform.position = new Vector3(50000f, 10f, 50000f); tb.transform.position = new Vector3(50100f, 10f, 50000f);
        var oldActive = Terrain.activeTerrain; Terrain.activeTerrain = ta;
        GroundSnap.Invalidate();
        T.Check("GroundSnap: height of the terrain under the point, not Terrain.activeTerrain", Math.Abs(GroundSnap.GroundY(new Vector3(50150f, 0f, 50050f)) - (10f + 65f)) < 0.5f
            && Math.Abs(GroundSnap.GroundY(new Vector3(50050f, 0f, 50050f)) - 30f) < 0.01f, GroundSnap.GroundY(new Vector3(50150f, 0f, 50050f)) + "");
        T.Check("GroundSnap: no terrain -> ground raycast (flat test ground at 0)", Math.Abs(GroundSnap.GroundY(new Vector3(90000f, 0f, 90000f))) < 0.01f);
        var floating = new GameObject("Floating crate"); floating.AddComponent<MeshRenderer>(); floating.transform.localScale = new Vector3(1f, 2f, 1f);
        floating.transform.position = new Vector3(50040f, 45f, 50040f);
        var sunk = new GameObject("Sunk crate"); sunk.AddComponent<MeshRenderer>();
        sunk.transform.position = new Vector3(50150f, 20f, 50040f);
        GroundSnap.Snap(floating); GroundSnap.Snap(sunk, 0.02f, true);
        float tilt = Quaternion.Angle(sunk.transform.rotation, Quaternion.identity);
        T.Check("GroundSnap: Snap puts the renderer bottom on the ground (floating and sunk props, within 0.25 m)", Math.Abs(GroundSnap.BottomGap(floating)) <= GroundSnap.Tolerance && Math.Abs(GroundSnap.BottomGap(sunk)) <= GroundSnap.Tolerance,
            GroundSnap.BottomGap(floating) + " / " + GroundSnap.BottomGap(sunk));
        T.Check("GroundSnap: slope align tilts a small prop to the ground (max 20 deg)", tilt > 5f && tilt <= 20.5f, tilt + "");
        foreach (var o in new[] { floating, sunk, ta.gameObject, tb.gameObject }) UnityEngine.Object.Destroy(o);
        Terrain.activeTerrain = oldActive;
        FakeEngine.Tick(0.02f);
        GroundSnap.Invalidate();

        // ---- props of the built world on the drawn ground
        float worstTree = 0f;
        foreach (var b in w.TreeBases) worstTree = Math.Max(worstTree, b.y - w.TerrainY(b));   // > 0 = floating
        float sunkTree = 0f;
        foreach (var b in w.TreeBases) sunkTree = Math.Max(sunkTree, w.TerrainY(b) - b.y);
        T.Check("Ground: open-world trees, palms and shrubs stand on the drawn tiles (none floats, sunk < 0.25 m + slope)", w.TreeBases.Count >= 50 && worstTree <= 0.01f && sunkTree < 1.2f, $"{w.TreeBases.Count} float {worstTree} sunk {sunkTree}");
        float worstGap = 0f; int props = 0; string worstName = "";
        System.Action<string, Vector3> gap = (n, at) => { float g = Math.Abs(at.y - w.TerrainY(at)); props++; if (g > worstGap) { worstGap = g; worstName = n; } };
        foreach (var sign in w.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Sign ") && t.parent != null && t.parent.name == "Signposts")) gap(sign.name, sign.position);
        foreach (var kv in w.Places) gap(kv.Key, kv.Value.position);
        T.Check("Ground: signposts and places sit on the drawn ground (within 0.25 m)", props > 10 && worstGap <= GroundSnap.Tolerance, props + " worst " + worstGap + " " + worstName);
        // farm dressing (palms, trees, house, sell points): prop roots stand on GroundSnap's ground
        var dd = DesertDressing.Instance; int ddProps = 0; float ddWorst = 0f;
        var ddRoot = dd != null ? dd.transform.Find("Desert Dressing") : null;
        if (ddRoot != null)
            foreach (Transform c in ddRoot)
            {
                if (c.GetComponent<Collider>() == null) continue;
                ddProps++; ddWorst = Math.Max(ddWorst, Math.Abs(c.position.y - GroundSnap.GroundY(c.position)));
            }
        T.Check("Ground: farm dressing props (trees, palms, sell points) stand on the ground (within 0.25 m)", ddProps > 5 && ddWorst <= GroundSnap.Tolerance, ddProps + " worst " + ddWorst);
        var probe = new Vector3(L.Center.x + L.Half * 0.6f, 0f, L.Center.z - L.Half * 0.55f);
        T.Check("Ground: world GroundY is the drawn tile height (what props are placed with)", Math.Abs(w.GroundY(probe) - w.TerrainY(probe)) < 1e-3f && Math.Abs(GroundSnap.GroundY(probe) - w.TerrainY(probe)) < 1e-3f);

        // ---- ground everywhere: the play area and a horizon ring around it
        int holes = 0, samples = 0; string first = "";
        float reach = L.Half + Math.Min(w.HorizonReach, 3000f) * 0.95f;
        for (float x = -reach; x <= reach; x += reach / 24f)
            for (float z = -reach; z <= reach; z += reach / 24f)
            {
                var p = new Vector3(L.Center.x + x, 0f, L.Center.z + z); samples++;
                if (!w.HasGroundAt(p)) { holes++; if (first == "") first = p.ToString(); }
            }
        T.Check("Ground: no holes on a grid across the world and out to the horizon", samples > 2000 && holes == 0, holes + "/" + samples + " first " + first);
        T.Check("Ground: horizon ring built (no shadows) at least 2.5 km past the world's edge", w.Horizon != null && w.HorizonReach >= 2500f && w.Horizon.GetComponentsInChildren<MeshRenderer>().Length > 0
            && w.Horizon.GetComponentsInChildren<MeshRenderer>().All(r => r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.Off));
        T.Check("Ground: every world tile uses the preset's terrain LOD (fine pixel error)", w.Tiles.All(t => t.heightmapPixelError <= GraphicsEnhancer.PresetPixelError(GraphicsEnhancer.Preset) && t.heightmapPixelError <= 3f));

        // ---- view distance per preset
        bool presetsOk = true; string pv = "";
        for (int p = 0; p < GraphicsEnhancer.PresetCount; p++)
        {
            float v = GraphicsEnhancer.PresetViewDistance(p); pv += v + " ";
            if (v < (p == GraphicsEnhancer.PresetLow ? 1000f : 1500f) || (p > 0 && v < GraphicsEnhancer.PresetViewDistance(p - 1))) presetsOk = false;
            if (p >= GraphicsEnhancer.PresetMedium && v < 2000f) presetsOk = false;   // beyond that the haze hides the land
        }
        T.Check("View: far clip per preset (Low >= 1 km, Medium+ >= 1.5 km and the whole world)", presetsOk, pv);
        T.Check("View: game camera far clip >= the preset's and the world's view distance", Camera.main.farClipPlane >= GraphicsEnhancer.PresetViewDistance(GraphicsEnhancer.Preset) - 0.01f && Camera.main.farClipPlane >= w.ViewDistance - 0.01f, Camera.main.farClipPlane + "");
    }
}
