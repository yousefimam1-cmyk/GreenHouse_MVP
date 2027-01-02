# LOOK 8: every building on both maps

| Kind | Code | Count | Player gets | Wave |
|---|---|---|---|---|
| Farm house + stages | FarmYard, NajdHouse/Delta models | 1 per map | inside yard | 1 |
| Farm gate, yard walls, machine sheds | FarmSite | 1 set per map | touching | 1 |
| Village houses (mud / brick / painted) | WorldPlaces NajdHouse, DeltaHouse, MudHouse | ~40 per map | touching, doors | 1 |
| Town houses and shops, bank | WorldTown.Building | ~30 per map | touching | 1 |
| Mosques, minarets | WorldTown.Mosque, MosqueSmall, Minaret | 3-4 per map | close | 2 |
| Factory sheds (silo, dairy, gin, port, dates, sugar) | WorldPlaces.Shed | ~15 | close, interiors | 2 |
| Silos, dairy, mill, kiln, station | WorldPlaces | 8 | close | 2 |
| Fuel station, dealer, showroom | FuelStations, Dealer | 2-4 | touching | 2 |
| Market stalls, cafe, tents | Stall, Cafe, Tent | ~30 | touching | 2 |
| Pigeon towers, watch tower, ruins | PigeonTower, Marqab, Ruin | ~12 | near | 2 |
| Barrage, bridges, arches | Barrage, Arches | 3 | near | 3 |
| Greenhouse shell | GreenhouseHouse | 1-4 | inside | 3 |

Shared: wall sets BuildMud / BuildPlaster / BuildBrick (2K, Poly Haven), kit atlas BuildKit (2K) with 13 pieces
(Tools/blender/build_buildtex.py, build_buildkit.py; merged by BuildingKit.cs into each place's mesh).

Wave 1 left out: the NajdHouse / DeltaHouse prefab models (farm house and most village houses) keep their own textures;
shop fronts, stairs and cables are not in the kit yet; no interiors changed. Pictures: scenarios houses, houses_delta.
