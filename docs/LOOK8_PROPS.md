# LOOK 8: props (everything but buildings, vehicles, trees, crops, animals, people)
Count = places in the code that put it down (each shows on whichever map has that place; yards and villages are on both). Near = how close the player gets.
| Kind | Count | Near | Old look | New source | State |
|---|---|---|---|---|---|
| Zir (water jar) | 20+ | 1 m | cone pot | own (2K) | done |
| Lamp lantern | 38 | 2 m | two slabs | PH wooden_lantern_01 | done (redone) |
| Bench | 19 | 1 m | planks | own (2K) | done |
| Sacks on pallet | 18 | 1 m | faceted blobs | own mesh: tied standing and stitched lying sacks, PH hessian | done (redone) |
| Steel drums (blue, green, red) | 16 | 1 m | cylinders | PH barrel_03, Barrel_01 | done |
| Tea table + chairs | 12 | 1 m | discs, sticks | own (2K) | done |
| Tyre stack | 12 | 2 m | cones | PH old_tyre | done |
| Water trough | 8 | 1 m | boxes | own (2K) | done |
| Camp fire / tea fire | 4 | 1 m | balls | PH stone_fire_pit | done |
| Yard tool rack, bucket | 1 | 1 m | sticks | PH spade, axe, broom, sledge, bucket | done |
| Flower pot (decor) | shop | 1 m | cylinder | PH planter_pot_clay | done |
| Boulders, loose stones (gathering) | many | 1 m | own low rocks | PH namaqualand, now wired into gathering spots (wave 1 models were not shown) | done |
| Crates | 15 | 1 m | faceted balls | own slatted crates; smooth tomatoes, oranges, cucumbers, pomegranates, aubergines with calyx and stem | done |
| Market stall, baskets, produce | 12 | 1 m | own 2K atlas | own stall: sagging striped awning, crates, sacks, jars | done |
| Hay bales | 14 | 1 m | boxes | own straw bale with twine, PH thatch; sheaves at the farm wall | done |
| Carts | 12 | 2 m | boxes | own spoked cart, PH planks | done |
| Rail fences, pens, gates | many | 1 m | boxes | round poles; breakable fences now show plank wood texture | done |
| Tents, rugs, cushions | 8+ | 1 m | own / flat slabs | own goat-hair tent and cushions; rugs woven with thickness and fringe | done |
| Bread oven | 2 | 1 m | domes | unchanged | not |
| Washing line, chicken coop | 1-2 | 1 m | boxes | own models | done |
| Pallets | 1-2 | 1 m | boxes | own models | done |
| Roadside bell, radio, mat, fence, village well | roadside | 1 m | boxes | own bell, radio, tea set, rug mat; fence and well unchanged | partly |
| Fuel pumps, price pole | stations | 1 m | boxes | own pump; pole on plinth with framed board | done |
| Signs, posts | many | 2 m | boxes | wooden post and frame | done |
| Irrigation parts (pump, valve, sprinkler, filter, intake, tank, pivot wheel, couplings) | farm | 1 m | primitives | own models; greenhouse unchanged | done |
| House furniture, shop shelves | homes, shops | 1 m | boxes | furniture already bevelled (kept); own shelf with goods in fuel shop; shaped goods in lit stores; decor tent/lantern models | done |
| Pen gates, mangers | yards | 1 m | none / boxes | braced wooden gate, own hay rack | done |
| Beehives, poultry feeder, hen coop | farm | 1 m | boxes | own models | done |
| Pigeon cots | farm | 2 m | plain cylinders | textured mud, perches (code) | done |
| Deadwood, twigs, clay, salt, gypsum | gathering | 1 m | | own smooth models (salt and gypsum: salt new, gypsum unchanged) | done except gypsum |
| Street lamps, power poles | many | 2 m | square sticks | round tapered posts, braced crossarms (code) | done |
| Courtyard pots baked into buildings (Najd, Delta) | 5 | 1 m | baked pots | the zir model | done |

All remaining plain boxes (world mesh and Build.Part) now have 2 cm chamfered edges on PC (SoftBox.cs); phones keep flat boxes.
