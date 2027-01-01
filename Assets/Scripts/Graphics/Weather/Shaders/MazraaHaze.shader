// Heat haze: the picture near the horizon trembles over hot ground. A ring around the camera re-draws the opaque picture
// behind it with a small moving offset. High and Ultra only (it needs HDRP's colour pyramid, which every preset with
// refraction has); off with calm effects. _MazraaAmbient.a (calm) also stops it here.
Shader "Mazraa/Haze"
{
    Properties
    {
        _NoiseMap("Noise", 2D) = "gray" {}
        _Strength("Strength", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "HDRenderPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-20" }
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
            float4 _NoiseMap_ST;
            float _Strength;
            CBUFFER_END
            TEXTURE2D(_NoiseMap);

            struct A { float3 pos : POSITION; float2 uv : TEXCOORD0; };
            struct V2F { float4 cs : SV_POSITION; float3 rws : TEXCOORD0; float2 uv : TEXCOORD1; };

            V2F Vert(A v)
            {
                V2F o;
                o.rws = TransformObjectToWorld(v.pos);
                o.cs = TransformWorldToHClip(o.rws);
                o.uv = v.uv;
                return o;
            }

            float4 Frag(V2F i) : SV_Target0
            {
                float edge = smoothstep(0.0, 0.3, i.uv.y) * smoothstep(1.0, 0.45, i.uv.y);
                float k = edge * _Strength * (1.0 - _MazraaAmbient.a);
                if (k < 0.01) discard;
                float t = MZ_TIME;
                float2 n = SAMPLE_TEXTURE2D_LOD(_NoiseMap, s_linear_repeat_sampler, i.uv * float2(9.0, 0.55) + float2(0.0, -t * 0.16), 0).gb
                         + SAMPLE_TEXTURE2D_LOD(_NoiseMap, s_linear_repeat_sampler, i.uv * float2(23.0, 1.1) + float2(0.3, -t * 0.27), 0).gb - 1.0;
                float2 uv = i.cs.xy * _ScreenSize.zw;
                float2 to = clamp(uv + n * float2(0.0022, 0.0034) * k, 0.001, 0.999);
                // never smear something that stands in front of the ring (a wall, a palm) into the haze
                if (MzEyeDepth(to * _ScreenSize.xy) < i.cs.w) to = uv;
                float a = saturate(k * 1.5);
                return MzOut(float4(SampleCameraColor(to) * a, a));
            }
            ENDHLSL
        }
    }
    Fallback Off
}
