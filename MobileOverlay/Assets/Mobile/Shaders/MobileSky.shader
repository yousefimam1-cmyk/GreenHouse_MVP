// Phone sky: the game's own three-colour gradient (same curve as HDRP's gradient sky), a sun or moon disc with glow, and
// cheap drifting clouds on the Mid / High tiers. Colours arrive as globals from MobileLook, before exposure.
Shader "Mazraa/MobileSky"
{
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            half4 _MzSkyTop, _MzSkyMid, _MzSkyLow, _MzSunColor;   // sun a = disc strength
            float4 _MzSunDir;                                       // w = clouds 0..1
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.dir = v.positionOS.xyz;
                return o;
            }
            float Hash(float2 p) { p = frac(p * float2(0.1031, 0.1030)); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.x); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float g = d.y * 2.2;
                half3 c = lerp(lerp(_MzSkyMid.rgb, _MzSkyLow.rgb, saturate(-g)), _MzSkyTop.rgb, saturate(g));
                float s = saturate(dot(d, _MzSunDir.xyz));
                half above = saturate(d.y * 20.0 + 0.5);
                half disc = smoothstep(0.99965, 0.9998, s) * 6.0 + pow(s, 900.0) * 0.8 + pow(s, 24.0) * 0.12;
                UNITY_BRANCH if (_MzSunDir.w > 0.01 && d.y > 0.02)
                {
                    float2 p = d.xz / (d.y + 0.12) * 1.6 + _Time.y * 0.004;
                    float n = Noise(p) * 0.55 + Noise(p * 2.7 + 7.0) * 0.3 + Noise(p * 6.1) * 0.15;
                    half cl = smoothstep(0.72 - 0.4 * _MzSunDir.w, 0.98 - 0.3 * _MzSunDir.w, n) * saturate(d.y * 5.0) * 0.7;
                    half3 cc = _MzSkyMid.rgb * 1.1 + _MzSunColor.rgb * (0.12 + 0.3 * pow(s, 6.0));
                    c = lerp(c, cc, cl);
                    disc *= 1.0 - cl;
                }
                c += _MzSunColor.rgb * (_MzSunColor.a * disc * above);
                c += (Hash(i.positionCS.xy) - 0.5) * 0.004 * (c + 0.02);   // hides banding in the 10-bit target
                return half4(max(c, 0.0), 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
