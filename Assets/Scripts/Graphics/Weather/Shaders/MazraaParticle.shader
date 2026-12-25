// Soft, lit particles for every small Mazraa effect: vertex colours work (HDRP/Unlit ignores them), they fade where they
// touch the ground and close to the camera, take the light of the sun and sky (dust does not glow at night) and glow
// towards the sun. The shape is drawn in the shader (no textures): 0 soft puff, 1 round glow, 2 leaf, 3 chip, 4 streak, 5 ring, 6 flame (a card that burns; vertex red = seed).
Shader "Mazraa/Particle"
{
    Properties
    {
        [MainColor] _BaseColor("Colour", Color) = (1,1,1,1)
        [MainTexture] _BaseMap("Unused (kept for old callers)", 2D) = "white" {}
        _NoiseMap("Noise", 2D) = "gray" {}
        _Shape("Shape", Float) = 0
        _Lit("Lit by sun and sky", Range(0,1)) = 1
        _Additive("Additive", Range(0,1)) = 0
        _Emit("Glow strength", Float) = 1
        _Scatter("Glow towards the sun", Range(0,4)) = 1
        _Soft("Soft contact (m)", Float) = 0.4
        _Near("Fade near the camera (m)", Float) = 0.6
        _Erode("Noise in the shape", Range(0,1)) = 0.6
        _FogAmount("Scene fog", Range(0,1)) = 1
        _Twinkle("Twinkle (stars)", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "HDRenderPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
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
            float4 _BaseColor, _BaseMap_ST, _NoiseMap_ST;
            float _Shape, _Lit, _Additive, _Emit, _Scatter, _Soft, _Near, _Erode, _FogAmount, _Twinkle;
            CBUFFER_END
            TEXTURE2D(_NoiseMap);

            struct A { float3 pos : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct V2F { float4 cs : SV_POSITION; float3 rws : TEXCOORD0; float2 uv : TEXCOORD1; float4 color : COLOR0; };

            V2F Vert(A v)
            {
                V2F o;
                o.rws = TransformObjectToWorld(v.pos);
                o.cs = TransformWorldToHClip(o.rws);
                if (_Twinkle > 0.0) o.cs.z = o.cs.w * 1e-6;   // stars: behind everything, whatever the camera's far plane is
                o.uv = v.uv;
                o.color = v.color * _BaseColor;
                return o;
            }

            float ShapeMask(float2 uv, float2 seed)
            {
                float2 d = uv * 2.0 - 1.0;
                float r = length(d);
                if (_Shape < 0.5)
                {   // puff: a soft ball eaten by noise, so a cloud of them has no visible circles
                    float n = SAMPLE_TEXTURE2D_LOD(_NoiseMap, s_linear_repeat_sampler, uv * 0.35 + seed, 0).r;
                    float body = saturate(1.0 - r);
                    return body * body * lerp(1.0, saturate(n * 2.2 - 0.35), _Erode) * saturate(body * 4.0);
                }
                if (_Shape < 1.5) { float g = saturate(1.0 - r); return g * g * g; }
                if (_Shape < 2.5)
                {   // leaf: a pointed oval with a mid rib
                    float w = 0.42 * (1.0 - d.y * d.y);
                    return smoothstep(0.0, 0.08, w - abs(d.x)) * (0.75 + 0.25 * smoothstep(0.0, 0.08, abs(d.x)));
                }
                if (_Shape < 3.5) return step(max(abs(d.x * 1.3), abs(d.y + d.x * 0.3)), 0.75);
                return smoothstep(0.55, 0.75, r) * smoothstep(1.0, 0.8, r);
            }

            // A card of rain: eight thin streaks of different length, never thinner than a pixel (then paler instead).
            float Streaks(float2 uv, float height, float seed)
            {
                float2 gu = float2(ddx(uv.x), ddy(uv.x)), gv = float2(ddx(uv.y), ddy(uv.y)), gh = float2(ddx(height), ddy(height));
                bool alongX = abs(dot(gu, gh)) * length(gv) > abs(dot(gv, gh)) * length(gu);   // which way the card is stretched
                float2 q = alongX ? uv.yx : uv;
                float px = (alongX ? length(gv) : length(gu)) * 8.0;
                float x = q.x * 8.0, k = floor(min(x, 7.0)), s = floor(seed * 255.0);
                float h1 = MzHash(float2(k * 3.1 + s, 3.7)), h2 = MzHash(float2(k + 11.3, s * 1.7 + 0.9));
                float w = max(0.11, px * 0.75), thin = saturate(1.0 - abs(x - k - 0.5 - (h1 - 0.5) * 0.7) / w) * sqrt(0.11 / w);
                float y = (q.y - h2 * 0.55) / (0.28 + 0.17 * h1);
                return thin * saturate(y * 5.0) * saturate((1.0 - y) * 3.0) * (0.55 + 0.75 * h2);
            }

            float N(float2 uv) { return SAMPLE_TEXTURE2D_LOD(_NoiseMap, s_linear_repeat_sampler, uv, 0).r; }

            // Tongues of fire: noise climbs through a narrowing body, tears the tip and cools from pale yellow to dark red.
            float4 Flame(float2 p, float seed, float t)
            {
                float n1 = N(float2(p.x * 0.55 + seed, p.y * 0.35 - t * 0.55)), n2 = N(float2(p.x * 1.3 - seed, p.y * 0.8 - t * 1.05));
                float x = (p.x - 0.5) * 2.0 + (n1 - 0.5) * 1.3 * p.y;
                float w = lerp(0.60, 0.08, p.y) * (0.7 + 0.7 * n2);
                float body = 1.0 - smoothstep(0.2, 1.0, abs(x) / w);
                body *= (1.0 - smoothstep(0.32, 0.95, p.y + (n2 - 0.5) * 1.1)) * smoothstep(0.0, 0.10, p.y);
                float heat = body * (1.15 - p.y * 0.95);
                float3 c = lerp(float3(1.0, 0.13, 0.02), float3(1.0, 0.42, 0.06), saturate(heat * 1.6));
                c = lerp(c, float3(1.0, 0.80, 0.42), saturate(heat * 2.0 - 1.0));
                return float4(c, saturate(body * 1.5));
            }

            float4 Frag(V2F i) : SV_Target0
            {
                if (_Shape > 5.5)
                {
                    float4 f = Flame(i.uv, i.color.r, MZ_TIME * (1.0 - 0.45 * _MazraaAmbient.a));
                    float fa = f.a * _BaseColor.a * saturate((MzEyeDepth(i.cs.xy) - i.cs.w) / 0.12) * saturate((i.cs.w - 0.3) / 0.4);
                    if (fa < 0.004) discard;
                    return MzOut(float4(f.rgb * _Emit * fa, fa * (1.0 - _Additive)));
                }
                float3 posAbs = GetAbsolutePositionWS(i.rws);
                float a = i.color.a * (_Shape > 3.5 && _Shape < 4.5 ? Streaks(i.uv, i.rws.y, i.color.r) : ShapeMask(i.uv, floor(posAbs.xz * 0.5) * 0.137));
                float eye = i.cs.w;
                if (_Soft > 0.001) a *= saturate((MzEyeDepth(i.cs.xy) - eye) / _Soft);
                a *= saturate((eye - 0.25) / max(_Near, 0.01));
                if (a < 0.002) discard;

                float3 V = GetWorldSpaceNormalizeViewDir(i.rws);
                float toSun = saturate(dot(-V, _MazraaSunDir.xyz));
                float glow = toSun * toSun * toSun; glow *= glow;
                float3 light = MzSun() * (0.55 + _Scatter * glow * 1.6) + _MazraaAmbient.rgb;
                float3 c = i.color.rgb * lerp(_Emit.xxx, light, _Lit);
                if (_Twinkle > 0.0)
                {
                    float tw = 0.5 + 0.5 * sin(MZ_TIME * (1.2 + 2.0 * i.color.b) + dot(posAbs, float3(0.11, 0.07, 0.13)));
                    c *= 1.0 - _Twinkle * tw * (1.0 - 0.8 * _MazraaAmbient.a);
                }
                float4 o = float4(c * a, a * (1.0 - _Additive));
                float4 f = MzFog(float4(o.rgb, a), i.cs.xy, i.cs.z, eye, i.rws, V, _FogAmount * (1.0 - _Additive));
                // an additive glow is only dimmed by the fog in front of it, the fog's own light is already on screen
                if (_Additive > 0.5 && _FogAmount > 0.0) f.rgb = o.rgb * exp(-eye * 0.004 * _FogAmount);
                return MzOut(float4(f.rgb, o.a));
            }
            ENDHLSL
        }
    }
    Fallback Off
}
