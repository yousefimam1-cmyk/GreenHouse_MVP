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
- C1 HIGH: ShelfSlot, Spot and MirrorPlane are saved in Room.unity but share Contract.cs, which matches none of their names; they can load as missing scripts in the player, while RoomBuild's own checks still pass in memory. Split into ShelfSlot.cs, Spot.cs, MirrorPlane.cs (same code). Then ROOM should count them after re-opening the saved scene.

**MIRROR**
- M1 CHECK: SubmitRenderRequest is called inside beginCameraRendering; the manual only describes it outside the render loop. Look for "recursive" errors in the robot's Player.log and a real picture in the mirror shot.

**FRAMES**
- F1 LOW: comment "aviator" in Glasses.cs: generic shape word, no brand. No change needed.
