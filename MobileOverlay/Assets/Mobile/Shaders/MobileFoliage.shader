// Phone foliage: alpha-cut leaves, fronds and grass with wind sway, one-light diffuse, vertex ambient, light through leaves.
// Wind weights come from vertex colours (FoliageMeshes): R bend, G flutter, B phase, A ambient occlusion. Global _MazraaWind.
Shader "Mazraa/MobileFoliage"
{
    Properties
    {
        [MainTexture] _BaseMap("Albedo (RGB) Alpha (A)", 2D) = "white" {}
        [MainColor] _BaseColor("Tint", Color) = (1, 1, 1, 1)
        _Cutoff("Alpha cutoff", Range(0, 1)) = 0.4
        _Smoothness("Smoothness (unused, read by the game)", Range(0, 1)) = 0.15
        _Translucency("Translucency", Range(0, 2)) = 0.45
        _WindStrength("Wind strength", Range(0, 3)) = 0.6
        _HueVariation("Per-plant colour variation", Range(0, 1)) = 0.2
    }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _Cutoff;
            half _Smoothness;
            half _Translucency;
            half _WindStrength;
            half _HueVariation;
        CBUFFER_END
        float4 _MazraaWind;

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float2 uv : TEXCOORD0;
            half4 color : COLOR;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        float3 PivotWS() { return GetObjectToWorldMatrix()._m03_m13_m23; }

        float3 Wind(float3 p, half4 c)
        {
            float3 pivot = PivotWS();
            float s = _MazraaWind.w * _WindStrength, t = _Time.y;
            float phase = dot(pivot.xz, float2(0.071, 0.113)) + c.b * 6.2831;
            float sway = (sin(t * 1.1 + phase) * 0.6 + 0.55) * s * c.r;
            float flutter = sin(t * 6.3 + dot(p, float3(2.1, 1.7, 2.9)) + phase) * 0.03 * (0.25 + s) * c.g;
            return p + float3(_MazraaWind.x * sway + flutter, -abs(sway) * 0.2 + flutter * 0.6, _MazraaWind.z * sway - flutter);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
                half4 ambientFog : TEXCOORD3;
                half3 tint : TEXCOORD4;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionWS = Wind(TransformObjectToWorld(v.positionOS.xyz), v.color);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.ambientFog = half4(SampleSH(o.normalWS) * v.color.a, ComputeFogFactor(o.positionCS.z));
                float3 pivot = PivotWS();
                float h = frac(sin(dot(pivot.xz, float2(12.9898, 78.233))) * 43758.5453);
                half3 to = h > 0.5 ? half3(1.08, 1.0, 0.8) : half3(0.88, 1.02, 0.94);
                o.tint = _BaseColor.rgb * lerp(half3(1, 1, 1), to, abs(h - 0.5) * 2.0 * _HueVariation);
                return o;
            }

            half4 Frag(Varyings i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                clip(tex.a * _BaseColor.a - _Cutoff);
                half3 n = normalize(i.normalWS);
                n = IS_FRONT_VFACE(face, n, -n);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
                half nl = dot(n, sun.direction);
                half through = pow(saturate(dot(v, -sun.direction)), 4.0) + 0.3 * saturate(-nl);
                half3 lit = i.ambientFog.rgb + sun.color * (sun.shadowAttenuation * (saturate(nl) + through * _Translucency));
                return half4(MixFog(tex.rgb * i.tint * lit, i.ambientFog.a), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                float3 p = Wind(TransformObjectToWorld(v.positionOS.xyz), v.color);
                o.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(p, TransformObjectToWorldNormal(v.normalOS), _LightDirection)));
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a * _BaseColor.a - _Cutoff);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionCS = TransformWorldToHClip(Wind(TransformObjectToWorld(v.positionOS.xyz), v.color));
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a * _BaseColor.a - _Cutoff);
                return i.positionCS.z;
            }
            ENDHLSL
        }
    }
    Fallback Off
}
