Shader "Resort/Palmhaven Swash"
{
    Properties
    {
        _Shoreline ("Modeled Shore Distance", 2D) = "gray" {}
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Name "Beach Swash"
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex BeachVertex
            #pragma fragment Fragment
            #pragma multi_compile_fog
            #include "IslandSurface.hlsl"
            #include "IslandShoreline.hlsl"

            struct BeachVaryings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half fog : TEXCOORD2;
            };

            BeachVaryings BeachVertex(float3 positionOS : POSITION, float3 normalOS : NORMAL)
            {
                BeachVaryings output;
                output.positionWS = TransformObjectToWorld(positionOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(normalOS);
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Fragment(BeachVaryings input) : SV_Target
            {
                float2 position = input.positionWS.xz;
                float shore = ModeledShoreDistance(position);
                // Skip the high terrain and sides of rocks. Leave the dock boards dry.
                float heightMask = 1.0 - smoothstep(0.035, 0.17, input.positionWS.y);
                float slopeMask = smoothstep(0.34, 0.67, normalize(input.normalWS).y);
                float beachMask = heightMask * slopeMask * (1.0 - PalmhavenDockMask(position))
                    * (1.0 - smoothstep(0.035, 0.23, shore));
                clip(beachMask - 0.015);

                float2 swash = ShoreSwash(position, shore, _Time.y);
                float foam = swash.x * 0.83;
                float film = swash.y * 0.25;
                float opacity = saturate(foam + film);
                half3 wetSand = half3(0.29, 0.63, 0.60);
                half3 foamColor = half3(0.83, 0.96, 0.94);
                half3 color = lerp(wetSand, foamColor, foam / max(opacity, 0.001));
                return half4(MixFog(color, input.fog), opacity * beachMask);
            }
            ENDHLSL
        }
    }
}
