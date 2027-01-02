Shader "UnityRoom/Lens"
{
    Properties
    {
        _TintColor("Sun tint (A = density, 0 = clear)", Color) = (0.1, 0.09, 0.08, 0)
        _Gradient("Gradient amount", Range(0, 1)) = 0
        _GradientStart("Gradient clear below uv.y", Range(0, 1)) = 0.2
        _GradientEnd("Gradient full above uv.y", Range(0, 1)) = 0.9
        _CoatColorA("Coating face on", Color) = (0.45, 1, 0.6, 1)
        _CoatColorB("Coating at an angle", Color) = (0.75, 0.45, 1, 1)
        _CoatStrength("Coating colour strength", Range(0, 1)) = 0.7
        _Reflectance("Reflectance face on", Range(0, 0.2)) = 0.03
        _Smoothness("Smoothness", Range(0, 1)) = 0.97
        [HideInInspector] _BaseMap("Unused, UV scale only", 2D) = "white" {}
        [HideInInspector] _Surface("Surface", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "UniversalMaterialType" = "Lit" "IgnoreProjector" = "True" "RenderType" = "Transparent" "Queue" = "Transparent" }
        LOD 300

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha, One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex LitPassVertex
            #pragma fragment RoomFragment
            #include_with_pragmas "Assets/Art/Shaders/RoomPragmas.hlsl"
            #include "Assets/Art/Shaders/LensInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"

            half3 LensFresnel(float cosTheta)
            {
                // Coating leaves a green rest reflection face on, purple at an angle, white at grazing.
                float e = 1 - saturate(cosTheta);
                half3 coat = lerp(_CoatColorA.rgb, _CoatColorB.rgb, smoothstep(0.1, 0.6, e));
                half3 f0 = _Reflectance * lerp(half3(1, 1, 1), coat, _CoatStrength);
                return F_Schlick(f0, saturate(cosTheta));
            }

            half3 RoomDirect(Light light, InputData inputData, SurfaceData s)
            {
                float3 h = SafeNormalize(float3(light.direction) + float3(inputData.viewDirectionWS));
                float ndl = dot(inputData.normalWS, light.direction);
                float ndv = max(dot(inputData.normalWS, inputData.viewDirectionWS), 0.001);
                float ndh = saturate(dot(inputData.normalWS, h));
                float ldh = saturate(dot(light.direction, h));
                half3 radiance = light.color * (light.distanceAttenuation * light.shadowAttenuation);
                float l = saturate(ndl);
                float r = max(PerceptualSmoothnessToRoughness(s.smoothness), 0.02);
                return radiance * LensFresnel(ldh) * (PI * DV_SmithJointGGX(ndh, l, ndv, r) * l);
            }

            #include "Assets/Art/Shaders/RoomLighting.hlsl"

            half4 RoomFragment(Varyings input, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target0
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            #ifdef LOD_FADE_CROSSFADE
                LODFadeCrossFade(input.positionCS);
            #endif
                input.normalWS *= IS_FRONT_VFACE(face, 1.0, -1.0);
                SurfaceData s;
                InitializeStandardLitSurfaceData(input.uv, s);
                InputData inputData;
                InitializeInputData(input, s.normalTS, inputData);
                InitializeBakedGIData(input, inputData);

                AmbientOcclusionFactor ao = CreateAmbientOcclusionFactor(inputData, s);
                half3 color = RoomDirectLights(inputData, s, ao);
                half3 f = LensFresnel(dot(inputData.normalWS, inputData.viewDirectionWS));
                color += RoomReflection(inputData, 1 - s.smoothness) * f;
                color += inputData.bakedGI * s.albedo * s.alpha;

                // Premultiplied blend: reflections stay bright on clear glass.
                half alpha = 1 - (1 - s.alpha) * (1 - Max3(f.r, f.g, f.b));
                half3 fogged = MixFog(color, inputData.fogCoord);
                // Fog colour must only cover what the lens covers.
                fogged = lerp(fogged, color, 1 - alpha);
                return half4(fogged, alpha);
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
