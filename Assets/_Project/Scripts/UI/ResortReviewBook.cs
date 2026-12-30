using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
internal sealed class ResortReviewBook : RawImage
{
    private const int Strips = 36;
    private const float FirstTurnDelay = 2.5f;
    private const float BetweenTurns = 6f;
    private const float TurnDuration = 1.9f;
    private const float PageWidth = 0.454f;
    private const float PageBottom = 0.105f;
    private const float PageTop = 0.925f;
    private static readonly Rect Island = new Rect(0.004f, 0.504f, 0.492f, 0.492f);
    private static readonly Rect Reviews = new Rect(0.504f, 0.504f, 0.492f, 0.492f);
    private static readonly Rect NextWave = new Rect(0.004f, 0.004f, 0.492f, 0.492f);
    private static readonly Rect ResortPlans = new Rect(0.504f, 0.004f, 0.492f, 0.492f);
    private RawImage leftPage;
    private RawImage rightPage;
    private bool motionEnabled;
    private bool showingPlans;
    private bool turning;
    private float nextTurn;
    private float turnStart;
    private float leafAngle;

    internal void Initialize(Texture pages, RawImage left, RawImage right, bool animate)
    {
        texture = pages;
        raycastTarget = false;
        leftPage = left;
        rightPage = right;
        leftPage.texture = rightPage.texture = pages;
        PlacePage(leftPage, 0.5f - PageWidth, 0.5f);
        PlacePage(rightPage, 0.5f, 0.5f + PageWidth);
        SetMotion(animate);
    }

    private static void PlacePage(RawImage page, float minX, float maxX)
    {
        RectTransform rect = page.rectTransform;
        rect.anchorMin = new Vector2(minX, PageBottom);
        rect.anchorMax = new Vector2(maxX, PageTop);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    internal void SetMotion(bool enabled)
    {
        motionEnabled = enabled;
        turning = false;
        ShowSpread();
        nextTurn = Time.unscaledTime + FirstTurnDelay;
        SetVerticesDirty();
    }

    internal void RequestTurn()
    {
        if (turning) return;
        if (!motionEnabled)
        {
            ShowOtherPage();
            return;
        }

        turning = true;
        turnStart = Time.unscaledTime;
        // Keep the current left page under the leaf and reveal the next right page as it lifts.
        rightPage.uvRect = showingPlans ? Reviews : ResortPlans;
        leafAngle = 0f;
        SetVerticesDirty();
    }

    private void Update()
    {
        if (!motionEnabled) return;
        float now = Time.unscaledTime;
        if (!turning)
        {
            if (now >= nextTurn) RequestTurn();
            return;
        }

        float progress = (now - turnStart) / TurnDuration;
        if (progress >= 1f)
        {
            turning = false;
            ShowOtherPage();
            nextTurn = now + BetweenTurns;
        }
        else
        {
            leafAngle = Mathf.SmoothStep(0f, 1f, progress);
        }
        SetVerticesDirty();
    }

    private void ShowOtherPage()
    {
        showingPlans = !showingPlans;
        ShowSpread();
    }

    private void ShowSpread()
    {
        leftPage.uvRect = showingPlans ? NextWave : Island;
        rightPage.uvRect = showingPlans ? ResortPlans : Reviews;
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        if (!turning) return;

        Rect rect = rectTransform.rect;
        float turnAngle = leafAngle * Mathf.PI;
        float bend = Mathf.Sin(turnAngle);
        Rect face = showingPlans ? ResortPlans : Reviews;
        Rect back = showingPlans ? Island : NextWave;
        const float stripWidth = 1f / Strips;
        Vector2 edge = Vector2.zero;
        for (int step = 0; step < Strips; step++)
        {
            float u = step * stripWidth;
            // Each equal-length strip rotates a little farther out toward the tip.
            float tangent = turnAngle + 0.92f * bend * (u + 0.5f * stripWidth - 0.18f);
            float across = Mathf.Cos(tangent);
            Vector2 next = edge + new Vector2(across, Mathf.Sin(tangent)) * stripWidth;
            bool showBack = across < 0f;
            Rect art = showBack ? back : face;
            int first = mesh.currentVertCount;
            AddEdge(mesh, rect, edge, bend, art, showBack ? 1f - u : u);
            AddEdge(mesh, rect, next, bend, art, showBack ? 1f - u - stripWidth : u + stripWidth);
            mesh.AddTriangle(first, first + 1, first + 3);
            mesh.AddTriangle(first, first + 3, first + 2);
            edge = next;
        }
    }

    private void AddEdge(VertexHelper mesh, Rect rect, Vector2 edge, float bend, Rect art, float u)
    {
        float lift = Mathf.Max(0f, edge.y);
        float shade = 1f - bend * 0.08f - 0.19f * lift;
        Color tint = new Color(shade, shade, shade * (1f - 0.04f * bend), color.a);
        float uvX = Mathf.Lerp(art.xMin, art.xMax, u);
        float x = 0.5f + PageWidth * edge.x;
        mesh.AddVert(Point(rect, x, PageBottom + lift * 0.29f), tint, new Vector2(uvX, art.yMin));
        mesh.AddVert(Point(rect, x, PageTop + lift * 0.19f), tint, new Vector2(uvX, art.yMax));
    }

    private static Vector2 Point(Rect rect, float x, float y) =>
        new Vector2(rect.xMin + rect.width * x, rect.yMin + rect.height * y);
}
