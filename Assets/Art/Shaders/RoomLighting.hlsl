// Light loop shared by Lens, Cloth and Skin. Include after LitForwardPass.hlsl and after
// half3 RoomDirect(Light light, InputData inputData, SurfaceData s) is defined.
#ifndef ROOM_LIGHTING
#define ROOM_LIGHTING

half3 RoomDirectLights(inout InputData inputData, SurfaceData s, AmbientOcclusionFactor ao)
{
    half4 shadowMask = CalculateShadowMask(inputData);
    uint layers = GetMeshRenderingLayer();
    Light mainLight = GetMainLight(inputData, shadowMask, ao);
    MixRealtimeAndBakedGI(mainLight, inputData.normalWS, inputData.bakedGI);

    half3 sum = 0;
#ifdef _LIGHT_LAYERS
    if (IsMatchingLightLayer(mainLight.layerMask, layers))
#endif
    sum += RoomDirect(mainLight, inputData, s);

#if defined(_ADDITIONAL_LIGHTS)
    uint pixelLightCount = GetAdditionalLightsCount();
    #if USE_CLUSTER_LIGHT_LOOP
    // Extra directional lights are not in the clusters.
    [loop] for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); lightIndex++)
    {
        CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
        Light light = GetAdditionalLight(lightIndex, inputData, shadowMask, ao);
        #ifdef _LIGHT_LAYERS
        if (IsMatchingLightLayer(light.layerMask, layers))
        #endif
        sum += RoomDirect(light, inputData, s);
    }
    #endif
    LIGHT_LOOP_BEGIN(pixelLightCount)
        Light light = GetAdditionalLight(lightIndex, inputData, shadowMask, ao);
        #ifdef _LIGHT_LAYERS
        if (IsMatchingLightLayer(light.layerMask, layers))
        #endif
        sum += RoomDirect(light, inputData, s);
    LIGHT_LOOP_END
#endif
    return sum;
}

// Reflection probes (blended and box projected by URP), or the sky where no probe reaches.
half3 RoomReflection(InputData inputData, half perceptualRoughness)
{
    half3 r = reflect(-inputData.viewDirectionWS, inputData.normalWS);
    return GlossyEnvironmentReflection(r, inputData.positionWS, perceptualRoughness, half(1.0), inputData.normalizedScreenSpaceUV);
}
#endif
