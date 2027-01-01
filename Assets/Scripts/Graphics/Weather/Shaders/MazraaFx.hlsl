// Shared by the Mazraa effect shaders (particles, dust wall, heat haze, water). HDRP 17, one ForwardOnly pass, no keywords:
// a material can never miss a stripped variant. Light comes from three globals written by WeatherFX (never the exposure or sky):
//   _MazraaSun      rgb = sun / moon colour x intensity (scene light units), a = 1 when written
//   _MazraaSunDir   xyz = direction TO the sun, w = game seconds (stops with the pause menu)
//   _MazraaAmbient  rgb = sky light as it looks on screen, a = calm effects (1 = no fast movement)
#ifndef MAZRAA_FX_INCLUDED
#define MAZRAA_FX_INCLUDED

#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
#include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"
#include "Packages/com.unity.render-pipelines.high-definition/Runtime/Lighting/AtmosphericScattering/AtmosphericScattering.hlsl"

float4 _MazraaSun, _MazraaSunDir, _MazraaAmbient;
float4 _MazraaWet;      // x = rain falling now, y = puddles 0..1, z = water quality 0..3, w = storm dust in the air
float4 _MazraaWind;     // xyz = direction, w = strength (AtmosphereLook)

#define MZ_TIME _MazraaSunDir.w

float MzEyeDepth(float2 pixel) { return LinearEyeDepth(LoadCameraDepth(uint2(clamp(pixel, 0.0, _ScreenSize.xy - 1.0))), _ZBufferParams); }

// Sun light on a matte surface, as it looks on screen (scene light x exposure / pi).
float3 MzSun() { return _MazraaSun.rgb * GetCurrentExposureMultiplier() * INV_PI; }

// Fog and haze of the scene over a premultiplied colour.
float4 MzFog(float4 c, float2 pixel, float deviceDepth, float eyeDepth, float3 posRWS, float3 V, float amount)
{
    if (amount <= 0.0) return c;
    PositionInputs p = GetPositionInput(pixel, _ScreenSize.zw, deviceDepth, eyeDepth, posRWS);
    float3 col, op;
    EvaluateAtmosphericScattering(p, V, col, op);
    c.rgb = lerp(c.rgb, c.rgb * (1.0 - op) + col * c.a, amount);
    return c;
}

float MzHash(float2 p) { p = frac(p * float2(0.1031, 0.1030)); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.x); }

// Last step of every effect: a broken value (NaN, infinite) would spread through bloom and blacken the whole picture for a frame.
float4 MzOut(float4 c)
{
    if (AnyIsNaN(c) || AnyIsInf(c)) return 0.0;
    return float4(clamp(c.rgb, 0.0, 64.0), saturate(c.a));
}
#endif
