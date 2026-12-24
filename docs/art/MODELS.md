# MODELS (blender agent): our own models, made by Tools/blender (rebuild: `python3 Tools/blender/build_<x>.py`)

Load: `MazraaModels.Spawn("Group/Name", parent, fallbackId)` or `Build.TryModel("Mazraa/Group/Name", parent)` (Resources path `Models/Mazraa/Group/Name`).
All: real metres, origin on the ground at the centre of the first room / base, front faces +Z, LOD0-2 in a LODGroup (LOD1 below 15 % screen height, LOD2 below 5 %), one HDRP/Lit material with albedo, normal (OpenGL) and mask map (metal, AO, detail 0.5, smoothness). No colliders: add a BoxCollider of the size below.
Original designs, no third-party art: nothing to add to CREDITS.md. Total on disk: 24.5 MB. Sheets: docs/art/sheets/.

| Name | Resources path | Size w x d x h (m) | Tris LOD0/1/2 | Tex | Use | Place |
|---|---|---|---|---|---|---|
| DatePalm_Adult | Models/Mazraa/DatePalm/DatePalm_Adult | 7.29 x 7.7 x 10.26 | 2006/938/199 | 1024 | Date palm, adult. Two materials: PalmTrunk (lit), PalmFrond (cutout, double sided). Wind weights in vertex colour (R sway, G phase, B frond) | Oasis groves, farm rows (date orchard growth stages), Delta canal banks |
| DatePalm_Mid | Models/Mazraa/DatePalm/DatePalm_Mid | 5.39 x 6.23 x 5.37 | 894/443/97 | 1024 | Date palm, mid. Two materials: PalmTrunk (lit), PalmFrond (cutout, double sided). Wind weights in vertex colour (R sway, G phase, B frond) | Oasis groves, farm rows (date orchard growth stages), Delta canal banks |
| DatePalm_Young | Models/Mazraa/DatePalm/DatePalm_Young | 3.74 x 4.03 x 2.65 | 486/234/57 | 1024 | Date palm, young. Two materials: PalmTrunk (lit), PalmFrond (cutout, double sided). Wind weights in vertex colour (R sway, G phase, B frond) | Oasis groves, farm rows (date orchard growth stages), Delta canal banks |
| DeltaHouse_Brick | Models/Mazraa/Delta/DeltaHouse_Brick | 7.64 x 9.06 x 8.38 | 1909/1208/588 | 2048 | Delta village / farm house: whitewashed ground floor, raw red-brick upper floor, balcony, rooftop life | Villages, neighbours' farms and the player's farm on the Delta map. Door faces +Z in Unity. |
| DeltaHouse_Wash | Models/Mazraa/Delta/DeltaHouse_Wash | 8.85 x 7.55 x 5.15 | 1501/876/548 | 2048 | Older Delta farmhouse: whitewashed mud brick with a blue dado, reed porch, bread oven, rooftop straw | Player's first house on the Delta map and neighbours (Am Hassan). Door faces +Z in Unity. |
| NajdBench | Models/Mazraa/NajdKit/NajdBench | 2 x 0.6 x 1.29 | 322/322/322 | 2048 | Mud bench (dakka) with two water jars and a mat | Beside doors, village square, market |
| NajdGate | Models/Mazraa/NajdKit/NajdGate | 4 x 0.7 x 4.25 | 202/202/202 | 2048 | Gate with two piers and a painted two-leaf door, 4 m wide overall, opening faces +Z | Najd map: villages, farm yard edges, qasr ruins. Snap walls end to end (4 m), put a Corner on each joint. |
| NajdHouse_1 | Models/Mazraa/NajdHouse/NajdHouse_1 | 5.85 x 4.78 x 4.52 | 1074/794/370 | 1024 | Player farmhouse, growth stage 1 of 4 (Najd map) | Farm home plot; door faces +Z in Unity. All stages keep the first room at the same spot, so swap in place. |
| NajdHouse_2 | Models/Mazraa/NajdHouse/NajdHouse_2 | 11.6 x 9.3 x 4.52 | 2438/2006/1326 | 2048 | Player farmhouse, growth stage 2 of 4 (Najd map) | Farm home plot; door faces +Z in Unity. All stages keep the first room at the same spot, so swap in place. |
| NajdHouse_3 | Models/Mazraa/NajdHouse/NajdHouse_3 | 11.6 x 9.21 x 7.52 | 3760/2948/1920 | 2048 | Player farmhouse, growth stage 3 of 4 (Najd map) | Farm home plot; door faces +Z in Unity. All stages keep the first room at the same spot, so swap in place. |
| NajdHouse_4 | Models/Mazraa/NajdHouse/NajdHouse_4 | 17 x 13.22 x 9.33 | 5728/4536/2752 | 2048 | Player farmhouse, growth stage 4 of 4 (Najd map) | Farm home plot; door faces +Z in Unity. All stages keep the first room at the same spot, so swap in place. |
| NajdRoom | Models/Mazraa/NajdKit/NajdRoom | 4.47 x 3.75 x 3.97 | 824/608/292 | 2048 | Small mud store room / village house, door faces +Z | Najd villages, neighbours, farm store |
| NajdTower | Models/Mazraa/NajdKit/NajdTower | 3.74 x 3.74 x 9.33 | 406/406/310 | 2048 | Round watch tower (marqab), landmark | Najd map: hill tops, village corner, late farm upgrade |
| NajdWall_4m | Models/Mazraa/NajdKit/NajdWall_4m | 4.36 x 0.36 x 2.52 | 96/96/56 | 2048 | Yard wall segment 4 m long, 2.1 m high, runs along X | Najd map: villages, farm yard edges, qasr ruins. Snap walls end to end (4 m), put a Corner on each joint. |
| NajdWall_Corner | Models/Mazraa/NajdKit/NajdWall_Corner | 0.62 x 0.62 x 3 | 48/48/12 | 2048 | Corner / end pier with stepped finial | Najd map: villages, farm yard edges, qasr ruins. Snap walls end to end (4 m), put a Corner on each joint. |
| PigeonTower | Models/Mazraa/Delta/PigeonTower | 3.66 x 4.05 x 10.85 | 1266/574/342 | 1024 | Delta pigeon tower (burj hamam): landmark seen from far, pigeons circle it | One per Delta village and one buyable for the farm. Door faces +Z in Unity. |
| Well/Handle | Models/Mazraa/Well/Well | 3.37 x 0.37 x 0.69 | 240 | 1024 | Windlass + crank, child of Well; turn about local X while the well runs | - |
| Well/Well | Models/Mazraa/Well/Well | 5 x 2.3 x 2.9 | 510/474/396 | 1024 | Farm well: stone ring, palm posts, shade roof, bucket, trough | Farm core, the first goal (scene object Well); also villages |

Well: `MazraaModels.DressWell(wellTransform)` hides the old renderers, adds our well and returns the windlass `Handle` (turns about local X). WellController already calls it.
Farmhouse: NajdHouse_1..4 keep the first room at the same spot: swap the model in place when the house is upgraded.
Palms: two materials (PalmTrunk lit, PalmFrond alpha cutout, double sided); vertex colour R = sway weight, G = phase, B = frond.
Not checked inside Unity yet: import, materials, LOD distances, the handle turning. Ask qa for a robot run after merging.
