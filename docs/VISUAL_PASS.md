# Visual + smoothness pass (Dec 2026, board cards 45-50)

Branch `visual-pass` = `hdrp` (newest, HDRP 17) + 4 parallel fixes. Headless suite: see the bottom.

| Owner report | Root cause | Fix |
|---|---|---|
| Things too dark | HDRP fixed exposure did not follow the sun; physical sky ambient far weaker than URP's; 41 converted mask-map materials had metallic = 1 (rocks) or smoothness = 1 (mirror); some AO crushed | `HdrpLook.ExposureForSun` (EV from sun intensity, night floor 1.6 EV, range -8..16), sky diffuse x1.35 day / x1.8 night, material remaps fixed, glowing pines fixed |
| Fishing pool invisible | 4 cm water slab buried on sloped ground; fish-tank water disc inside the solid tank; URP-only shader name in dust FX | Reservoir raised to highest ground + stone basin, `MaxLook.TintedWater` (HDRP/Lit transparent, a 0.8), tank body lowered, `Rp.MakeTransparent` keywords/queue |
| Textures/objects flying | Props placed at the analytic height or `Terrain.activeTerrain` (wrong open-world tile); rim berms lowered after props were placed | `World/GroundSnap.cs` (terrain under x,z, raycast fallback, bounds-bottom snap), `Build.GroundY` fix, rim opened in Awake |
| Floor not loading all around | Far clip too short, terrain pixel error/basemap, no ground past the world edge | Far clip 1200/2000/2600/3200 m per preset, terrain LOD per preset, 3.6 km horizon ring + skirt |
| Stutter / smoothness | Minimap camera full HDRP render every frame, sync save writes every 2 s, per-frame finds/arrays | Minimap 30 Hz, async save flush, cached lookups, F3 overlay, Shift+F3 / Mazraa > Benchmark, dynamic resolution, shader prewarm hook |
| Planting too dumb | Planner only ranked by price | `FarmCore/PlantingPlanner.cs` + `Data/planting.json`: 0-100 score with top-3 reasons (season, rotation, soil test, water, market), rows/grid/intercrop with companions, seed rate trade-off, combos, giant/rare crops, planting skill unlocks auto-planner + Apply best plan. Design: `docs/PLANTING_DESIGN.md` |

## Check in the Unity editor / Windows build (cannot be done headless)
1. Noon, sunset, night, dust storm on Low/Medium/High/Ultra: nothing black or blown out.
2. Reservoir + fish tanks: water visible, fish visible in tanks.
3. Walk/drive the whole map edge: no floating props, ground to the horizon.
4. F3 overlay + Shift+F3 benchmark per preset: target 60 fps Medium, 1% low > 45. Results land in BENCHMARK.md.
5. Fields page (planting): suggestions with reasons, Apply best plan.

## Token rule
Code graph: `pip install graphifyy && graphify update Assets/Scripts` (move `Assets/Scripts/graphify-out` to the root), then `graphify def/callers/outline/query` before opening files.
