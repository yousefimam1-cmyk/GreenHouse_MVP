Shader "UnityRoom/Skin"
{
    Properties
    {
        [MainColor] _BaseColor("Colour", Color) = (0.78, 0.57, 0.45, 1)
        [MainTexture] _BaseMap("Colour map", 2D) = "white" {}
        [Normal] _BumpMap("Normal map", 2D) = "bump" {}
        _BumpScale("Normal strength", Range(0, 2)) = 1
        _MaskMap("Mask (G AO, A smoothness)", 2D) = "white" {}
        _OcclusionStrength("AO strength", Range(0, 1)) = 1
        _Smoothness("Smoothness, sharp lobe", Range(0, 1)) = 0.6
        _Smoothness2("Wide lobe, part of smoothness", Range(0, 1)) = 0.6
        _LobeMix("Wide lobe share", Range(0, 1)) = 0.6
        _ScatterColor("Scatter colour", Color) = (1, 0.3, 0.15, 1)
        _Scatter("Scatter width", Range(0, 1)) = 0.4
        [HideInInspector] _Surface("Surface", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "UniversalMaterialType" = "Lit" "IgnoreProjector" = "True" "RenderType" = "Opaque" "Queue" = "Geometry" }
        LOD 300

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex LitPassVertex
            #pragma fragment RoomFragment
            #include_with_pragmas "Assets/Art/Shaders/RoomPragmas.hlsl"
            #include "Assets/Art/Shaders/SkinInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"

            #define SKIN_F0 half(0.028)

            half3 RoomDirect(Light light, InputData inputData, SurfaceData s)
            {
                float3 h = SafeNormalize(float3(light.direction) + float3(inputData.viewDirectionWS));
                float ndl = dot(inputData.normalWS, light.direction);
                float ndv = max(dot(inputData.normalWS, inputData.viewDirectionWS), 0.001);
                float ndh = saturate(dot(inputData.normalWS, h));
                float ldh = saturate(dot(light.direction, h));
                half3 radiance = light.color * (light.distanceAttenuation * light.shadowAttenuation);
                // Each colour wraps by its own scatter width, so the shadow edge turns red.
                float3 w = _Scatter * _ScatterColor.rgb;
                float3 diffuse = saturate((ndl + w) / ((1 + w) * (1 + w)));
                float l = saturate(ndl);
                float r1 = max(PerceptualSmoothnessToRoughness(s.smoothness), 0.02);
                float r2 = max(PerceptualSmoothnessToRoughness(s.smoothness * _Smoothness2), 0.02);
                float lobes = lerp(DV_SmithJointGGX(ndh, l, ndv, r1), DV_SmithJointGGX(ndh, l, ndv, r2), _LobeMix);
                float spec = PI * lobes * F_Schlick(SKIN_F0, ldh) * l;
                return radiance * (s.albedo * diffuse + spec);
            }

            #include "Assets/Art/Shaders/RoomLighting.hlsl"

            void RoomFragment(Varyings input, out half4 outColor : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out uint outRenderingLayers : SV_Target1
            #endif
            )
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            #ifdef LOD_FADE_CROSSFADE
                LODFadeCrossFade(input.positionCS);
            #endif
                SurfaceData s;
                InitializeStandardLitSurfaceData(input.uv, s);
                InputData inputData;
                InitializeInputData(input, s.normalTS, inputData);
                InitializeBakedGIData(input, inputData);
                AmbientOcclusionFactor ao = CreateAmbientOcclusionFactor(inputData, s);
                half3 color = RoomDirectLights(inputData, s, ao);
                half NdotV = saturate(dot(inputData.normalWS, inputData.viewDirectionWS));
                half fresnel = Pow4(1 - NdotV);
                half rough = 1 - s.smoothness * lerp(half(1.0), _Smoothness2, _LobeMix);
                half f = lerp(SKIN_F0, max(1 - rough, SKIN_F0), fresnel) / (1 + Sq(Sq(rough)));
                // Blocked ambient light goes red first, not grey.
                half3 skinAO = pow(max(ao.indirectAmbientOcclusion, 0.01).xxx, 1 - 0.5 * _Scatter * _ScatterColor.rgb);
                color += inputData.bakedGI * s.albedo * skinAO;
                color += RoomReflection(inputData, rough) * f * ao.indirectAmbientOcclusion;
                outColor = half4(MixFog(color, inputData.fogCoord), 1);
            #ifdef _WRITE_RENDERING_LAYERS
                outRenderingLayers = EncodeMeshRenderingLayer();
            #endif
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull Back
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Assets/Art/Shaders/SkinInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R Cull Back
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            #include "Assets/Art/Shaders/SkinInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On Cull Back
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include "Assets/Art/Shaders/SkinInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitDepthNormalsPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "Meta"
            Tags { "LightMode" = "Meta" }
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex UniversalVertexMeta
            #pragma fragment UniversalFragmentMetaLit
            #pragma shader_feature EDITOR_VISUALIZATION
            #include "Assets/Art/Shaders/SkinInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitMetaPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "MotionVectors"
            Tags { "LightMode" = "MotionVectors" }
            ColorMask RG Cull Back
            HLSLPROGRAM
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #include "Assets/Art/Shaders/SkinInput.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ObjectMotionVectors.hlsl"
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
