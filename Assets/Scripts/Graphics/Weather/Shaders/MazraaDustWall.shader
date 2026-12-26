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
            // height and slope of the noise
            float3 N3(float2 uv) { float3 v = SAMPLE_TEXTURE2D_LOD(_NoiseMap, s_linear_repeat_sampler, uv, 0).rgb; return float3(v.r, v.gb * 2.0 - 1.0); }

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
                // three sheets: 0 low dust rolling ahead, 1 the front itself, 2 the taller, paler dust behind it
                float3 k = i.layer < 0.2 ? float3(1, 0, 0) : i.layer < 0.5 ? float3(0, 1, 0) : float3(0, 0, 1);
                float sx = i.uv.x + i.layer * 5.3, uy = i.uv.y;
                // the height of the front changes in long, uneven waves
                float swell = N(float2(sx * 0.071 + t * 0.0006, 0.31 + i.layer * 0.7)) * 0.62 + N(float2(sx * 0.23 - t * 0.001, 0.77 + i.layer * 0.4)) * 0.38;
                // billows: turned against the ground and in sizes that do not divide each other, so nothing is seen to repeat; small ones ride on the big rolls
                float2 p = float2(sx * 0.93 + uy * 0.31, uy * 1.75 - sx * 0.12);
                float3 big = N3(p * float2(0.27, 0.24) + float2(t * 0.002, -t * 0.007));
                float2 roll = big.yz * 0.09 + (big.x - 0.5) * 0.22;
                float3 mid = N3(p * float2(0.83, 0.71) + roll + float2(-t * 0.004, -t * 0.017));
                float3 fine = N3(p * float2(2.9, 2.5) + roll * 2.0 + float2(t * 0.008, -t * 0.035));
                float cloud = big.x * 0.5 + mid.x * 0.34 + fine.x * 0.16;
                float top = dot(k, float3(0.24, 0.62, 0.80)) + dot(k, float3(0.54, 0.74, 0.67)) * (swell - 0.5) + 0.16 * (mid.x - 0.5) + 0.09 * (fine.x - 0.5) + 0.10 * (big.x - 0.5);
                float a = smoothstep(0.0, 1.0, (top - uy) / dot(k, float3(0.34, 0.11, 0.16)) + 0.35);
                a *= k.x > 0.5 ? lerp(1.0, saturate(cloud * 2.2 - 0.25), 0.75) : lerp(1.0, saturate(cloud * 2.6 - 0.1), saturate(uy * 0.8));
                a *= dot(k, float3(0.72, 1.0, 0.96)) * saturate((1.0 - uy) * 12.0) * smoothstep(0.0, 0.06, uy + 0.03);
                a *= saturate((11.0 - abs(i.uv.x)) / 4.5);   // the wings thin out instead of ending in a torn edge
                a *= saturate((MzEyeDepth(i.cs.xy) - eye) / 12.0) * saturate((eye - 4.0) / 25.0) * _Density * _BaseColor.a;
                if (a < 0.003) discard;
                float3 V = GetWorldSpaceNormalizeViewDir(i.rws);
                // every billow is round: the slope of the noise turns it to the sun or away from it
                float2 g = big.yz * 1.1 + mid.yz + fine.yz * 0.22;
                float3 n = normalize(float3(-g.x, 0.25 - g.y, 1.0));
                float lit = saturate(dot(TransformObjectToWorldDir(n), _MazraaSunDir.xyz) * 0.7 + 0.35);   // dust scatters: the side away from the sun is not black
                float crest = saturate(1.0 - (top - uy) / 0.22);   // thin dust at the top lets the light through
                float shade = lerp(0.48, 1.0, saturate((cloud - 0.22) * 1.9)) * lerp(k.x > 0.5 ? 0.8 : 0.58, 1.0, saturate(uy / max(top, 0.1) * 1.25));   // dark creases, heavy foot
                float3 sun = MzSun() * 0.75, sky = _MazraaAmbient.rgb;
                float3 c = _BaseColor.rgb * (sun * (lit * 1.25 + crest * 0.28) + sky * (0.75 + 0.225 * n.y)) * shade;
                c = lerp(c, _BaseColor.rgb * (sun * (k.x > 0.5 ? 0.95 : 0.55) + sky), dot(k, float3(0.55, 0.08, 0.36)));
                return MzOut(MzFog(float4(c * a, a), i.cs.xy, i.cs.z, eye, i.rws, V, _FogAmount));
            }
            ENDHLSL
        }
    }
    Fallback Off
}
