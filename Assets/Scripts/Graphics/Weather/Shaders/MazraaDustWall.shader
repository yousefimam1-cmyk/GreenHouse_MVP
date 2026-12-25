// The front of a haboob: a tall curved sheet of boiling dust. Noise rolls up and over, the top edge is torn, the foot is
// dense and hides the ground line. uv.x = metres along the front / 100, uv.y = 0 foot .. 1 top, vertex colour r = layer.
Shader "Mazraa/DustWall"
{
    Properties
    {
        [MainColor] _BaseColor("Colour", Color) = (0.72,0.58,0.43,1)
        _NoiseMap("Noise", 2D) = "gray" {}
        _Density("Density", Range(0,1)) = 1
        _FogAmount("Scene fog", Range(0,1)) = 0.45
        _Veil("1 = dust in the air around the camera", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "HDRenderPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-10" }
        Pass
        {
            Name "ForwardOnly"
            Tags { "LightMode" = "ForwardOnly" }
            Blend One OneMinusSrcAlpha
            ColorMask RGB
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma only_renderers d3d11 playstation xboxone xboxseries vulkan metal switch
            #pragma vertex Vert
            #pragma fragment Frag
            #include "MazraaFx.hlsl"

            CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor, _NoiseMap_ST;
            float _Density, _FogAmount, _Veil;
            CBUFFER_END
            TEXTURE2D(_NoiseMap);

            struct A { float3 pos : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct V2F { float4 cs : SV_POSITION; float3 rws : TEXCOORD0; float2 uv : TEXCOORD1; float layer : TEXCOORD2; };

            V2F Vert(A v)
            {
                V2F o;
                o.rws = TransformObjectToWorld(v.pos);
                o.cs = TransformWorldToHClip(o.rws);
                o.uv = v.uv; o.layer = v.color.r;
                return o;
            }

            float N(float2 uv) { return SAMPLE_TEXTURE2D_LOD(_NoiseMap, s_linear_repeat_sampler, uv, 0).r; }

            float4 Frag(V2F i) : SV_Target0
            {
                float eye = i.cs.w;
                if (_Veil > 0.5)
                {   // inside the storm: brown air that swallows things with distance, sky included; slow gusts
                    float3 dir = normalize(i.rws);
                    float gust = N(float2(dir.x + dir.z, dir.y * 1.5) * 0.35 + MZ_TIME * float2(0.012, 0.004));
                    float far01 = 1.0 - exp(-min(MzEyeDepth(i.cs.xy), 2000.0) / lerp(260.0, 48.0, _Density) * (0.75 + 0.5 * gust));
                    float va = saturate(far01 * _Density * 0.96);
                    return MzOut(float4(_BaseColor.rgb * (MzSun() * 0.42 + _MazraaAmbient.rgb * 0.8) * (0.85 + 0.3 * gust) * va, va));
                }
                float t = MZ_TIME * (1.0 - 0.6 * _MazraaAmbient.a);
                float2 uv = float2(i.uv.x + i.layer * 0.37, i.uv.y * 1.9);   // billows as wide as they are tall
                // big rolls climb the face, small ones ride on them
                float big = N(uv * float2(0.55, 0.45) + float2(t * 0.004, -t * 0.012));
                float2 roll = (big - 0.5) * 0.25;
                float mid = N(uv * float2(1.7, 1.3) + roll + float2(-t * 0.006, -t * 0.022));
                float fine = N(uv * float2(5.3, 4.1) + roll * 2.0 + float2(t * 0.01, -t * 0.04));
                float cloud = big * 0.5 + mid * 0.33 + fine * 0.17;
                float top = 0.72 + 0.30 * (big - 0.5) * 2.0 + 0.12 * (mid - 0.5);
                float a = saturate((top + 0.10 - i.uv.y) / 0.2); a = a * a * (3.0 - 2.0 * a);
                a *= lerp(1.0, saturate(cloud * 2.4 - 0.2), saturate(i.uv.y));
                a *= smoothstep(0.0, 0.06, i.uv.y + 0.03);
                a *= saturate((11.0 - abs(i.uv.x)) / 4.5);   // the wings thin out instead of ending in a torn edge
                a *= saturate((MzEyeDepth(i.cs.xy) - eye) / 12.0) * saturate((eye - 4.0) / 25.0) * _Density * _BaseColor.a;
                if (a < 0.003) discard;
                float3 V = GetWorldSpaceNormalizeViewDir(i.rws);
                float shade = lerp(0.45, 1.15, saturate((cloud - 0.3) * 2.0)) * lerp(0.6, 1.0, saturate(i.uv.y * 1.8));   // dark, heavy foot
                float3 c = _BaseColor.rgb * (MzSun() * 0.75 + _MazraaAmbient.rgb) * shade;
                return MzOut(MzFog(float4(c * a, a), i.cs.xy, i.cs.z, eye, i.rws, V, _FogAmount));
            }
            ENDHLSL
        }
    }
    Fallback Off
}
