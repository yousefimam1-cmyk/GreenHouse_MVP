# Mazraa (المزرعة) audit, 22 Dec 2026

Scope: code, data and YAML of `yousefimam1-cmyk/GreenHouse_MVP`. **Nothing here was run in the Unity editor** (no editor
on this machine). What was run: the repo's headless harness (mono + fake UnityEngine) and the static checks.
"Read" = seen in code. "Measured" = a script or test produced the number. "Unverified" = needs the editor.

## 0. Read this first

1. **`master` is not the game.** `master` is the original prototype (1 commit, URP). The real game is `mazraa-dev`
   (= `visual-pass`, 153 commits ahead, last commit 9 Dec 2026): HDRP 17.3, open world, 262 scripts / 50,661 lines,
   25 + 50 missions, co-op, Egypt pack, Store packaging. The work branch `feat/ux-audit-2026-12` was moved onto
   `mazraa-dev` before any change. Anyone who clones the default branch gets a two-month-old prototype.
   Fix: make `mazraa-dev` the default branch on GitHub (Slade, 1 click), or merge it into `master`.
2. Baseline before my changes (measured): headless **1903 / 1903** pass in about 15 min, static **35 / 35**.
3. Project map (read): Unity **6000.3.10f1**, **HDRP 17.3.0** in `Packages/manifest.json` (the HDRP plan is done in
   packages; `docs/ARCHITECTURE.md` still says URP 17.3: stale). Input System 1.18 (`activeInputHandler: 1`),
   Cinemachine 3.1.6, uGUI 2.0 + TextMeshPro, DOTween (free). Scenes in the build: `Assets/Scenes/Blak_Pulse_Main.unity`
   (2.9 MB) and `Playground.unity`. No UI prefabs to speak of: **every screen is built in code** (`MenuKit`, `UiKit`,
   `UiTheme` in `Assets/Scripts/UI/UiKit.cs`), systems are added at boot through `[MazraaSystem]`. Data: JSON packs in
   `Assets/Resources/Data`. Save: one JSON file with backup (`Assets/Scripts/Base/SaveData.cs`). Localisation: English
   keys to Arabic in `Loc.cs` + `Resources/Data/Loc/*.json`, own shaper `ArabicShaper.cs`, font Tajawal Bold (OFL).

## 1. Findings ranked by player impact

### P0: a player hits these in the first session

| # | Finding | Where | Status |
|---|---|---|---|
| 1 | **Wrapped Arabic reads bottom-up.** `ArabicShaper.Shape` reverses a whole line and only splits on `\n`. When TextMeshPro wraps that reversed string, the END of the sentence is on the first line. Every Arabic paragraph that wraps is affected: story card, mission descriptions, help page, tutorial hints, quiz cards. A headless check now proves it (`UxTests`: "the unwrapped shaped string starts with the end of the sentence"). | `Assets/Scripts/Localization/ArabicShaper.cs:68-75`, used by `Loc.Display` (`Loc.cs:305`) | **Fixed for the story card and cutscene captions** (`ArabicLayout`, `ArabicWrapText`). Other long texts still need `ArabicWrapText.Set` (list in section 6). How it looks with the real font: unverified |
| 2 | **The first 10 minutes are text, then a test, then the game.** New farm = a 3-paragraph story card (`StoryIntro`, `Loc.cs:204-209`) → 11-step "Mazraa Academy" controls drill (`ControlsTutorial.cs:36-52`) → mission 1. Nothing shows the farm or the goal of day 1 before asking the player to read and drill. | `UI/StoryIntro.cs`, `UI/ControlsTutorial.cs` | **Improved**: arrival cutscene carries the story in 4 short captions and replaces the card; a 5-step "Your first day" checklist shows the day's loop. Academy is still 11 steps: cut Sprint / Jump / Switch camera to make it 8 (design call for Slade) |
| 3 | **Arabic voice is Gulf, with full stops.** Measured over 2,658 Arabic strings: **264 end a sentence with a full stop, 19 have ellipses**, and Gulf-only words are common (`ما فيه` 14, `وانيت` 12, `زين` 16, `مو` 11, `وش` 9, `للحين` 7, `حبحب` 5). The rule is Egyptian-friendly Arabic with no full stops or ellipses. Biggest files: `Resources/Data/farmlife.json` (30), `Loc/60_cozy.json` (27), `missions.json` (24), `Missions/93_egypt.json` (20). | `Loc.cs:26-229`, `Resources/Data/**` | **Not fixed** (a rewrite of 280+ lines of copy needs Slade's ear, not a regex). New text in this branch follows the rule and a test enforces it for cutscenes. Tool: `plan/mazraa/tools/scan.py` lists every line |
| 4 | **One alert slot.** `ShowAlertMessage` replaces the current line. "Mission complete", "+150 SAR" and "Harvested 72 kg" fire in the same second, so the player sees only the last one. | `Assets/Scripts/Managers/UIManager.cs:258-268` | Not fixed. Needs a small toast queue (3 lines, newest at the bottom). Design in DESIGN.md §5 |
| 5 | **Alerts raised while paused were invisible.** Fades ran on scaled time (`DOTweenSettings: defaultTimeScaleIndependent: 0`), so anything shown from the pause menu ("New game started") never faded in. | `UIManager.cs:266-272` | **Fixed** (`SetUpdate(true)`). The hold time still uses `Invoke` (scaled), so it stays up until unpause: acceptable |
| 6 | **Shop: one key press buys, no confirm, no undo.** Digit keys buy instantly (`ShopUI.cs:169-174`), including the 6,000 cow. There is no sell-back and no "you can't afford this" preview beyond a line of text. | `Assets/Scripts/UI/ShopUI.cs` | Not fixed. Add hold-to-buy above a price threshold and a 5 s "Undo" (DESIGN.md §6) |
| 6b | **Signed numbers flip in Arabic.** `+350 ريال` was shown as `350+` because the shaper treated a leading sign as right-to-left text. | `Localization/ArabicShaper.cs` (`Reorder`) | **Fixed** (`IsNumberSign`), with tests |
| 7 | **Floating numbers ignored language and map.** `"+72 kg"` and `"+1,200 SAR"` were hard-coded: Latin in Arabic, and SAR on the Egypt map where the currency is EGP. | `Assets/Scripts/Graphics/FeedbackFX.cs:23,31` | **Fixed**. 24 more hard-coded `kg` / `SAR` spots remain (measured, see scan output): `Life/LifeUI.cs:190`, `UI/ShopUI.cs:263`, `Cozy/PetSystem.cs:329`, `FarmLife/CropMastery.cs:85`, `FarmCore/FarmFields.cs:416,646`, `FarmCore/IrrigationPlanner.cs:240,252` |

### P1: hurts within the first hours

| # | Finding | Where | Status |
|---|---|---|---|
| 8 | **Reduce motion was a half promise.** The setting existed but panel entrances still scaled, harvest still punched, floating text still flew. | `UI/UiMotion.cs`, `Graphics/FeedbackFX.cs` | **Fixed** for those; new tweens and cutscenes honour it |
| 9 | **About 25 keys are hard-wired** and not in the rebind screen: `L` flips the whole UI language instantly, `H` help, `M` prices, `G` graphics, `T`/`N`/`B` training, `J`/`K`/`C` cozy, `U` utilities, `F8`. One mistyped `L` and a child sees a game in another language. | `Managers/GameManager.cs:87-88`, `UI/GameHUD.cs` (M), list printed by `Tests/static_tests.py` | Not fixed. Move language to Settings only; route the rest through `GameInput` |
| 10 | **Controller: works in menus, weaker in the world.** Read: `MenuNav`, `GamepadBridge`, glyph swapping and PlayStation labels exist and are tested. Gaps: the hard-wired keys above have no pad binding; the story card showed `[Enter]` to pad players (**fixed**, it now goes through `Glyphs`); the day-old `H` help page is a keyboard list. Feel, dead zones and vibration: unverified | `Input/*` | Partly fixed |
| 11 | **Economy: early game is generous, mid game is flat.** Measured from data: start 500, the 25 base missions pay **13,250** in total, first-harvest mission asks for 100 kg at 10/kg (= 1,000). Animals all pay back in the same ~30 min (chicken 300 → 9.6/min, cow 6,000 → 200/min) and sheep are strictly worse (2,500 → 60/min, 42 min). So there is no interesting choice: buy the biggest animal you can afford. Field crops: wheat seed 120 for 70 kg × 7 = 490 in 240 s; watermelon 150 for 120 kg × 4 = 480 in 150 s (best per minute, no reason to plant wheat except missions). | `Resources/Data/economy.json`, `missions.json` | Not changed (balance is a design decision; numbers here to argue with). Suggest: sheep interval 90 → 60 s, wheat price 7 → 9 or contracts that favour it |
| 12 | **No end-of-day beat.** Days rolled over silently; the only feedback was the clock. | `Farming/WorldClock.cs:119` | **Added**: `DaySummary` card (income, spending, net, harvest, sales, missions, today's weather, next job) |
| 13 | **No sleep / skip-night.** A day is 6-48 real minutes (`GameSettings.DayLengths`); nights are dead time. | `Input/GameSettings.cs:35` | Not added. A bed at the farmhouse that calls `WorldClock.NextDay()` behind a 2 s fade is the cheapest big win left |
| 14 | **HUD text sizes.** Type scale is sound (`UiTheme`: 15/17/20/24/30/44 at a 1080p reference, scaled by `CanvasScaler` match 0.5, UI scale 90-150 %). Outliers: minimap labels 13 px (`UI/Minimap.cs:294`), world map 8 (`World/WorldMap.cs:201`). At 1440p everything scales ×1.33 (fine); at 1280×720 the 15 px caption becomes 10 px: too small. | `UI/UiKit.cs:38`, `UI/Minimap.cs:294` | Not fixed. Raise `Caption` to 16 and minimap to 15; real readability at 1080p / 1440p: unverified |
| 15 | **Arabic font has one weight.** Only Tajawal **Bold** ships and is turned into a dynamic TMP font at runtime (`Loc.cs:316-331`), so all Arabic is bold, hierarchy by weight is lost, and the first frame that shows a new glyph pays an atlas update. | `Resources/Fonts`, `Loc.cs:316` | Not fixed. Add Tajawal Regular/Medium (same OFL) and prebake a static atlas in the editor |

### P2: bugs, performance, structure

| # | Finding | Where |
|---|---|---|
| 16 | Per-frame searches (measured, 8 hits): `Camera.main` every frame in `UI/Billboard.cs:11`, `UI/ObjectiveMarker.cs:55`, `Farming/WorldClock.cs:113`; `FindObjectsByType<Camera>` in `Input/SettingsApplier.cs:91`; `FindAnyObjectByType` in `Audio/AmbientAudio.cs:69` and `Input/GamepadBridge.cs:36` (both guarded by a null check, fine once found); `ToArray()` in `Graphics/Look/FoliageGrass.cs:153` (only when dirty). `Billboard` is on every floating label: cache the camera in one static per frame. Real frame cost: unverified |
| 17 | 77+ `Update()` loops and 81 `Instance` singletons with 900+ direct uses (the repo's own `docs/ARCHITECTURE.md` says so). Any boot-order change is a null reference. New systems in this branch null-check every `Instance` |
| 18 | `SaveData.WriteAtomic` deletes the save and then moves the temp file in (`Base/SaveData.cs:207-218`). A power cut between the two lines leaves no main file; the loader recovers from `.tmp` or `.bak`, so no farm is lost, but `File.Replace` would close the window. `DeleteAll` keeps only `mazraa.language`, `mazraa.gfx*`, `mazraa.vol.*` (`SaveData.cs:224`): fine because other settings live in PlayerPrefs. No cloud save, no save version shown to the player |
| 19 | Settings live in PlayerPrefs (Windows registry), progress in `AppData/LocalLow/Almadarek Games/Mazraa`. A Store reinstall keeps the registry: settings survive, saves may not. Document it or move settings into a second JSON file |
| 20 | God classes (lines, measured): `WorldTown` 1,143, `MultiplayerManager` 988, `OpenWorld` 976, `FarmFields` 959, `GameHUD` 834, `MarketManager` 676. `GameHUD` mixes layout, text, input (`M` key) and "new game" logic (`UI/GameHUD.cs:124-140`) |
| 21 | `FeedbackFX.Float` creates a GameObject + TextMeshPro per number and destroys it (GC + canvas rebuild on every harvest). Pool 8 of them |
| 22 | Scene and identifiers still carry prototype names: scene `Blak_Pulse_Main`, solution `GreenHouse_MVP.slnx`, `metroPackageName: GreenHouse` (`ProjectSettings/ProjectSettings.asset:874`), `defaultScreenWidth: 1024` (`:45`) |
| 23 | Two cameras for a cutscene would double HDRP cost; the new director disables the other cameras while it plays (same pattern as `FarmLife/PhotoMode.cs:139`). Unverified in HDRP |

## 2. Store readiness (Windows + Microsoft Store)

Good (read): company "Almadarek Games", product "Mazraa", version 0.9.0, MSIX packer and Inno Setup script, EULA and
privacy drafts, Store notes in `installer/STORE_RELEASE.md`, credits page in game, save in the right AppData folder.

Blocking or risky:
- **Unity Asset Store content is committed to a public GitHub repo**: `Assets/FarmCrops` (175 MB), `Assets/Fantasy
  Skybox FREE` (135 MB), `Assets/Old Water Well` (75 MB), `Assets/ModularFirstPersonController`, `Assets/StarterAssets`,
  `Assets/TerrainDemoScene_URP` (669 MB). The Asset Store EULA lets you ship them inside a game; it does not let you
  redistribute the source assets, and a public repo does exactly that. Make the repo private or move those folders out
  (git history would still contain them). This is the biggest licence problem. It needs Slade's decision
- The repo's own report (`Tests/UNUSED_ASSETS.md`): 322 assets never referenced (471 MB) and 959 referenced only by
  unused assets (3.6 GB). The Store package will be far larger than the "about 600 MB" the Store notes promise
- `Assets/Sounds/FarmMusic.mp3`, `InteractSound.mp3`, `WaterSound.mp3`: credits say "original Mazraa theme (made for the
  game)". No source or licence file sits next to them. Get that in writing before a Store upload
- The credits did not name **Omar Latif** (the repo is his). **Fixed**: "Original greenhouse prototype: Omar Latif" in
  `UI/GameMenu.cs`, with Arabic. Check the wording with him
- Branding: the in-game story names Al-Qassim (`Loc.cs:204-209`), map names carry countries (`regions.json`). That is
  in-game content, fine. Store text and trailers should say "farming simulator" with no country. The new cutscene
  captions name no country (a test enforces it)
- EULA is a draft, no code signing certificate (SmartScreen warning), Store listing is English-only (`en-us`) although
  the game is bilingual: add `ar-sa` / `ar-eg` listing languages
- No crash reporting, no telemetry opt-in, no version string on the title screen (unverified, not found in code)
- Age rating answers assume text chat: `Multiplayer/ChatSafety.cs` exists; the filter lists were not reviewed

## 3. What is solid (so nobody "fixes" it)

- A real design system in code (`UiTheme`: surfaces, one amber accent, 4 px grid, type scale), mirrored for RTL
- Headless harness that compiles the whole game against a fake engine and plays it: rare and valuable. Keep it green
- Save: batched, atomic with backup, corrupt-file quarantine, schema version and migrations, co-op guest protection
- Data packs: missions, crops, events, cutscenes and translations are JSON files loaded in name order. Content can
  grow without touching code
- Accessibility page already has UI scale, colour-blind palettes, high contrast, notification time, reduce motion

## 4. Slade the playtester: brutal scores

I did not play a build. These are scores for what the code and data will produce, and I say where I am guessing.

| Area | /10 | Why |
|---|---|---|
| First 10 minutes | 4 → 6 | Before: wall of text, then an 11-step exam. Nobody streams that. After this branch: an arrival shot, four lines, a checklist. Still unproven until I see the camera not clipping through a greenhouse |
| Core loop clarity | 6 | Well → greenhouse → harvest → truck → market is clear on paper and the orange marker helps. But it is a greenhouse management game for 20 minutes before it is a farming sim, and the box says farming sim |
| HUD | 6 | Farming-Simulator layout, sensible sizes, mirrored in Arabic. One alert line that eats its own messages. Minimap text at 13 px |
| Menus | 7 | Consistent kit, pad navigation, tested. Feels like a tool, not a place: no art, no farm behind the menu |
| Shop and inventory | 4 | A list with number keys. One key buys a cow. No icons per row, no compare, no undo, no "what does this do for me" |
| Feedback and juice | 4 → 5 | One float text and a 6 % punch. No coin sound stack, no screen-edge glow on a sale, no particles on harvest. The day card and tweens are a start |
| Arabic | 3 → 4 | Wrapped paragraphs were upside down. Dialect is wrong for the brief. Everything is bold. The shaper itself is decent for a home-made one |
| Controller | 6 | Menus yes. World keys half. Guessing on feel |
| Economy | 5 | Works, generous, flat. No hard choices, no reason to pick sheep or wheat |
| Bugs / stability | 7 | 1,900 headless checks are real. Rendering, physics and input are untested by definition |
| Performance | ? (5) | Guess. HDRP + procedural world + 77 Update loops on a mid PC. There is a benchmark tool; no numbers in the repo |
| Store readiness | 4 | Packaging is there. Asset Store files in a public repo, unverified music, draft EULA, 4 GB of unused assets |
| **Overall** | **5 / 10** | A deep systems prototype with a thin first impression. The next month should be spent on the first hour, the shop, sound and Arabic, not on new systems |

**Verdict: FIX FIRST.** Do not upload to the Store until: the licence problem is closed, Arabic copy is rewritten, and
someone has watched a new player's first 15 minutes without talking.

## 5. What this branch changed

See `TEST_IN_UNITY.md` for how to check each one. Summary:
`ArabicLayout` + `ArabicWrapText` (finding 1), `CutsceneDirector` + 6 cutscenes in JSON (finding 2), `FirstDayGuide`
(2), `DaySummary` (12), `UiTween` / `UiEase` (8), fixes for findings 5, 7, 8, 10 and the credit, editor menu
per-map currency in every "SAR" sentence (`Loc.MapCurrency`), the warm "Dar" tokens and a larger type scale in `UiTheme`
with regenerated kit sprites, `Mazraa > UX`, about 100 new headless checks in `Tests/Headless/UxTests.cs`. Settings > Game has two new toggles
(Cutscenes, Day summary). Nothing in a scene or prefab file was edited.

## 6. Round 2 status (23 Dec)

| Finding | Status now |
|---|---|
| 1 Wrapped Arabic reads bottom-up | **Fixed everywhere in code**: `ArabicAutoWrap` is added by `Loc.ApplyFont` to every Arabic UI text; a headless sweep and a static rule fail if a text skips it. Real TextMeshPro: unverified |
| 3 Full stops and ellipses | **Removed** from 286 lines; a static test keeps them out. Dialect unchanged (Gulf): see `DIALECT_CHOICE.md`, waiting for Slade |
| 4 One alert slot | **Fixed**: three-line queue (`ToastQueue`) |
| 6 One-key buying | **Fixed**: hold-to-buy from 1,000 up, second click with the mouse, 5 s undo for animals / feed / seeds |
| Shop and storage as lists | **Rebuilt as art cards** (`ShopUI`, `ItemCard`, Inventory page). Fixed-pixel layout never seen in the editor |
| Licences | `LICENCES.md` + `LICENCES_FILES.csv` (1,550 files). Nothing deleted. Decision needed from Slade |

## 7. Still not done
1. Dialect decision, then the copy pass
2. Sleep / skip night
3. Sound pass (3 audio files in the whole project)
4. Tajawal Regular + Medium, prebaked atlas
5. Repo visibility and licence clean-up (Slade)
6. Cut the Academy to 8 steps
7. Rendered thumbnails of the real models in the card art windows (kit icons are placeholders)
8. Hard-wired keys (L, H, M, G...) into the rebind screen
