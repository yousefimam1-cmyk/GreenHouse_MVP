# Shaders (URP 17.3, Forward+)

Use one material per look; a MaterialPropertyBlock turns off SRP batching for that object.

- **UnityRoom/Lens** (transparent, double sided, no shadow or depth): `_TintColor` (A = density, 0 clear, about 0.8 sun), `_Gradient`, `_GradientStart`, `_GradientEnd` (uv.y, top dark), `_CoatColorA`, `_CoatColorB`, `_CoatStrength`, `_Reflectance`, `_Smoothness`
- **UnityRoom/Cloth**: `_BaseColor`, `_BaseMap`, `_BumpMap`, `_BumpScale`, `_MaskMap` (G AO, A smoothness), `_OcclusionStrength`, `_Smoothness`, `_SheenColor`, `_SheenRoughness`, `_Wrap`
- **UnityRoom/Skin**: the same maps and `_BaseColor`, `_Smoothness`, `_Smoothness2`, `_LobeMix`, `_ScatterColor`, `_Scatter`
- **UnityRoom/Mirror**: `_MirrorTex`, `_MirrorBlend` (0 = reflection probe, for far mirrors), `_Tint`, `_EdgeColor`, `_EdgeWidth`, `_Smoothness`

Mirror: quad with uv 0..1. `_MirrorTex` is sampled by screen position, so render it with the player camera's projection and its view matrix times the plane reflection (`GL.invertCulling`), same aspect, linear HDR, no post effects. Do not flip it.
Normal maps need tangents on the mesh and the Normal Map import type; mask maps import without sRGB.
Keep these materials in the scene or in Resources, or `Shader.Find` fails in a build.
