using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Read-only preparation view of the next configured wave and saved staffing.</summary>
public sealed class UpcomingWavePanelUI : MonoBehaviour
{
    private sealed class ForecastRow
    {
        public RectTransform Rect;
        public Image Background;
        public Image Accent;
        public TMP_Text Demand;
        public TMP_Text DemandNote;
        public TMP_Text Worker;
    }

    private readonly Dictionary<ResortNeed, ForecastRow> rows = new Dictionary<ResortNeed, ForecastRow>(5);
    private GuestWaveController controller;
    private WaveNeedsPanelUI iconSource;
    private Action openWorkers;
    private TMP_Text title;
    private TMP_Text description;
    private TMP_Text footer;
    private Button startButton;
    private RectTransform panel;

    public void Initialize(GuestWaveController waveController, WaveNeedsPanelUI icons, Action manageWorkers)
    {
        controller = waveController;
        iconSource = icons;
        openWorkers = manageWorkers;
    }

    private void OnEnable()
    {
        if (rows.Count == 0) BuildUI();
        if (controller != null) controller.OnWaveStateChanged += HandleWaveStateChanged;
        Refresh();
    }

    private void OnDisable()
    {
        if (controller != null) controller.OnWaveStateChanged -= HandleWaveStateChanged;
    }

    private void HandleWaveStateChanged(GuestWaveState state)
    {
        if (state != GuestWaveState.Ready) gameObject.SetActive(false);
    }

    private void BuildUI()
    {
        panel = (RectTransform)transform;
        panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
        panel.pivot = new Vector2(0.5f, 0.5f);
        panel.anchoredPosition = Vector2.zero;
        panel.sizeDelta = new Vector2(940f, 750f);
        Image background = GetComponent<Image>();
        ResortMenuStyle.Panel(background);
        background.raycastTarget = true;

        ResortMenuStyle.Card("Forecast Header", panel, new Vector2(0f, 310f), new Vector2(876f, 82f), ResortMenuStyle.Teal);
        title = AddText("WaveForecastTitle", panel, new Vector2(-47f, 310f),
            new Vector2(690f, 46f), 32f, TextAlignmentOptions.Center);
        description = AddText("WaveForecastDescription", panel, new Vector2(0f, 261f),
            new Vector2(840f, 32f), 21f, TextAlignmentOptions.Center);
        title.color = ResortMenuStyle.Paper;
        title.fontStyle = FontStyles.Bold;
        description.color = WaveNeedRowUI.Muted;
        description.rectTransform.anchoredPosition = new Vector2(0f, 246f);

        Button close = AddButton("CloseWaveForecast", panel, new Vector2(366f, 310f),
            new Vector2(104f, 60f), "Close", ResortMenuStyle.Gold);
        close.onClick.AddListener(() => gameObject.SetActive(false));

        AddHeading("ServiceHeading", panel, new Vector2(-250f, 211f), new Vector2(230f, 30f), "SERVICE");
        AddHeading("DemandHeading", panel, new Vector2(96f, 211f), new Vector2(190f, 30f), "EXPECTED NEED");
        AddHeading("WorkerHeading", panel, new Vector2(300f, 211f), new Vector2(200f, 30f), "WORKER");

        for (int i = 0; i < WaveNeedPresentation.StableOrder.Length; i++)
        {
            ResortNeed need = WaveNeedPresentation.StableOrder[i];
            rows.Add(need, AddRow(panel, need, 157f - i * 68f));
        }

        footer = AddText("WaveForecastFooter", panel, new Vector2(0f, -208f),
            new Vector2(840f, 54f), 20f, TextAlignmentOptions.Center);
        footer.color = WaveNeedRowUI.Muted;

        Button workers = AddButton("ManageWorkersFromForecast", panel, new Vector2(-174f, -295f),
            new Vector2(320f, 64f), "Manage Workers", ResortMenuStyle.Gold);
        workers.onClick.AddListener(() => openWorkers?.Invoke());
        startButton = AddButton("StartWaveFromForecast", panel, new Vector2(174f, -295f),
            new Vector2(320f, 64f), "Start Wave", ResortMenuStyle.Action);
        startButton.onClick.AddListener(StartWave);
        foreach (RectTransform child in panel)
        {
            bool footerControl = child == footer.rectTransform || child == workers.transform || child == startButton.transform;
            Vector2 position = child.anchoredPosition;
            child.anchorMin = child.anchorMax = new Vector2(0.5f, footerControl ? 0f : 1f);
            child.anchoredPosition = position + Vector2.up * (footerControl ? 375f : -375f);
        }
    }

    private ForecastRow AddRow(RectTransform panel, ResortNeed need, float y)
    {
        GameObject rowObject = new GameObject("Forecast_" + need,
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        RectTransform rect = (RectTransform)rowObject.transform;
        rect.SetParent(panel, false);
        Place(rect, new Vector2(0f, y), new Vector2(850f, 62f));
        Image rowBackground = rowObject.GetComponent<Image>();
        ResortMenuStyle.SetRounded(rowBackground, ResortMenuStyle.Paper);
        rowBackground.raycastTarget = false;

        GameObject accentObject = new GameObject("ServiceAccent", typeof(RectTransform),
            typeof(CanvasRenderer), typeof(Image));
        RectTransform accentRect = (RectTransform)accentObject.transform;
        accentRect.SetParent(rect, false);
        Place(accentRect, new Vector2(-418f, 0f), new Vector2(5f, 54f));
        Image accent = accentObject.GetComponent<Image>();
        accent.raycastTarget = false;
        accent.color = WaveNeedPresentation.ColorFor(need);

        GameObject iconObject = new GameObject("NeedIcon", typeof(RectTransform),
            typeof(CanvasRenderer), typeof(RawImage));
        RectTransform iconRect = (RectTransform)iconObject.transform;
        iconRect.SetParent(rect, false);
        Place(iconRect, new Vector2(-378f, 0f), new Vector2(36f, 36f));
        RawImage icon = iconObject.GetComponent<RawImage>();
        icon.texture = iconSource != null ? iconSource.GetIconFor(need) : null;
        icon.color = WaveNeedPresentation.ColorFor(need);
        icon.raycastTarget = false;

        TMP_Text name = AddText("ServiceName", rect, new Vector2(-220f, 0f),
            new Vector2(245f, 35f), 24f, TextAlignmentOptions.MidlineLeft);
        name.text = WaveNeedPresentation.NameFor(need);
        name.color = ResortMenuStyle.Ink;
        name.fontStyle = FontStyles.Bold;
        TMP_Text demand = AddText("BaseDemand", rect, new Vector2(96f, 10f),
            new Vector2(145f, 33f), 27f, TextAlignmentOptions.Center);
        TMP_Text demandNote = AddText("DemandEmphasis", rect, new Vector2(96f, -16f),
            new Vector2(165f, 22f), 16f, TextAlignmentOptions.Center);
        TMP_Text worker = AddText("WorkerAssignment", rect, new Vector2(300f, 0f),
            new Vector2(200f, 36f), 22f, TextAlignmentOptions.Center);
        return new ForecastRow { Rect = rect, Background = rowBackground, Accent = accent,
            Demand = demand, DemandNote = demandNote, Worker = worker };
    }

    private void Refresh()
    {
        if (title == null) return;
        WaveDefinition next = controller != null && controller.CurrentState == GuestWaveState.Ready
            ? controller.CurrentWaveDefinition : null;
        bool hasNextWave = next != null;
        title.text = hasNextWave ? "UPCOMING WAVE " + next.WaveNumber : "NO UPCOMING WAVE";
        description.text = hasNextWave ? "Expected base demand and current Worker assignments"
            : "All configured waves are complete.";
        startButton.interactable = hasNextWave;

        int visibleCount = 0;
        int highestDemand = 0;
        int lowestDemand = int.MaxValue;
        foreach (ResortNeed need in WaveNeedPresentation.StableOrder)
        {
            ForecastRow row = rows[need];
            bool visible = hasNextWave && controller.IsNeedUnlocked(need);
            row.Rect.gameObject.SetActive(visible);
            if (!visible) continue;
            int units = BaseDemandFor(next, need);
            visibleCount++;
            highestDemand = Mathf.Max(highestDemand, units);
            lowestDemand = Mathf.Min(lowestDemand, units);
        }

        panel.sizeDelta = new Vector2(940f, Mathf.Max(475f, 750f - (5 - visibleCount) * 68f));
        int shownIndex = 0;
        foreach (ResortNeed need in WaveNeedPresentation.StableOrder)
        {
            ForecastRow row = rows[need];
            if (!row.Rect.gameObject.activeSelf) continue;
            row.Rect.anchoredPosition = new Vector2(0f, -218f - shownIndex++ * 68f);
            int units = BaseDemandFor(next, need);
            bool relativelyHigh = units > 0 && units == highestDemand && highestDemand > lowestDemand;
            row.Background.color = relativelyHigh ? ResortMenuStyle.Gold
                : Color.Lerp(ResortMenuStyle.Paper, WaveNeedPresentation.ColorFor(need), 0.18f);
            row.Accent.color = relativelyHigh ? new Color(1f, 0.82f, 0.43f)
                : WaveNeedPresentation.ColorFor(need);
            row.Demand.text = units.ToString();
            row.Demand.color = ResortMenuStyle.Ink;
            row.DemandNote.text = relativelyHigh ? "HIGHER DEMAND" : string.Empty;
            row.DemandNote.color = ResortMenuStyle.Warning;

            bool foundStaffing = controller.TryGetServicePerformance(need, out ServicePerformance performance);
            row.Worker.text = !foundStaffing ? "Unavailable" : performance.Staffed ? "Staffed" : "No Worker";
            row.Worker.color = !foundStaffing ? WaveNeedRowUI.Muted
                : performance.Staffed ? ResortMenuStyle.Success : ResortMenuStyle.Warning;
        }

        footer.text = !hasNextWave ? "There is no configured wave to start."
            : visibleCount == 0 ? "No purchased services have forecast demand."
            : "Check staffing before your guests arrive.";
    }

    private static int BaseDemandFor(WaveDefinition definition, ResortNeed need)
    {
        int units = 0;
        if (definition.Demands == null) return units;
        foreach (NeedDemand demand in definition.Demands)
            if (demand.need == need) units += Mathf.Max(0, demand.units);
        return units;
    }

    private void StartWave()
    {
        if (controller == null || controller.CurrentState != GuestWaveState.Ready
            || controller.CurrentWaveDefinition == null) return;
        startButton.interactable = false;
        controller.StartWaveFromButton();
        if (controller.CurrentState == GuestWaveState.Ready) Refresh();
    }

    private static TMP_Text AddText(string name, Transform parent, Vector2 position,
        Vector2 size, float fontSize, TextAlignmentOptions alignment)
    {
        TMP_Text label = WaveNeedRowUI.CreateText(name, parent, position, size, fontSize, alignment);
        label.enableAutoSizing = true;
        label.fontSizeMin = Mathf.Max(16f, fontSize - 3f);
        label.fontSizeMax = fontSize;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.overflowMode = TextOverflowModes.Truncate;
        return label;
    }

    private static void AddHeading(string name, Transform parent, Vector2 position, Vector2 size, string value)
    {
        TMP_Text label = AddText(name, parent, position, size, 19f, TextAlignmentOptions.Center);
        label.text = value;
        label.color = WaveNeedRowUI.Muted;
        label.fontStyle = FontStyles.Bold;
    }

    internal static Button AddButton(string name, RectTransform parent, Vector2 position,
        Vector2 size, string label, Color color)
    {
        RectTransform rect = ResortMenuStyle.Group(name, parent, Vector2.one * 0.5f, position, size);
        bool lightFace = color.grayscale > 0.68f;
        return ResortMenuStyle.Button(rect, label, 23f, color, lightFace ? ResortMenuStyle.Ink : Color.white);
    }

    private static void Place(RectTransform rect, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }
}
