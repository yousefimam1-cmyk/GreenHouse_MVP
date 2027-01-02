# MODELS (blender agent): our own models, made by Tools/blender (rebuild: `python3 Tools/blender/build_<x>.py`)

Load: `MazraaModels.Spawn("Group/Name", parent, fallbackId)` or `Build.TryModel("Mazraa/Group/Name", parent)` (Resources path `Models/Mazraa/Group/Name`).
All: real metres, origin on the ground at the centre of the first room / base, front faces +Z, LOD0-2 in a LODGroup (LOD1 below 15 % screen height, LOD2 below 5 %), one HDRP/Lit material with albedo, normal (OpenGL) and mask map (metal, AO, detail 0.5, smoothness). No colliders: add a BoxCollider of the size below.
Original designs; plants use CC0 leaf and bark scans (CREDITS.md). Sheets: docs/art/sheets/.

| Name | Resources path | Size w x d x h (m) | Tris per LOD | Tex | Use | Place |
|---|---|---|---|---|---|---|
| Bed_Beans_1 | Models/Mazraa/BedCrops/Beans_1 | 0.28 x 0.33 x 0.12 | 156/70 | 1024 | One plant, growth stage 1 of 4 | Greenhouse beds (CropbedVisuals) |
| Bed_Beans_2 | Models/Mazraa/BedCrops/Beans_2 | 0.51 x 0.47 x 1.9 | 304/136 | 1024 | One plant, growth stage 2 of 4 | Greenhouse beds (CropbedVisuals) |
| Bed_Beans_3 | Models/Mazraa/BedCrops/Beans_3 | 0.62 x 0.62 x 1.9 | 802/360 | 1024 | One plant, growth stage 3 of 4 | Greenhouse beds (CropbedVisuals) |
| Bed_Beans_4 | Models/Mazraa/BedCrops/Beans_4 | 0.58 x 0.59 x 1.9 | 1398/629 | 1024 | One plant, growth stage 4 of 4 | Greenhouse beds (CropbedVisuals) |
| Bed_Cantaloupe_1 | Models/Mazraa/BedCrops/Cantaloupe_1 | 0.14 x 0.18 x 0.1 | 64/64 | 1024 | One plant, growth stage 1 of 4 | Greenhouse beds (CropbedVisuals) |
| Bed_Cantaloupe_2 | Models/Mazraa/BedCrops/Cantaloupe_2 | 0.51 x 0.64 x 0.14 | 468/210 | 1024 | One plant, growth stage 2 of 4 | Greenhouse beds (CropbedVisuals) |
| Bed_Cantaloupe_3 | Models/Mazraa/BedCrops/Cantaloupe_3 | 1.03 x 1.1 x 0.19 | 1408/632 | 1024 | One plant, growth stage 3 of 4 | Greenhouse beds (CropbedVisuals) |
| Bed_Cantaloupe_4 | Models/Mazraa/BedCrops/Cantaloupe_4 | 1.14 x 1.26 x 0.18 | 1560/702 | 1024 | One plant, growth stage 4 of 4 | Greenhouse beds (CropbedVisuals) |
| Bed_Cucumber_1 | Models/Mazraa/BedCrops/Cucumber_1 | 0.16 x 0.16 x 0.13 | 64/64 | 1024 | One plant, growth stage 1 of 4 | Greenhouse beds (CropbedVisuals) |
| Bed_Cucumber_2 | Models/Mazraa/BedCrops/Cucumber_2 | 0.56 x 0.52 x 1.8 | 320/144 | 1024 | One plant, growth stage 2 of 4 | Greenhouse beds (CropbedVisuals) |
| Bed_Cucumber_3 | Models/Mazraa/BedCrops/Cucumber_3 | 0.71 x 0.69 x 1.8 | 804/360 | 1024 | One plant, growth stage 3 of 4 | Greenhouse beds (CropbedVisuals) |
| Bed_Cucumber_4 | Models/Mazraa/BedCrops/Cucumber_4 | 0.74 x 0.71 x 1.8 | 1368/615 | 1024 | One plant, growth stage 4 of 4 | Greenhouse beds (CropbedVisuals) |
| Bed_Eggplant_1 | Models/Mazraa/BedCrops/Eggplant_1 | 0.18 x 0.19 x 0.15 | 76/76 | 1024 | One plant, growth stage 1 of 4 | Greenhouse beds (CropbedVisuals) |
| Bed_Eggplant_2 | Models/Mazraa/BedCrops/Eggplant_2 | 0.41 x 0.41 x 0.39 | 196/88 | 1024 | One plant, growth stage 2 of 4 | Greenhouse beds (CropbedVisuals) |
| Bed_Eggplant_3 | Models/Mazraa/BedCrops/Eggplant_3 | 0.61 x 0.71 x 0.7 | 674/303 | 1024 | One plant, growth stage 3 of 4 | Greenhouse beds (CropbedVisuals) |
| Bed_Eggplant_4 | Models/Mazraa/BedCrops/Eggplant_4 | 0.82 x 0.75 x 0.94 | 1252/563 | 1024 | One plant, growth stage 4 of 4 | Greenhouse beds (CropbedVisuals) |
| Bed_Lettuce_1 | Models/Mazraa/BedCrops/Lettuce_1 | 0.12 x 0.1 x 0.06 | 80/80 | 1024 | One plant, growth stage 1 of 4 | Greenhouse beds (CropbedVisuals) |
| Bed_Lettuce_2 | Models/Mazraa/BedCrops/Lettuce_2 | 0.21 x 0.2 x 0.09 | 176/78 | 1024 | One plant, growth stage 2 of 4 | Greenhouse beds (CropbedVisuals) |
| Bed_Lettuce_3 | Models/Mazraa/BedCrops/Lettuce_3 | 0.32 x 0.33 x 0.13 | 320/144 | 1024 | One plant, growth stage 3 of 4 | Greenhouse beds (CropbedVisuals) |
| Bed_Lettuce_4 | Models/Mazraa/BedCrops/Lettuce_4 | 0.39 x 0.4 x 0.16 | 480/216 | 1024 | One plant, growth stage 4 of 4 | Greenhouse beds (CropbedVisuals) |
| Bed_Pepper_1 | Models/Mazraa/BedCrops/Pepper_1 | 0.13 x 0.16 x 0.14 | 76/76 | 1024 | One plant, growth stage 1 of 4 | Greenhouse beds (CropbedVisuals) |
| Bed_Pepper_2 | Models/Mazraa/BedCrops/Pepper_2 | 0.35 x 0.32 x 0.36 | 226/101 | 1024 | One plant, growth stage 2 of 4 | Greenhouse beds (CropbedVisuals) |
| Bed_Pepper_3 | Models/Mazraa/BedCrops/Pepper_3 | 0.52 x 0.51 x 0.61 | 740/333 | 1024 | One plant, growth stage 3 of 4 | Greenhouse beds (CropbedVisuals) |
| Bed_Pepper_4 | Models/Mazraa/BedCrops/Pepper_4 | 0.66 x 0.62 x 0.81 | 1304/586 | 1024 | One plant, growth stage 4 of 4 | Greenhouse beds (CropbedVisuals) |
| Bed_Strawberry_1 | Models/Mazraa/BedCrops/Strawberry_1 | 0.18 x 0.18 x 0.06 | 96/96 | 1024 | One plant, growth stage 1 of 4 | Greenhouse beds (CropbedVisuals) |
| Bed_Strawberry_2 | Models/Mazraa/BedCrops/Strawberry_2 | 0.37 x 0.35 x 0.12 | 216/100 | 1024 | One plant, growth stage 2 of 4 | Greenhouse beds (CropbedVisuals) |
| Bed_Strawberry_3 | Models/Mazraa/BedCrops/Strawberry_3 | 0.54 x 0.53 x 0.22 | 924/415 | 1024 | One plant, growth stage 3 of 4 | Greenhouse beds (CropbedVisuals) |
| Bed_Strawberry_4 | Models/Mazraa/BedCrops/Strawberry_4 | 0.6 x 0.57 x 0.24 | 1588/714 | 1024 | One plant, growth stage 4 of 4 | Greenhouse beds (CropbedVisuals) |
| Berseem_1 | Models/Mazraa/Crops/Berseem_1 | 1 x 1.03 x 0.12 | 18/6 | 1024 | Crop, growth stage 1 of 4, one per square metre, one material, instanced | CropVisuals (fields, beds), GroundCover (Delta strips) |
| Berseem_2 | Models/Mazraa/Crops/Berseem_2 | 1.04 x 1.06 x 0.28 | 56/6 | 1024 | Crop, growth stage 2 of 4, one per square metre, one material, instanced | CropVisuals (fields, beds), GroundCover (Delta strips) |
| Berseem_3 | Models/Mazraa/Crops/Berseem_3 | 1.23 x 0.99 x 0.47 | 68/6 | 1024 | Crop, growth stage 3 of 4, one per square metre, one material, instanced | CropVisuals (fields, beds), GroundCover (Delta strips) |
| Berseem_4 | Models/Mazraa/Crops/Berseem_4 | 1.2 x 1.14 x 0.58 | 72/6 | 1024 | Crop, growth stage 4 of 4, one per square metre, one material, instanced | CropVisuals (fields, beds), GroundCover (Delta strips) |
| Cotton_1 | Models/Mazraa/Crops/Cotton_1 | 0.74 x 0.88 x 0.14 | 80/6 | 1024 | Crop, growth stage 1 of 4, one per square metre, one material, instanced | CropVisuals (fields, beds), GroundCover (Delta strips) |
| Cotton_2 | Models/Mazraa/Crops/Cotton_2 | 1.13 x 1.23 x 0.52 | 160/6 | 1024 | Crop, growth stage 2 of 4, one per square metre, one material, instanced | CropVisuals (fields, beds), GroundCover (Delta strips) |
| Cotton_3 | Models/Mazraa/Crops/Cotton_3 | 1.43 x 1.61 x 0.94 | 240/6 | 1024 | Crop, growth stage 3 of 4, one per square metre, one material, instanced | CropVisuals (fields, beds), GroundCover (Delta strips) |
| Cotton_4 | Models/Mazraa/Crops/Cotton_4 | 1.45 x 1.51 x 1.08 | 260/6 | 1024 | Crop, growth stage 4 of 4, one per square metre, one material, instanced | CropVisuals (fields, beds), GroundCover (Delta strips) |
| Maize_1 | Models/Mazraa/Crops/Maize_1 | 0.93 x 0.89 x 0.1 | 64/6 | 1024 | Crop, growth stage 1 of 4, one per square metre, one material, instanced | CropVisuals (fields, beds), GroundCover (Delta strips) |
| Maize_2 | Models/Mazraa/Crops/Maize_2 | 1.58 x 1.47 x 0.83 | 232/6 | 1024 | Crop, growth stage 2 of 4, one per square metre, one material, instanced | CropVisuals (fields, beds), GroundCover (Delta strips) |
| Maize_3 | Models/Mazraa/Crops/Maize_3 | 1.65 x 1.99 x 2.12 | 508/6 | 1024 | Crop, growth stage 3 of 4, one per square metre, one material, instanced | CropVisuals (fields, beds), GroundCover (Delta strips) |
| Maize_4 | Models/Mazraa/Crops/Maize_4 | 1.76 x 1.96 x 2.57 | 548/6 | 1024 | Crop, growth stage 4 of 4, one per square metre, one material, instanced | CropVisuals (fields, beds), GroundCover (Delta strips) |
| Rice_1 | Models/Mazraa/Crops/Rice_1 | 0.85 x 0.82 x 0.2 | 18/6 | 1024 | Crop, growth stage 1 of 4, one per square metre, one material, instanced | CropVisuals (fields, beds), GroundCover (Delta strips) |
| Rice_2 | Models/Mazraa/Crops/Rice_2 | 1.04 x 1.06 x 0.52 | 56/6 | 1024 | Crop, growth stage 2 of 4, one per square metre, one material, instanced | CropVisuals (fields, beds), GroundCover (Delta strips) |
| Rice_3 | Models/Mazraa/Crops/Rice_3 | 1.08 x 1.21 x 0.92 | 64/6 | 1024 | Crop, growth stage 3 of 4, one per square metre, one material, instanced | CropVisuals (fields, beds), GroundCover (Delta strips) |
| Rice_4 | Models/Mazraa/Crops/Rice_4 | 1.31 x 1.1 x 0.86 | 68/6 | 1024 | Crop, growth stage 4 of 4, one per square metre, one material, instanced | CropVisuals (fields, beds), GroundCover (Delta strips) |
| Tomato_1 | Models/Mazraa/Crops/Tomato_1 | 0.28 x 0.26 x 0.15 | 24/6 | 1024 | Crop, growth stage 1 of 4, one per square metre, one material, instanced | CropVisuals (fields, beds), GroundCover (Delta strips) |
| Tomato_2 | Models/Mazraa/Crops/Tomato_2 | 0.62 x 0.62 x 0.93 | 58/6 | 1024 | Crop, growth stage 2 of 4, one per square metre, one material, instanced | CropVisuals (fields, beds), GroundCover (Delta strips) |
| Tomato_3 | Models/Mazraa/Crops/Tomato_3 | 0.88 x 0.88 x 1.33 | 110/6 | 1024 | Crop, growth stage 3 of 4, one per square metre, one material, instanced | CropVisuals (fields, beds), GroundCover (Delta strips) |
| Tomato_4 | Models/Mazraa/Crops/Tomato_4 | 0.91 x 0.89 x 1.38 | 126/6 | 1024 | Crop, growth stage 4 of 4, one per square metre, one material, instanced | CropVisuals (fields, beds), GroundCover (Delta strips) |
| Wheat_1 | Models/Mazraa/Crops/Wheat_1 | 0.96 x 0.73 x 0.16 | 20/6 | 1024 | Crop, growth stage 1 of 4, one per square metre, one material, instanced | CropVisuals (fields, beds), GroundCover (Delta strips) |
| Wheat_2 | Models/Mazraa/Crops/Wheat_2 | 1 x 1.02 x 0.43 | 52/6 | 1024 | Crop, growth stage 2 of 4, one per square metre, one material, instanced | CropVisuals (fields, beds), GroundCover (Delta strips) |
| Wheat_3 | Models/Mazraa/Crops/Wheat_3 | 1.02 x 1.16 x 1 | 64/6 | 1024 | Crop, growth stage 3 of 4, one per square metre, one material, instanced | CropVisuals (fields, beds), GroundCover (Delta strips) |
| Wheat_4 | Models/Mazraa/Crops/Wheat_4 | 1.22 x 1.07 x 1 | 68/6 | 1024 | Crop, growth stage 4 of 4, one per square metre, one material, instanced | CropVisuals (fields, beds), GroundCover (Delta strips) |
| DatePalm_Adult | Models/Mazraa/DatePalm/DatePalm_Adult | 7.59 x 7.64 x 10.14 | 6752/1471/172/6 | 1024 | Date palm, adult: real leaf bases on the trunk, 4 LODs (last: picture cards). Vertex colour R bend, G flutter, B phase, A occlusion | Groves, farm rows (orchard growth stages), canal banks |
| DatePalm_Mid | Models/Mazraa/DatePalm/DatePalm_Mid | 6.66 x 6.59 x 5.35 | 3010/1173/120/6 | 1024 | Date palm, mid: real leaf bases on the trunk, 4 LODs (last: picture cards). Vertex colour R bend, G flutter, B phase, A occlusion | Groves, farm rows (orchard growth stages), canal banks |
| DatePalm_Young | Models/Mazraa/DatePalm/DatePalm_Young | 4.56 x 4.45 x 2.62 | 1146/750/76/6 | 1024 | Date palm, young: real leaf bases on the trunk, 4 LODs (last: picture cards). Vertex colour R bend, G flutter, B phase, A occlusion | Groves, farm rows (orchard growth stages), canal banks |
| DeltaHouse_Brick | Models/Mazraa/Delta/DeltaHouse_Brick | 7.64 x 9.06 x 8.38 | 1909/1172/588 | 2048 | Delta village / farm house: whitewashed ground floor, raw red-brick upper floor, balcony, rooftop life | Villages, neighbours' farms and the player's farm on the Delta map. Door faces +Z in Unity. |
| DeltaHouse_Wash | Models/Mazraa/Delta/DeltaHouse_Wash | 8.85 x 7.55 x 5.15 | 1501/876/548 | 2048 | Older Delta farmhouse: whitewashed mud brick with a blue dado, reed porch, bread oven, rooftop straw | Player's first house on the Delta map and neighbours (Am Hassan). Door faces +Z in Unity. |
| PigeonTower | Models/Mazraa/Delta/PigeonTower | 3.66 x 4.05 x 10.85 | 1266/574/342 | 1024 | Delta pigeon tower (burj hamam): landmark seen from far, pigeons circle it | One per Delta village and one buyable for the farm. Door faces +Z in Unity. |
| Greenhouse/BedValve | Models/Mazraa/Greenhouse/BedValve | 0.1 x 0.23 x 0.96 | 336/280/188 | 512 | Riser and ball valve at the head of a bed | Both greenhouses (GreenhouseWaterView) |
| Greenhouse/ControlCabinet | Models/Mazraa/Greenhouse/ControlCabinet | 0.93 x 0.42 x 2.95 | 1058/622/166 | 512 | Climate computer: screen, lamps, switches, conduits to the roof tie. Front +Z | Control station of each greenhouse (GreenhouseHouse) |
| Greenhouse/Greenhouse | Models/Mazraa/Greenhouse/Greenhouse | 7.52 x 17.71 x 5.24 | 5672/4056/2508 | 512 | Arched polycarbonate greenhouse, flat shared materials; open doorway at both ends | The farm's two greenhouses (GreenhouseHouse) |
| Greenhouse/ValveHandle | Models/Mazraa/Greenhouse/ValveHandle | 0.03 x 0.01 x 0.17 | 72/72/44 | 512 | Lever of the bed valve, turns about Z | Both greenhouses (GreenhouseWaterView) |
| Greenhouse/WaterPanel | Models/Mazraa/Greenhouse/WaterPanel | 0.66 x 0.21 x 2.25 | 462/462/110 | 512 | Wall panel of the water, front +Z | Both greenhouses (GreenhouseWaterView) |
| Greenhouse/WaterUnit | Models/Mazraa/Greenhouse/WaterUnit | 1.62 x 4.31 x 2.26 | 5584/4924/3708 | 512 | Water of the house: tank, pump, filter, fertiliser drum. Wall at x 0, outlet at x -0.45 z 1.6 h 0.1 | Both greenhouses (GreenhouseWaterView) |
| NajdHouse_1 | Models/Mazraa/NajdHouse/NajdHouse_1 | 5.85 x 4.78 x 4.52 | 1074/794/370 | 1024 | Player farmhouse, growth stage 1 of 4 (Najd map) | Farm home plot; door faces +Z in Unity. All stages keep the first room at the same spot, so swap in place. |
| NajdHouse_2 | Models/Mazraa/NajdHouse/NajdHouse_2 | 11.6 x 9.3 x 4.52 | 2438/2006/1326 | 2048 | Player farmhouse, growth stage 2 of 4 (Najd map) | Farm home plot; door faces +Z in Unity. All stages keep the first room at the same spot, so swap in place. |
| NajdHouse_3 | Models/Mazraa/NajdHouse/NajdHouse_3 | 11.6 x 10.61 x 7.52 | 3784/2972/1920 | 2048 | Player farmhouse, growth stage 3 of 4 (Najd map) | Farm home plot; door faces +Z in Unity. All stages keep the first room at the same spot, so swap in place. |
| NajdHouse_4 | Models/Mazraa/NajdHouse/NajdHouse_4 | 17 x 13.22 x 9.33 | 5728/4536/2752 | 2048 | Player farmhouse, growth stage 4 of 4 (Najd map) | Farm home plot; door faces +Z in Unity. All stages keep the first room at the same spot, so swap in place. |
| NajdBench | Models/Mazraa/NajdKit/NajdBench | 2 x 0.6 x 1.29 | 322/322/322 | 2048 | Mud bench (dakka) with two water jars and a mat | Beside doors, village square, market |
| NajdGate | Models/Mazraa/NajdKit/NajdGate | 4 x 0.7 x 4.25 | 202/202/202 | 2048 | Gate with two piers and a painted two-leaf door, 4 m wide overall, opening faces +Z | Najd map: villages, farm yard edges, qasr ruins. Snap walls end to end (4 m), put a Corner on each joint. |
| NajdRoom | Models/Mazraa/NajdKit/NajdRoom | 4.47 x 3.75 x 3.97 | 824/608/292 | 2048 | Small mud store room / village house, door faces +Z | Najd villages, neighbours, farm store |
| NajdTower | Models/Mazraa/NajdKit/NajdTower | 3.74 x 3.74 x 9.33 | 406/406/310 | 2048 | Round watch tower (marqab), landmark | Najd map: hill tops, village corner, late farm upgrade |
| NajdWall_4m | Models/Mazraa/NajdKit/NajdWall_4m | 4.36 x 0.36 x 2.52 | 96/96/56 | 2048 | Yard wall segment 4 m long, 2.1 m high, runs along X | Najd map: villages, farm yard edges, qasr ruins. Snap walls end to end (4 m), put a Corner on each joint. |
| NajdWall_Corner | Models/Mazraa/NajdKit/NajdWall_Corner | 0.62 x 0.62 x 3 | 48/48/12 | 2048 | Corner / end pier with stepped finial | Najd map: villages, farm yard edges, qasr ruins. Snap walls end to end (4 m), put a Corner on each joint. |
| Bale | Models/Mazraa/Props/Bale | 1.42 x 2.53 x 0.95 | 2944/883/234 | 2048 | Straw bale tied with two twines | Barns, farm yards, depots (WorldPlaces.Bales) |
| Beehive | Models/Mazraa/Props/Beehive | 0.76 x 0.68 x 0.69 | 628/250/94 | 2048 | Box beehive on feet; entrance faces +Z | Apiary |
| Bell | Models/Mazraa/Props/Bell | 0.41 x 0.41 x 0.45 | 772/308/115 | 2048 | Brass bell with its clapper | Roadside school bell |
| Bench | Models/Mazraa/Props/Bench | 1.8 x 0.55 x 0.93 | 680/204 | 2048 | Plank bench with back and arms | Yards, squares, roadside shade (WorldPlaces.Bench) |
| Campfire | Models/Mazraa/Props/Campfire | 1.62 x 1.57 x 0.47 | 276/276/266 | 2048 | Fire place: stone ring, charred logs, ash (flame and smoke come from the vfx) | Camps, farm yard evenings, tea spots |
| Cart | Models/Mazraa/Props/Cart | 1.9 x 4.52 x 1.26 | 2892/1156/346 | 2048 | Wooden farm cart with spoked, iron-tyred wheels | Yards, depots, markets |
| Coop | Models/Mazraa/Props/Coop | 1.62 x 1.84 x 1.33 | 2448/978/292 | 2048 | Plank hen house on legs with a ramp; door faces +Z | Chicken run, story |
| Crates | Models/Mazraa/Props/Crates | 2.03 x 0.52 x 0.65 | 8864/3545/1062 | 2048 | Slatted crates of tomatoes, oranges, cucumbers, pomegranates and aubergines | Markets, farm yard, shops |
| Cushion | Models/Mazraa/Props/Cushion | 1.2 x 0.55 x 0.28 | 800/320/119 | 2048 | Floor cushion | Majlis corners |
| Cushions | Models/Mazraa/Props/Cushions | 3.64 x 2.45 x 0.67 | 450/364/144 | 2048 | Floor seating: rug, three long cushions, back rests, coffee tray | Majlis, tents, cafe corners, house decor (FarmDecor / Decorations) |
| Drum | Models/Mazraa/Props/Drum | 0.63 x 0.64 x 0.93 | 1473/589/220 | 2048 | Blue steel drum | Yards, depots (WorldPlaces.Barrel) |
| DrumRed | Models/Mazraa/Props/DrumRed | 0.58 x 0.58 x 0.9 | 2000/799/299 | 2048 | Red steel drum | Yards, depots |
| Feeder | Models/Mazraa/Props/Feeder | 0.54 x 0.53 x 0.5 | 496/198/74 | 2048 | Round poultry feeder | Chicken run |
| Fence_3m | Models/Mazraa/Props/Fence_3m | 3.12 x 0.14 x 1.35 | 220/220/64 | 2048 | Fence segment 3 m: posts, two rails, palm ribs | Pens, yard edges, gardens (replaces Resources/Models/Fence) |
| Fence_Gate | Models/Mazraa/Props/Fence_Gate | 2.3 x 0.18 x 1.95 | 184/184/100 | 2048 | Wooden gate 2 m between posts with a top bar | Pens and yards |
| FirePit | Models/Mazraa/Props/FirePit | 1.3 x 1.29 x 0.35 | 3499/1399/524 | 2048 | Ring of stones with ash | Camps, tea spots |
| FlowerPot | Models/Mazraa/Props/FlowerPot | 0.6 x 0.59 x 0.5 | 1200/480/179 | 2048 | Clay planter | Decor, doorways |
| FuelPump | Models/Mazraa/Props/FuelPump | 0.68 x 1.18 x 1.77 | 1108/442/166 | 2048 | Fuel pump with counter, hoses and nozzles (brand head drawn in code) | Fuel stations |
| Intake | Models/Mazraa/Props/Intake | 1.6 x 1.22 x 1.56 | 836/334/124 | 2048 | Canal intake: rendered basin, plank sluice and screw wheel | Canal nodes |
| Jars | Models/Mazraa/Props/Jars | 1.82 x 0.76 x 1.07 | 473/429/429 | 2048 | Three clay water jars | Doorways, wells, markets (WorldPlaces.Jar) |
| Lantern | Models/Mazraa/Props/Lantern | 0.28 x 0.29 x 0.66 | 3000/1200/450 | 2048 | Wood and iron lantern; the lit panes are drawn in code | Every lamp post and gate lamp |
| Manger | Models/Mazraa/Props/Manger | 2.11 x 0.78 x 0.98 | 1116/446/167 | 2048 | Wooden hay rack full of straw | Stock pens |
| Node_clay_bank | Models/Mazraa/Props/Node_clay_bank | 2.22 x 1.54 x 0.69 | 120/120/110 | 2048 | Clay bank: red-brown lumps | Gathering spot (crafting); about 1.6 m footprint |
| Node_deadwood | Models/Mazraa/Props/Node_deadwood | 1.26 x 0.71 x 1.95 | 72/72/72 | 2048 | Dead tree stump with broken branches | Gathering spot (crafting); about 1.6 m footprint |
| Node_gypsum_seam | Models/Mazraa/Props/Node_gypsum_seam | 1.67 x 1.26 x 0.61 | 140/140/132 | 2048 | Gypsum seam: pale crystals in tan rock | Gathering spot (crafting); about 1.6 m footprint |
| Node_loose_stone | Models/Mazraa/Props/Node_loose_stone | 1.15 x 1.13 x 0.34 | 2500/999/300 | 2048 | Loose stones | Gathering spot |
| Node_rock | Models/Mazraa/Props/Node_rock | 2.25 x 1.1 x 0.78 | 2500/1000/375 | 2048 | Boulders: stone | Gathering spot |
| Node_salt_crust | Models/Mazraa/Props/Node_salt_crust | 1.67 x 1.65 x 0.28 | 156/156/152 | 2048 | Salt crust: white plates and small mounds | Gathering spot (crafting); about 1.6 m footprint |
| Node_twigs | Models/Mazraa/Props/Node_twigs | 1.46 x 1.44 x 0.12 | 108/108/108 | 2048 | Fallen twigs: a scatter of dry sticks | Gathering spot (crafting); about 1.6 m footprint |
| Pallet | Models/Mazraa/Props/Pallet | 1.2 x 1 x 0.12 | 792/396/158 | 2048 | Wooden pallet | Farm yard, markets |
| PipeFilter | Models/Mazraa/Props/PipeFilter | 0.72 x 0.46 x 0.57 | 760/304/114 | 2048 | Twin drip filters with a gauge | Drip fields |
| PivotWheel | Models/Mazraa/Props/PivotWheel | 0.18 x 0.9 x 0.9 | 964/384/144 | 2048 | Drive wheel of a pivot tower | Pivot irrigation |
| Pump | Models/Mazraa/Props/Pump | 0.94 x 0.67 x 0.99 | 1480/592/222 | 2048 | Electric pump with motor fins, flanged outlet and hand valve | Wells (IrrigationSystem) |
| Radio | Models/Mazraa/Props/Radio | 0.66 x 0.22 x 0.72 | 464/184/68 | 2048 | Old wooden radio | Roadside radio spot |
| Sack | Models/Mazraa/Props/Sack | 0.68 x 0.54 x 0.82 | 1084/432/162 | 2048 | One tied grain sack | Roadside and story spots |
| Sacks | Models/Mazraa/Props/Sacks | 2.05 x 1.35 x 0.88 | 7884/3152/1182 | 2048 | Woven grain sacks, tied and stitched, on a pallet | Mills, markets, farm store |
| Sheaf | Models/Mazraa/Props/Sheaf | 1.87 x 0.93 x 1.93 | 3756/3016/3016 | 2048 | Three standing sheaves of dry stalks, tied | Against the farm yard wall |
| ShopShelf | Models/Mazraa/Props/ShopShelf | 2.58 x 0.21 x 1.95 | 6222/1865/496 | 2048 | Shop shelves with tins, jars, cartons and sacks (faces +Z) | Shop windows |
| Sprinkler | Models/Mazraa/Props/Sprinkler | 0.45 x 0.39 x 1.28 | 388/154/58 | 2048 | Impact sprinkler on a riser | Fields (IrrigationSystem) |
| Stall | Models/Mazraa/Props/Stall | 3.97 x 2.11 x 2.76 | 10151/3552/1014 | 2048 | Market stall: sagging striped awning with scalloped edge, crates, sacks and jars; counter faces +Z | Souqs, roadside stand, farm shop |
| StrawHeap | Models/Mazraa/Props/StrawHeap | 2.64 x 2.54 x 1.91 | 120/108/108 | 2048 | Straw heap 2.6 m wide with a pitchfork | Farm yards, threshing floors, Delta roofs and fields |
| TeaChair | Models/Mazraa/Props/TeaChair | 0.48 x 0.52 x 0.95 | 448/156 | 2048 | Cafe chair with a rush seat | Round the tea tables (WorldPlaces.TeaTable) |
| TeaSet | Models/Mazraa/Props/TeaSet | 0.55 x 0.55 x 0.26 | 1558/623/233 | 2048 | Enamel tea pot and glasses on a brass tray | Tea spots |
| TeaTable | Models/Mazraa/Props/TeaTable | 0.86 x 0.86 x 0.96 | 1010/281 | 2048 | Round cafe table with a tray, brass teapot and two glasses of tea | Tea spots, yards, village squares (WorldPlaces.TeaTable) |
| Tent | Models/Mazraa/Props/Tent | 5.89 x 6.06 x 2.49 | 15818/6326/1897 | 2048 | Goat-hair camp tent, open to +Z: sagging cloth, rug with fringe, cushions, divider | Bedouin camp, desert rest stops, herders |
| ToolRack | Models/Mazraa/Props/ToolRack | 3.67 x 0.53 x 1.45 | 9196/3218/1103 | 2048 | Spades, axe, broom, sledge and a bucket leaning on a wall | Farm yard lean-to |
| TyreStack | Models/Mazraa/Props/TyreStack | 0.99 x 0.99 x 0.75 | 4200/1680/630 | 2048 | Three old tyres | Workshops, yards, fuel stations |
| Valve | Models/Mazraa/Props/Valve | 0.6 x 0.41 x 0.39 | 732/292/108 | 2048 | Gate valve with red hand wheel on a tee | Pipe junctions |
| WashLine | Models/Mazraa/Props/WashLine | 0.34 x 4.5 x 2 | 1564/625/233 | 2048 | Washing line with clothes on two posts; runs along Unity z | Farm yard |
| WaterJar | Models/Mazraa/Props/WaterJar | 0.69 x 0.68 x 1.06 | 1482/414 | 2048 | Zir: clay water jar in a wooden stand, lid and tin cup (MazraaModels.ZirTint for colour variants) | Yards, doorways, markets, wells, shop decor (fl_zir) |
| WaterTank | Models/Mazraa/Props/WaterTank | 3.47 x 3.24 x 3.02 | 2322/928/347 | 2048 | Banded water tank with ladder and outlet | Tank nodes |
| WaterTrough | Models/Mazraa/Props/WaterTrough | 3.62 x 0.96 x 0.59 | 496/198 | 2048 | Stone water trough, 3.5 m | Wells, pens, markets (WorldPlaces.Trough) |
| Acacia_1 | Models/Mazraa/Trees/Acacia_1 | 10.12 x 9.74 x 6.33 | 3508/1374/286/6 | 1024 | Bark + leaf cut-out, 4 LODs (last: picture cards). Vertex colour R bend, G flutter, B phase, A occlusion | TreeModels puts it in by map and species |
| Acacia_2 | Models/Mazraa/Trees/Acacia_2 | 8.09 x 8.58 x 5.68 | 2818/1176/216/6 | 1024 | Bark + leaf cut-out, 4 LODs (last: picture cards). Vertex colour R bend, G flutter, B phase, A occlusion | TreeModels puts it in by map and species |
| Arfaj_1 | Models/Mazraa/Trees/Arfaj_1 | 1.79 x 1.72 x 1.14 | 1282/526/254/6 | 1024 | Bark + leaf cut-out, 4 LODs (last: picture cards). Vertex colour R bend, G flutter, B phase, A occlusion | TreeModels puts it in by map and species |
| Arfaj_2 | Models/Mazraa/Trees/Arfaj_2 | 1.35 x 1.43 x 0.92 | 970/462/218/6 | 1024 | Bark + leaf cut-out, 4 LODs (last: picture cards). Vertex colour R bend, G flutter, B phase, A occlusion | TreeModels puts it in by map and species |
| Athel_1 | Models/Mazraa/Trees/Athel_1 | 9.11 x 8.1 x 7.76 | 5216/1828/452/6 | 1024 | Bark + leaf cut-out, 4 LODs (last: picture cards). Vertex colour R bend, G flutter, B phase, A occlusion | TreeModels puts it in by map and species |
| Athel_2 | Models/Mazraa/Trees/Athel_2 | 6.19 x 6.51 x 5.17 | 3012/1168/268/6 | 1024 | Bark + leaf cut-out, 4 LODs (last: picture cards). Vertex colour R bend, G flutter, B phase, A occlusion | TreeModels puts it in by map and species |
| Banana_1 | Models/Mazraa/Trees/Banana_1 | 4.34 x 4.45 x 4.04 | 1184/320/144/6 | 1024 | Bark + leaf cut-out, 4 LODs (last: picture cards). Vertex colour R bend, G flutter, B phase, A occlusion | TreeModels puts it in by map and species |
| Banana_2 | Models/Mazraa/Trees/Banana_2 | 3.07 x 3.11 x 3.09 | 592/160/72/6 | 1024 | Bark + leaf cut-out, 4 LODs (last: picture cards). Vertex colour R bend, G flutter, B phase, A occlusion | TreeModels puts it in by map and species |
| Casuarina_1 | Models/Mazraa/Trees/Casuarina_1 | 7.15 x 7.23 x 12.62 | 4708/1674/320/6 | 1024 | Bark + leaf cut-out, 4 LODs (last: picture cards). Vertex colour R bend, G flutter, B phase, A occlusion | TreeModels puts it in by map and species |
| Casuarina_2 | Models/Mazraa/Trees/Casuarina_2 | 6.12 x 5.84 x 10.09 | 3490/1334/202/6 | 1024 | Bark + leaf cut-out, 4 LODs (last: picture cards). Vertex colour R bend, G flutter, B phase, A occlusion | TreeModels puts it in by map and species |
| Citrus_1 | Models/Mazraa/Trees/Citrus_1 | 4.27 x 4.66 x 3.91 | 2570/1092/156/6 | 1024 | Bark + leaf cut-out, 4 LODs (last: picture cards). Vertex colour R bend, G flutter, B phase, A occlusion | TreeModels puts it in by map and species |
| Citrus_2 | Models/Mazraa/Trees/Citrus_2 | 3.91 x 3.81 x 3.27 | 2032/832/128/6 | 1024 | Bark + leaf cut-out, 4 LODs (last: picture cards). Vertex colour R bend, G flutter, B phase, A occlusion | TreeModels puts it in by map and species |
| Eucalyptus_1 | Models/Mazraa/Trees/Eucalyptus_1 | 7.87 x 7.59 x 13.69 | 4436/1518/388/6 | 1024 | Bark + leaf cut-out, 4 LODs (last: picture cards). Vertex colour R bend, G flutter, B phase, A occlusion | TreeModels puts it in by map and species |
| Eucalyptus_2 | Models/Mazraa/Trees/Eucalyptus_2 | 6.66 x 6.77 x 12.02 | 3424/1182/288/6 | 1024 | Bark + leaf cut-out, 4 LODs (last: picture cards). Vertex colour R bend, G flutter, B phase, A occlusion | TreeModels puts it in by map and species |
| Ghada_1 | Models/Mazraa/Trees/Ghada_1 | 3.95 x 4.58 x 3.35 | 2078/906/190/6 | 1024 | Bark + leaf cut-out, 4 LODs (last: picture cards). Vertex colour R bend, G flutter, B phase, A occlusion | TreeModels puts it in by map and species |
| Ghada_2 | Models/Mazraa/Trees/Ghada_2 | 3.23 x 3.49 x 2.41 | 1668/732/350/6 | 1024 | Bark + leaf cut-out, 4 LODs (last: picture cards). Vertex colour R bend, G flutter, B phase, A occlusion | TreeModels puts it in by map and species |
| Mango_1 | Models/Mazraa/Trees/Mango_1 | 7.67 x 7.16 x 6.16 | 3906/1688/238/6 | 1024 | Bark + leaf cut-out, 4 LODs (last: picture cards). Vertex colour R bend, G flutter, B phase, A occlusion | TreeModels puts it in by map and species |
| Mango_2 | Models/Mazraa/Trees/Mango_2 | 6.49 x 6.28 x 5.48 | 3036/1336/188/6 | 1024 | Bark + leaf cut-out, 4 LODs (last: picture cards). Vertex colour R bend, G flutter, B phase, A occlusion | TreeModels puts it in by map and species |
| Mulberry_1 | Models/Mazraa/Trees/Mulberry_1 | 8.88 x 8.83 x 6.72 | 5048/2124/284/6 | 1024 | Bark + leaf cut-out, 4 LODs (last: picture cards). Vertex colour R bend, G flutter, B phase, A occlusion | TreeModels puts it in by map and species |
| Mulberry_2 | Models/Mazraa/Trees/Mulberry_2 | 7.28 x 7.65 x 5.87 | 3502/1532/226/6 | 1024 | Bark + leaf cut-out, 4 LODs (last: picture cards). Vertex colour R bend, G flutter, B phase, A occlusion | TreeModels puts it in by map and species |
| Reed_1 | Models/Mazraa/Trees/Reed_1 | 3.73 x 3.49 x 3.18 | 104/26/12/6 | 1024 | Bark + leaf cut-out, 4 LODs (last: picture cards). Vertex colour R bend, G flutter, B phase, A occlusion | TreeModels puts it in by map and species |
| Reed_2 | Models/Mazraa/Trees/Reed_2 | 2.49 x 2.47 x 2.39 | 72/18/8/6 | 1024 | Bark + leaf cut-out, 4 LODs (last: picture cards). Vertex colour R bend, G flutter, B phase, A occlusion | TreeModels puts it in by map and species |
| Rimth_1 | Models/Mazraa/Trees/Rimth_1 | 2.1 x 1.92 x 1.29 | 1394/642/300/6 | 1024 | Bark + leaf cut-out, 4 LODs (last: picture cards). Vertex colour R bend, G flutter, B phase, A occlusion | TreeModels puts it in by map and species |
| Rimth_2 | Models/Mazraa/Trees/Rimth_2 | 1.49 x 1.42 x 0.93 | 972/460/216/6 | 1024 | Bark + leaf cut-out, 4 LODs (last: picture cards). Vertex colour R bend, G flutter, B phase, A occlusion | TreeModels puts it in by map and species |
| Sidr_1 | Models/Mazraa/Trees/Sidr_1 | 8.23 x 7.5 x 6.23 | 4176/1740/240/6 | 1024 | Bark + leaf cut-out, 4 LODs (last: picture cards). Vertex colour R bend, G flutter, B phase, A occlusion | TreeModels puts it in by map and species |
| Sidr_2 | Models/Mazraa/Trees/Sidr_2 | 6.4 x 6.99 x 5.18 | 3432/1382/264/6 | 1024 | Bark + leaf cut-out, 4 LODs (last: picture cards). Vertex colour R bend, G flutter, B phase, A occlusion | TreeModels puts it in by map and species |
| Sycamore_1 | Models/Mazraa/Trees/Sycamore_1 | 12.81 x 13.7 x 10.19 | 8136/3294/828/6 | 1024 | Bark + leaf cut-out, 4 LODs (last: picture cards). Vertex colour R bend, G flutter, B phase, A occlusion | TreeModels puts it in by map and species |
| Sycamore_2 | Models/Mazraa/Trees/Sycamore_2 | 12.02 x 11.74 x 9.15 | 6332/2592/624/6 | 1024 | Bark + leaf cut-out, 4 LODs (last: picture cards). Vertex colour R bend, G flutter, B phase, A occlusion | TreeModels puts it in by map and species |
| Tarfa_1 | Models/Mazraa/Trees/Tarfa_1 | 4.55 x 4.66 x 3.03 | 2516/1168/622/6 | 1024 | Bark + leaf cut-out, 4 LODs (last: picture cards). Vertex colour R bend, G flutter, B phase, A occlusion | TreeModels puts it in by map and species |
| Tarfa_2 | Models/Mazraa/Trees/Tarfa_2 | 3.35 x 3.37 x 2.33 | 1712/758/408/6 | 1024 | Bark + leaf cut-out, 4 LODs (last: picture cards). Vertex colour R bend, G flutter, B phase, A occlusion | TreeModels puts it in by map and species |
| Typha_1 | Models/Mazraa/Trees/Typha_1 | 2.59 x 2.88 x 2.39 | 88/22/10/6 | 1024 | Bark + leaf cut-out, 4 LODs (last: picture cards). Vertex colour R bend, G flutter, B phase, A occlusion | TreeModels puts it in by map and species |
| Typha_2 | Models/Mazraa/Trees/Typha_2 | 2.4 x 1.67 x 1.84 | 56/14/6/6 | 1024 | Bark + leaf cut-out, 4 LODs (last: picture cards). Vertex colour R bend, G flutter, B phase, A occlusion | TreeModels puts it in by map and species |
| Willow_1 | Models/Mazraa/Trees/Willow_1 | 8.83 x 9.59 x 7.96 | 4912/2008/310/6 | 1024 | Bark + leaf cut-out, 4 LODs (last: picture cards). Vertex colour R bend, G flutter, B phase, A occlusion | TreeModels puts it in by map and species |
| Willow_2 | Models/Mazraa/Trees/Willow_2 | 7.81 x 8.28 x 6.78 | 4220/1656/378/6 | 1024 | Bark + leaf cut-out, 4 LODs (last: picture cards). Vertex colour R bend, G flutter, B phase, A occlusion | TreeModels puts it in by map and species |
| Well/Handle | Models/Mazraa/Well/Well | 3.37 x 0.37 x 0.69 | 240 | 1024 | Windlass + crank, child of Well; turn about local X while the well runs | - |
| Well/Well | Models/Mazraa/Well/Well | 5 x 2.3 x 2.9 | 510/474/396 | 1024 | Farm well: stone ring, palm posts, shade roof, bucket, trough | Farm core, the first goal (scene object Well); also villages |

Well: `MazraaModels.DressWell(wellTransform)` hides the old renderers, adds our well and returns the windlass `Handle` (turns about local X). WellController already calls it.
Farmhouse: NajdHouse_1..4 keep the first room at the same spot: swap the model in place when the house is upgraded.
Trees (Mazraa/Trees, DatePalm): LODGroup with 3 mesh LODs + picture cards; bark tiles, leaves are cut-out cards lit by the crown's own normals (double sided, normal mode None). `TreeModels` (Assets/Scripts/Helper) picks them by map and TreeType name; far cells of the open world merge the picture cards (AddFar / EmitFar). Place one by hand: `m:Trees/Mango_1` in PlaceModel. Species follow REALISM.md: no ghaf (not in Qassim), no papyrus.
Crops (Mazraa/Crops/<Crop>_1..4): one patch = 1 x 1 m, one material, LOD1 = 6 triangles. CropVisuals, FarmFieldRenderer (cards beyond 38 m) and GroundCover (Delta strips, reeds) use them.
Vertex colour of all plants: R bend, G flutter, B phase, A occlusion. HDRP/Lit does not move them yet: a wind shader can read these.
Sources of the leaf and bark scans: Tools/blender/fetch_plant_sources.sh, credits in Assets/ThirdParty/CREDITS.md. Rewrite this table: `python3 Tools/blender/models_md.py`.
Not checked inside Unity yet: import, materials, LOD distances, the handle turning. Ask qa for a robot run after merging.
