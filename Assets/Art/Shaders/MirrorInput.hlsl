#ifndef ROOM_MIRROR_INPUT
#define ROOM_MIRROR_INPUT
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceInput.hlsl"
TEXTURE2D(_MirrorTex); SAMPLER(sampler_MirrorTex);

// Same layout in every pass: needed by the SRP Batcher.
CBUFFER_START(UnityPerMaterial)
float4 _BaseMap_ST;
float4 _BaseMap_TexelSize;
half4 _Tint;
half4 _EdgeColor;
half _EdgeWidth;
half _Smoothness;
half _MirrorBlend;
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
    s.smoothness = _Smoothness;
    s.occlusion = 0; // the picture already holds all indirect light
}
#endif
