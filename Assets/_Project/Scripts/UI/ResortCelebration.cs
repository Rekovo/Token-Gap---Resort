using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
internal sealed class ResortCelebration : MaskableGraphic
{
    private const float Duration = 1.8f;
    private static readonly Color32[] Palette =
    {
        new Color32(255, 195, 83, 255),
        new Color32(255, 119, 108, 255),
        new Color32(114, 238, 210, 255),
        new Color32(173, 166, 255, 255)
    };
    private float startedAt;

    internal static ResortCelebration Create(RectTransform parent)
    {
        RectTransform rect = ResortMenuStyle.Group("Celebration", parent, Vector2.zero, Vector2.zero, Vector2.zero);
        ResortMenuStyle.Stretch(rect);
        var effect = rect.gameObject.AddComponent<ResortCelebration>();
        effect.raycastTarget = false;
        effect.enabled = false;
        return effect;
    }

    internal void Play()
    {
        enabled = ResortTitleScreen.MenuMotionEnabled;
        if (!enabled) return;
        startedAt = Time.unscaledTime;
        SetVerticesDirty();
    }

    private void Update()
    {
        if (Time.unscaledTime - startedAt >= Duration)
        {
            enabled = false;
            return;
        }
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect bounds = rectTransform.rect;
        float elapsed = Time.unscaledTime - startedAt;
        for (int i = 0; i < 44; i++)
        {
            float delay = Mathf.Repeat(i * 0.173f, 0.27f);
            if (elapsed < delay) continue;

            float age = elapsed - delay;
            float fraction = i * 0.618f;
            float lane = Mathf.Repeat(fraction, 1f);
            float side = i % 2 == 0 ? -1f : 1f;
            float x = bounds.center.x + side * bounds.width * Mathf.Lerp(0.25f, 0.46f, lane);
            float y = bounds.yMax + 14f - bounds.height * (0.50f + lane * 0.45f) * age;
            x += Mathf.Sin(i + age * 4f) * (12f + lane * 18f);
            Color32 tint = Palette[i % Palette.Length];
            tint.a = (byte)(255f * (1f - Mathf.InverseLerp(1.05f, Duration, elapsed)));
            AddPiece(mesh, new Vector2(x, y), 3f + lane * 4f, 4f + lane * 5f, i + age * (2f + lane * 5f), tint);
        }
    }

    private static void AddPiece(VertexHelper mesh, Vector2 center, float halfWidth, float halfHeight, float angle, Color32 tint)
    {
        Vector2 across = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        Vector2 up = new Vector2(-across.y, across.x) * halfHeight;
        across *= halfWidth;
        int index = mesh.currentVertCount;
        mesh.AddVert(center - across - up, tint, Vector2.zero);
        mesh.AddVert(center - across + up, tint, Vector2.zero);
        mesh.AddVert(center + across + up, tint, Vector2.zero);
        mesh.AddVert(center + across - up, tint, Vector2.zero);
        mesh.AddTriangle(index, index + 1, index + 2);
        mesh.AddTriangle(index, index + 2, index + 3);
    }
}
