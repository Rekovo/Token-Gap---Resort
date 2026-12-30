using TMPro;
using UnityEngine;
using UnityEngine.UI;

internal sealed class BuildingUpgradeReveal
{
    private readonly RectTransform root;
    private readonly RectTransform banner;
    private readonly CanvasGroup bannerVisibility;
    private readonly WaveResultStarGraphic[] sparks;
    private readonly Camera islandCamera;
    private readonly Camera canvasCamera;
    private readonly Bounds buildingBounds;

    internal BuildingUpgradeReveal(RectTransform canvas, BuildingSlot building, Camera camera, int seats, bool animate)
    {
        islandCamera = camera;
        buildingBounds = building.UpgradeBounds;
        Canvas gameCanvas = canvas.GetComponentInParent<Canvas>();
        canvasCamera = gameCanvas != null && gameCanvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? gameCanvas.worldCamera : null;
        root = ResortMenuStyle.Group("Building upgrade reveal", canvas, Vector2.one * 0.5f,
            Vector2.zero, Vector2.zero);
        ResortMenuStyle.Stretch(root);
        Image inputShield = root.gameObject.AddComponent<Image>();
        inputShield.color = Color.clear;
        inputShield.raycastTarget = true;

        sparks = new WaveResultStarGraphic[animate ? 8 : 0];
        for (int i = 0; i < sparks.Length; i++)
        {
            RectTransform rect = ResortMenuStyle.Group("Upgrade sparkle", root, Vector2.one * 0.5f,
                Vector2.zero, new Vector2(26f, 26f));
            var sparkle = rect.gameObject.AddComponent<WaveResultStarGraphic>();
            sparkle.raycastTarget = false;
            sparks[i] = sparkle;
        }

        banner = ResortMenuStyle.Group("Upgraded building", root, Vector2.one * 0.5f,
            Vector2.zero, new Vector2(370f, 84f));
        bannerVisibility = banner.gameObject.AddComponent<CanvasGroup>();
        ResortMenuStyle.Plate(banner, ResortMenuStyle.Cream);
        TMP_Text name = WaveNeedRowUI.CreateText("Building", banner, new Vector2(0f, 14f),
            new Vector2(340f, 34f), 25f, TextAlignmentOptions.Center);
        name.text = WorkerManagementPanelUI.DisplayName(building) + " upgraded";
        name.color = ResortMenuStyle.Ink;
        name.fontStyle = FontStyles.Bold;
        TMP_Text level = WaveNeedRowUI.CreateText("Level and capacity", banner, new Vector2(0f, -17f),
            new Vector2(340f, 25f), 20f, TextAlignmentOptions.Center);
        level.text = $"Level {building.Level}  ·  {seats:N0} service seats";
        level.color = ResortMenuStyle.Success;
    }

    internal void Draw(float elapsed, float duration, bool animate)
    {
        Vector2 center = ToCanvas(buildingBounds.center);
        Vector2 roof = ToCanvas(new Vector3(buildingBounds.center.x, buildingBounds.max.y, buildingBounds.center.z));
        Rect viewport = ResortMenuStyle.SafeBounds(root);
        float bannerScale = Mathf.Clamp((viewport.width - 32f) / banner.rect.width, 0.1f, 1f);
        banner.localScale = Vector3.one * bannerScale;
        float halfWidth = banner.rect.width * bannerScale * 0.5f;
        float offset = animate ? Mathf.SmoothStep(16f, 0f, elapsed / 0.28f) : 0f;
        banner.anchoredPosition = new Vector2(
            Mathf.Clamp(roof.x, viewport.xMin + halfWidth, viewport.xMax - halfWidth),
            Mathf.Clamp(Mathf.Max(roof.y, center.y) + 60f - offset, viewport.yMin + 140f, viewport.yMax - 138f));
        bannerVisibility.alpha = !animate ? 1f
            : Mathf.Clamp01(elapsed / 0.16f) * Mathf.Clamp01((duration - elapsed) / 0.25f);

        float radius = Mathf.Clamp(Mathf.Abs(roof.y - center.y) * 1.7f + 32f, 48f, 112f);
        for (int i = 0; i < sparks.Length; i++)
        {
            float life = Mathf.Clamp01((elapsed - i % 3 * 0.07f) / 0.9f);
            float angle = i * (Mathf.PI * 2f / sparks.Length) + 0.32f;
            Vector2 spread = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * 0.66f);
            RectTransform star = sparks[i].rectTransform;
            star.anchoredPosition = center + spread * Mathf.Lerp(radius * 0.55f, radius * 1.32f, life)
                + Vector2.up * (life * 35f);
            star.localRotation = Quaternion.Euler(0f, 0f, i * 19f + life * 48f);
            star.localScale = Vector3.one * Mathf.Lerp(1f, 0.35f, life);
            Color tint = i % 2 == 0 ? new Color32(255, 202, 81, 255) : new Color32(255, 247, 211, 255);
            tint.a = Mathf.Sin(life * Mathf.PI);
            sparks[i].color = tint;
        }
    }

    internal void Close() => Object.Destroy(root.gameObject);

    private Vector2 ToCanvas(Vector3 worldPoint)
    {
        if (islandCamera == null) return Vector2.zero;
        Vector3 screenPoint = islandCamera.WorldToScreenPoint(worldPoint);
        if (screenPoint.z <= 0f) return Vector2.zero;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screenPoint, canvasCamera, out Vector2 position);
        return position;
    }
}
