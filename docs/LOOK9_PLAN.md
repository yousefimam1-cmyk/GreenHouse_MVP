LOOK 9: graphics engine upgrade. Starts ONLY after look 8 wave 1 (props, houses, ground), breaking things, movement and collisions are merged and green. One agent, one switch at a time: measure (robot perf + picture), keep it only if it looks better and the RTX 3060 laptop budget holds (High above 100 FPS, Ultra above 60). Every switch tied to the quality level, never on phones unless named.
State today (HDRP 17.3, Unity 6000.3): on: SSR, SSAO, contact shadows, cascades, volumetric clouds, TAA, decals. OFF: water system, SSGI, subsurface scattering, GPU Resident Drawer. Sky = GradientSky. World is built at run time, so baked light (APV, lightmaps) does not fit.
Order (best gain first):
1. Physically Based Sky with aerial perspective, sun/moon from the game clock, Camera Space, clouds and fog matched. High+Ultra, Medium if cheap.
2. SSGI (High: half resolution, Ultra: full) or, if too noisy, better ambient: one reflection probe per area, refreshed by time of day. No APV.
3. GPU Resident Drawer + GPU occlusion culling: BatchRendererGroup Variants = Keep All, objects with MaterialPropertyBlock fall out, all own shaders must be SRP-Batcher safe (else magenta). Static batching off. Check the magenta risk in a real build on both maps. It frees CPU, costs a little GPU.
4. HDRP water for canals, Nile, lake, sea: flow, foam at the banks, caustics, reeds at the edge. Keep the present water on Low and phones. Fishing, boats, swimming and water height must match.
5. Subsurface/translucency for skin, leaves, grapes, tomatoes (diffusion profiles). Fabric shader for clothes.
6. STP or the vendor upscaler as an option in settings (fixed scale on DX11).
7. Decals: tyre tracks, mud, cracks, oil, wall stains, leaves. Pooled.
8. Distance: per-tile grass impostors, tree impostors, hills and haze on the horizon. Grass bends under feet, animals and wheels.
9. GPU particles only for sandstorm, fireflies, sparks and dust behind vehicles (VFX Graph on High/Ultra).
10. Parallax/tessellated ground near the camera on Ultra.
Skipped with reasons: virtual shadow maps (Unreal only; raise cascades/resolution instead), bindless (the resident drawer covers it), ray tracing (too heavy), control rig (authoring tool).
Final step: AUDIT. Same 12 views per map, day, sunset, night, old and new side by side; rank all changes by visible gain against cost, drop the weak ones, list the best for the owner.
