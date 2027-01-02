#ifndef ROOM_LENS_INPUT
#define ROOM_LENS_INPUT
#define _SURFACE_TYPE_TRANSPARENT 1
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceInput.hlsl"

// Same layout in every pass: needed by the SRP Batcher.
CBUFFER_START(UnityPerMaterial)
float4 _BaseMap_ST;
float4 _BaseMap_TexelSize;
half4 _TintColor;
half4 _CoatColorA;
half4 _CoatColorB;
half _Smoothness;
half _Reflectance;
half _CoatStrength;
half _Gradient;
half _GradientStart;
half _GradientEnd;
half _Surface;
UNITY_TEXTURE_STREAMING_DEBUG_VARS;
CBUFFER_END

// Name fixed by URP: LitForwardPass.hlsl and LitMetaPass.hlsl call it.
void InitializeStandardLitSurfaceData(float2 uv, out SurfaceData s)
{
    s = (SurfaceData)0;
    s.normalTS = half3(0, 0, 1);
    s.occlusion = 1;
    s.alpha = 1;
    // Gradient: full tint at the top of the lens (uv.y = 1), clear at the bottom.
    half g = smoothstep(_GradientStart, max(_GradientEnd, _GradientStart + 0.001), uv.y);
    s.albedo = _TintColor.rgb;
    s.alpha = _TintColor.a * lerp(half(1.0), g, _Gradient);
    s.smoothness = _Smoothness;
}
#endif
