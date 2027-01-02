# LOOK 8: every building on both maps

Houses are modelled in Blender (`Tools/blender/build_houses8.py` + `house8.py`) as real architecture, baked to one 4K sheet each
(albedo, normal, mask) plus one shared close-up grain (HDRP detail map). `Assets/Scripts/World/Houses.cs` picks one per plot, puts the door,
the solid boxes and the detail levels. Nothing in the build = the old box shapes (headless tests).

| Models | What | Used by |
|---|---|---|
| NS1, NM1, NM2, NL1, NL2 | Najdi mud houses, one and two floors | Old village, oasis, neighbours, town houses, farm house stages |
| DS1, DS2, DT1, DT2, DT3, DM1 | Delta houses: painted, bare brick, mud | Village, ezba, hamlets, neighbours, town houses, farm house |
| FNS, FNU / FDS, FDG, FDU, FDV | street front of one storey, 9 m: shop, door, upper floors | town shops, Delta town houses of 3 floors and more |
| WN1, WD1 | 4 m of yard wall, two different faces | farm yard, farm site, village yards |
| NR1 | ruin | old village |

Build one: `H8SRC=<Poly Haven 2K files> python3 Tools/blender/build_houses8.py NM1 draft` (pictures) or `final` (bake + Unity files, 6 min).
Source photos: see CREDITS.md. Still old: mosques, sheds, silos, bank front, side and back walls of town shops, Najd farm tower and room.
