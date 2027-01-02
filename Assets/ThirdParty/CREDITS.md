# Third-party assets

| Asset | Author | License | Used as |
|---|---|---|---|
| Car Kit 3.1 (truck-flat, tractor + colormap) | Kenney (kenney.nl) | CC0 1.0 | Resources/Models/Truck.fbx, Tractor.fbx |
| Nature Kit (crops, fence) | Kenney (kenney.nl) | CC0 1.0 | Resources/Models/Crops/*, Fence.fbx |
| Farm Animals Pack (cow, sheep) | Quaternius | CC0 1.0 | Resources/Models/cow.fbx, sheep.fbx (re-exported to face +Z, legacy animations) |
| Chicken (animated) | Čestmír Dammer (CDmir), opengameart.org | CC0 | Resources/Models/chicken.fbx (converted from .blend) |
| Mini Characters (4 people, 30+ animations) | Kenney (kenney.nl) | CC0 1.0 | Resources/Models/Characters (shopkeepers, workers, buyers, drivers) |
| MakeHuman base mesh, morph targets, weights (github.com/makehumancommunity/makehuman, LICENSE.md section C) and system assets pack: skins, short01 / short04 / braid01 hair, eyebrows, eyelashes, eyes, male_casualsuit01 / 03, shoes01 / 04 (static.makehumancommunity.org/assets/assetpacks/makehuman_system_assets.html) | MakeHuman team, Data Collection AB, Joel Palmius, Jonas Hauquier | CC0 1.0 | Resources/People: bodies, faces, hands, hair, two shirts, shoes (re-mixed, re-textured, thinned; robes and headwear are the project's own) |
| Universal Animation Library, standard (quaternius.com/packs/universalanimationlibrary.html) | Quaternius | CC0 1.0 | Resources/People/people.bytes: idle, walk, run, sit, drive, talk ... retargeted; hoe, sow, pick, water, carry, greet, wave are the project's own |
| Animal Pack Vol.2 (dog, cat, eagle) | Quaternius | CC0 1.0 | Resources/Models/dog, cat, eagle |
| Farm Animals Pack (horse) | Quaternius | CC0 1.0 | Resources/Models/horse |
| Tajawal Bold font | Boutros Fonts | SIL OFL 1.1 | Resources/Fonts (Arabic UI) |
| Farm Crops (crop growth stages) | asset already in the project (Assets/FarmCrops) | its original licence | Resources/Models/FarmCrops: copies of 40 stage meshes (materials stay in Assets/FarmCrops) |
| Sounds (engine, wind, crickets, birds, footsteps, animal calls) | generated in code (Audio/ProceduralAudio.cs) | project's own | no audio files |
| wooden_lantern_01 (polyhaven.com/a/wooden_lantern_01) | Poly Haven | CC0 1.0 | Resources/Models/Mazraa/Props/Lantern |
| barrel_03 (polyhaven.com/a/barrel_03) | Poly Haven | CC0 1.0 | Resources/Models/Mazraa/Props/Drum |
| Barrel_01 (polyhaven.com/a/Barrel_01) | Poly Haven | CC0 1.0 | Resources/Models/Mazraa/Props/DrumRed |
| old_tyre (polyhaven.com/a/old_tyre) | Poly Haven | CC0 1.0 | Resources/Models/Mazraa/Props/TyreStack |
| stone_fire_pit (polyhaven.com/a/stone_fire_pit) | Poly Haven | CC0 1.0 | Resources/Models/Mazraa/Props/FirePit |
| planter_pot_clay (polyhaven.com/a/planter_pot_clay) | Poly Haven | CC0 1.0 | Resources/Models/Mazraa/Props/FlowerPot |
| rusted_spade_01 (polyhaven.com/a/rusted_spade_01) | Poly Haven | CC0 1.0 | Resources/Models/Mazraa/Props/ToolRack |
| wooden_axe_03 (polyhaven.com/a/wooden_axe_03) | Poly Haven | CC0 1.0 | Resources/Models/Mazraa/Props/ToolRack |
| wooden_broom (polyhaven.com/a/wooden_broom) | Poly Haven | CC0 1.0 | Resources/Models/Mazraa/Props/ToolRack |
| sledgehammer_01 (polyhaven.com/a/sledgehammer_01) | Poly Haven | CC0 1.0 | Resources/Models/Mazraa/Props/ToolRack |
| wooden_bucket_01 (polyhaven.com/a/wooden_bucket_01) | Poly Haven | CC0 1.0 | Resources/Models/Mazraa/Props/ToolRack |
| namaqualand_boulder_02 (polyhaven.com/a/namaqualand_boulder_02) | Poly Haven | CC0 1.0 | Resources/Models/Mazraa/Props/Node_rock |
| namaqualand_stones_01 (polyhaven.com/a/namaqualand_stones_01) | Poly Haven | CC0 1.0 | Resources/Models/Mazraa/Props/Node_loose_stone |
| hessian_230 (polyhaven.com/a/hessian_230) | Poly Haven | CC0 1.0 | Resources/Models/Mazraa/Props/Sacks (texture) |
| weathered_brown_planks (polyhaven.com/a/weathered_brown_planks) | Poly Haven | CC0 1.0 | Resources/Models/Mazraa/Props/Sacks (pallet texture) |
| thatch_roof_angled (polyhaven.com/a/thatch_roof_angled) | Poly Haven | CC0 1.0 | Resources/Models/Mazraa/Props/Bale, Sheaf (straw texture, recoloured) |

Recommended next imports (all free):
- Quaternius "Farm Buildings" (CC0) - barn, silo, shop stall: Resources/Models/Barn, ShopStall.
- Poly Haven HDRIs and textures (CC0) for sky and ground.
Any model placed at those paths replaces the placeholder automatically and is scaled to fit.


## Graphics makeover (Resources/Look) - Poly Haven, CC0 1.0

All from Poly Haven (https://polyhaven.com, licence CC0 1.0, https://polyhaven.com/license), downloaded via api.polyhaven.com.
Textures were resized and re-packed with a Python script (mask = R metal, G AO, B height, A smoothness). Foliage atlases were composed
from the leaf textures listed below (cluster cards, grass tufts). The date palm frond atlas is procedurally drawn (project's own).

| Asset (Poly Haven id) | Author | License | Used as |
|---|---|---|---|
| White Stucco (white_stucco) | Amal Kumar | CC0 1.0 | Resources/Look/Textures/plaster_d/_n/_m (albedo, normal, packed mask; resized to 1K / 512) |
| Rusty Metal Sheet (rusty_metal_sheet) | Amal Kumar | CC0 1.0 | Resources/Look/Textures/metal_d/_n/_m (albedo, normal, packed mask; resized to 1K / 512) |
| Rough Linen (rough_linen) | colormass, Rico Cilliers | CC0 1.0 | Resources/Look/Textures/linen_d/_n/_m (albedo, normal, packed mask; resized to 1K / 512) |
| Curly Teddy Natural (curly_teddy_natural) | colormass, Rico Cilliers | CC0 1.0 | Resources/Look/Textures/wool_d/_n/_m (albedo, normal, packed mask; resized to 1K / 512) |
| Hessian 230 (hessian_230) | colormass, Rico Cilliers | CC0 1.0 | Resources/Look/Textures/hessian_d/_n/_m (albedo, normal, packed mask; resized to 1K / 512) |
| Bark Brown 02 (bark_brown_02) | Rob Tuytel | CC0 1.0 | Resources/Look/Textures/bark_d/_n/_m (albedo, normal, packed mask; resized to 1K / 512) |
| Palm Tree Bark (palm_tree_bark) | Dimitrios Savva, Rico Cilliers | CC0 1.0 | Resources/Look/Textures/eucbark_d/_n/_m (albedo, normal, packed mask; resized to 1K / 512) |
| Jacaranda Tree (jacaranda_tree) leaves | Poly Haven | CC0 1.0 | acacia_leaves_d.png (acacia / ghaf leaf clusters) |
| Grass Medium 01 (grass_medium_01) diffuse, dry diffuse, alpha | Poly Haven | CC0 1.0 | grass_green_d.png, grass_dry_d.png (instanced grass tufts, dry shrubs) |
| Island Tree 02 (island_tree_02) leaves | Poly Haven | CC0 1.0 | euc_leaves_d.png (eucalyptus clusters) |
| Shrub 04 (shrub_04) leaves | Poly Haven | CC0 1.0 | sidr_leaves_d.png (sidr / desert shrub clusters) |
| 2K versions (Ultra preset) of white_stucco (plaster); the other 2K ground / brick / bark files are the round-2 assets listed below | same authors as above | CC0 1.0 | Resources/Look/Textures2K/*_d.jpg / *_n.jpg (2K diffuse + OpenGL normal, re-encoded JPG q90) |
| Date palm frond atlas | generated (project's own) | - | palm_frond_d.png |
| Foliage shader Mazraa/Foliage | project's own | - | Resources/Look/Shaders/MazraaFoliage.shader |

## Placeholder pass (model catalog: Resources/Models/catalog.json, see PLACEHOLDERS.md)

| Asset | Author | License | Used as |
|---|---|---|---|
| City Kit Industrial 2.0 (building-h, detail-tank, detail-tank-large, solar-panel-landscape-group, water-tower, shipping-container-a/b + colormap) | Kenney (kenney.nl) | CC0 1.0 | ThirdParty/KenneyCityKitIndustrial: Barn, Utilities/SolarPanel, WaterTank, Biogas |
| Car Kit (sedan, suv, van, hatchback-sports, delivery + colormap) | Kenney (kenney.nl) | CC0 1.0 | ThirdParty/KenneyCarKitTown: town traffic / parked cars |
| Kloofendal 48d Partly Cloudy (Pure Sky) HDRI, 2K (kloofendal_48d_partly_cloudy_puresky) | Greg Zaal, Poly Haven | CC0 1.0 | ThirdParty/PolyHavenSky: Look/Materials/SkyHDRI (Ultra sky) |

## Realistic pass (art-realistic branch) - converted with Blender (bpy), see PLACEHOLDERS.md

| Asset | Author | License | Used as |
|---|---|---|---|
| Portable Generator (portable_generator) | Poly Haven | CC0 1.0 | ThirdParty/PolyHavenFarmProps: `Utilities/Generator` (decimated 50%) |
| Modular Electricity Poles (modular_electricity_poles, preset 03) | Poly Haven | CC0 1.0 | ThirdParty/PolyHavenFarmProps: `Utilities/PowerPole` (decimated 50%) |
| Covered Car (covered_car) | Poly Haven | CC0 1.0 | ThirdParty/PolyHavenFarmProps: `CoveredCar` parked in town |
| Barrel 03 (barrel_03), Wooden Crate 02 (wooden_crate_02), Plastic Crate 02 (plastic_crate_02), Metal Jerrycan (metal_jerrycan), Cement Bag (cement_bag) | Poly Haven | CC0 1.0 | ThirdParty/PolyHavenFarmProps: `Props/*` barn yard clutter |
| Shrub 02 (shrub_02), Wild Rooibos Bush (wild_rooibos_bush) | Poly Haven | CC0 1.0 | ThirdParty/PolyHavenFarmProps: `Shrub`, `DryShrub` |
| Realtime Rancher's 3D Model Pack (cow) | LD, opengameart.org | CC0 | ThirdParty/OGARealtimeRanchers: `cow` (2K textures) |

## Music and sound (made for Mazraa)
`Assets/Resources/Music` (12 pieces, 3 stingers) and `Assets/Resources/Sounds` (153 machine, world, foley and menu sounds) are original:
composed and synthesised by the scripts in `Tools/audio` (written with an AI assistant). No samples, recordings, borrowed
melodies or paid generators. Measurements: `Tools/audio/measured.json`.
## Voices (Assets/Resources/Voices): computer generated
Egyptian lines: NAMAA-Egyptian-TTS by NAMAA (MIT) on Chatterbox by Resemble AI (MIT). Najdi lines: Fasee7-Najdi-Small by Wittify (Apache-2.0) on VoxCPM2 by OpenBMB (Apache-2.0).
The speakers are invented; no person was recorded for them. Details: `Tools/voice/LICENCES.md`.
## Vehicles, machines, buildings, props (Resources/Models/Vehicles, Machines, Mazraa): the project's own meshes, built by the scripts in Tools/blender
## Interface: logo, icons, glyphs, UI kit, loading pictures and sponsor signs are drawn by the scripts in Branding; Assets/Artwork (4 rounded button shapes) is drawn for this project
Fonts: Tajawal (SIL OFL 1.1, text in Resources/Fonts/Tajawal-OFL.txt), Liberation Sans (SIL OFL 1.1, ships with TextMesh Pro).
## Unity Asset Store packages (used in the game under the Asset Store EULA; the raw files may not be passed on)
Farm Crops, Old Water Well, Modular First Person Controller (one reticle picture). Also: Unity Starter Assets (Unity Companion Licence), DOTween (Demigiant).
## Look textures, round 2 (24 Dec 2026): chosen in /plan/mazraa-aaa/TEXTURES.md, graded there, resized to 1K (masks 512, R metal G AO B height A smoothness) and 2K where the high preset uses it. All CC0 1.0. They replace the earlier files of the same name.
| Asset | Source | Licence | Used as |
|---|---|---|---|
| dirt_floor | https://polyhaven.com/a/dirt_floor | CC0 1.0 | Resources/Look/Textures(2K)/sand_* (Najd red soil; the old sandy_gravel_02 had bands that tiled as stripes) |
| gravel_floor | https://polyhaven.com/a/gravel_floor | CC0 1.0 | gravel_* |
| marble_rock_02 | https://polyhaven.com/a/marble_rock_02 | CC0 1.0 | rock_* (slab rock on slopes) |
| farm_soil | https://polyhaven.com/a/farm_soil | CC0 1.0 | tilled_* |
| dry_mud_field_001 | https://polyhaven.com/a/dry_mud_field_001 | CC0 1.0 | soil_* (Delta dark soil) |
| Grass007 | https://ambientcg.com/a/Grass007 | CC0 1.0 | grass_* (Delta berseem) |
| Bricks101 | https://ambientcg.com/a/Bricks101 | CC0 1.0 | build_brick_red_new_* (red brick of the building kit) |
| patterned_clay_plaster | https://polyhaven.com/a/patterned_clay_plaster | CC0 1.0 | build_mud_plaster_najdi_* |
| sandstone_blocks_08 | https://polyhaven.com/a/sandstone_blocks_08 | CC0 1.0 | build_limestone_dressed_* |
| Plaster002 | https://ambientcg.com/a/Plaster002 | CC0 1.0 | build_gypsum_trim_* (white wash) |
| mud_cracked_dry_03 | https://polyhaven.com/a/mud_cracked_dry_03 | CC0 1.0 | build_najd_salt_crust_* |
| slumped_mortar_brick | https://polyhaven.com/a/slumped_mortar_brick | CC0 1.0 | mudbrick_* |
| concrete_floor_worn_02 | https://polyhaven.com/a/concrete_floor_worn_02 | CC0 1.0 | concrete_* |
| Asphalt026A | https://ambientcg.com/a/Asphalt026A | CC0 1.0 | asphalt_* |
| worn_corrugated_iron | https://polyhaven.com/a/worn_corrugated_iron | CC0 1.0 | corrugated_* |
| weathered_planks | https://polyhaven.com/a/weathered_planks | CC0 1.0 | wood_* |
| Bark004 | https://ambientcg.com/a/Bark004 | CC0 1.0 | palmbark_* |
Not used (looked worse in a 3x3 tile test than today's): lime_wash for Plaster (stain patches repeat), najd_cliff_limestone as the terrain rock layer (busy, repeats; fine for cliff meshes).
## Animals (Resources/Models/Animals): the project's own
Camel, Najdi sheep, Ardi goat, cow, buffalo, donkey, horse, saluki, cat, desert fox, gerbil, dhab lizard, hen, pigeon, hoopoe, egret, eagle / falcon and tilapia
are sculpted, painted and rigged by our scripts in Tools/blender/animals from general anatomy (no third-party model, scan or texture). They replace the Quaternius / CDmir
animals, which stay as a fallback when a file is missing.
## Trees, shrubs, reeds and field crops (Resources/Models/Mazraa/Trees, Crops, DatePalm): the project's own meshes
Grown and built by Tools/blender/build_trees.py, build_crops.py, build_palm.py. The leaf pictures are composed from single leaves cut out of these CC0 scans, the bark is graded from CC0 scans; the palm trunk, needles, ears, cobs, bolls and fruit are painted by the scripts.
| Asset | Source | Licence | Used as |
|---|---|---|---|
| LeafSet002, 003, 007, 010, 013, 014, 018, 022, 023, 024 | https://ambientcg.com (e.g. https://ambientcg.com/a/LeafSet024) | CC0 1.0 | leaves of trees, shrubs, cotton, tomato, berseem, maize husks, banana |
| Foliage001, 002, 005 | https://ambientcg.com (e.g. https://ambientcg.com/a/Foliage001) | CC0 1.0 | palm leaflets, reed, cattail, wheat, rice and maize blades, reed plumes |
| bark_willow_02, bark_bluegum, bark_platanus | https://polyhaven.com (e.g. https://polyhaven.com/a/bark_willow_02) | CC0 1.0 | BarkRough, BarkEuc, BarkSycamore |

## Buildings (LOOK 8)
| Asset | Source | Licence | Used as |
|---|---|---|---|
| clay_plaster | https://polyhaven.com/a/clay_plaster | CC0 1.0 | Resources/Look/Textures/buildmud_* (graded) |
| painted_plaster_wall | https://polyhaven.com/a/painted_plaster_wall | CC0 1.0 | buildplaster_* (graded) |
| brick_wall_006 | https://polyhaven.com/a/brick_wall_006 | CC0 1.0 | buildbrick_* |
| worn_planks | https://polyhaven.com/a/worn_planks | CC0 1.0 | wood of the kit atlas buildkit_* |

LOOK 8 houses (Models/Mazraa/House, baked from Poly Haven, CC0): clay_plaster, coral_mud_01, clay_block_wall, white_plaster_02, rough_plaster_broken, large_red_bricks, blue_painted_planks, weathered_planks, reed_roof_03, rough_concrete, bark_brown_02
## Look 8: hi-res ground and bark (High / Ultra on PC)
| Asset | Link | Licence | Used as |
|---|---|---|---|
| coast_sand_01 | https://polyhaven.com/a/coast_sand_01 | CC0 1.0 | Resources/Look/Textures2K/sand_* (4K, colour graded to the 1K set) |
| rocky_gravel | https://polyhaven.com/a/rocky_gravel | CC0 1.0 | Textures2K/gravel_* (4K, graded) |
| brown_mud_dry | https://polyhaven.com/a/brown_mud_dry | CC0 1.0 | Textures2K/soil_* (4K, graded) |
| Grass007 | https://ambientcg.com/a/Grass007 | CC0 1.0 | Textures2K/grass_* (4K, graded) |
| bark_brown_02 | https://polyhaven.com/a/bark_brown_02 | CC0 1.0 | Textures2K/bark_* (2K, graded) |
| Asphalt026A | https://ambientcg.com/a/Asphalt026A | CC0 1.0 | Textures2K/asphalt_* (2K) |
| cliff_side | https://polyhaven.com/a/cliff_side | CC0 1.0 | Textures2K/rock_* (4K, colour graded; replaces marble_rock_02 on PC) |
| asphalt_02 | https://polyhaven.com/a/asphalt_02 | CC0 1.0 | Textures2K/asphalt_* (2K, cracked; replaces Asphalt026A on PC) |
## Buildings (LOOK 8)
| Asset | Source | Licence | Used as |
| clay_plaster | https://polyhaven.com/a/clay_plaster | CC0 1.0 | Resources/Look/Textures/buildmud_* (graded) |
| painted_plaster_wall | https://polyhaven.com/a/painted_plaster_wall | CC0 1.0 | buildplaster_* (graded) |
| brick_wall_006 | https://polyhaven.com/a/brick_wall_006 | CC0 1.0 | buildbrick_* |
| worn_planks | https://polyhaven.com/a/worn_planks | CC0 1.0 | wood of the kit atlas buildkit_* |
LOOK 8 houses (Models/Mazraa/House, baked from Poly Haven, CC0): clay_plaster, coral_mud_01, clay_block_wall, white_plaster_02, rough_plaster_broken, large_red_bricks, blue_painted_planks, weathered_planks, reed_roof_03, rough_concrete, bark_brown_02
