using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Reusable Pool and Bungalows purchase view.</summary>
public sealed class AreaPurchasePanel : MonoBehaviour
{
    private const string Pool = "POOL";
    private const string Bungalows = "BUNGALOWS";
    private static readonly Color PoolAccent = new Color(0.47f, 0.88f, 0.80f);
    private static readonly Color BungalowsAccent = new Color(1f, 0.79f, 0.49f);
    private GuestWaveController controller;
    private Action later;
    private string selected = Pool;
    private string postWaveKey;
    private bool purchasing;
    private Button poolTab, bungalowsTab, purchase;
    private Image accent;
    private Image poolUnderline, bungalowsUnderline, priceBackground;
    private AreaPreviewGraphic preview;
    private TMP_Text title, requirement, price, service, worker, shortfall, feedback;

    public void Initialize(GuestWaveController waves, Action onLater)
    {
        controller = waves;
        later = onLater;
        BuildUI();
    }

    public void Focus(string key)
    {
        if (postWaveKey != null && key != postWaveKey) return;
        if (key == Pool || key == Bungalows) selected = key;
        if (feedback != null) feedback.text = string.Empty;
        Refresh();
    }

    public void BeginPostWaveOffer(string key)
    {
        postWaveKey = key;
        Focus(key);
    }

    public void EndPostWaveOffer()
    {
        postWaveKey = null;
        Refresh();
    }

    private void OnEnable()
    {
        if (controller == null) return;
        controller.OnCurrencyChanged += Refresh;
        controller.OnWaveStateChanged += HandleState;
        controller.OnBuildingPurchased += HandlePurchase;
        Refresh();
    }

    private void OnDisable()
    {
        if (controller == null) return;
        controller.OnCurrencyChanged -= Refresh;
        controller.OnWaveStateChanged -= HandleState;
        controller.OnBuildingPurchased -= HandlePurchase;
        purchasing = false;
    }

    private void HandleState(GuestWaveState _) => Refresh();
    private void HandlePurchase(string _) => Refresh();

    private void BuildUI()
    {
        RectTransform root = (RectTransform)transform;
        root.sizeDelta = new Vector2(840f, 610f);
        Image panelBackground = GetComponent<Image>();
        if (panelBackground != null) panelBackground.color = new Color(0.10f, 0.23f, 0.20f, 0.985f);
        // The shared MenuPanel prefab includes a bottom Close button. Later owns that action here.
        Transform inheritedClose = transform.Find("PrimaryButton");
        if (inheritedClose != null) inheritedClose.gameObject.SetActive(false);
        Transform menuTitle = transform.Find("MenuTitle");
        if (menuTitle is RectTransform titleRect)
            titleRect.anchoredPosition = new Vector2(titleRect.anchoredPosition.x, -42f);
        if (menuTitle != null && menuTitle.TryGetComponent(out TMP_Text label)) label.text = "AREA UNLOCKS";
        poolTab = UpcomingWavePanelUI.AddButton("PoolOfferTab", root, new Vector2(-184f, 174f),
            new Vector2(350f, 60f), "POOL", new Color(0.14f, 0.36f, 0.32f));
        bungalowsTab = UpcomingWavePanelUI.AddButton("BungalowsOfferTab", root, new Vector2(184f, 174f),
            new Vector2(350f, 60f), "BUNGALOWS", new Color(0.32f, 0.29f, 0.28f));
        poolTab.onClick.AddListener(() => Focus(Pool));
        bungalowsTab.onClick.AddListener(() => Focus(Bungalows));
        SetButtonTextSize(poolTab, 24f);
        SetButtonTextSize(bungalowsTab, 24f);
        poolUnderline = AccentLine("PoolSelection", root, new Vector2(-184f, 141f), new Vector2(336f, 5f));
        bungalowsUnderline = AccentLine("BungalowsSelection", root,
            new Vector2(184f, 141f), new Vector2(336f, 5f));

        GameObject strip = new GameObject("AreaAccent", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        strip.transform.SetParent(root, false);
        Place((RectTransform)strip.transform, new Vector2(-388f, 5f), new Vector2(7f, 198f));
        accent = strip.GetComponent<Image>();
        accent.raycastTarget = false;
        GameObject art = new GameObject("AreaPreview", typeof(RectTransform), typeof(CanvasRenderer),
            typeof(AreaPreviewGraphic));
        art.transform.SetParent(root, false);
        Place((RectTransform)art.transform, new Vector2(-260f, 11f), new Vector2(225f, 190f));
        preview = art.GetComponent<AreaPreviewGraphic>();
        preview.raycastTarget = false;

        title = Text("OfferTitle", root, new Vector2(112f, 108f), new Vector2(405f, 40f), 30f);
        requirement = Text("UnlockRequirement", root, new Vector2(112f, 66f), new Vector2(405f, 32f), 24f);
        priceBackground = AccentLine("PurchaseCostBackground", root,
            new Vector2(112f, 12f), new Vector2(410f, 54f));
        price = Text("PurchaseCost", root, new Vector2(112f, 12f), new Vector2(390f, 46f), 30f,
            TextAlignmentOptions.Center);
        price.fontStyle = FontStyles.Bold;
        service = Text("NewService", root, new Vector2(112f, -38f), new Vector2(405f, 32f), 24f);
        worker = Text("AdditionalWorker", root, new Vector2(112f, -76f), new Vector2(405f, 32f), 24f);
        shortfall = Text("Affordability", root, new Vector2(0f, -129f), new Vector2(740f, 32f), 24f,
            TextAlignmentOptions.Center);
        feedback = Text("PurchaseFeedback", root, new Vector2(0f, -171f), new Vector2(740f, 32f), 23f,
            TextAlignmentOptions.Center);
        Button laterButton = UpcomingWavePanelUI.AddButton("LaterAreaOffer", root,
            new Vector2(-173f, -241f), new Vector2(320f, 62f), "LATER", new Color(0.18f, 0.35f, 0.30f));
        laterButton.onClick.AddListener(() => later?.Invoke());
        SetButtonTextSize(laterButton, 26f);
        purchase = UpcomingWavePanelUI.AddButton("PurchaseArea", root,
            new Vector2(173f, -241f), new Vector2(320f, 62f), "PURCHASE", new Color(0.25f, 0.49f, 0.35f));
        purchase.onClick.AddListener(Buy);
        SetButtonTextSize(purchase, 26f);
    }

    private static void SetButtonTextSize(Button button, float size)
    {
        TMP_Text label = button.GetComponentInChildren<TMP_Text>();
        label.fontSize = size;
        label.fontSizeMin = size - 3f;
        label.fontSizeMax = size;
    }

    private static Image AccentLine(string name, RectTransform parent, Vector2 position, Vector2 size)
    {
        GameObject line = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        line.transform.SetParent(parent, false);
        Place((RectTransform)line.transform, position, size);
        Image image = line.GetComponent<Image>();
        image.raycastTarget = false;
        return image;
    }

    private static TMP_Text Text(string name, Transform parent, Vector2 position, Vector2 size,
        float sizeInPoints, TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft)
    {
        TMP_Text label = WaveNeedRowUI.CreateText(name, parent, position, size, sizeInPoints, alignment);
        label.enableAutoSizing = true;
        label.fontSizeMin = Mathf.Max(17f, sizeInPoints - 3f);
        label.fontSizeMax = sizeInPoints;
        label.overflowMode = TextOverflowModes.Truncate;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.color = Color.white;
        return label;
    }

    private static void Place(RectTransform rect, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    private void Refresh()
    {
        if (controller == null || title == null) return;
        bool isPool = selected == Pool;
        ResortNeed need = isPool ? ResortNeed.Relax : ResortNeed.OceanView;
        bool owned = controller.IsNeedUnlocked(need);
        bool eligible = controller.IsAreaEligible(selected);
        int cost = controller.GetBuildingUnlockCost(selected);
        int reputation = controller.CurrentReputation;
        int requiredReputation = controller.GetAreaReputationThreshold(selected);
        Color tint = isPool ? PoolAccent : BungalowsAccent;
        accent.color = tint;
        poolUnderline.color = PoolAccent;
        bungalowsUnderline.color = BungalowsAccent;
        poolUnderline.gameObject.SetActive(isPool);
        bungalowsUnderline.gameObject.SetActive(!isPool);
        preview.SetBuilding(isPool, tint);
        poolTab.GetComponent<Image>().color = isPool ? new Color(0.20f, 0.51f, 0.43f)
            : new Color(0.13f, 0.31f, 0.28f);
        bungalowsTab.GetComponent<Image>().color = isPool ? new Color(0.28f, 0.25f, 0.24f)
            : new Color(0.53f, 0.37f, 0.22f);
        poolTab.interactable = postWaveKey == null || postWaveKey == Pool;
        bungalowsTab.interactable = postWaveKey == null || postWaveKey == Bungalows;
        TMP_Text poolLabel = poolTab.GetComponentInChildren<TMP_Text>();
        TMP_Text bungalowsLabel = bungalowsTab.GetComponentInChildren<TMP_Text>();
        poolLabel.fontStyle = isPool ? FontStyles.Bold : FontStyles.Normal;
        bungalowsLabel.fontStyle = isPool ? FontStyles.Normal : FontStyles.Bold;
        poolLabel.color = isPool ? Color.white : new Color(0.76f, 0.87f, 0.83f);
        bungalowsLabel.color = isPool ? new Color(0.88f, 0.81f, 0.74f) : Color.white;
        title.text = (isPool ? "POOL" : "BUNGALOWS") + (owned ? "  •  PURCHASED"
            : eligible ? "  •  AVAILABLE" : "  •  LOCKED");
        title.color = owned ? new Color(0.62f, 0.91f, 0.68f) : eligible ? tint : Color.white;
        requirement.text = $"Reputation: {reputation:N0} / {requiredReputation:N0}";
        requirement.color = eligible || owned ? tint : Color.white;
        price.text = $"Cost: {cost:N0} Coins";
        price.color = tint;
        priceBackground.color = isPool ? new Color(0.14f, 0.35f, 0.29f, 0.98f)
            : new Color(0.35f, 0.28f, 0.23f, 0.98f);
        service.text = "New service: " + WaveNeedPresentation.NameFor(need);
        worker.text = "+1 Worker on purchase";
        int missing = Mathf.Max(0, cost - controller.CurrentCoins);
        shortfall.text = owned ? "Area open" : !eligible ? $"Earn {requiredReputation - reputation:N0} more Reputation"
            : missing > 0 ? $"Missing: {missing:N0} Coins" : "Ready to purchase. Reputation is kept.";
        shortfall.color = missing > 0 && eligible ? BungalowsAccent : tint;
        purchase.interactable = !purchasing && !owned && controller.CanPurchaseArea(selected);
        purchase.GetComponentInChildren<TMP_Text>().text = owned ? "PURCHASED" : "PURCHASE";
        poolLabel.text = TabLabel(Pool, ResortNeed.Relax, "POOL");
        bungalowsLabel.text = TabLabel(Bungalows, ResortNeed.OceanView, "BUNGALOWS");
    }

    private string TabLabel(string key, ResortNeed need, string name) => name + "  •  " +
        (controller.IsNeedUnlocked(need) ? "PURCHASED" : controller.IsAreaEligible(key) ? "AVAILABLE" : "LOCKED");

    private void Buy()
    {
        if (purchasing || controller == null || !controller.CanPurchaseArea(selected))
        {
            Refresh();
            return;
        }
        purchasing = true;
        purchase.interactable = false;
        bool success = controller.TryUnlockServiceBuilding(selected);
        purchasing = false;
        feedback.text = success ? (selected == Bungalows ? "Bungalows open! Ocean View is ready."
            : "Pool open! Relax is ready.") : "Purchase failed. Please try again.";
        feedback.color = success ? new Color(0.64f, 0.94f, 0.70f) : BungalowsAccent;
        Refresh();
    }
}
