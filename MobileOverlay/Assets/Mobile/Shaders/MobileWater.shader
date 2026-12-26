// Phone water: three analytic waves, Fresnel, reflection of the small gradient sky cube, sun glint, main-light shadow, fog.
// No depth or opaque texture is read (both cost a full-screen copy on a tile-based GPU).
Shader "Mazraa/MobileWater"
{
    Properties
    {
        [MainColor] _BaseColor("Water colour, alpha = opacity from above", Color) = (0.14, 0.42, 0.44, 0.8)
        _Smoothness("Smoothness", Range(0, 1)) = 0.86
        _WaveScale("Wave length (m)", Float) = 1.8
        _WaveStrength("Wave strength", Range(0, 2)) = 0.5
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Smoothness;
                float _WaveScale;
                half _WaveStrength;
            CBUFFER_END
            float4 _MazraaWind;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half4 normalFog : TEXCOORD1; };

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalFog = half4(TransformObjectToWorldNormal(v.normalOS), ComputeFogFactor(o.positionCS.z));
                return o;
            }

            float2 Slope(float2 p, float2 d, float len, float k)
            {
                float w = 6.2831853 / len;
                return d * (k * cos(dot(d, p) * w + _Time.y * 0.6 * sqrt(9.81 * w)));
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.positionWS.xz;
                float L = max(0.05, _WaveScale);
                float2 s = Slope(p, float2(-0.6, -0.8), L, 0.10) + Slope(p, float2(-0.98, -0.2), L * 0.57, 0.08) + Slope(p, float2(0.1, -0.995), L * 0.31, 0.06);
                half3 toCam = GetWorldSpaceViewDir(i.positionWS);
                half dist = length(toCam);
                half3 v = toCam / max(0.001, dist);
                s *= _WaveStrength * (0.35 + 0.5 * _MazraaWind.w) * saturate(1.2 - dist / 90.0);   // waves smaller than a pixel only shimmer
                half3 n0 = normalize(i.normalFog.xyz);
                half3 n = normalize(lerp(n0, normalize(half3(-s.x, 1, -s.y)), saturate(n0.y)));
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half fres = 0.03 + 0.97 * pow(1.0 - saturate(dot(n, v)), 5.0);
                half3 body = _BaseColor.rgb * (SampleSH(n) + sun.color * (saturate(dot(n, sun.direction)) * sun.shadowAttenuation));
                half3 sky = GlossyEnvironmentReflection(reflect(-v, n), 0.15, 1.0);
                half spec = pow(saturate(dot(n, normalize(v + sun.direction))), 40.0 + 260.0 * _Smoothness) * 1.6;
                half3 c = lerp(body, sky, fres * _Smoothness) + sun.color * (spec * sun.shadowAttenuation);
                return half4(MixFog(c, i.normalFog.w), saturate(_BaseColor.a + fres * 0.6));
            }
            ENDHLSL
        }
    }
    Fallback Off
}
