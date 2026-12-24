# Mazraa art direction

**One line:** a hand-painted toy farm under a big clear sky. Simple shapes, few colours, soft light. Never photoreal, never blocks.

## Rules
1. **Light tells the time.** One sun on a tilted arc (58 degrees at noon, so there are always shadows). Dawn is pink and cool, noon is clear blue, dusk is deep orange, night is blue and readable with warm lamps. The sun and moon share one light that is at zero when it changes sides.
2. **The sky paints the shadows.** A three-colour gradient sky (zenith, horizon, ground bounce) set by `DayNightCycle`, shown by `HdrpLook`. It is the ambient light, so shadows are blue-ish by day and never black. The haze takes the sky's colour: far ground melts into the horizon.
3. **Fixed exposure, no swings.** Exposure follows a smooth light level, not the camera. Weather light eases over seconds. Neutral tonemapping keeps hues; white things stay white, not burnt.
4. **Palette.** Warm ground (sand, red soil, mud brick), cool sky, green only where water is. Accent colours are small and saturated (awnings, tractors, signs). Nothing pure white (max albedo about 0.9), nothing pure black.
5. **Materials are matte.** Painted wood, plaster, cloth, fur: smoothness under 0.15. Shine is for metal, glass and water only. No untextured white: every model has a colour or a texture.
6. **One ground.** The farm terrain and the open world use the same sand, gravel and rock layers. Edges between soils are soft, never stepped.
7. **Quiet motion.** No flicker, shimmer, popping or pulsing. Sky and light change in steps too small to see.
8. **Postcards.** The title is always late afternoon. The first view of the farm must look good with the HUD hidden.

## Budget
60 fps on an RTX 3060 at 1080p Medium: gradient sky (cheap), no shadows on lamps, at most about 12 night lamps near the farm, volumetric fog on High and up only.

## Assets and licences
Existing, procedural or CC0 only. Poly Haven models and textures: CC0 (`Assets/ThirdParty/PolyHavenFarmProps/License.txt`); `dry_bush_d.png` was brightened (gamma 1.7) for this pass. No new third-party assets were added.

## Where it lives
`Assets/Scripts/Graphics/HdrpLook.cs` (sky, fog, exposure, tonemap), `DayNightCycle.cs` (sun arc, colours, lamps), `GraphicsEnhancer.cs` (grade), `Look/` (ground, models, vegetation).
