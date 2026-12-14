Shader "Resort/Island Cards"
{
    Properties
    {
        _Atlas ("Environment Atlas", 2D) = "white" {}
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="AlphaTest" "RenderType"="TransparentCutout" }
        Cull Off

        Pass
        {
            Name "Island Cards"
            Tags { "LightMode"="UniversalForwardOnly" }

            HLSLPROGRAM
            #pragma vertex IslandVertex
            #pragma fragment Fragment
            #pragma multi_compile_fog
            #include "IslandSurface.hlsl"

            TEXTURE2D(_Atlas); SAMPLER(sampler_Atlas);

            half4 Fragment(IslandVaryings input) : SV_Target
            {
                half4 color = SAMPLE_TEXTURE2D(_Atlas, sampler_Atlas, input.uv);
                clip(color.a - 0.64);
                return half4(MixFog(color.rgb * half3(0.91, 0.95, 0.91), input.fog), 1.0);
            }
            ENDHLSL
        }
    }
}
