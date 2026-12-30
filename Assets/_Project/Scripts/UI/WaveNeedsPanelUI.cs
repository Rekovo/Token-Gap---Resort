using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class WaveNeedsPanelUI : MonoBehaviour
{
    private const float Margin = 14f;
    private const float HeaderHeight = 78f;
    private const float RowGap = 9f;
    private const float DefaultTop = 188f;

    [SerializeField] private GuestWaveController controller;
    [Header("Need icons (SVG textures)")]
    [SerializeField] private Texture roomsIcon;
    [SerializeField] private Texture drinksIcon;
    [SerializeField] private Texture foodIcon;
    [SerializeField] private Texture relaxIcon;
    [SerializeField] private Texture oceanViewIcon;

    private readonly Dictionary<ResortNeed, WaveNeedRowUI> rows = new();
    private readonly Dictionary<ResortNeed, QueueTrendPresentation> queueTrends = new();
    private readonly List<WaveNeedSnapshot> snapshots = new(5);
    private RectTransform panel;
    private TMP_Text arrivalText;
    private TMP_Text toggleText;
    private Action<ResortNeed> managementOpener;
    private float topInset = DefaultTop;

    public bool IsExpanded { get; private set; }

    public void SetManagementOpener(Action<ResortNeed> opener) => managementOpener = opener;

    public void SetExpanded(bool expanded)
    {
        if (IsExpanded == expanded) return;
        IsExpanded = expanded;
        ApplyLayout();
    }

    public void SetRushNoticeVisible(bool visible)
    {
        float inset = visible ? 274f : DefaultTop;
        if (topInset == inset) return;
        topInset = inset;
        ApplyLayout();
    }

    private void OnEnable()
    {
        if (controller == null) controller = FindAnyObjectByType<GuestWaveController>();
        if (panel == null) BuildUI();
        if (controller == null) return;

        controller.OnWaveStarted += HandleWaveStarted;
        controller.OnWaveStateChanged += HandleStateChanged;
        controller.OnNeedStateChanged += HandleNeedStateChanged;
        controller.OnServicePerformanceChanged += HandlePerformanceChanged;
        controller.OnArrivalProgressChanged += HandleArrivalProgressChanged;
        Refresh();
    }

    private void OnDisable()
    {
        if (controller == null) return;
        controller.OnWaveStarted -= HandleWaveStarted;
        controller.OnWaveStateChanged -= HandleStateChanged;
        controller.OnNeedStateChanged -= HandleNeedStateChanged;
        controller.OnServicePerformanceChanged -= HandlePerformanceChanged;
        controller.OnArrivalProgressChanged -= HandleArrivalProgressChanged;
    }

    private void BuildUI()
    {
        panel = (RectTransform)transform;
        foreach (Transform child in panel) child.gameObject.SetActive(false);

        Image card = GetComponent<Image>();
        ResortMenuStyle.Panel(card);
        var shadow = gameObject.AddComponent<Shadow>();
        shadow.effectColor = WaveNeedRowUI.CardShadow;
        shadow.effectDistance = new Vector2(0f, -4f);
        Button cardButton = MakeButton(card);
        cardButton.transition = Selectable.Transition.None;
        cardButton.onClick.AddListener(() => SetExpanded(true));

        Image header = WaveNeedRowUI.AddImage("Header", panel, WaveNeedRowUI.HeaderTeal);
        ResortMenuStyle.SetRounded(header, ResortMenuStyle.Teal);
        WaveNeedRowUI.PlaceTop(header.rectTransform, Margin, -Margin, Margin, HeaderHeight);
        MakeButton(header).onClick.AddListener(() => SetExpanded(!IsExpanded));

        TMP_Text title = CreateHeaderLabel("Title", header.transform, 28f, 14f, -135f, 8f, 33f);
        title.text = "Guest needs";
        title.fontStyle = FontStyles.Bold;
        title.color = new Color32(255, 250, 234, 255);
        arrivalText = CreateHeaderLabel("WaveStatus", header.transform, 18f, 14f, -135f, 43f, 24f);
        arrivalText.color = new Color32(210, 242, 226, 255);

        Image toggle = WaveNeedRowUI.AddImage("ToggleBadge", header.transform, WaveNeedRowUI.ButtonGold);
        ResortMenuStyle.SetRounded(toggle, ResortMenuStyle.Gold, true);
        toggle.rectTransform.anchorMin = toggle.rectTransform.anchorMax = new Vector2(1f, 0.5f);
        toggle.rectTransform.pivot = new Vector2(1f, 0.5f);
        toggle.rectTransform.anchoredPosition = new Vector2(-12f, 0f);
        toggle.rectTransform.sizeDelta = new Vector2(111f, 42f);
        toggleText = ResortMenuStyle.Label("Toggle", toggle.rectTransform, "", 18f, ResortMenuStyle.Ink, 8f);

        foreach (ResortNeed need in WaveNeedPresentation.StableOrder)
        {
            var obj = new GameObject("NeedRow_" + need, typeof(RectTransform), typeof(CanvasRenderer));
            obj.transform.SetParent(panel, false);
            WaveNeedRowUI row = obj.AddComponent<WaveNeedRowUI>();
            row.Initialize(need, GetIconFor(need), SelectNeed);
            obj.SetActive(false);
            rows.Add(need, row);
            queueTrends.Add(need, new QueueTrendPresentation());
        }
    }

    private void ApplyLayout()
    {
        if (panel == null) return;

        float rowHeight = IsExpanded ? 119f : 67f;
        int visible = 0;
        foreach (ResortNeed need in WaveNeedPresentation.StableOrder)
        {
            WaveNeedRowUI row = rows[need];
            row.SetExpanded(IsExpanded, managementOpener != null);
            if (!row.gameObject.activeSelf) continue;
            float top = Margin + HeaderHeight + RowGap + visible * (rowHeight + RowGap);
            WaveNeedRowUI.PlaceTop((RectTransform)row.transform, Margin, -Margin, top, rowHeight);
            visible++;
        }

        float height = 2f * Margin + HeaderHeight + visible * (rowHeight + RowGap);
        panel.anchorMin = panel.anchorMax = panel.pivot = Vector2.one;
        panel.sizeDelta = new Vector2(IsExpanded ? 544f : 432f, height);
        toggleText.text = IsExpanded ? "Less −" : "Details +";
        FitToViewport();
    }

    private void OnRectTransformDimensionsChange()
    {
        FitToViewport();
    }

    private void FitToViewport()
    {
        if (panel == null || panel.parent is not RectTransform parent) return;
        Rect safe = ResortMenuStyle.SafeBounds(parent);
        panel.anchoredPosition = safe.max - parent.rect.max - new Vector2(24f, topInset);
        float widthScale = (safe.width - 48f) / panel.sizeDelta.x;
        float heightScale = (safe.height - topInset - 126f) / panel.sizeDelta.y;
        float scale = Mathf.Clamp(Mathf.Min(widthScale, heightScale), 0.1f, 1f);
        panel.localScale = Vector3.one * scale;
    }

    private void LateUpdate() => FitToViewport();

    private void Refresh()
    {
        controller.GetNeedSnapshots(snapshots);
        foreach (WaveNeedRowUI row in rows.Values) row.gameObject.SetActive(false);

        foreach (WaveNeedSnapshot snapshot in snapshots)
        {
            if (snapshot.Total <= 0 || !controller.IsNeedUnlocked(snapshot.Need)) continue;
            WaveNeedRowUI row = rows[snapshot.Need];
            row.gameObject.SetActive(true);
            RenderSnapshot(snapshot, row);
            RefreshServiceInfo(snapshot.Need, row);
        }

        UpdateArrivalText();
        ApplyLayout();
    }

    private void RenderSnapshot(WaveNeedSnapshot snapshot, WaveNeedRowUI row)
    {
        QueueTrendPresentation trend = queueTrends[snapshot.Need];
        trend.Observe(snapshot.Waiting);
        row.SetSnapshot(snapshot);
        row.SetQueueFeedback(snapshot.Waiting, snapshot.Processing, trend.Direction);
    }

    private void HandleWaveStarted(int _)
    {
        foreach (QueueTrendPresentation trend in queueTrends.Values) trend.Reset();
        Refresh();
    }

    private void HandleStateChanged(GuestWaveState _) => UpdateArrivalText();
    private void HandleArrivalProgressChanged(float _) => UpdateArrivalText();

    private void HandleNeedStateChanged(WaveNeedSnapshot snapshot)
    {
        if (rows.TryGetValue(snapshot.Need, out WaveNeedRowUI row) && row.gameObject.activeSelf)
            RenderSnapshot(snapshot, row);
    }

    private void HandlePerformanceChanged(ServicePerformance performance)
    {
        if (rows.TryGetValue(performance.Need, out WaveNeedRowUI row) && row.gameObject.activeSelf)
            SetServiceInfo(performance.Need, row, performance);
    }

    private void RefreshServiceInfo(ResortNeed need, WaveNeedRowUI row)
    {
        controller.TryGetServicePerformance(need, out ServicePerformance performance);
        SetServiceInfo(need, row, performance);
    }

    private void SetServiceInfo(ResortNeed need, WaveNeedRowUI row, ServicePerformance performance)
    {
        controller.TryGetServicePlaces(need, out int places);
        row.SetServiceInfo(performance.Staffed, places, performance.EnergyBoosted);
    }

    private void UpdateArrivalText()
    {
        arrivalText.text = controller.CurrentState switch
        {
            GuestWaveState.Paused => "Wave paused",
            GuestWaveState.Resolving => "Finishing services",
            _ => controller.AreNeedArrivalsClosed ? "Serving remaining guests" : "Guests arriving"
        };
    }

    private void SelectNeed(ResortNeed need)
    {
        if (IsExpanded) managementOpener?.Invoke(need);
        else SetExpanded(true);
    }

    public Texture GetIconFor(ResortNeed need) => need switch
    {
        ResortNeed.Rooms => roomsIcon,
        ResortNeed.Drinks => drinksIcon,
        ResortNeed.Food => foodIcon,
        ResortNeed.Relax => relaxIcon,
        ResortNeed.OceanView => oceanViewIcon,
        _ => null
    };

    private static Button MakeButton(Image image)
    {
        image.raycastTarget = true;
        Button button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        return button;
    }

    private static TMP_Text CreateHeaderLabel(string name, Transform parent, float size,
        float left, float right, float top, float height)
    {
        TMP_Text label = WaveNeedRowUI.CreateText(name, parent, Vector2.zero, Vector2.zero, size, TextAlignmentOptions.MidlineLeft);
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.overflowMode = TextOverflowModes.Truncate;
        WaveNeedRowUI.PlaceTop(label.rectTransform, left, right, top, height);
        return label;
    }
}
