Shader "Resort/Palmhaven Paving"
{
    Properties
    {
        _Paving ("Stone Paving", 2D) = "white" {}
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Name "Paving"
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex IslandVertex
            #pragma fragment Fragment
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "IslandSurface.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_Paving); SAMPLER(sampler_Paving);

            half4 Fragment(IslandVaryings input) : SV_Target
            {
                half3 stone = SAMPLE_TEXTURE2D(_Paving, sampler_Paving, IslandTile(input.positionWS.xz * 0.77)).rgb;
                stone = lerp(half3(0.72, 0.56, 0.43), stone, 0.42);
                Light sun = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                stone *= lerp(0.78, 1.0, sun.shadowAttenuation);
                float side = 1.0 - smoothstep(0.79, 1.0, abs(input.uv.x * 2.0 - 1.0));
                float ends = smoothstep(0, 0.13, input.uv.y) * (1.0 - smoothstep(0.85, 1, input.uv.y));
                return half4(MixFog(stone, input.fog), side * ends);
            }
            ENDHLSL
        }
    }
}
