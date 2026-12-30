using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class WaveUpgradeRecommendation
{
    public ResortNeed Need { get; }
    public string BuildingKey { get; }
    public string BuildingName { get; }
    public string NeedName { get; }
    public int CurrentLevel { get; }
    public int NextLevel => CurrentLevel + 1;
    public int CurrentCapacity { get; }
    public int NextCapacity { get; }
    public int CoinCost { get; }
    public double BottleneckSeconds { get; }
    public string Reason => NeedName + " had a bottleneck; more places may reduce waiting.";

    public WaveUpgradeRecommendation(ResortNeed need, string buildingKey, string buildingName, string needName,
        int currentLevel, int currentCapacity, int nextCapacity, int coinCost, double bottleneckSeconds)
    {
        Need = need;
        BuildingKey = buildingKey;
        BuildingName = buildingName;
        NeedName = needName;
        CurrentLevel = currentLevel;
        CurrentCapacity = currentCapacity;
        NextCapacity = nextCapacity;
        CoinCost = coinCost;
        BottleneckSeconds = bottleneckSeconds;
    }
}

/// <summary>Read-only presentation of one committed wave result.</summary>
public sealed class WaveResultsPanelUI : MonoBehaviour
{
    private const float CardWidth = 1220f;
    private const float CardHeight = 820f;
    private const float ServiceRowSpacing = 66f;
    private sealed class ServiceView
    {
        public ResortNeed Need;
        public int Demand;
        public int Served;
        public double? Contribution;
        public double? BottleneckSeconds;
    }

    private sealed class ServiceRow
    {
        public GameObject Root;
        public Image Background;
        public TMP_Text Name;
        public TMP_Text Detail;
        public TMP_Text Bottleneck;
    }

    private readonly List<ServiceRow> rows = new List<ServiceRow>(5);
    private readonly List<WaveResultStarGraphic> stars = new List<WaveResultStarGraphic>(5);
    private GuestWaveController controller;
    private Action continueAction;
    private RectTransform panelRect;
    private ResortCelebration celebration;
    private RectTransform recommendationRect;
    private RectTransform continueRect;
    private TMP_Text heading;
    private TMP_Text ratingText;
    private TMP_Text satisfactionText;
    private TMP_Text coinsText;
    private TMP_Text energyText;
    private TMP_Text reputationText;
    private TMP_Text guestsText;
    private TMP_Text needUnitsText;
    private TMP_Text recommendationText;

    public bool IsShowing => gameObject.activeSelf;
    public WaveUpgradeRecommendation CurrentUpgradeRecommendation { get; private set; }

    public void Initialize(GuestWaveController waveController, Action onContinue)
    {
        controller = waveController;
        continueAction = onContinue;
    }

    public void Show(WaveCompletionResult live, SavedWaveResult saved)
    {
        if (live == null && saved == null) return;
        if (heading == null) BuildUI();
        if (live != null && saved != null && saved.CompletionToken != live.CompletionToken) saved = null;

        int wave = saved?.WaveNumber ?? live.WaveNumber;
        int rating = saved?.Rating ?? live.Rating;
        double satisfaction = saved?.Satisfaction ?? live.Satisfaction;
        int coins = saved?.Coins ?? live.Coins;
        int energy = saved?.Energy ?? live.Energy;
        int reputation = saved?.Reputation ?? live.Reputation;
        int completed = saved?.CompletedNeedUnits ?? live.CompletedNeedUnits;
        int total = saved?.TotalNeedUnits ?? live.TotalNeedUnits;
        int guests = saved?.VisualGuestCount ?? live.VisualGuestCount;
        bool hasCompletedGuestCount = live != null && controller != null && controller.CurrentState == GuestWaveState.Completed
            && controller.LatestCompletedResult?.CompletionToken == live.CompletionToken;
        List<ServiceView> services = ReadServices(live, saved);

        heading.text = "Wave " + wave + " complete";
        int filledStars = rating == 6 ? 5 : Mathf.Clamp(rating, 0, 5);
        for (int i = 0; i < stars.Count; i++)
            stars[i].color = i < filledStars ? new Color32(173, 100, 19, 255)
                : new Color32(150, 131, 98, 255);
        ratingText.text = rating == 6 ? "PERFECT STAY" : rating + (rating == 1 ? " STAR" : " STARS");
        satisfactionText.text = (satisfaction * 100d).ToString("0.#") + "% guest satisfaction";
        coinsText.text = $"+{coins:N0}";
        energyText.text = $"+{energy:N0}";
        reputationText.text = $"+{reputation:N0}";
        guestsText.text = hasCompletedGuestCount
            ? "Guests arrived: " + controller.GuestsArrived + "/" + guests
            : "Visual guests: " + guests;
        needUnitsText.text = $"Needs served: {completed:N0} / {total:N0}";
        CurrentUpgradeRecommendation = FindUpgradeRecommendation(services);
        bool hasRecommendation = CurrentUpgradeRecommendation != null;
        recommendationRect.gameObject.SetActive(hasRecommendation);
        if (hasRecommendation)
        {
            WaveUpgradeRecommendation recommendation = CurrentUpgradeRecommendation;
            recommendationText.text = $"Suggested upgrade: {recommendation.BuildingName}  ·  "
                + $"{recommendation.CurrentCapacity} → {recommendation.NextCapacity} places";
        }

        for (int i = 0; i < rows.Count; i++)
        {
            ServiceRow row = rows[i];
            if (i >= services.Count) { row.Root.SetActive(false); continue; }
            ServiceView service = services[i];
            row.Root.SetActive(true);
            row.Name.text = WaveNeedPresentation.NameFor(service.Need);
            row.Detail.text = $"{service.Served:N0}/{service.Demand:N0} served"
                + (service.Contribution.HasValue
                    ? $"  ·  {service.Contribution.Value * 100d:0.#}% wait score"
                    : string.Empty);
            bool bottleneck = service.BottleneckSeconds > 0d;
            row.Bottleneck.text = bottleneck
                ? Duration(service.BottleneckSeconds.Value) + " bottleneck"
                : "No bottleneck";
            row.Bottleneck.color = bottleneck ? ResortMenuStyle.Warning
                : ResortMenuStyle.Success;
            row.Background.color = bottleneck ? new Color32(255, 230, 206, 255)
                : ResortMenuStyle.Cream;
        }
        panelRect.sizeDelta = new Vector2(CardWidth, hasRecommendation ? CardHeight : CardHeight - 80f);
        continueRect.anchoredPosition = new Vector2(0f, hasRecommendation ? -342f : -262f);
        transform.SetAsLastSibling();
        gameObject.SetActive(true);
        ResortMenuStyle.FitDialog(panelRect);
        celebration.Play();
    }

    private void OnRectTransformDimensionsChange()
    {
        if (panelRect != null) ResortMenuStyle.FitDialog(panelRect);
    }

    public void Hide() => gameObject.SetActive(false);

    public WaveUpgradeRecommendation GetUpgradeRecommendation(SavedWaveResult saved) => saved == null
        ? null : FindUpgradeRecommendation(ReadServices(null, saved));

    private List<ServiceView> ReadServices(WaveCompletionResult live, SavedWaveResult saved)
    {
        var result = new List<ServiceView>(5);
        foreach (ResortNeed need in WaveNeedPresentation.StableOrder)
        {
            if (saved != null)
            {
                foreach (SavedWaveNeedResult service in saved.Services)
                    if (TryNeed(service.NeedKey, out ResortNeed savedNeed) && savedNeed == need)
                    {
                        result.Add(new ServiceView { Need = need, Demand = service.DemandTotal,
                            Served = service.UnitsServed, Contribution = service.AverageContribution,
                            BottleneckSeconds = service.BottleneckSeconds });
                        break;
                    }
            }
            else
            {
                foreach (WaveNeedPerformance service in live.Services)
                    if (service.Need == need)
                    {
                        result.Add(new ServiceView { Need = need, Demand = service.DemandTotal,
                            Served = service.UnitsServed, Contribution = service.AverageContribution,
                            BottleneckSeconds = service.BottleneckSeconds });
                        break;
                    }
            }
        }
        return result;
    }

    private WaveUpgradeRecommendation FindUpgradeRecommendation(List<ServiceView> services)
    {
        ServiceView best = null;
        int bestCapacity = 0;
        int bestNextCapacity = 0;
        int bestLevel = 0;
        int bestCost = 0;
        foreach (ServiceView service in services)
        {
            if (!service.BottleneckSeconds.HasValue || service.BottleneckSeconds.Value <= 0d) continue;
            if (controller == null || !controller.TryGetUnlockedServiceLevel(service.Need, out int level)
                || level >= 3)
                continue;
            int cost = controller.GetBuildingUpgradeCost(BuildingKey(service.Need));
            if (cost < 0) continue;
            int current = controller.GetConfiguredServicePlacesForLevel(level);
            int next = controller.GetConfiguredServicePlacesForLevel(level + 1);
            if (next <= current || (best != null
                && service.BottleneckSeconds.Value <= best.BottleneckSeconds.Value))
                continue;
            best = service;
            bestCapacity = current;
            bestNextCapacity = next;
            bestLevel = level;
            bestCost = cost;
        }
        return best == null ? null : new WaveUpgradeRecommendation(best.Need, BuildingKey(best.Need),
            BuildingName(best.Need), WaveNeedPresentation.NameFor(best.Need), bestLevel,
            bestCapacity, bestNextCapacity, bestCost, best.BottleneckSeconds.Value);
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

        celebration = ResortCelebration.Create(backdrop);
        panelRect = CreateImage("ResultsCard", backdrop, Vector2.zero,
            new Vector2(CardWidth, CardHeight), ResortMenuStyle.Cream);
        ResortMenuStyle.Panel(panelRect.GetComponent<Image>());
        RectTransform content = ResortMenuStyle.Group("ResultsContent", panelRect, new Vector2(0.5f, 1f),
            Vector2.zero, new Vector2(CardWidth, CardHeight));
        RectTransform header = CreateImage("ResultsHeader", content, new Vector2(0f, 347f),
            new Vector2(1136f, 70f), ResortMenuStyle.Teal);
        heading = Text("WaveHeading", header, Vector2.zero, new Vector2(1072f, 52f), 38f, ResortMenuStyle.Paper);
        heading.fontStyle = FontStyles.Bold;

        RectTransform overview = CreateImage("WaveOverview", content, new Vector2(-365f, 40f),
            new Vector2(406f, 484f), ResortMenuStyle.Paper);
        CreateRatingStars(overview);
        ratingText = Text("RatingLabel", overview, new Vector2(0f, 142f),
            new Vector2(344f, 29f), 23f, ResortMenuStyle.Warning);
        satisfactionText = Text("Satisfaction", overview, new Vector2(0f, 97f),
            new Vector2(344f, 34f), 26f, ResortMenuStyle.Ink);
        TMP_Text rewardHeading = Text("RewardsHeading", overview, new Vector2(0f, 42f),
            new Vector2(344f, 28f), 23f, ResortMenuStyle.Ink);
        rewardHeading.fontStyle = FontStyles.Bold;
        rewardHeading.text = "Rewards earned";
        coinsText = AddReward(overview, "Coins", -9f, ResortMenuStyle.Gold);
        energyText = AddReward(overview, "Energy", -85f, ResortMenuStyle.Sky);
        reputationText = AddReward(overview, "Reputation", -161f, ResortMenuStyle.Lilac);

        RectTransform performance = CreateImage("ServicePerformance", content, new Vector2(220f, 40f),
            new Vector2(696f, 484f), ResortMenuStyle.Paper);
        TMP_Text serviceHeading = Text("ServiceHeading", performance, new Vector2(0f, 192f),
            new Vector2(628f, 42f), 30f, ResortMenuStyle.Ink);
        serviceHeading.fontStyle = FontStyles.Bold;
        serviceHeading.text = "Service performance";
        guestsText = Text("GuestCount", performance, new Vector2(-155f, 140f),
            new Vector2(306f, 32f), 23f, ResortMenuStyle.Ink);
        needUnitsText = Text("NeedUnitCount", performance, new Vector2(155f, 140f),
            new Vector2(306f, 32f), 23f, ResortMenuStyle.Ink);
        for (int i = 0; i < WaveNeedPresentation.StableOrder.Length; i++)
            rows.Add(CreateServiceRow(performance, 80f - i * ServiceRowSpacing));

        recommendationRect = CreateImage("RecommendationCard", content, new Vector2(0f, -247f),
            new Vector2(1136f, 60f), ResortMenuStyle.Gold);
        recommendationText = Text("Recommendation", recommendationRect, Vector2.zero,
            new Vector2(1070f, 46f), 23f, ResortMenuStyle.Ink);

        continueRect = ResortMenuStyle.Group("ContinueButton", content, Vector2.one * 0.5f,
            new Vector2(0f, -342f), new Vector2(466f, 72f));
        ResortMenuStyle.Button(continueRect, "Continue", 28f, ResortMenuStyle.Action,
            ResortMenuStyle.Paper, () => continueAction?.Invoke());
    }

    private void CreateRatingStars(RectTransform overview)
    {
        RectTransform starRow = ResortMenuStyle.Group("RatingStars", overview, Vector2.one * 0.5f,
            new Vector2(0f, 186f), new Vector2(338f, 52f));
        for (int i = 0; i < 5; i++)
        {
            RectTransform star = ResortMenuStyle.Group("RatingStar" + (i + 1), starRow, Vector2.one * 0.5f,
                new Vector2((i - 2) * 58f, 0f), new Vector2(48f, 48f));
            var graphic = star.gameObject.AddComponent<WaveResultStarGraphic>();
            graphic.raycastTarget = false;
            stars.Add(graphic);
        }
    }

    private static TMP_Text AddReward(RectTransform overview, string label, float y, Color color)
    {
        RectTransform tile = CreateImage(label + "Reward", overview, new Vector2(0f, y),
            new Vector2(350f, 60f), color);
        TMP_Text caption = Text(label + "Caption", tile, new Vector2(-78f, 0f), new Vector2(144f, 34f),
            22f, ResortMenuStyle.Ink);
        caption.alignment = TextAlignmentOptions.MidlineLeft;
        caption.text = label;
        TMP_Text amount = Text(label + "Earned", tile, new Vector2(76f, 0f),
            new Vector2(152f, 40f), 30f, ResortMenuStyle.Ink);
        amount.alignment = TextAlignmentOptions.MidlineRight;
        amount.fontStyle = FontStyles.Bold;
        return amount;
    }

    private ServiceRow CreateServiceRow(RectTransform panel, float y)
    {
        RectTransform card = CreateImage("ServiceResult", panel, new Vector2(0f, y),
            new Vector2(648f, 54f), ResortMenuStyle.Cream);
        TMP_Text name = Text("ServiceName", card, new Vector2(-224f, 0f),
            new Vector2(158f, 32f), 22f, ResortMenuStyle.Ink);
        name.alignment = TextAlignmentOptions.MidlineLeft;
        name.fontStyle = FontStyles.Bold;
        TMP_Text detail = Text("ServiceDetail", card, new Vector2(-7f, 0f),
            new Vector2(266f, 32f), 19f, ResortMenuStyle.Ink);
        TMP_Text bottleneck = Text("Bottleneck", card, new Vector2(223f, 0f),
            new Vector2(166f, 32f), 18f, ResortMenuStyle.Ink);
        bottleneck.alignment = TextAlignmentOptions.MidlineRight;
        return new ServiceRow { Root = card.gameObject, Background = card.GetComponent<Image>(),
            Name = name, Detail = detail, Bottleneck = bottleneck };
    }

    private static TMP_Text Text(string name, Transform parent, Vector2 position, Vector2 size,
        float sizeInPoints, Color color)
    {
        TMP_Text label = WaveNeedRowUI.CreateText(name, parent, position, size,
            sizeInPoints, TextAlignmentOptions.Center);
        label.color = color;
        label.enableAutoSizing = true;
        label.fontSizeMin = sizeInPoints - 2f;
        label.fontSizeMax = sizeInPoints;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.overflowMode = TextOverflowModes.Truncate;
        return label;
    }

    private static RectTransform CreateImage(string name, RectTransform parent, Vector2 position,
        Vector2 size, Color color) =>
        ResortMenuStyle.Card(name, parent, position, size, color).rectTransform;

    private static string Duration(double seconds) => seconds < 0.1d ? "<0.1s"
        : seconds.ToString("0.#") + "s";

    private static bool TryNeed(string key, out ResortNeed need)
    {
        switch (key)
        {
            case "ROOMS": need = ResortNeed.Rooms; return true;
            case "DRINKS": need = ResortNeed.Drinks; return true;
            case "FOOD": need = ResortNeed.Food; return true;
            case "RELAX": need = ResortNeed.Relax; return true;
            case "OCEAN_VIEW": need = ResortNeed.OceanView; return true;
            default: need = default; return false;
        }
    }

    private static string BuildingKey(ResortNeed need)
    {
        switch (need)
        {
            case ResortNeed.Rooms: return "RECEPTION";
            case ResortNeed.Drinks: return "BEACH_BAR";
            case ResortNeed.Food: return "RESTAURANT";
            case ResortNeed.Relax: return "POOL";
            case ResortNeed.OceanView: return "BUNGALOWS";
            default: throw new ArgumentOutOfRangeException(nameof(need));
        }
    }

    private static string BuildingName(ResortNeed need)
    {
        switch (need)
        {
            case ResortNeed.Rooms: return "Reception";
            case ResortNeed.Drinks: return "Beach Bar";
            case ResortNeed.Food: return "Restaurant";
            case ResortNeed.Relax: return "Pool";
            case ResortNeed.OceanView: return "Bungalows";
            default: throw new ArgumentOutOfRangeException(nameof(need));
        }
    }
}

/// <summary>Five-point UI star that does not depend on a font glyph or an imported sprite.</summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class WaveResultStarGraphic : MaskableGraphic
{
    protected override void OnPopulateMesh(VertexHelper helper)
    {
        helper.Clear();
        Rect rect = GetPixelAdjustedRect();
        Vector2 center = rect.center;
        float outer = Mathf.Min(rect.width, rect.height) * 0.48f;
        float inner = outer * 0.44f;
        UIVertex vertex = UIVertex.simpleVert;
        vertex.color = color;
        vertex.position = new Vector3(center.x, center.y);
        helper.AddVert(vertex);
        for (int i = 0; i < 10; i++)
        {
            float angle = Mathf.PI * 0.5f + i * Mathf.PI / 5f;
            float radius = i % 2 == 0 ? outer : inner;
            vertex.position = new Vector3(center.x + Mathf.Cos(angle) * radius,
                center.y + Mathf.Sin(angle) * radius);
            helper.AddVert(vertex);
        }
        for (int i = 0; i < 10; i++)
            helper.AddTriangle(0, i + 1, (i + 1) % 10 + 1);
    }
}
