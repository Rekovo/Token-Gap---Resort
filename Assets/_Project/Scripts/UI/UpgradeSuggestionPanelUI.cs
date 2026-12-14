using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Optional post-wave upgrade offer; purchases remain in Worker Management.</summary>
public sealed class UpgradeSuggestionPanelUI : MonoBehaviour
{
    private const float CardWidth = 920f;
    private const float CardHeight = 660f;
    private GuestWaveController controller;
    private Action upgradeNow;
    private Action later;
    private WaveUpgradeRecommendation recommendation;
    private RectTransform card;
    private TMP_Text buildingName;
    private TMP_Text levels;
    private TMP_Text capacity;
    private TMP_Text cost;
    private TMP_Text reason;
    private TMP_Text affordability;
    private Button upgradeButton;
    private Button laterButton;
    private bool actionPending;

    public bool IsShowing => gameObject.activeSelf;
    public string RecommendedBuildingKey => recommendation?.BuildingKey;

    public void Initialize(GuestWaveController waves, Action onUpgradeNow, Action onLater)
    {
        controller = waves;
        upgradeNow = onUpgradeNow;
        later = onLater;
        BuildUI();
    }

    public void Show(WaveUpgradeRecommendation offer)
    {
        if (offer == null) return;
        recommendation = offer;
        actionPending = false;
        buildingName.text = offer.BuildingName.ToUpperInvariant();
        levels.text = $"LEVEL {offer.CurrentLevel}  →  LEVEL {offer.NextLevel}";
        capacity.text = $"{offer.CurrentCapacity}  →  {offer.NextCapacity} SERVICE PLACES  (+{offer.NextCapacity - offer.CurrentCapacity})";
        cost.text = $"UPGRADE COST  •  {offer.CoinCost:N0} COINS";
        reason.text = offer.Reason;
        RefreshAffordability();
        transform.SetAsLastSibling();
        gameObject.SetActive(true);
    }

    public void Hide() => gameObject.SetActive(false);

    private void OnEnable()
    {
        actionPending = false;
        if (controller != null) controller.OnCurrencyChanged += RefreshAffordability;
        RefreshAffordability();
    }

    private void OnDisable()
    {
        if (controller != null) controller.OnCurrencyChanged -= RefreshAffordability;
    }

    private void OnRectTransformDimensionsChange()
    {
        if (card == null) return;
        Rect bounds = ((RectTransform)transform).rect;
        float scale = Mathf.Min(1.35f, (bounds.width - 40f) / CardWidth,
            (bounds.height - 40f) / CardHeight);
        card.localScale = Vector3.one * Mathf.Max(0.5f, scale);
    }

    private void RefreshAffordability()
    {
        if (recommendation == null || affordability == null || controller == null) return;
        int missing = Mathf.Max(0, recommendation.CoinCost - controller.CurrentCoins);
        affordability.text = missing > 0 ? $"Missing: {missing:N0} Coins"
            : "Affordable with your current Coins";
        affordability.color = missing > 0 ? new Color(1f, 0.72f, 0.53f)
            : new Color(0.66f, 0.94f, 0.74f);
        bool stillValid = controller.TryGetUnlockedServiceLevel(recommendation.Need,
            out int level) && level == recommendation.CurrentLevel
            && controller.GetBuildingUpgradeCost(recommendation.BuildingKey) == recommendation.CoinCost;
        upgradeButton.interactable = !actionPending && stillValid;
        laterButton.interactable = !actionPending;
    }

    private void BeginAction(Action action)
    {
        if (actionPending) return;
        actionPending = true;
        upgradeButton.interactable = false;
        laterButton.interactable = false;
        action?.Invoke();
        if (isActiveAndEnabled)
        {
            actionPending = false;
            RefreshAffordability();
        }
    }

    private void BuildUI()
    {
        RectTransform backdrop = (RectTransform)transform;
        backdrop.anchorMin = Vector2.zero;
        backdrop.anchorMax = Vector2.one;
        backdrop.offsetMin = Vector2.zero;
        backdrop.offsetMax = Vector2.zero;
        Image shade = GetComponent<Image>();
        shade.color = new Color(0.025f, 0.08f, 0.08f, 0.88f);
        shade.raycastTarget = true;

        card = AddImage("SuggestionCard", backdrop, Vector2.zero,
            new Vector2(CardWidth, CardHeight), new Color(0.08f, 0.20f, 0.18f, 1f));
        Text("Title", card, new Vector2(0f, 270f), new Vector2(840f, 46f),
            35f, new Color(0.85f, 0.96f, 0.89f)).text = "UPGRADE SUGGESTION";
        Text("OptionalLabel", card, new Vector2(0f, 227f), new Vector2(840f, 32f),
            21f, new Color(0.74f, 0.89f, 0.80f)).text = "OPTIONAL  •  PREPARE FOR THE NEXT WAVE";
        buildingName = Text("RecommendedBuilding", card, new Vector2(0f, 166f),
            new Vector2(840f, 50f), 38f, Color.white);
        levels = Text("LevelComparison", card, new Vector2(0f, 112f),
            new Vector2(840f, 38f), 29f, new Color(0.76f, 0.94f, 0.85f));
        capacity = Text("CapacityComparison", card, new Vector2(0f, 67f),
            new Vector2(840f, 36f), 27f, Color.white);

        RectTransform costCard = AddImage("CostCard", card, new Vector2(0f, -8f),
            new Vector2(840f, 82f), new Color(0.17f, 0.38f, 0.29f, 1f));
        cost = Text("UpgradeCost", costCard, Vector2.zero,
            new Vector2(800f, 52f), 32f, new Color(1f, 0.85f, 0.52f));
        affordability = Text("Affordability", card, new Vector2(0f, -71f),
            new Vector2(840f, 32f), 23f, Color.white);
        reason = Text("RecommendationReason", card, new Vector2(0f, -133f),
            new Vector2(820f, 64f), 23f, new Color(0.88f, 0.94f, 0.88f));
        reason.textWrappingMode = TextWrappingModes.Normal;

        laterButton = UpcomingWavePanelUI.AddButton("LaterUpgrade", card,
            new Vector2(-190f, -246f), new Vector2(350f, 76f), "LATER",
            new Color(0.20f, 0.35f, 0.32f));
        upgradeButton = UpcomingWavePanelUI.AddButton("UpgradeNow", card,
            new Vector2(190f, -246f), new Vector2(350f, 76f), "UPGRADE NOW",
            new Color(0.18f, 0.47f, 0.34f));
        laterButton.onClick.AddListener(() => BeginAction(later));
        upgradeButton.onClick.AddListener(() => BeginAction(upgradeNow));
        OnRectTransformDimensionsChange();
    }

    private static TMP_Text Text(string name, Transform parent, Vector2 position, Vector2 size,
        float points, Color color)
    {
        TMP_Text label = WaveNeedRowUI.CreateText(name, parent, position, size,
            points, TextAlignmentOptions.Center);
        label.color = color;
        label.enableAutoSizing = true;
        label.fontSizeMin = points - 3f;
        label.fontSizeMax = points;
        label.overflowMode = TextOverflowModes.Truncate;
        label.raycastTarget = false;
        return label;
    }

    private static RectTransform AddImage(string name, Transform parent, Vector2 position,
        Vector2 size, Color color)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        RectTransform rect = (RectTransform)obj.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        obj.GetComponent<Image>().color = color;
        return rect;
    }
}
