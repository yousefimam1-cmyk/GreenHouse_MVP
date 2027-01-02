Shader "UnityRoom/Mirror"
{
    Properties
    {
        [NoScaleOffset] _MirrorTex("Mirror picture (set by script)", 2D) = "black" {}
        _MirrorBlend("0 = reflection probe, 1 = picture", Range(0, 1)) = 1
        _Tint("Tint", Color) = (0.95, 0.97, 0.96, 1)
        _EdgeColor("Edge tint", Color) = (0.7, 0.82, 0.78, 1)
        _EdgeWidth("Edge width in uv", Range(0, 0.2)) = 0.015
        _Smoothness("Smoothness", Range(0, 1)) = 0.95
        [HideInInspector] _BaseMap("Unused, UV scale only", 2D) = "white" {}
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
            #include "Assets/Art/Shaders/MirrorInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"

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
                // _MirrorTex: same view as this camera, reflected in the mirror plane, upright.
                half3 picture = SAMPLE_TEXTURE2D(_MirrorTex, sampler_MirrorTex, inputData.normalizedScreenSpaceUV).rgb;
                half3 r = reflect(-inputData.viewDirectionWS, inputData.normalWS);
                half3 probe = GlossyEnvironmentReflection(r, inputData.positionWS, 0, half(1.0), inputData.normalizedScreenSpaceUV);
                float2 border = min(input.uv, 1 - input.uv);
                half edge = 1 - smoothstep(0, max(_EdgeWidth, 0.0001), min(border.x, border.y));
                s.emission = lerp(probe, picture, _MirrorBlend) * lerp(_Tint.rgb, _EdgeColor.rgb, edge);
                half3 color = UniversalFragmentPBR(inputData, s).rgb; // adds lamp glints, Forward+ loop inside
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
            #include "Assets/Art/Shaders/MirrorInput.hlsl"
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
            #include "Assets/Art/Shaders/MirrorInput.hlsl"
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
            #include "Assets/Art/Shaders/MirrorInput.hlsl"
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
            #include "Assets/Art/Shaders/MirrorInput.hlsl"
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
            #include "Assets/Art/Shaders/MirrorInput.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ObjectMotionVectors.hlsl"
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
