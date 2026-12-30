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
    private RawImage illustratedPreview;
    private TMP_Text title, requirement, price, service, worker, shortfall, feedback, closeLabel;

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
        if (panelBackground != null) ResortMenuStyle.Panel(panelBackground);
        // Use the same close action for Build and post-wave area offers.
        Transform inheritedClose = transform.Find("PrimaryButton");
        if (inheritedClose != null) inheritedClose.gameObject.SetActive(false);
        Transform menuTitle = transform.Find("MenuTitle");
        if (menuTitle != null) menuTitle.gameObject.SetActive(false);
        Image header = ResortMenuStyle.Card("Build Header", root, new Vector2(0f, 251f),
            new Vector2(776f, 72f), ResortMenuStyle.Teal);
        ResortMenuStyle.Label("Title", header.rectTransform, "Build", 34f, ResortMenuStyle.Paper);
        poolTab = UpcomingWavePanelUI.AddButton("PoolOfferTab", root, new Vector2(-184f, 174f),
            new Vector2(350f, 60f), "Pool", ResortMenuStyle.Paper);
        bungalowsTab = UpcomingWavePanelUI.AddButton("BungalowsOfferTab", root, new Vector2(184f, 174f),
            new Vector2(350f, 60f), "Bungalows", ResortMenuStyle.Paper);
        poolTab.onClick.AddListener(() => Focus(Pool));
        bungalowsTab.onClick.AddListener(() => Focus(Bungalows));
        SetButtonTextSize(poolTab, 24f);
        SetButtonTextSize(bungalowsTab, 24f);
        poolUnderline = AccentLine("PoolSelection", root, new Vector2(-184f, 141f), new Vector2(336f, 5f));
        bungalowsUnderline = AccentLine("BungalowsSelection", root,
            new Vector2(184f, 141f), new Vector2(336f, 5f));

        ResortMenuStyle.Card("Area Details Card", root, new Vector2(0f, 13f),
            new Vector2(776f, 235f), ResortMenuStyle.Paper);
        GameObject strip = new GameObject("AreaAccent", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        strip.transform.SetParent(root, false);
        Place((RectTransform)strip.transform, new Vector2(-388f, 5f), new Vector2(7f, 198f));
        accent = strip.GetComponent<Image>();
        accent.raycastTarget = false;
        Texture art = Resources.Load<Texture2D>("ResortFrontEnd/BuildingPreviews");
        RectTransform artwork = ResortMenuStyle.Group("Area Preview", root, Vector2.one * 0.5f,
            new Vector2(-240f, 13f), new Vector2(216f, 216f));
        if (art != null)
        {
            illustratedPreview = artwork.gameObject.AddComponent<RawImage>();
            illustratedPreview.texture = art;
            illustratedPreview.raycastTarget = false;
        }
        else
        {
            artwork.gameObject.AddComponent<CanvasRenderer>();
            preview = artwork.gameObject.AddComponent<AreaPreviewGraphic>();
            preview.raycastTarget = false;
        }

        title = Text("OfferTitle", root, new Vector2(112f, 108f), new Vector2(405f, 40f), 30f);
        requirement = Text("UnlockRequirement", root, new Vector2(112f, 66f), new Vector2(405f, 32f), 24f);
        priceBackground = ResortMenuStyle.Card("PurchaseCostBackground", root, new Vector2(112f, 12f),
            new Vector2(410f, 54f), ResortMenuStyle.Gold);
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
            new Vector2(-173f, -241f), new Vector2(320f, 62f), "Close", ResortMenuStyle.Gold);
        closeLabel = laterButton.GetComponentInChildren<TMP_Text>();
        laterButton.onClick.AddListener(() => later?.Invoke());
        SetButtonTextSize(laterButton, 26f);
        purchase = UpcomingWavePanelUI.AddButton("PurchaseArea", root,
            new Vector2(173f, -241f), new Vector2(320f, 62f), "Purchase", ResortMenuStyle.Action);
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
        label.color = ResortMenuStyle.Ink;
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
        if (illustratedPreview != null)
            illustratedPreview.uvRect = new Rect(isPool ? 0.005f : 0.505f, 0.005f, 0.49f, 0.99f);
        else
            preview.SetBuilding(isPool, tint);
        ((Image)poolTab.targetGraphic).color = isPool ? ResortMenuStyle.Mint : ResortMenuStyle.Paper;
        ((Image)bungalowsTab.targetGraphic).color = isPool ? ResortMenuStyle.Paper : ResortMenuStyle.Gold;
        poolTab.interactable = postWaveKey == null || postWaveKey == Pool;
        bungalowsTab.interactable = postWaveKey == null || postWaveKey == Bungalows;
        TMP_Text poolLabel = poolTab.GetComponentInChildren<TMP_Text>();
        TMP_Text bungalowsLabel = bungalowsTab.GetComponentInChildren<TMP_Text>();
        poolLabel.fontStyle = isPool ? FontStyles.Bold : FontStyles.Normal;
        bungalowsLabel.fontStyle = isPool ? FontStyles.Normal : FontStyles.Bold;
        title.text = (isPool ? "Pool" : "Bungalows") + (owned ? "  ·  Purchased"
            : eligible ? "  ·  Available" : "  ·  Locked");
        title.fontStyle = FontStyles.Bold;
        title.color = owned || eligible ? ResortMenuStyle.Success : ResortMenuStyle.Ink;
        requirement.text = $"Reputation  {reputation:N0} / {requiredReputation:N0}";
        requirement.color = eligible || owned ? ResortMenuStyle.Success : ResortMenuStyle.Ink;
        price.text = $"{cost:N0} Coins";
        priceBackground.color = owned ? ResortMenuStyle.Mint : ResortMenuStyle.Gold;
        service.text = "New service: " + WaveNeedPresentation.NameFor(need);
        worker.text = "+1 Worker on purchase";
        int missing = Mathf.Max(0, cost - controller.CurrentCoins);
        shortfall.text = owned ? "Area open" : !eligible ? $"Earn {requiredReputation - reputation:N0} more Reputation"
            : missing > 0 ? $"Missing: {missing:N0} Coins" : "Ready to purchase. Reputation is kept.";
        shortfall.color = missing > 0 && eligible ? ResortMenuStyle.Warning : WaveNeedRowUI.Muted;
        closeLabel.text = postWaveKey == null ? "Close" : "Later";
        purchase.interactable = !purchasing && !owned && controller.CanPurchaseArea(selected);
        purchase.GetComponentInChildren<TMP_Text>().text = owned ? "Purchased" : "Purchase";
        poolLabel.text = TabLabel(Pool, ResortNeed.Relax, "Pool");
        bungalowsLabel.text = TabLabel(Bungalows, ResortNeed.OceanView, "Bungalows");
    }

    private string TabLabel(string key, ResortNeed need, string name) => name + "  •  " +
        (controller.IsNeedUnlocked(need) ? "Purchased" : controller.IsAreaEligible(key) ? "Available" : "Locked");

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
        feedback.color = success ? ResortMenuStyle.Success : ResortMenuStyle.Warning;
        Refresh();
    }
}
