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
        affordability.color = missing > 0 ? ResortMenuStyle.Warning
            : ResortMenuStyle.Success;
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
        shade.color = ResortMenuStyle.Shade;
        shade.raycastTarget = true;

        card = AddImage("SuggestionCard", backdrop, Vector2.zero,
            new Vector2(CardWidth, CardHeight), ResortMenuStyle.Cream);
        ResortMenuStyle.Panel(card.GetComponent<Image>());
        AddImage("UpgradeHeader", card, new Vector2(0f, 270f),
            new Vector2(840f, 62f), ResortMenuStyle.Teal);
        Text("Title", card, new Vector2(0f, 270f), new Vector2(840f, 46f),
            35f, ResortMenuStyle.Paper).text = "Upgrade available";
        Text("OptionalLabel", card, new Vector2(0f, 227f), new Vector2(840f, 32f),
            21f, ResortMenuStyle.Ink).text = "Prepare for the next wave";
        buildingName = Text("RecommendedBuilding", card, new Vector2(0f, 166f),
            new Vector2(840f, 50f), 38f, ResortMenuStyle.Ink);
        levels = Text("LevelComparison", card, new Vector2(0f, 112f),
            new Vector2(840f, 38f), 29f, ResortMenuStyle.Success);
        capacity = Text("CapacityComparison", card, new Vector2(0f, 67f),
            new Vector2(840f, 36f), 27f, ResortMenuStyle.Ink);

        RectTransform costCard = AddImage("CostCard", card, new Vector2(0f, -8f),
            new Vector2(840f, 82f), ResortMenuStyle.Gold);
        cost = Text("UpgradeCost", costCard, Vector2.zero,
            new Vector2(800f, 52f), 32f, ResortMenuStyle.Ink);
        affordability = Text("Affordability", card, new Vector2(0f, -71f),
            new Vector2(840f, 32f), 23f, ResortMenuStyle.Ink);
        reason = Text("RecommendationReason", card, new Vector2(0f, -133f),
            new Vector2(820f, 64f), 23f, ResortMenuStyle.Ink);
        reason.textWrappingMode = TextWrappingModes.Normal;

        laterButton = UpcomingWavePanelUI.AddButton("LaterUpgrade", card,
            new Vector2(-190f, -246f), new Vector2(350f, 76f), "LATER",
            ResortMenuStyle.Gold);
        upgradeButton = UpcomingWavePanelUI.AddButton("UpgradeNow", card,
            new Vector2(190f, -246f), new Vector2(350f, 76f), "UPGRADE NOW",
            ResortMenuStyle.Action);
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

    private static RectTransform AddImage(string name, RectTransform parent, Vector2 position,
        Vector2 size, Color color) =>
        ResortMenuStyle.Card(name, parent, position, size, color).rectTransform;
}
