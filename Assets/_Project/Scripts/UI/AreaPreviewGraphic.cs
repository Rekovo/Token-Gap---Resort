using UnityEngine;
using UnityEngine.UI;

/// <summary>Compact illustrated previews for the two authored 3D service sites.</summary>
public sealed class AreaPreviewGraphic : MaskableGraphic
{
    private bool pool = true;

    public void SetBuilding(bool showPool, Color tint)
    {
        pool = showPool;
        color = tint;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect r = GetPixelAdjustedRect();
        Quad(vh, r.xMin, r.yMin, r.xMax, r.yMax, new Color(0.13f, 0.29f, 0.27f));
        if (pool)
        {
            // Sand deck, white coping, water and ladder read as a pool at small sizes.
            Quad(vh, r.xMin + 14f, r.yMin + 17f, r.xMax - 14f, r.yMax - 17f,
                new Color(0.81f, 0.70f, 0.52f));
            Quad(vh, r.xMin + 28f, r.yMin + 31f, r.xMax - 28f, r.yMax - 31f,
                new Color(0.95f, 0.93f, 0.81f));
            Quad(vh, r.xMin + 36f, r.yMin + 39f, r.xMax - 36f, r.yMax - 39f,
                new Color(0.16f, 0.65f, 0.78f));
            for (int i = 0; i < 3; i++)
                Quad(vh, r.xMin + 49f, r.yMin + 57f + i * 31f,
                    r.xMax - 53f, r.yMin + 61f + i * 31f,
                    new Color(0.52f, 0.86f, 0.88f));
            Color rail = new Color(0.96f, 0.96f, 0.89f);
            Quad(vh, r.xMax - 48f, r.yMin + 43f, r.xMax - 45f, r.yMin + 77f, rail);
            Quad(vh, r.xMax - 58f, r.yMin + 43f, r.xMax - 55f, r.yMin + 77f, rail);
            Quad(vh, r.xMax - 57f, r.yMin + 51f, r.xMax - 46f, r.yMin + 54f, rail);
            Quad(vh, r.xMax - 57f, r.yMin + 65f, r.xMax - 46f, r.yMin + 68f, rail);
            Quad(vh, r.xMin + 27f, r.yMax - 27f, r.xMin + 54f, r.yMax - 22f,
                new Color(0.96f, 0.91f, 0.78f));
            Quad(vh, r.xMax - 54f, r.yMax - 27f, r.xMax - 27f, r.yMax - 22f,
                new Color(0.96f, 0.91f, 0.78f));
        }
        else
        {
            Quad(vh, r.xMin + 10f, r.yMin + 17f, r.xMax - 10f, r.yMax - 16f,
                new Color(0.70f, 0.68f, 0.50f));
            Quad(vh, r.xMin + 10f, r.yMin + 17f, r.xMax - 10f, r.yMin + 31f,
                new Color(0.24f, 0.57f, 0.64f));
            House(vh, r.xMin + 42f, r.yMin + 42f, 53f);
            House(vh, r.xMin + 129f, r.yMin + 47f, 54f);
            Quad(vh, r.xMin + 50f, r.yMin + 36f, r.xMin + 87f, r.yMin + 42f,
                new Color(0.60f, 0.40f, 0.27f));
            Quad(vh, r.xMin + 137f, r.yMin + 41f, r.xMin + 175f, r.yMin + 47f,
                new Color(0.60f, 0.40f, 0.27f));
        }
    }

    private static void House(VertexHelper vh, float x, float y, float width)
    {
        Quad(vh, x, y, x + width, y + 61f, new Color(0.83f, 0.67f, 0.47f));
        Triangle(vh, new Vector2(x - 9f, y + 61f), new Vector2(x + width * 0.5f, y + 103f),
            new Vector2(x + width + 9f, y + 61f), new Color(0.43f, 0.29f, 0.24f));
        Quad(vh, x + width * 0.38f, y, x + width * 0.68f, y + 35f,
            new Color(0.21f, 0.38f, 0.39f));
        Quad(vh, x + 7f, y + 29f, x + 19f, y + 45f, new Color(0.27f, 0.66f, 0.72f));
        Quad(vh, x + width - 18f, y + 29f, x + width - 6f, y + 45f,
            new Color(0.27f, 0.66f, 0.72f));
    }

    private static void Quad(VertexHelper vh, float x0, float y0, float x1, float y1, Color tint)
    {
        int i = vh.currentVertCount;
        vh.AddVert(new Vector2(x0, y0), tint, Vector2.zero);
        vh.AddVert(new Vector2(x0, y1), tint, Vector2.zero);
        vh.AddVert(new Vector2(x1, y1), tint, Vector2.zero);
        vh.AddVert(new Vector2(x1, y0), tint, Vector2.zero);
        vh.AddTriangle(i, i + 1, i + 2);
        vh.AddTriangle(i, i + 2, i + 3);
    }

    private static void Triangle(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Color tint)
    {
        int i = vh.currentVertCount;
        vh.AddVert(a, tint, Vector2.zero);
        vh.AddVert(b, tint, Vector2.zero);
        vh.AddVert(c, tint, Vector2.zero);
        vh.AddTriangle(i, i + 1, i + 2);
    }
}
