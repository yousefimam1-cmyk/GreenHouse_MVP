// Water of canals, ditches, ponds, tanks and puddles. Flowing ripples along the channel, foam where it meets the bank, the
// bed seen through shallow water, sky light and sun glitter, rain rings. Cost follows _MazraaWet.z (quality 0..3):
//   0 colour + sky tint; 1 + ripples, foam, sun glitter; 2 + refraction and a short screen-space reflection; 3 + a long one.
// Mesh data: uv0 = (metres to the nearest bank, metres along), uv1 = flow direction xz (metres per second); still water has none.
Shader "Mazraa/Water"
{
    Properties
    {
        [MainColor] _BaseColor("Colour", Color) = (0.14,0.42,0.44,0.8)
        _Deep("Deep colour", Color) = (0.03,0.12,0.12,1)
        _NoiseMap("Noise", 2D) = "gray" {}
        _Smoothness("Smoothness", Range(0,1)) = 0.9
        _Mode("0 still, 1 channel, 2 puddle", Float) = 0
        _Foam("Foam", Range(0,1)) = 0.7
        _Clarity("Clear depth (m)", Float) = 0.9
        _Ripple("Ripples", Range(0,1)) = 0.5
    }
    SubShader
    {
        Tags { "RenderPipeline" = "HDRenderPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-30" }
        Pass
        {
            Name "ForwardOnly"
            Tags { "LightMode" = "ForwardOnly" }
            Blend One OneMinusSrcAlpha
            ColorMask RGB
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma target 4.5
            #pragma only_renderers d3d11 playstation xboxone xboxseries vulkan metal switch
            #pragma vertex Vert
            #pragma fragment Frag
            #include "MazraaFx.hlsl"

            CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor, _Deep, _NoiseMap_ST;
            float _Smoothness, _Mode, _Foam, _Clarity, _Ripple;
            CBUFFER_END
            TEXTURE2D(_NoiseMap);

            struct A { float3 pos : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; float2 flow : TEXCOORD1; };
            struct V2F { float4 cs : SV_POSITION; float3 rws : TEXCOORD0; float2 uv : TEXCOORD1; float2 flow : TEXCOORD2; float3 n : TEXCOORD3; };

            V2F Vert(A v)
            {
                V2F o;
                o.rws = TransformObjectToWorld(v.pos);
                o.cs = TransformWorldToHClip(o.rws);
                o.uv = v.uv; o.flow = v.flow;
                o.n = TransformObjectToWorldNormal(v.normal);
                return o;
            }

            float4 Noise(float2 uv) { return SAMPLE_TEXTURE2D(_NoiseMap, s_trilinear_repeat_sampler, uv); }

            // Two copies of the ripples carried by the flow, each fades out before it stretches.
            float2 Ripples(float2 p, float2 flow, float t, float scale)
            {
                float a = frac(t * 0.25), b = frac(t * 0.25 + 0.5);
                float2 na = Noise((p - flow * a * 4.0) * scale).gb - 0.5;
                float2 nb = Noise((p - flow * b * 4.0) * scale + 0.37).gb - 0.5;
                return lerp(na, nb, abs(a * 2.0 - 1.0)) * 2.0;
            }

            float2 RainRings(float2 p, float t)
            {
                float2 sum = 0.0;
                for (int k = 0; k < 2; k++)
                {
                    float2 q = p * (2.2 + k * 1.3) + k * 7.7;
                    float2 cell = floor(q);
                    float h = MzHash(cell + k * 19.0), life = frac(t * (0.9 + 0.4 * h) + h * 7.0);
                    float2 d = frac(q) - 0.5 - (float2(h, frac(h * 17.0)) - 0.5) * 0.4;
                    float r = length(d);
                    float ring = sin((r - life * 0.45) * 60.0) * smoothstep(0.06, 0.0, abs(r - life * 0.45)) * (1.0 - life);
                    sum += d / max(r, 0.02) * ring;
                }
                return sum;
            }

            float3 Reflection(float3 rws, float3 R, float quality, float2 pixel, float3 sky)
            {
                if (quality < 1.5) return sky;
                int steps = quality > 2.5 ? 32 : 18;
                float len = quality > 2.5 ? 140.0 : 90.0;
                float jitter = InterleavedGradientNoise(pixel, 0);
                float last = 0.0;
                for (int s = 1; s <= steps; s++)
                {
                    float k = (s - 1 + jitter) / steps;
                    float d = 0.3 + len * k * k;
                    float4 h = TransformWorldToHClip(rws + R * d);
                    if (h.w <= 0.05) break;
                    float2 uv = h.xy / h.w * float2(0.5, -0.5) + 0.5;   // clip space is upside down (see Common.hlsl)
                    if (any(uv < 0.0) || any(uv > 1.0)) break;
                    float gap = h.w - MzEyeDepth(uv * _ScreenSize.xy);
                    if (gap > 0.0 && gap < (d - last) * 1.5 + 0.3)
                    {
                        float2 e = saturate(min(uv, 1.0 - uv) * 8.0);
                        return lerp(sky, SampleCameraColor(uv, 1.0), e.x * e.y);
                    }
                    last = d;
                }
                return sky;
            }

            float4 Frag(V2F i) : SV_Target0
            {
                float q = unity_OrthoParams.w > 0.5 ? min(_MazraaWet.z, 1.0) : _MazraaWet.z, t = MZ_TIME;   // the minimap has no picture to look through
                float3 posAbs = GetAbsolutePositionWS(i.rws);
                float2 p = posAbs.xz;
                float3 V = GetWorldSpaceNormalizeViewDir(i.rws);
                float eye = i.cs.w, dist = length(i.rws);
                float up = saturate(i.n.y);
                float calm = 1.0 - 0.5 * _MazraaAmbient.a;

                // ---- ripples
                float2 flow = _Mode > 0.5 && _Mode < 1.5 ? i.flow : _MazraaWind.xz * 0.12;
                float2 r = 0.0; float wide = _Mode > 0.5 && _Mode < 1.5 ? saturate((i.uv.x - 1.5) / 5.0) : 0.0;   // a river has real waves, a ditch has ripples
                if (q > 0.5)
                {
                    float close = saturate(1.0 - dist / 160.0);
                    r = Ripples(p, flow, t * calm, 0.32) * 0.65 + Ripples(p.yx, flow.yx * 1.6, t * calm + 1.7, 0.95) * 0.35;
                    // wind lies on the water in patches (dark ruffled, light smooth) over a slow long swell
                    float gust = smoothstep(0.32, 0.68, Noise(p * 0.017 + _MazraaWind.xz * t * calm * 0.006).r);
                    r = r * (0.45 + 1.1 * gust) + Ripples(p, _MazraaWind.xz * 0.35, t * calm * 0.6 + 3.1, 0.075) * 0.55;
                    r *= _Ripple * (0.11 + 0.13 * close) * (0.7 + 0.8 * saturate(_MazraaWind.w));
                    r *= 1.0 + 1.3 * wide;
                    if (_MazraaWet.x > 0.02) r += RainRings(p, t * calm) * 0.22 * _MazraaWet.x * close;
                }
                float3 N = normalize(float3(-r.x, 1.0, -r.y));
                N = normalize(lerp(i.n, N, up));

                // ---- how much water the eye looks through
                float sceneEye = MzEyeDepth(i.cs.xy);
                float path = max(0.0, sceneEye - eye) * dist / max(eye, 0.05);
                float2 uv = i.cs.xy * _ScreenSize.zw;
                float3 bed = 0.0; bool refr = q > 1.5;
                if (refr)
                {
                    float2 to = clamp(uv + r * saturate(path) * 0.35 / max(1.0, eye * 0.25), 0.002, 0.998);
                    float e2 = MzEyeDepth(to * _ScreenSize.xy);
                    if (e2 > eye) path = max(0.0, e2 - eye) * dist / max(eye, 0.05); else to = uv;
                    bed = SampleCameraColor(to);
                }
                float murk = 1.0 - exp(-path / max(_Clarity, 0.05));
                murk = max(murk, _Mode > 1.5 ? 0.25 : _BaseColor.a * 0.75);

                // ---- body colour, sky, sun
                float3 sun = MzSun(), amb = _MazraaAmbient.rgb;
                float3 silt = _BaseColor.rgb * (1.0 + 1.1 * (1.0 - wide) * step(0.5, _Mode) * step(_Mode, 1.5) * exp(-i.uv.x * 0.5));   // stirred up and lighter along the banks
                float3 body = lerp(silt, _Deep.rgb, saturate(murk * murk) * (_Mode > 0.5 && _Mode < 1.5 ? 0.55 + 0.45 * saturate(i.uv.x / 8.0) : 1.0)) * (sun * saturate(_MazraaSunDir.y) + amb);
                // far away many small waves share one pixel: together they mirror a higher, darker part of the sky, and less of it
                float rough = _Ripple * (0.05 + (0.13 + 0.05 * wide) * saturate(dist / 90.0)) * (0.6 + 0.8 * saturate(_MazraaWind.w)) * up;
                float3 R = reflect(-V, N); R.y = abs(R.y) + 0.02 + rough * 1.6; R = normalize(R);
                float3 sky = q > 0.5 ? SampleSkyTexture(R, 1.0 + rough * 8.0, 0).rgb * GetCurrentExposureMultiplier() : amb;
                float3 mirror = reflect(-V, N); mirror.y = abs(mirror.y) + 0.02;   // banks, trees and bridges stand in the water where they are
                sky = Reflection(i.rws, normalize(mirror), q, i.cs.xy, sky);
                float NdotV = saturate(dot(N, V));
                float fres = 0.02 + 0.98 * pow(1.0 - NdotV, 5.0 * exp(-2.69 * rough)) / (1.0 + 22.7 * pow(rough, 1.5));
                fres = lerp(0.04, fres, up) * _Smoothness;
                float3 H = normalize(V + _MazraaSunDir.xyz);
                float tight = lerp(420.0, 90.0, saturate(rough * 5.0));   // a glittering path under a low sun
                float spec = q > 0.5 ? pow(saturate(dot(N, H)), tight) * 0.062 * tight * step(0.0, _MazraaSunDir.y) : 0.0;
                if (q > 0.5 && wide > 0.0)
                {   // single wave faces that catch the sun: a path of sparks
                    float2 f = Ripples(p * 1.7 + 11.0, flow * 1.7 + _MazraaWind.xz * 0.5, t * calm * 1.6, 1.9) * 0.34 + r;
                    float3 Nf = normalize(float3(-f.x, 1.0, -f.y)); float spark = pow(saturate(dot(Nf, H)), 900.0) * step(0.0, _MazraaSunDir.y);
                    spec += spark * 34.0 * wide * saturate(1.0 - dist / 260.0) * saturate(fres * 6.0);
                }
                float3 shine = sky * fres + min(sun * spec, 6.0) * fres * 4.0;

                // ---- foam: a broken line at the bank, thin streaks carried by the flow
                float foam = 0.0;
                if (q > 0.5 && _Foam > 0.0 && _Mode > 0.5 && _Mode < 1.5)
                {
                    float2 carried = float2(i.uv.x, i.uv.y - length(flow) * t * calm);
                    float n = Noise(carried * float2(0.5, 0.22)).a, n2 = Noise(carried * float2(0.21, 0.05) + 0.3).r;
                    float bank = 1.0 - saturate(i.uv.x / (0.12 + 0.38 * n2));
                    foam = saturate(bank * 1.6 - (1.0 - n) * 0.9);   // only at the bank: nets of foam in the open looked like a swimming pool
                    foam = saturate(foam) * _Foam * saturate(1.0 - dist / 90.0);
                }

                if (refr && _Mode < 0.5 && dist < 70.0)
                {   // still water laps at its edge: a thin broken line that breathes
                    float lap = saturate(1.0 - path / 0.35) * smoothstep(0.35, 0.75, Noise(p * 0.45 + t * calm * 0.02).a + 0.22 * sin(t * calm * 0.9 + path * 16.0));
                    foam = max(foam, lap * 0.4 * _Clarity * saturate(1.4 - dist / 50.0));
                }

                float alpha; float3 c;
                if (refr) { c = bed * lerp(1.0, _BaseColor.rgb * 1.6 + 0.2, saturate(murk * 1.5)) * (1.0 - murk) + body * murk; alpha = 1.0; }
                else { c = body * murk; alpha = murk; }
                c = c * (1.0 - fres) + shine;
                alpha = saturate(alpha + fres);
                c = lerp(c, 0.75 * (sun * 0.8 + amb), foam); alpha = max(alpha, foam);

                if (_Mode > 1.5)
                {   // puddle: a torn patch that grows with the rain and shrinks as it dries (uv0 = 0..1 over the patch)
                    float rr = length(i.uv * 2.0 - 1.0), n = Noise(p * 0.11).r;
                    float level = _MazraaWet.y * 1.25 - rr - (n - 0.5) * 1.3;
                    float m = smoothstep(0.0, 0.18, level) * saturate(1.0 - rr * rr) * saturate(_MazraaWet.y * 4.0);
                    if (m < 0.01) discard;
                    c *= m; alpha *= m;
                }
                return MzOut(MzFog(float4(c, alpha), i.cs.xy, i.cs.z, eye, i.rws, V, 1.0));
            }
            ENDHLSL
        }
    }
    Fallback Off
}
