Shader "Resort/Island Ground"
{
    Properties
    {
        _Grass ("Grass", 2D) = "white" {}
        _Sand ("Dry Sand", 2D) = "white" {}
        _WetSand ("Wet Sand", 2D) = "white" {}
        _Paving ("Stone Paving", 2D) = "white" {}
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Name "Island Ground"
            Tags { "LightMode"="UniversalForwardOnly" }

            HLSLPROGRAM
            #pragma vertex IslandVertex
            #pragma fragment Fragment
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH

            #include "IslandSurface.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_Grass);   SAMPLER(sampler_Grass);
            TEXTURE2D(_Sand);    SAMPLER(sampler_Sand);
            TEXTURE2D(_WetSand); SAMPLER(sampler_WetSand);
            TEXTURE2D(_Paving);  SAMPLER(sampler_Paving);

            float SegmentDistance(float2 p, float2 start, float2 end)
            {
                float2 delta = end - start;
                return length(p - start - delta * saturate(dot(p - start, delta) / dot(delta, delta)));
            }

            half4 Fragment(IslandVaryings input) : SV_Target
            {
                float2 p = input.positionWS.xz;
                float shore = ShoreDistance(p);
                float variation = sin(p.x * 2.7 + p.y) * sin(p.y * 2.1 - p.x) * 0.16;
                half grassDetail = SAMPLE_TEXTURE2D(_Grass, sampler_Grass, IslandTile(p * 0.29)).g;
                // Match the warm olive lawn baked into the building bases.
                half3 grass = half3(0.27, 0.315, 0.06) * lerp(0.60, 1.38, grassDetail);
                half3 sand = SAMPLE_TEXTURE2D(_Sand, sampler_Sand, IslandTile(p * 0.24)).rgb;
                half3 wet = SAMPLE_TEXTURE2D(_WetSand, sampler_WetSand, IslandTile(p * 0.25)).rgb;
                sand = lerp(half3(0.77, 0.56, 0.31), sand, 0.66);
                half3 color = lerp(grass, sand, smoothstep(-2.45, -1.6, shore + variation));
                color = lerp(color, lerp(sand, wet, 0.44), smoothstep(-0.57, -0.07, shore));

                // Ground-level paving leads from the boat and splits toward the existing plots.
                float2 hub = float2(-0.55, -1.5);
                float2 approach = float2(0.64, -6.20);
                float path = SegmentDistance(p, float2(0.6, -12.0), float2(0.92, -8.8));
                path = min(path, SegmentDistance(p, float2(0.92, -8.8), approach));
                path = min(path, SegmentDistance(p, approach, float2(-0.22, -3.7)));
                path = min(path, SegmentDistance(p, float2(-0.22, -3.7), hub));
                path = min(path, SegmentDistance(p, hub, float2(-0.17, 1.15)));
                path = min(path, SegmentDistance(p, float2(-0.17, 1.15), float2(0.8, 3.95)));
                path = min(path, SegmentDistance(p, hub, float2(-2.87, -0.02)));
                path = min(path, SegmentDistance(p, float2(-2.87, -0.02), float2(-4.4, 2.65)));
                float2 beachBarBend = float2(4.65, -1.25);
                path = min(path, SegmentDistance(p, hub, float2(2.16, -1.20)));
                path = min(path, SegmentDistance(p, float2(2.16, -1.20), beachBarBend));
                path = min(path, SegmentDistance(p, beachBarBend, float2(6.46, -0.47)));
                path = min(path, SegmentDistance(p, approach, float2(2.97, -5.35)));
                path = min(path, SegmentDistance(p, float2(2.97, -5.35), float2(5.02, -6.10)));
                path = min(path, SegmentDistance(p, float2(-0.08, -4.3), float2(-2.7, -4.44)));
                path = min(path, SegmentDistance(p, float2(-2.7, -4.44), float2(-4.9, -3.55)));
                path = min(path, length(p - hub) - 0.38);
                half3 stone = SAMPLE_TEXTURE2D(_Paving, sampler_Paving, IslandTile(p * 0.85)).rgb;
                color *= lerp(0.88, 1.0, smoothstep(0.47, 0.62, path));
                color = lerp(color, stone * 0.87, 1.0 - smoothstep(0.39, 0.48, path + variation * 0.2));

                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN) && !defined(_SURFACE_TYPE_TRANSPARENT)
                    float4 shadowCoord = ComputeScreenPos(TransformWorldToHClip(input.positionWS));
                #else
                    float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                #endif
                Light sun = GetMainLight(shadowCoord);
                color *= lerp(0.69, 1.0, sun.shadowAttenuation);
                return half4(MixFog(color, input.fog), 1.0);
            }
            ENDHLSL
        }
    }
}
