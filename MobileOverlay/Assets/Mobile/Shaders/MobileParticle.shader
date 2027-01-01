// Phone version of Mazraa/Particle (Scripts/Graphics/Weather/Shaders): same properties and shapes, lit by sun and sky, URP fog.
// Left out: the soft fade at the ground (needs a depth texture) and twinkle.
Shader "Mazraa/MobileParticle"
{
    Properties
    {
        [MainColor] _BaseColor("Colour", Color) = (1, 1, 1, 1)
        [MainTexture] _BaseMap("Unused (kept for old callers)", 2D) = "white" {}
        _NoiseMap("Noise", 2D) = "gray" {}
        _Shape("Shape", Float) = 0
        _Lit("Lit by sun and sky", Range(0, 1)) = 1
        _Additive("Additive", Range(0, 1)) = 0
        _Emit("Glow strength", Float) = 1
        _Scatter("Glow towards the sun", Range(0, 4)) = 1
        _Near("Fade near the camera (m)", Float) = 0.6
        _Erode("Noise in the shape", Range(0, 1)) = 0.6
        _FogAmount("Scene fog", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_NoiseMap); SAMPLER(sampler_NoiseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor, _BaseMap_ST, _NoiseMap_ST;
                float _Shape, _Lit, _Additive, _Emit, _Scatter, _Near, _Erode, _FogAmount;
            CBUFFER_END
            float _MzInvExposure;   // MobileLook: scene value that looks like 1 on screen

            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float4 uvSeed : TEXCOORD0; half4 color : COLOR0; half fog : TEXCOORD1; };

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                float3 p = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(p);
                o.uvSeed = float4(v.uv, floor(p.xz * 0.5) * 0.137);
                o.fog = ComputeFogFactor(o.positionCS.z);
                Light sun = GetMainLight();
                half s = saturate(dot(-GetWorldSpaceNormalizeViewDir(p), sun.direction)); s = s * s * s; s *= s;
                half3 light = sun.color * (0.55 + _Scatter * s * 1.6) + SampleSH(half3(0, 1, 0));
                o.color = v.color * _BaseColor;
                o.color.rgb *= lerp((_Emit * _MzInvExposure).xxx, light, _Lit);
                o.color.a *= saturate((o.positionCS.w - 0.25) / max(_Near, 0.01));
                return o;
            }

            half Mask(float2 uv, float2 seed)
            {
                float2 d = uv * 2.0 - 1.0;
                half r = length(d);
                if (_Shape < 0.5)
                {
                    half n = SAMPLE_TEXTURE2D_LOD(_NoiseMap, sampler_NoiseMap, uv * 0.35 + seed, 0).r, body = saturate(1.0 - r);
                    return body * body * lerp(1.0, saturate(n * 2.2 - 0.35), _Erode) * saturate(body * 4.0);
                }
                if (_Shape < 1.5) { half g = saturate(1.0 - r); return g * g * g; }
                if (_Shape < 2.5) return smoothstep(0.0, 0.08, 0.42 * (1.0 - d.y * d.y) - abs(d.x));
                if (_Shape < 3.5) return step(max(abs(d.x * 1.3), abs(d.y + d.x * 0.3)), 0.75);
                if (_Shape < 4.5) return saturate(1.0 - abs(d.x)) * saturate(1.0 - abs(d.y)) * saturate((1.0 - abs(d.y)) * 3.0);
                return smoothstep(0.55, 0.75, r) * smoothstep(1.0, 0.8, r);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half a = i.color.a * Mask(i.uvSeed.xy, i.uvSeed.zw);
                half3 c = lerp(i.color.rgb, MixFog(i.color.rgb, i.fog), _FogAmount * (1.0 - _Additive));
                return half4(c * a, a * (1.0 - _Additive));
            }
            ENDHLSL
        }
    }
    Fallback Off
}
