# Mazraa vs Farming Simulator 25 - parity audit

Goal (from the user): "an exact replica of Farming Simulator 25 with no art copied, mixing in the best of other
high-quality games". The legal and store-safe reading we work to: match FS25's **gameplay systems, controls, UI
structure / information architecture and feel**, using only Mazraa's own art, names and text. That means no Giants
logos, icons, screenshots, model rips, real machinery brand names or verbatim FS text. Where a design element is
generic (a clock block, tabbed menus, Tab to switch vehicles, Q to attach), we match it. Where it is expressive (art,
icons, wording), we make our own.

Status key: **done** = playable, saved, tested headless; **partial** = exists in a simpler form (the gap is noted);
**missing** = not in the game yet. File paths are under `Assets/Scripts/` unless noted.

## Sources used

- FS25 overview and feature list: <https://farmingsimulator.wiki.gg/wiki/Farming_Simulator_25>
- FS25 PC keyboard controls (Tab next vehicle, Q attach / detach, V lower / raise, H helper, F1 help): <https://www.magicgameworld.com/?p=107752>
- FS25 manual (official, controls and menus): <https://manuals.giants-software.com/Farming_Simulator_25/Basegame/lang/en/FS25-manual_EN.pdf>
- Beginner guides: <https://www.bisecthosting.com/pt-pt/blog/farming-simulator-25-beginners-guide-controls-vehicles-harvest-crops-walkthrough>
- Feature roundups: <https://www.thrustmaster.com/news/farming-simulator-25-great-new-features-that-you-wont-want-to-miss-out-on/>

## Summary (re-checked against the code, January 2027)

| | done | partial | missing | total |
|---|---|---|---|---|
| October audit | 44 | 18 | 11 | 73 |
| Now | 65 | 5 | 3 | 73 |

Sections 4 and 5 rows that named FarmCore as pending are built. "Done" means reachable by the player and covered by a headless test.
The every-crop loop (plough to sale, both maps) is `Tests/Headless/CropLoopTests.cs`.

## 1. HUD

| System (FS25) | Mazraa | Status | Where |
|---|---|---|---|
| Top-right block: clock, date / season, weather + temperature, money | Clock block. Status / mission and training panels stack under it; mirrored in Arabic | done (new) | `UI/GameHUD.cs` (ClockText, StackRightColumn) |
| Bottom-right vehicle gauges: speed, fuel, damage, cruise, gear / RPM | Gauge cluster: big speed + cruise / limiter, RPM / gear, fuel, damage and load bars, implement state, drivetrain details | done (new) | `UI/GameHUD.cs` (RefreshGauges, SpeedLine) |
| Top-left context help (F1-style key hints for what you are doing) | Context help box: on foot / truck / tractor. Names the implement in reach and follows the device (gamepad says "hold Y") | done (new) | `UI/ContextHelp.cs` |
| Notifications top-centre | One message at a time with a queue, on purpose (clean screen). No stacked feed or history | partial | `UI/ToastQueue.cs` |
| Minimap bottom-left with field numbers | Round minimap bottom-left (bottom-right in Arabic); field plots show their number; GPS route dots | done (new) | `UI/Minimap.cs` |
| Minimap modes (size / zoom cycling, hide) | `;` cycles near / far / hidden (saved); also a button on the full map. A phone has near / far (the round map is its map button) | done | `UI/Minimap.cs` |
| Direction / objective hints | Objective marker + HUD arrow to the next stop | done | `UI/ObjectiveMarker.cs`, `UI/GameHUD.cs` |

## 2. In-game menu (one tabbed screen)

The farm menu is one tabbed screen. LB / RB or Q / E switch tabs, as in FS, and 1-9 / 0 jump to a tab. A tab strip
runs across the top. Open it with I or O, or from the pause menu's "Farm menu (all tabs)".

| Tab (FS25) | Mazraa | Status | Where |
|---|---|---|---|
| Map with filters and field info | Full map with legend, places, waypoints and fast travel; field icons coloured by crop, moisture, ground, yield or next job (`'` or its button) | done | `UI/Minimap.cs`, `FarmCore/FarmFieldObject.cs` |
| Calendar per crop | Sow (S) / harvest (H) per season and crop, with the current season marked. Read from `ICropCalendarSource`, so FarmCore can plug in | done (new) | `UI/MenuPages.cs` |
| Weather forecast | Today + 5 days with day / night temperatures. The forecast is pre-rolled, so it comes true (saved) | done (new) | `Farming/WorldClock.cs`, `UI/MenuPages.cs` |
| Prices per selling point | Prices tab per good and per selling point, with where to sell | done | `UI/EconomyPages.cs`, `Managers/MarketManager.cs` |
| Vehicles: list / locate / sell / lease | Fuel, condition, hours, locate, repaint, wheels, sell; vehicles and implements can be leased by the day | done | `UI/MenuPages.cs`, `UI/ShopUI.cs` |
| Finances | Accounts by category, the last 7 days and the season | done | `UI/EconomyPages.cs`, `Finance/FinanceLedger.cs` |
| Statistics | Money earned, harvest, days, missions, animals, distance driven | done | `UI/FarmInfoScreen.cs` |
| Animals | Herds (owned / max), product and interval, ready products, feed, water, cleanliness, health, productivity | done (new) | `UI/MenuPages.cs` |
| Production | Production lines with supply / collect / sell / auto | done | `UI/EconomyPages.cs`, `Fish/ProcessingYard.cs` |
| Contracts | Contracts board, accept, progress | done | `UI/EconomyPages.cs` |
| Help / encyclopedia | 9 topics (start, driving, implements, fields, weather, animals, selling, map / GPS, dealer), EN / AR, device glyphs | done (new) | `UI/MenuPages.cs` |
| Settings | Settings hub: graphics, controls with rebinding, game, accessibility, audio | done | `UI/GameMenuSettings.cs`, `Input/GameSettingsOptions.cs` |

## 3. Vehicles, implements and driving

| System (FS25) | Mazraa | Status | Where |
|---|---|---|---|
| Tab cycles vehicles (also from on foot) | Tab: on foot it enters the nearest vehicle, in a vehicle the next one, and the old vehicle stays parked. Gamepad switches from the Vehicles tab | done (new) | `Vehicle/VehicleSwitcher.cs` |
| Attach / detach implements (Q) with a physics hitch | Q / hold Y; the implement glides onto the hitch and hits obstacles. Rigid, no joint physics | done | `Vehicle/TractorHitch.cs` |
| Lower / raise (V) | V (tap Y). Only a lowered, unfolded implement works the ground | done (new) | `Vehicle/TractorHitch.cs` |
| Fold / unfold | Hold V. Lowering unfolds first, and a raised implement auto-folds at road speed | done (new) | `Vehicle/TractorHitch.cs` |
| Turn implement on / off (B) | A lowered implement works; raising it is the only off switch | missing | - |
| Workers / AI helpers on fields and courses (H) | J in the tractor (or from the field): a hired driver drives the tractor along the field with the right implement | done | `FarmCore/FieldDriver.cs` |
| GPS / steering assist | GPS straight-line lane assist (Slash / R3) + GPS route by road to the waypoint | done | `Vehicle/DriveAssists.cs`, `UI/GpsRoute.cs` |
| Cruise control / speed limiter | Y / D-pad up, +/- set speed | done | `Vehicle/DriveAssists.cs` |
| Engine start, gearbox (auto / manual / CVT), RPM, slip, 4WD, diff lock, tyre pressure | Full drivetrain model | done | `Vehicle/Drivetrain.cs`, `Vehicle/Vehicle.cs` |
| Fuel, wear, damage, repair, towing | Fuel by load, engine / tyre wear, repair at workshops, tow when out of fuel | done | `Vehicle/Vehicle.cs` |
| Camera: inside cab / outside orbit | Cab view, chase camera, look back | done | `Vehicle/CabView.cs`, `Vehicle/VehicleCamera.cs` |
| Lights, beacons, horn | Lights auto / low / high / off, beacons, horn | done | `Vehicle/VehicleExtras.cs` |
| Radio | Own stations, U key | done | `Vehicle/VehicleExtras.cs` |
| Dealership configurations (colour, wheels, extras) | Vehicle catalogue bought in the shop, paint and wheels, front weights. No preview turntable | done | `UI/ShopUI.cs`, `Vehicle/VehicleCatalogue.cs` |
| Leasing | Implements and vehicles lease by the day and go back any time; if the fee cannot be paid they go back with no debt | done | `FarmCore/FieldJobs.cs`, `Vehicle/VehicleGarage.cs` |

## 4. Field work chain and crops

| System (FS25) | Mazraa | Status | Where |
|---|---|---|---|
| Cultivate | Cultivator implement, or hoe by hand | done | `FarmCore/FieldWork.cs` |
| Plough | Plow implement / E on a plot | done | `Vehicle/Tractor.cs`, `Farming/FieldPlot.cs` |
| Sow | Seeder (best seed in stock), sowing density | done | `Vehicle/Tractor.cs`, `Farming/SoilManager.cs` |
| Fertilise | Fertiliser spreader, products with N-P-K | done | `FarmCore/FarmImplements.cs` |
| Spray (weeds / pests) | Sprayer with folding booms; hand cures | done | `FarmCore/FarmImplements.cs` |
| Roll / mulch | Roller (stones) and mulcher | done | `FarmCore/FieldWork.cs` |
| Harvest | Combine with grain tank and unloading pipe, or header on the tractor | done | `Vehicle/CombineVehicle.cs`, `FarmCore/HarvestFlow.cs` |
| Swath, bale, wrap | Mower, baler, bales lie on the field; green bales are wrapped as silage | done | `FarmCore/HarvestFlow.cs` |
| Collect / store | Farm store; tipping pad and silo beside the loading bay | done | `FarmCore/GrainSilo.cs` |
| Stones / weeds / lime / rolling | pH, lime, nutrients, weeds, stones and rolling | done | `FarmCore/FarmAgronomy.cs` |
| Crop growth stages and seasons | Stage models, sow seasons, weather effects | done | `Graphics/CropVisuals.cs`, `Farming/FieldPlot.cs` |
| Irrigation | Methods per field (drip lines etc.), well, utilities grid | done | `Farming/SoilManager.cs`, `Utilities/` |
| Trailers / tipping | Towed trailers; cargo is tipped at the silo pad | done | `Vehicle/VehicleTrailer.cs`, `FarmCore/GrainSilo.cs` |
| Silos / bunkers | Farm store and silo; silage comes as wrapped bales. No bunker silo | partial | `Managers/EconomyManager.cs` |
| Pallets | Goods from the store stacked at a stand, lifted, loaded into a truck or trailer, sold | done | `Vehicle/PalletYard.cs` |
| Forklift / front loader / telehandler | Rear pallet fork on the tractor; no front loader, bucket or telehandler | partial | `Vehicle/PalletYard.cs` |
| Greenhouses (Mazraa extra) | Module-driven greenhouses with crop beds | done | `Managers/GreenhouseManager.cs` |
| Orchards / trees (date palms) | Orchard trees and saplings | done | `Crops/OrchardManager.cs` |

## 5. Animals, production and economy

| System (FS25) | Mazraa | Status | Where |
|---|---|---|---|
| Animal husbandry (buy, feed, water, clean, products, young) | Pen with feed, water, cleaning, products; herd health and the vet | done | `Farming/AnimalPen.cs`, `Life/HerdManager.cs` |
| Feed mixing (TMR) | One feed type | missing | - |
| Manure / slurry | Pen cleaning gives manure, spread as fertiliser. No slurry | partial | `Farming/PenTask.cs`, `FarmCore/FarmFields.cs` |
| Production chains | Processing yard (mill etc.) with inputs / outputs, auto mode | done | `Fish/ProcessingYard.cs` |
| Selling points with dynamic prices | Several selling points per map, daily prices, a destination for loads | done | `Managers/MarketManager.cs` |
| Contracts / missions | Buyer contracts + field contracts; campaign missions | done | `Managers/MarketManager.cs`, `Managers/MissionManager.cs` |
| Buying land | Farmland parcels for sale in the open world, land office | done | `World/WorldLand.cs`, `Finance/LandOffice.cs` |
| Loans / bank | Bank with loans and interest | done | `Finance/BankManager.cs` |
| Construction / placeable buildings | Build mode: walls, roofs, furniture; decorations and utilities | done | `Building/BuildMode.cs` |
| Forestry | - | missing | - |
| Fishing / aquaculture (FS25 expansion) | Fishing spots, fish farm, hives, dovecote | done | `Fish/` |

## 6. World, meta and multiplayer

| System (FS25) | Mazraa | Status | Where |
|---|---|---|---|
| Large map with roads, towns, selling places | 2.4 km open world, ring highway, places, signposts | done | `World/` |
| Fast travel to visited places | For a fee by distance; one button goes to the nearest town (visited or not) with the vehicle | done | `World/WorldMap.cs` |
| Day / night, seasons, weather (rain, heat, fog, storms) | Day / night, 4 seasons, sunny / cloudy / rain / heatwave, dust storms (events) | done | `Graphics/DayNightCycle.cs`, `Farming/WorldClock.cs`, `Events/EventDirector.cs` |
| Multiplayer farms with roles / permissions | Co-op with visitor / helper / partner / host permissions. One shared farm | partial | `Multiplayer/NetActions.cs` |
| Achievements | 24 achievements with progress | done | `Managers/AchievementManager.cs` |
| Career start options / economy difficulty | New farmer / manager / start-from-scratch, economy levels, free play, challenges | done | `Managers/Career.cs`, `Managers/GameModes.cs` |
| Save slots, autosave | Career slots, autosave | done | `UI/SaveSlots.cs` |
| Tutorials | Controls tutorial, tutorial overlay, academy | done | `UI/ControlsTutorial.cs`, `UI/TutorialOverlay.cs` |
| Key rebinding, gamepad glyphs (Xbox / PlayStation) | Done | done | `Input/GameInput.cs`, `Input/Glyphs.cs` |
| Photo mode | Done | done | `FarmLife/PhotoMode.cs` |

## 7. Best of other games: concrete adaptations

| Idea (game) | Adaptation in Mazraa | Status |
|---|---|---|
| Calendar, heart events, festivals (Stardew Valley) | Farm life journal, friendship, festivals, daily quests | done (`FarmLife/`, `Cozy/`) |
| Order board (Hay Day) | Roadside stand orders | done (`FarmLife/RoadsideStand.cs`) |
| GPS route line and road atlas (Euro Truck Simulator 2) | Orange route by road over the road graph: in the world, on the minimap and on the full map, with a HUD "GPS: x km by road" line | done (new, `UI/GpsRoute.cs`) |
| Photo mode polish (Forza Horizon) | Photo mode exists. Next: depth of field / filters / hide-HUD presets and a "pose the vehicle" option | partial |
| Building / construction placement (Ranch Simulator) | Build mode places walls, roofs and furniture (`Building/BuildMode.cs`) | done |
| No-fail relaxed mode (Farm Together) | Free play with unlimited money exists (GameModes). Next: a "relaxed" toggle (no fuel use, no wear, crops never wither) | partial |
| Auto-pilot courses | The hired driver works its own course over a field; no recording of your own course | partial |
| Dealer configurator with live preview (Forza / FS shop) | Paint and wheels apply live on the vehicle. Next: a 3D preview turntable in the dealership | partial (new) |
| Learn while farming (agronomy) | Learn mode quizzes and crop reference cards | done (`Learn/`) |

## 8. Biggest gaps left

1. No front loader, bucket or telehandler (pallets move on a rear fork only).
2. No forestry.
3. Animals eat one feed: no feed mixing, no slurry.
4. No separate farms in co-op, and no stacked message history.

Also open: no implement on / off separate from raising, no bunker silo. The modelled tipper, sprayer, mower, baler and rake on
`feat/farm-machines` are not wired in: their part names and fold angles do not match `ImplementModel`.
