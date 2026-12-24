// The front of a haboob: a tall curved sheet of boiling dust. Noise rolls up and over, the top edge is torn, the foot is
// dense and hides the ground line. uv.x = metres along the front / 100, uv.y = 0 foot .. 1 top, vertex colour r = layer.
Shader "Mazraa/DustWall"
{
    Properties
    {
        [MainColor] _BaseColor("Colour", Color) = (0.76,0.56,0.36,1)
        _NoiseMap("Noise", 2D) = "gray" {}
        _Density("Density", Range(0,1)) = 1
        _FogAmount("Scene fog", Range(0,1)) = 0.45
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
            float _Density, _FogAmount;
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
                float t = MZ_TIME * (1.0 - 0.6 * _MazraaAmbient.a);
                float2 uv = float2(i.uv.x + i.layer * 0.37, i.uv.y);
                // big rolls climb the face, small ones ride on them
                float big = N(uv * float2(0.55, 0.45) + float2(t * 0.004, -t * 0.012));
                float2 roll = (big - 0.5) * 0.25;
                float mid = N(uv * float2(1.7, 1.3) + roll + float2(-t * 0.006, -t * 0.022));
                float fine = N(uv * float2(5.3, 4.1) + roll * 2.0 + float2(t * 0.01, -t * 0.04));
                float cloud = big * 0.5 + mid * 0.33 + fine * 0.17;
                float top = 0.62 + 0.42 * (big - 0.5) * 2.0 + 0.2 * (mid - 0.5);
                float a = smoothstep(top + 0.16, top - 0.16, i.uv.y + (0.5 - cloud) * 0.35);
                a *= lerp(1.0, saturate(cloud * 2.4 - 0.4), saturate(i.uv.y * 1.6));
                a *= smoothstep(0.0, 0.06, i.uv.y + 0.03);
                float eye = i.cs.w;
                a *= saturate((MzEyeDepth(i.cs.xy) - eye) / 12.0) * saturate((eye - 4.0) / 25.0) * _Density * _BaseColor.a;
                if (a < 0.003) discard;
                float3 V = GetWorldSpaceNormalizeViewDir(i.rws);
                float shade = lerp(0.45, 1.15, saturate((cloud - 0.3) * 2.0)) * lerp(0.6, 1.0, saturate(i.uv.y * 1.8));   // dark, heavy foot
                float3 c = _BaseColor.rgb * (MzSun() * 0.75 + _MazraaAmbient.rgb) * shade;
                return MzFog(float4(c * a, a), i.cs.xy, i.cs.z, eye, i.rws, V, _FogAmount);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
