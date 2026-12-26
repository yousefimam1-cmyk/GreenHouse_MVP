# Phone render path (URP)
The repository is an HDRP project (PC). `Tools/mobile/to_urp.py` turns a throwaway checkout into a URP project before Unity starts; this folder is copied to `Assets/Mobile` there. The PC editor never sees it. Never commit a converted checkout.

- `python3 Tools/mobile/to_urp.py --check`: report only (materials, textures, unknown shaders).
- `python3 Tools/mobile/compile_check.py`: C# check with stand-ins, no Unity.
- `.github/workflows/urp-check.yml`: real Unity build plus robot pictures.

## Materials
| HDRP | Phone |
|---|---|
| HDRP/Lit opaque, cut-out, transparent | URP/Lit with the same colour, tiling, cull, cutoff and queue |
| Mask map (R metallic, G occlusion, A smoothness) | same texture as occlusion map (G). Also as metallic map (R, A) when red is not empty, else constant smoothness (saves a texture read) |
| Smoothness remap max | `_Smoothness` (a remap minimum is lost, and reported) |
| Emissive colour | `_EmissionColor` = colour x pi (`Rp.EmissiveScale`) |
| HDRP/Unlit | URP/Particles/Unlit |
| HDRP/TerrainLit | Mazraa/MobileGround: the same four layers as matt colour, normal maps on Mid and High, sky light as global numbers |
| Look foliage | Mazraa/MobileFoliage: wind, one light, light through leaves |
| Look water | Mazraa/MobileWater: three waves, sky reflection, no depth or colour copy |
| Mazraa/Particle (weather, dust, sparks) | Mazraa/MobileParticle: same shapes, no soft contact |
| Mazraa/Water, DustWall, Haze (HDRP-only) | left out: the game falls back to the Look water, no dust-wall mesh, no heat haze |
| Gradient sky, volumetric clouds | Mazraa/MobileSky: same three colours, sun disc, noise clouds (Mid, High) |
| Height, detail, subsurface, clear coat | not on phones (reported) |

## Look
HdrpLook, DayNightCycle and GraphicsEnhancer write HDRP-named volumes (`HdrpShim.cs`). `MobileLook` blends them and drives URP: exposure becomes post-exposure, the gradient lights the world (spherical harmonics and a 16 px reflection cube), mean free path becomes fog density.

Baked light and its shadow mask are removed from the scenes (they were baked for a fixed sun and blacked out the ground past the shadow distance).

## Tiers (`MobileTier.cs`; the graphics preset is the tier)
| | Low | Mid (2022 mid-range) | High (2022+ flagship) |
|---|---|---|---|
| Target | 30 fps | 30 fps | 60 fps |
| 3D lines, governor floor | 540, 400 | 720, 480 | 1000, 620 |
| MSAA | off | 2x | 4x |
| Sun shadows | off, blobs | 1 cascade 1024, 30 m | 2 cascades 2048, 70 m |
| Lamps per object | 1 | 2 | 4 |
| Far clip | 900 m | 1400 m | 2200 m |
| Draw-call budget | 250 | 450 | 800 |
| Textures | half | 1K | 1K |

These are design targets. No phone has measured them. Memory budget 1.2 GB for the whole process.

## Textures
Android override in every `.meta`: albedo ASTC 6x6 up to 1024, normals 5x5 (look 1024, others 512), masks 8x8 up to 512, UI 5x5. Ultra's 2K set, the photo sky and HDRP's settings are left out.
