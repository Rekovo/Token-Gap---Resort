Shader "Resort/Island Water"
{
    Properties
    {
        _Shallow ("Shallow Water", 2D) = "white" {}
        _Deep ("Deep Water", 2D) = "white" {}
        _Caustics ("Caustics", 2D) = "black" {}
        _Atlas ("Environment Atlas", 2D) = "black" {}
        _Shoreline ("Modeled Shore Distance", 2D) = "gray" {}
        _UseModeledShore ("Use Modeled Shore", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Name "Island Water"
            Tags { "LightMode"="UniversalForwardOnly" }

            HLSLPROGRAM
            #pragma vertex IslandVertex
            #pragma fragment Fragment
            #pragma multi_compile_fog

            #include "IslandSurface.hlsl"
            #include "IslandShoreline.hlsl"

            TEXTURE2D(_Shallow);  SAMPLER(sampler_Shallow);
            TEXTURE2D(_Deep);     SAMPLER(sampler_Deep);
            TEXTURE2D(_Caustics); SAMPLER(sampler_Caustics);
            TEXTURE2D(_Atlas);    SAMPLER(sampler_Atlas);

            CBUFFER_START(UnityPerMaterial)
                float _UseModeledShore;
            CBUFFER_END

            float WaterShoreDistance(float2 position)
            {
                if (_UseModeledShore < 0.5)
                    return ShoreDistance(position);

                return ModeledShoreDistance(position);
            }

            half3 Reef(half3 water, float2 p, float2 center, float2 size, float4 rect)
            {
                float2 uv = (p - center) / size + 0.5;
                float inside = step(0, uv.x) * step(0, uv.y) * step(uv.x, 1) * step(uv.y, 1);
                half4 rock = SAMPLE_TEXTURE2D(_Atlas, sampler_Atlas, rect.xy + saturate(uv) * rect.zw);
                return lerp(water, lerp(rock.rgb, water, 0.53), rock.a * inside * 0.75);
            }

            half4 Fragment(IslandVaryings input) : SV_Target
            {
                float2 p = input.positionWS.xz;
                float t = _Time.y;
                float shore = WaterShoreDistance(p);
                float dockMask = PalmhavenDockMask(p) * step(0.5, _UseModeledShore);
                float shallow = 1.0 - smoothstep(0.22, 4.65, shore);
                float2 flow = p + float2(sin(p.y * 0.53 + t * 0.55), cos(p.x * 0.51 - t * 0.47)) * 0.18;

                half3 deep = SAMPLE_TEXTURE2D(_Deep, sampler_Deep, IslandTile(flow * 0.16 + float2(t * 0.017, t * 0.011))).rgb;
                deep = lerp(half3(0.022, 0.25, 0.40), deep, 0.34);
                half3 nearWater = SAMPLE_TEXTURE2D(_Shallow, sampler_Shallow, IslandTile(flow * 0.235 - float2(t * 0.025, t * 0.015))).rgb;
                nearWater = lerp(half3(0.035, 0.63, 0.56), nearWater, 0.47);
                half3 color = lerp(deep, nearWater, shallow);
                half caustics = SAMPLE_TEXTURE2D(_Caustics, sampler_Caustics, IslandTile(p * 0.38 + float2(t * 0.023, -t * 0.018))).r;
                color += caustics * caustics * shallow * (1.0 - 0.75 * dockMask) * half3(0.055, 0.084, 0.071);

                // The selected atlas crops have shallow-water color painted around the rocks.
                color = Reef(color, p, float2(-10.2, -8.7), float2(2.35, 1.45), float4(0.400, 0.404, 0.119, 0.119));
                color = Reef(color, p, float2(8.35, -10.0), float2(2.65, 1.64), float4(0.561, 0.402, 0.094, 0.132));
                color = Reef(color, p, float2(-8.1, 10.1), float2(2.2, 1.4), float4(0.400, 0.404, 0.119, 0.119));

                float2 swash = ShoreSwash(p, shore, t) * (1.0 - dockMask);
                color = lerp(color, half3(0.74, 0.94, 0.91), saturate(swash.x + swash.y * 0.11));
                return half4(MixFog(color, input.fog), 1.0);
            }
            ENDHLSL
        }
    }
}
