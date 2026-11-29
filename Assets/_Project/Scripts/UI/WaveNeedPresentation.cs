using UnityEngine;

/// <summary>Shared names and colors for wave need displays.</summary>
public static class WaveNeedPresentation
{
    public static readonly ResortNeed[] StableOrder =
    {
        ResortNeed.Rooms,
        ResortNeed.Drinks,
        ResortNeed.Food,
        ResortNeed.Relax,
        ResortNeed.OceanView
    };

    public static string NameFor(ResortNeed need)
    {
        switch (need)
        {
            case ResortNeed.Rooms: return "Rooms";
            case ResortNeed.Drinks: return "Drinks";
            case ResortNeed.Food: return "Food";
            case ResortNeed.Relax: return "Relax";
            case ResortNeed.OceanView: return "Ocean View";
            default: return need.ToString();
        }
    }

    public static Color ColorFor(ResortNeed need)
    {
        switch (need)
        {
            case ResortNeed.Rooms: return new Color(0.48f, 0.86f, 0.75f);
            case ResortNeed.Drinks: return new Color(0.45f, 0.79f, 0.96f);
            case ResortNeed.Food: return new Color(1f, 0.72f, 0.45f);
            case ResortNeed.Relax: return new Color(0.67f, 0.86f, 0.56f);
            case ResortNeed.OceanView: return new Color(1f, 0.83f, 0.43f);
            default: return Color.white;
        }
    }

    public static string QueueArrow(int direction) => direction > 0 ? "↑" : direction < 0 ? "↓" : string.Empty;

    public static Color QueueTrendColor(int direction) => direction > 0
        ? new Color(1f, 0.70f, 0.42f) : new Color(0.48f, 0.91f, 0.80f);
}

/// <summary>Presentation-only net queue trend, sampled to avoid frame-by-frame direction flicker.</summary>
public sealed class QueueTrendPresentation
{
    private const float SampleSeconds = 0.5f;
    private const float HoldSeconds = 1.25f;
    private int sampledWaiting;
    private int direction;
    private float nextSampleAt;
    private float visibleUntil;
    private bool initialized;

    public int Direction => Time.unscaledTime < visibleUntil ? direction : 0;

    public void Reset()
    {
        sampledWaiting = 0;
        direction = 0;
        nextSampleAt = 0f;
        visibleUntil = 0f;
        initialized = false;
    }

    public void Observe(int waiting)
    {
        float now = Time.unscaledTime;
        if (!initialized)
        {
            initialized = true;
            sampledWaiting = Mathf.Max(0, waiting);
            nextSampleAt = now + SampleSeconds;
        }
        if (waiting <= 0)
        {
            sampledWaiting = 0;
            direction = 0;
            visibleUntil = 0f;
            nextSampleAt = now + SampleSeconds;
            return;
        }
        if (now < nextSampleAt) return;
        int change = waiting - sampledWaiting;
        sampledWaiting = waiting;
        nextSampleAt = now + SampleSeconds;
        if (change != 0)
        {
            direction = change > 0 ? 1 : -1;
            visibleUntil = now + HoldSeconds;
        }
        else if (now >= visibleUntil) direction = 0;
    }
}
