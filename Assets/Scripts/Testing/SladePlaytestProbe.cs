#if UNITY_5_3_OR_NEWER
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

/// <summary>Scenario "probe": switches HDRP features off one group at a time and measures the picture, to find what a (software) driver cannot draw.</summary>
public partial class SladePlaytest
{
    private static readonly string[] HeavyFields = { "Volumetrics", "VolumetricClouds", "ReprojectionForVolumetrics", "AtmosphericScattering", "SSR", "TransparentSSR", "SSAO", "SSGI", "ContactShadows", "ScreenSpaceShadows", "Decals", "Refraction",
        "Distortion", "RoughDistortion", "MotionVectors", "ObjectMotionVectors", "TransparentsWriteMotionVector", "SubsurfaceScattering", "Transmission", "Water", "ReflectionProbe", "PlanarProbe", "ProbeVolume", "AdaptiveProbeVolume", "LowResTransparent", "AsyncCompute", "LensFlareScreenSpace", "HighQualityLineRendering" };

    private static void Override(HDAdditionalCameraData d, string field, bool on)
    {
        FrameSettingsField f;
        try { f = (FrameSettingsField)Enum.Parse(typeof(FrameSettingsField), field); } catch (Exception) { return; }
        d.customRenderingSettings = true;
        var mask = d.renderingPathCustomFrameSettingsOverrideMask; mask.mask[(uint)f] = true; d.renderingPathCustomFrameSettingsOverrideMask = mask;
        d.renderingPathCustomFrameSettings.SetEnabled(f, on);
    }
    private static void Clear(HDAdditionalCameraData d)
    {
        d.customRenderingSettings = false; d.renderingPathCustomFrameSettingsOverrideMask = new FrameSettingsOverrideMask();
        d.clearColorMode = HDAdditionalCameraData.ClearColorMode.Sky; d.allowDynamicResolution = true;
    }

    private IEnumerator ProbeBody()
    {
        RealTime(); yield return Until(() => !LoadingScreen.Visible && GameMenu.IsOpen, 240f, "the title screen"); yield return Real(1f);
        Note("pipeline " + (RenderPipelineManager.currentPipeline != null ? RenderPipelineManager.currentPipeline.GetType().Name : "NONE") + ", asset " + (GraphicsSettings.currentRenderPipeline != null ? GraphicsSettings.currentRenderPipeline.name : "NONE")
            + ", quality " + QualitySettings.names[QualitySettings.GetQualityLevel()] + ", sun " + (RenderSettings.sun != null ? RenderSettings.sun.intensity.ToString("F2") : "none") + ", exposure " + (HdrpLook.Instance != null ? HdrpLook.Instance.AppliedExposureEV.ToString("F2") : "?")
            + ", formats R11G11B10 rw " + SystemInfo.SupportsRandomWriteOnRenderTextureFormat(RenderTextureFormat.RGB111110Float) + ", async compute " + SystemInfo.supportsAsyncCompute + ", hdr out " + SystemInfo.hdrDisplaySupportFlags);
        foreach (var c in Camera.allCameras) Note("camera " + c.name + " depth " + c.depth + " mask " + c.cullingMask + " target " + (c.targetTexture != null) + " far " + c.farClipPlane + " at " + V(c.transform.position));
        Camera cam = null; foreach (var c in Camera.allCameras) if (c.targetTexture == null && (cam == null || c.depth > cam.depth)) cam = c;
        Need(cam != null, "no camera");
        foreach (var cv in FindObjectsByType<Canvas>(FindObjectsSortMode.None)) if (cv.isRootCanvas) cv.enabled = false;
        var d = cam.GetComponent<HDAdditionalCameraData>() ?? cam.gameObject.AddComponent<HDAdditionalCameraData>();
        var vol = new GameObject("Probe Volume").AddComponent<Volume>(); vol.isGlobal = true; vol.priority = 1000f; vol.weight = 0f;
        var prof = ScriptableObject.CreateInstance<VolumeProfile>(); vol.sharedProfile = prof;
        var ve = prof.Add<VisualEnvironment>(true); ve.skyType.Override((int)SkyType.Gradient);
        var gs = prof.Add<GradientSky>(true); gs.top.Override(Color.blue); gs.middle.Override(Color.cyan); gs.bottom.Override(Color.green);
        var modes = new List<KeyValuePair<string, Action>>
        {
            new KeyValuePair<string, Action>("base", () => { }),
            new KeyValuePair<string, Action>("red_background", () => { d.clearColorMode = HDAdditionalCameraData.ClearColorMode.Color; d.backgroundColorHDR = Color.red; }),
            new KeyValuePair<string, Action>("gradient_sky", () => vol.weight = 1f),
            new KeyValuePair<string, Action>("no_postprocess", () => Override(d, "Postprocess", false)),
            new KeyValuePair<string, Action>("no_exposure", () => Override(d, "ExposureControl", false)),
            new KeyValuePair<string, Action>("no_dynamic_resolution", () => d.allowDynamicResolution = false),
            new KeyValuePair<string, Action>("no_clouds_volumetrics", () => { Override(d, "VolumetricClouds", false); Override(d, "Volumetrics", false); }),
            new KeyValuePair<string, Action>("no_fog", () => Override(d, "AtmosphericScattering", false)),
            new KeyValuePair<string, Action>("no_heavy", () => { foreach (var f in HeavyFields) Override(d, f, false); }),
            new KeyValuePair<string, Action>("forward", () => { Override(d, "LitShaderMode", true); d.renderingPathCustomFrameSettings.litShaderMode = LitShaderMode.Forward; }),
            new KeyValuePair<string, Action>("no_tile_compute", () => { foreach (var f in new[] { "DeferredTile", "ComputeLightEvaluation", "ComputeLightVariants", "ComputeMaterialVariants", "FPTLForForwardOpaque", "BigTilePrepass" }) Override(d, f, false); }),
            new KeyValuePair<string, Action>("minimal", () => { foreach (var f in HeavyFields) Override(d, f, false); Override(d, "Postprocess", false); Override(d, "ShadowMaps", false); d.allowDynamicResolution = false; d.clearColorMode = HDAdditionalCameraData.ClearColorMode.Color; d.backgroundColorHDR = Color.red; }),
            new KeyValuePair<string, Action>("minimal_gradient", () => { foreach (var f in HeavyFields) Override(d, f, false); Override(d, "Postprocess", false); d.allowDynamicResolution = false; vol.weight = 1f; }),
            new KeyValuePair<string, Action>("preset_low", () => GraphicsEnhancer.SetPreset(0)),
            new KeyValuePair<string, Action>("preset_low_minimal", () => { foreach (var f in HeavyFields) Override(d, f, false); d.allowDynamicResolution = false; vol.weight = 1f; }),
        };
        if (scenario.Contains("fields"))
        {
            modes.Clear();
            foreach (var f0 in HeavyFields) { string f = f0; modes.Add(new KeyValuePair<string, Action>("without_" + f, () => Override(d, f, false))); }
        }
        foreach (var m in modes)
        {
            Clear(d); vol.weight = 0f; m.Value(); float t0 = Time.realtimeSinceStartup;
            yield return Frames(6); float ms = (Time.realtimeSinceStartup - t0) / 6f * 1000f;
            yield return RawShot("probe_" + m.Key); Note(m.Key + ": brightness " + lastBrightness.ToString("F1") + " of 255, " + ms.ToString("F0") + " ms per frame");
        }
        // the camera into a texture, read back: is only the way to the screen broken?
        Clear(d); var rt = new RenderTexture(640, 360, 24); cam.targetTexture = rt; yield return Frames(4);
        var t = new Texture2D(640, 360, TextureFormat.RGB24, false); RenderTexture.active = rt; t.ReadPixels(new Rect(0, 0, 640, 360), 0, 0); RenderTexture.active = null; cam.targetTexture = null;
        System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, "99_probe_rendertexture.jpg"), t.EncodeToJPG(85)); CheckPicture(t); Note("render texture: brightness " + lastBrightness.ToString("F1"));
    }
}
#endif
