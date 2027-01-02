# Review

## API sheet: Unity 6000.3 / URP 17.3

Checked in the 6000.3 docs, UnityCsReference 6000.3 and Graphics 6000.3/staging.

| Often written | Right |
|---|---|
| `rb.velocity`, `rb.drag`, `PhysicMaterial` | `linearVelocity`, `linearDamping`, `PhysicsMaterial` |
| `FindObjectOfType`, `FindObjectsOfType` (obsolete) | `FindFirstObjectByType<T>()`, `FindAnyObjectByType<T>()`, `FindObjectsByType<T>(FindObjectsSortMode.None)` |
| `GraphicsSettings.renderPipelineAsset` (obsolete) | `GraphicsSettings.defaultRenderPipeline`; each quality level overrides it: `QualitySettings.renderPipeline` |
| several MonoBehaviours in one file | fine for run-time AddComponent; for a component SAVED IN A SCENE Unity picks the class named like the file, so one file per class |
| `new UniversalRenderPipelineAsset()` | `UniversalRenderPipelineAsset.Create(rendererData)`, then AssetDatabase.CreateAsset for both; `ResourceReloader.ReloadAllNullIn(data, UniversalRenderPipelineAsset.packagePath)` |
| `PostProcessData.GetDefaultPostProcessData()` | internal: load `.../Runtime/Data/PostProcessData.asset` |
| setting every URP asset property | setter internal: supportsMainLightShadows, supportsAdditionalLightShadows, supportsSoftShadows, mainLight/additionalLightsRenderingMode, reflectionProbeBlending, reflectionProbeBoxProjection, lightProbeSystem. Use SerializedObject: `m_MainLightShadowsSupported`, `m_AdditionalLightShadowsSupported`, `m_SoftShadowsSupported`, `m_ReflectionProbeBlending`, `m_ReflectionProbeBoxProjection` |
| public setters that do exist | supportsHDR, msaaSampleCount, renderScale, shadowDistance, shadowCascadeCount, maxAdditionalLightsCount, main/additionalLightsShadowmapResolution, colorGradingMode, upscalingFilter, volumeProfile, gpuResidentDrawerMode |
| SSAO settings in C# | settings class internal: SerializedObject `m_Settings.Intensity/Radius/Falloff/DirectLightingStrength/Downsample/AfterOpaque/Source/Samples`. Add: AddObjectToAsset(ssao, data), `data.rendererFeatures.Add`, `m_RendererFeatureMap` = local file id |
| `_FORWARD_PLUS`, `USE_FORWARD_PLUS` (deprecated 6.1) | `#pragma multi_compile _ _CLUSTER_LIGHT_LOOP`, `USE_CLUSTER_LIGHT_LOOP`; `data.renderingMode = RenderingMode.ForwardPlus`; loop `LIGHT_LOOP_BEGIN/END` needs a local `InputData inputData` |
| Volume | `profile.Add<T>()` then AddObjectToAsset(component, profile); `x.Override(v)`, not only `.value` |
| LightmapEditorSettings, `Lightmapper.Enlighten` | `Lightmapping.lightingSettings = new LightingSettings{...}` (getter throws when null); `Lightmapping.Bake()` returns bool; ProgressiveCPU without a GPU; not with -nographics |
| `StaticEditorFlags.NavigationStatic` (obsolete) | `Unity.AI.Navigation.NavMeshSurface`: BuildNavMesh() runs in batch; save `navMeshData` as an asset before the scene |
| `LightProbeGroup.probePositions`, `Light.lightmapBakeType` | editor only |
| `Shader.Find` at run time | null unless the shader is used by a built material, in Resources or Always Included; `shader_feature` variants only exist if a built material uses them |
| `Camera.Render()`, `RenderSingleCamera` in a URP callback | `RenderPipeline.SubmitRenderRequest(cam, new UniversalRenderPipeline.SingleCameraRequest{destination=rt})` |
| `BuildPlayer` in batch | returns a BuildReport, does not fail the process: check `summary.result`, then `EditorApplication.Exit(1)` |

## Findings (open unless marked)

**CONTRACT (Contract.cs)**
- C1 FIXED in d403a2c: three scene components shared Contract.cs, so the player lost their fields and stopped with "level0 is corrupted" (run 53304953681). A check in RoomBuild on the re-opened scene would catch it next time.

**CI**
- I1 FIXED in d403a2c: the relative -logFile path was resolved from the player's own folder.

**ROOM**
- R0 MEDIUM: Expose() clamps at -2 EV, but the cloud bake measured light 6.18, which needs -3.0 EV: the room is one stop too bright. Lower the baked lamps or widen the clamp.
- R00 LOW: the player step takes 20 min, mostly shader variants.

**MIRROR**
- M1 CHECK: SubmitRenderRequest is called inside beginCameraRendering; the manual only describes it outside the render loop. Look for "recursive" errors in the robot's Player.log and a real picture in the mirror shot.

**ROBOT**
- R1 HIGH: check "slots" calls a pair bad when its box touches any solid collider, but FurnitureKit.Shelf has one BoxCollider over the whole shelf (front at d/2+.006) and its slots sit at d/2-.025, so all 140 wall-shelf slots fail and CI goes red. Skip the slot's own furniture: `hits[k].transform == s.transform.parent`.

**PLAY**
- P1 MEDIUM: Customer.Pay sets Now = Pay, then holds out the pair for .9 s, then sets `game.Served = false`: an E press in that first .9 s is lost although the hint is already shown. Clear Served before `Now = Step.Pay`.
- P2 MEDIUM: Customer.Pay has no time limit while walking to the till: a player standing on the Till spot (the hint works there, 1.5 m) keeps the customer .6 m off, so Arrived never comes and the whole line stops. Accept "close enough" (< .9 m and StuckTime > 1), or a limit.
- P3 LOW: table slots are at y .787 but Game.Handy starts at .85, so customers never browse the tables. Use > .7 like Staff and Robot.
- P4 LOW: the body is culled from the main camera, so the player casts no shadow in the own view.

**STAFF**
- T1 LOW: hand-over point is till z 5.85, staff stands at z 7.05: 1.2 m, arm is about .6 m, so the hands never meet. Use a point over the counter that both can reach, or stop the hand at the counter edge.

- T2 LOW: Staff.Create uses Body.Kind.Woman; Body has its own Body.Kind.Staff (staff clothes), which nothing uses.

**BODY**
- B1 MEDIUM until committed: only man is in Resources/People (man.bytes read and checked: all bones, face anchor and indices match Body.cs and Locomotion). woman, staff and casual fall back to the man.
- B2 MEDIUM: CREDITS.md does not name the MakeHuman CC0 base and skin picture, and its line "no photos, no downloads" is no longer true (ROOM owns the file, BODY knows the sources).
- B3 LOW: Assets/People/tools/__pycache__/*.pyc are committed; remove them and ignore `__pycache__/`.
- B4 LOW: soles reach y -.034 at rest: check that shoes do not sink into the floor.
- B5 LOW, with PLAY: the man's face anchor is at y 1.67, Player.Eye is 1.60: the view jumps 7 cm when trying on, and the arms hang from higher shoulders than the view. Take Eye from the face anchor.

**FRAMES**
- F1 LOW: comment "aviator" in Glasses.cs: generic shape word, no brand. No change needed.
