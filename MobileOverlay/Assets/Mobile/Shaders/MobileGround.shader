// Phone ground: the terrain's four layers as plain matt colour (what sand, gravel and soil are), one sun, the lamps of the tier, sky light, fog.
// URP's Terrain/Lit is not used on phones: there the ground depends on per-layer metal / smoothness / mask numbers and on the engine's per-object
// sky light, and OpenGL ES showed sand dark orange-brown while Vulkan was right. Here nothing can be metallic, and the sky light comes from
// MobileLook as global numbers (_MzSHAr ..). _MZ_DETAIL (Mid, High) adds the normal maps. Four layers at most, no far-ground picture.
Shader "Mazraa/MobileGround"
{
    Properties
    {
        [HideInInspector] _Control("Control", 2D) = "red" {}
        [HideInInspector] _Splat0("Layer 0", 2D) = "grey" {}
        [HideInInspector] _Splat1("Layer 1", 2D) = "grey" {}
        [HideInInspector] _Splat2("Layer 2", 2D) = "grey" {}
        [HideInInspector] _Splat3("Layer 3", 2D) = "grey" {}
        [HideInInspector] _Normal0("Normal 0", 2D) = "bump" {}
        [HideInInspector] _Normal1("Normal 1", 2D) = "bump" {}
        [HideInInspector] _Normal2("Normal 2", 2D) = "bump" {}
        [HideInInspector] _Normal3("Normal 3", 2D) = "bump" {}
        [HideInInspector] _MainTex("Base", 2D) = "grey" {}
        [HideInInspector] _BaseColor("Colour", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry-100" "RenderPipeline" = "UniversalPipeline" "TerrainCompatible" = "True" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #pragma multi_compile_local _ _MZ_DETAIL
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling nomatrices nolightprobe nolightmap
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            float4 _Control_TexelSize;
            float4 _Splat0_ST, _Splat1_ST, _Splat2_ST, _Splat3_ST;
            float4 _DiffuseRemapScale0, _DiffuseRemapScale1, _DiffuseRemapScale2, _DiffuseRemapScale3;
            float4 _MzSHAr, _MzSHAg, _MzSHAb, _MzSHBr, _MzSHBg, _MzSHBb, _MzSHC;
            TEXTURE2D(_Control); SAMPLER(sampler_Control);
            TEXTURE2D(_Splat0); TEXTURE2D(_Splat1); TEXTURE2D(_Splat2); TEXTURE2D(_Splat3); SAMPLER(sampler_Splat0);
            TEXTURE2D(_Normal0); TEXTURE2D(_Normal1); TEXTURE2D(_Normal2); TEXTURE2D(_Normal3); SAMPLER(sampler_Normal0);

            #ifdef UNITY_INSTANCING_ENABLED
            TEXTURE2D(_TerrainHeightmapTexture); TEXTURE2D(_TerrainNormalmapTexture);
            float4 _TerrainHeightmapRecipSize, _TerrainHeightmapScale;
            #endif
            UNITY_INSTANCING_BUFFER_START(Terrain)
                UNITY_DEFINE_INSTANCED_PROP(float4, _TerrainPatchInstanceData)
            UNITY_INSTANCING_BUFFER_END(Terrain)

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 uv01 : TEXCOORD1;
                float4 uv23 : TEXCOORD2;
                float3 positionWS : TEXCOORD3;
                float4 normalFog : TEXCOORD4;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                #ifdef UNITY_INSTANCING_ENABLED
                float4 tile = UNITY_ACCESS_INSTANCED_PROP(Terrain, _TerrainPatchInstanceData);
                float2 at = (v.positionOS.xy + tile.xy) * tile.z;
                v.positionOS.xz = at * _TerrainHeightmapScale.xz;
                v.positionOS.y = UnpackHeightmap(_TerrainHeightmapTexture.Load(int3(at, 0))) * _TerrainHeightmapScale.y;
                v.normalOS = _TerrainNormalmapTexture.Load(int3(at, 0)).rgb * 2.0 - 1.0;
                v.uv = at * _TerrainHeightmapRecipSize.zw;
                #endif
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = v.uv;
                o.uv01 = float4(v.uv * _Splat0_ST.xy + _Splat0_ST.zw, v.uv * _Splat1_ST.xy + _Splat1_ST.zw);
                o.uv23 = float4(v.uv * _Splat2_ST.xy + _Splat2_ST.zw, v.uv * _Splat3_ST.xy + _Splat3_ST.zw);
                o.normalFog = float4(TransformObjectToWorldNormal(v.normalOS), ComputeFogFactor(o.positionCS.z));
                return o;
            }

            float3 Sky(float3 n)
            {
                float4 a = float4(n, 1.0), b = n.xyzz * n.yzzx; float c = n.x * n.x - n.y * n.y;
                return max(0.0, float3(dot(_MzSHAr, a), dot(_MzSHAg, a), dot(_MzSHAb, a)) + float3(dot(_MzSHBr, b), dot(_MzSHBg, b), dot(_MzSHBb, b)) + _MzSHC.rgb * c);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float4 w = SAMPLE_TEXTURE2D(_Control, sampler_Control, (i.uv * (_Control_TexelSize.zw - 1.0) + 0.5) * _Control_TexelSize.xy);
                w /= max(dot(w, 1.0), 0.001);
                float3 c = SAMPLE_TEXTURE2D(_Splat0, sampler_Splat0, i.uv01.xy).rgb * _DiffuseRemapScale0.rgb * w.r
                         + SAMPLE_TEXTURE2D(_Splat1, sampler_Splat0, i.uv01.zw).rgb * _DiffuseRemapScale1.rgb * w.g
                         + SAMPLE_TEXTURE2D(_Splat2, sampler_Splat0, i.uv23.xy).rgb * _DiffuseRemapScale2.rgb * w.b
                         + SAMPLE_TEXTURE2D(_Splat3, sampler_Splat0, i.uv23.zw).rgb * _DiffuseRemapScale3.rgb * w.a;
                float3 n = normalize(i.normalFog.xyz);
                #ifdef _MZ_DETAIL
                float3 t = UnpackNormal(SAMPLE_TEXTURE2D(_Normal0, sampler_Normal0, i.uv01.xy)) * w.r + UnpackNormal(SAMPLE_TEXTURE2D(_Normal1, sampler_Normal0, i.uv01.zw)) * w.g
                         + UnpackNormal(SAMPLE_TEXTURE2D(_Normal2, sampler_Normal0, i.uv23.xy)) * w.b + UnpackNormal(SAMPLE_TEXTURE2D(_Normal3, sampler_Normal0, i.uv23.zw)) * w.a;
                n = normalize(n * max(t.z, 0.1) + float3(t.x, 0.0, t.y));   // terrains are never turned: u runs along x, v along z
                #endif
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float3 lit = Sky(n) + sun.color * (saturate(dot(n, sun.direction)) * sun.shadowAttenuation * sun.distanceAttenuation);
                #ifdef _ADDITIONAL_LIGHTS
                uint count = GetAdditionalLightsCount();
                for (uint k = 0u; k < count; k++) { Light l = GetAdditionalLight(k, i.positionWS); lit += l.color * (saturate(dot(n, l.direction)) * l.distanceAttenuation); }
                #endif
                return half4(MixFog(c * lit, i.normalFog.w), 1.0);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Terrain/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Terrain/Lit/DepthOnly"
    }
}
