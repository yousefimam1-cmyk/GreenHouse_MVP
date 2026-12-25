// Paints a vehicle's or machine's atlas for its colour and condition (VehicleAtlas): a plain full-screen blit, so it works the
// same under HDRP and URP. The result is an ordinary texture on an ordinary lit material.
// _TintMask: R = body paint, G = where dust settles, B = where paint chips and rusts, A = where mud sticks (cars: 1 = use G).
Shader "Hidden/Mazraa/VehicleBake"
{
    Properties { _MainTex ("Albedo or mask", 2D) = "white" {} _TintMask ("Tint", 2D) = "black" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        CGINCLUDE
        #include "UnityCG.cginc"
        sampler2D _MainTex, _TintMask;
        float4 _Paint;                      // rgb linear, a = 1 repaint, 0 = keep the baked colour
        float4 _Wear;                       // x dust, y mud, z rust, w mud mask in alpha (1) or not (0)
        float4 _DustColour, _MudColour;

        float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
        float noise(float2 p)
        {
            float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
            return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + float2(1, 1)), f.x), f.y);
        }
        float cloud(float2 p) { return noise(p) * 0.55 + noise(p * 2.7) * 0.3 + noise(p * 7.1) * 0.15; }

        // x dust, y mud, z rust cover at this point
        float3 cover(float2 uv, float4 t)
        {
            float n = cloud(uv * 38);
            float dust = saturate(t.g * _Wear.x * 1.15 + _Wear.x * 0.16) * (0.72 + 0.4 * n);
            float where_ = lerp(t.g, t.a, _Wear.w);
            float mud = smoothstep(0.42, 0.62, where_ * _Wear.y * 1.1 + (n - 0.5) * 0.55) * step(0.001, _Wear.y);
            float rust = smoothstep(0.45, 0.6, t.b * _Wear.z + (n - 0.5) * 0.4) * step(0.001, _Wear.z);
            return saturate(float3(dust * 0.8, mud, rust));
        }
        ENDCG
        Pass    // 0: colour
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            float4 frag (v2f_img i) : SV_Target
            {
                float4 c = tex2D(_MainTex, i.uv), t = tex2D(_TintMask, i.uv);
                float grey = dot(c.rgb, float3(0.3, 0.59, 0.11));
                float3 painted = _Paint.rgb * lerp(0.62, 1.12, saturate(grey * 1.35));
                c.rgb = lerp(c.rgb, painted, t.r * _Paint.a);
                float3 w = cover(i.uv, t);
                c.rgb = lerp(c.rgb, float3(0.16, 0.062, 0.026) * (0.7 + 0.6 * noise(i.uv * 210)), w.z);
                c.rgb = lerp(c.rgb, _DustColour.rgb, w.x);
                c.rgb = lerp(c.rgb, _MudColour.rgb * (0.75 + 0.5 * noise(i.uv * 160)), w.y);
                return float4(c.rgb, 1);
            }
            ENDCG
        }
        Pass    // 1: HDRP mask map (R metal, G occlusion, B detail, A smoothness)
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            float4 frag (v2f_img i) : SV_Target
            {
                float4 m = tex2D(_MainTex, i.uv), t = tex2D(_TintMask, i.uv);
                float3 w = cover(i.uv, t);
                float dull = max(w.x * 0.85, max(w.y, w.z));
                m.r *= 1 - max(w.y, max(w.z, w.x * 0.8));
                m.a = lerp(m.a, 0.12, dull);
                return m;
            }
            ENDCG
        }
    }
}
