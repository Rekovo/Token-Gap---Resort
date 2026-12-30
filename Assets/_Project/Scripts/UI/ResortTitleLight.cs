using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
internal sealed class ResortTitleLight : MaskableGraphic
{
    private float time;
    private bool moving;

    internal void SetMotion(bool enabled)
    {
        moving = enabled;
        SetVerticesDirty();
    }

    internal void SetTime(float seconds)
    {
        if (Mathf.Approximately(time, seconds)) return;
        time = seconds;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect rect = rectTransform.rect;
        AddWindowLight(mesh, rect);
        if (!moving) return;

        AddBirds(mesh, rect);
        for (int i = 0; i < 9; i++)
        {
            float phase = time * (0.078f + 0.008f * i) + i * 0.261f;
            float life = Mathf.Repeat(phase, 1f);
            float x = Mathf.Repeat(i * 0.367f, 1f) * 0.88f + 0.06f;
            float y = 0.08f + 0.84f * life;
            x += 0.029f * Mathf.Sin(time * 0.42f + i);
            var position = new Vector2(rect.xMin + rect.width * x, rect.yMin + rect.height * y);
            float radius = Mathf.Lerp(2.2f, 5.2f, Mathf.Repeat(i * 0.281f, 1f));
            byte alpha = (byte)(138f * Mathf.Sin(life * Mathf.PI));
            AddMote(mesh, position, radius, alpha);
        }
    }

    private static void AddWindowLight(VertexHelper mesh, Rect rect)
    {
        var warm = new Color32(255, 213, 147, 30);
        var warmClear = new Color32(255, 213, 147, 0);
        AddQuad(mesh, Point(rect, 0f, 0f), Point(rect, 0f, 0.21f),
            Point(rect, 1f, 0.21f), Point(rect, 1f, 0f), warm, warmClear, warmClear, warm);
        AddReflection(mesh, rect, 0.21f, 0.12f, 0.18f, 21);
        AddReflection(mesh, rect, 0.29f, 0.12f, 0.035f, 13);
        AddReflection(mesh, rect, 0.82f, 0.10f, 0.12f, 12);
    }

    private static void AddReflection(VertexHelper mesh, Rect rect, float x, float lean, float width, byte alpha)
    {
        var clear = new Color32(242, 250, 255, 0);
        var glass = new Color32(242, 250, 255, alpha);
        Vector2 bottom = Point(rect, x - lean, 0f);
        Vector2 top = Point(rect, x + lean, 1f);
        Vector2 halfWidth = Vector2.right * (rect.width * width * 0.5f);
        AddQuad(mesh, bottom - halfWidth, top - halfWidth, top, bottom, clear, clear, glass, glass);
        AddQuad(mesh, bottom, top, top + halfWidth, bottom + halfWidth, glass, glass, clear, clear);
    }

    private void AddBirds(VertexHelper mesh, Rect rect)
    {
        const float passDuration = 11f;
        const float interval = 23f;
        for (int i = 0; i < 3; i++)
        {
            float elapsed = time - 1f - i * 0.72f;
            if (elapsed < 0f) continue;
            float flightTime = Mathf.Repeat(elapsed, interval);
            if (flightTime >= passDuration) continue;

            float progress = flightTime / passDuration;
            float fade = Mathf.Clamp01(progress * 7f) * Mathf.Clamp01((1f - progress) * 7f);
            float flap = Mathf.Sin(flightTime * 5.2f + i * 1.65f);
            float altitude = 0.78f - i * 0.036f + 0.045f * Mathf.Sin(progress * Mathf.PI);
            Vector2 bird = Point(rect, Mathf.Lerp(0.06f, 0.95f, progress), altitude);
            float span = Mathf.Min(rect.width, rect.height) * (0.015f - i * 0.0015f);
            AddWing(mesh, bird, span, 0.28f + flap * 0.58f, -1f, new Color32(36, 76, 80, (byte)(176f * fade)));
            AddWing(mesh, bird, span * 0.87f, 0.28f + flap * 0.58f, 1f, new Color32(36, 76, 80, (byte)(158f * fade)));
        }
    }

    private static void AddWing(VertexHelper mesh, Vector2 center, float span, float bend, float side, Color32 tint)
    {
        Vector2 tip = center + new Vector2(span * side, span * (bend + 0.1f * side));
        Vector2 elbow = center + new Vector2(span * side * 0.49f, span * (bend * 0.5f + 0.19f));
        Vector2 root = center + Vector2.down * (span * 0.15f);
        int start = mesh.currentVertCount;
        mesh.AddVert(center, tint, Vector2.zero);
        mesh.AddVert(elbow, tint, Vector2.zero);
        mesh.AddVert(tip, tint, Vector2.zero);
        mesh.AddVert(root, tint, Vector2.zero);
        mesh.AddTriangle(start, start + 1, start + 3);
        mesh.AddTriangle(start + 1, start + 2, start + 3);
    }

    private static void AddQuad(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, Vector2 d,
        Color32 colorA, Color32 colorB, Color32 colorC, Color32 colorD)
    {
        int start = mesh.currentVertCount;
        mesh.AddVert(a, colorA, Vector2.zero);
        mesh.AddVert(b, colorB, Vector2.zero);
        mesh.AddVert(c, colorC, Vector2.zero);
        mesh.AddVert(d, colorD, Vector2.zero);
        mesh.AddTriangle(start, start + 1, start + 2);
        mesh.AddTriangle(start, start + 2, start + 3);
    }

    private static Vector2 Point(Rect rect, float x, float y) =>
        new Vector2(rect.xMin + rect.width * x, rect.yMin + rect.height * y);

    private static void AddMote(VertexHelper mesh, Vector2 center, float radius, byte alpha)
    {
        var core = new Color32(255, 232, 173, alpha);
        var edge = new Color32(255, 232, 173, 0);
        const int sides = 8;
        int offset = mesh.currentVertCount;
        mesh.AddVert(center, core, Vector2.zero);
        for (int i = 0; i < sides; i++)
        {
            float angle = Mathf.PI * 2f * i / sides;
            var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            mesh.AddVert(center + direction * radius, edge, Vector2.zero);
            mesh.AddTriangle(offset, offset + 1 + i, offset + 1 + (i + 1) % sides);
        }
    }
}
