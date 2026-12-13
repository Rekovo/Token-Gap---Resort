#ifndef RESORT_ISLAND_SHORELINE_INCLUDED
#define RESORT_ISLAND_SHORELINE_INCLUDED

TEXTURE2D(_Shoreline); SAMPLER(sampler_Shoreline);

float ModeledShoreDistance(float2 position)
{
    // The Palmhaven distance texture covers 34 world units around the scene origin.
    float2 uv = position / 34.0 + 0.5;
    float2 clampedUV = saturate(uv);
    float distance = SAMPLE_TEXTURE2D(_Shoreline, sampler_Shoreline, clampedUV).r;
    return (distance - 0.5) * 14.0 + length((uv - clampedUV) * 34.0);
}

float PalmhavenDockMask(float2 position)
{
    // Cover the dock's deck and end posts, with a soft transition into the sea.
    float width = smoothstep(-1.60, -1.35, position.x)
        * (1.0 - smoothstep(1.95, 2.20, position.x));
    float alongDock = smoothstep(-14.15, -13.80, position.y)
        * (1.0 - smoothstep(-7.55, -7.25, position.y));
    return width * alongDock;
}

float2 ShoreSwash(float2 position, float shore, float time)
{
    float swell = 0.5 + 0.5 * sin(time * 1.65 + sin(dot(position, float2(0.61, 0.48))) * 0.48);
    float lace = sin(dot(position, float2(5.3, 4.1)) + time * 0.7)
        * sin(dot(position, float2(-3.1, 6.7)) - time * 0.56);
    float front = lerp(0.40, -0.46, swell) + lace * 0.055;
    float fromFront = shore - front;

    float lip = 1.0 - smoothstep(0.028, 0.15, abs(fromFront));
    float streaks = (1.0 - smoothstep(0.035, 0.14, abs(fromFront - 0.24 - lace * 0.08)))
        * smoothstep(-0.2, 0.7, lace);
    float foam = saturate(lip * (0.65 + lace * 0.2) + streaks * 0.33);
    float film = smoothstep(-0.06, 0.15, fromFront) * (1.0 - smoothstep(0.35, 0.68, fromFront));
    return float2(foam, film);
}

#endif
