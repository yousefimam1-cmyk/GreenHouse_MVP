#ifndef ROOM_SKIN_INPUT
#define ROOM_SKIN_INPUT
#define _NORMALMAP 1
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceInput.hlsl"
TEXTURE2D(_MaskMap); SAMPLER(sampler_MaskMap);

// Same layout in every pass: needed by the SRP Batcher.
CBUFFER_START(UnityPerMaterial)
float4 _BaseMap_ST;
float4 _BaseMap_TexelSize;
half4 _BaseColor;
half4 _ScatterColor;
half _BumpScale;
half _OcclusionStrength;
half _Smoothness;
half _Smoothness2;
half _LobeMix;
half _Scatter;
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
    half4 mask = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, uv);
    s.albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb * _BaseColor.rgb;
    s.normalTS = SampleNormal(uv, TEXTURE2D_ARGS(_BumpMap, sampler_BumpMap), _BumpScale);
    s.occlusion = lerp(half(1.0), mask.g, _OcclusionStrength);
    s.smoothness = mask.a * _Smoothness;
}
#endif
