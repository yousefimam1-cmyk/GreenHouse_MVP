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
- C1 FIXED in d403a2c: three scene components shared Contract.cs, so the player lost their fields and stopped with "level0 is corrupted" (run 533_04953681). A check in RoomBuild on the re-opened scene would catch it next time.

**CI**
- I1 FIXED in d403a2c: the relative -logFile path was resolved from the player's own folder.

**ROOM**
- R0: range widened in ba68cfa; check in the next pictures that white walls and white cloth keep detail (burnt in run 533_08646597).
- R01 LOW: SSAO shows as dark grain on wood and cloth seen from near (pictures 04, 05, 06): less intensity or more samples.
- R02 LOW: 1967 draw calls on average; 100 fps on the target PC is not measured anywhere.
- R00 LOW: the player step takes 20 min, mostly shader variants.

**MIRROR**
- M1: no error in the robot's Player.log, and the mirror shows a picture in 03_inside_b; the near view (09_mirror) is not proven yet. Was: SubmitRenderRequest is called inside beginCameraRendering; the manual only describes it outside the render loop. Look for "recursive" errors in the robot's Player.log and a real picture in the mirror shot.

**ROBOT**
- R1 FIXED in 3c9fbf1.
- R2 HIGH, false alarm that keeps CI red: "feet" and "heads" fail only because a customer leaves at (-3.9, -3.1) and comes back at (-4, -3). That is under the .5 m that counts as a jump, so the robot compares the old visit with the new one. Forget `seen[l]` when l is not in Locomotion.All.
- R3 HIGH: "pictures" was cut off at 9 of 15 (part limit 330 s on software Vulkan): no put-on and no mirror picture exists yet. The whole run took 7 of its 20 minutes, so give this part about 700 s.

**PLAY**
- P1, P2, P3, P5/B5 FIXED in 7a793c2. P4 LOW stays: no player shadow in the own view.
- P6 LOW: Player.Dress takes Eye and ahead from InverseTransformPoint, which divides by the body's scale (.965-1.045), but uses them as metres: up to 7 cm wrong. Use `Face.position - transform.position`, turned by the inverse rotation.

**STAFF**
- T1 FIXED in 7a793c2. T2 LOW: Body.Kind.Staff (staff clothes) is still not used by Staff.Create.

**BODY**
- B6 MEDIUM: the beard looks like loose dark flakes on the cheek (06_hud, run 533_08646597, older person files): check it in the next pictures.
- B1 FIXED in 37f49d4: all four person files read and checked (bones, anchors, indices, textures).
- B2 MEDIUM: CREDITS.md does not name the MakeHuman CC0 base and skin picture, and its line "no photos, no downloads" is no longer true (ROOM owns the file, BODY knows the sources).
- B3 LOW: 4 .pyc files are still tracked: `git rm --cached` them (the ignore file is there).
- B4 LOW: at rest the man's soles are at y 0 but woman +1.9 cm, staff and casual +1.5 cm: check that they do not float.

**FRAMES**
- F1 LOW: comment "aviator" in Glasses.cs: generic shape word, no brand. No change needed.
