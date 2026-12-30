using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

internal sealed class SuddenRushNotice
{
    private readonly RectTransform panel;
    private readonly TMP_Text title;
    private readonly TMP_Text detail;
    private readonly Button move;
    private readonly Button energy;
    private readonly Button dismiss;
    private readonly TMP_Text dismissLabel;
    private readonly GuestWaveController controller;
    private ResortNeed? target;
    private float feedbackUntil;
    private float nextEnergyRefresh;
    private string feedback;
    private bool staffed;
    private bool boosted;

    public bool IsVisible => panel.gameObject.activeSelf;

    public SuddenRushNotice(Transform parent, GuestWaveController controller, Action<ResortNeed> openWorkers)
    {
        this.controller = controller;
        var root = new GameObject("SuddenRushNotice", typeof(RectTransform), typeof(Image));
        panel = (RectTransform)root.transform;
        panel.SetParent(parent, false);
        panel.anchorMin = panel.anchorMax = panel.pivot = Vector2.one;
        panel.anchoredPosition = new Vector2(-24f, -116f);
        panel.sizeDelta = new Vector2(518f, 142f);
        ResortMenuStyle.Panel(root.GetComponent<Image>());
        title = WaveNeedRowUI.CreateText("RushTitle", panel, new Vector2(0f, 48f),
            new Vector2(470f, 28f), 24f, TextAlignmentOptions.Center);
        title.color = ResortMenuStyle.Warning;
        detail = WaveNeedRowUI.CreateText("RushDetail", panel, new Vector2(0f, 15f),
            new Vector2(470f, 30f), 21f, TextAlignmentOptions.Center);
        detail.color = ResortMenuStyle.Ink;
        move = UpcomingWavePanelUI.AddButton("RushMoveWorker", panel, new Vector2(-132f, -31f),
            new Vector2(218f, 52f), "Move Worker Here", ResortMenuStyle.Action);
        energy = UpcomingWavePanelUI.AddButton("RushUseEnergy", panel, new Vector2(55f, -31f),
            new Vector2(140f, 52f), "Use Energy", ResortMenuStyle.Sky);
        dismiss = UpcomingWavePanelUI.AddButton("RushIgnore", panel, new Vector2(191f, -31f),
            new Vector2(116f, 52f), "Ignore", ResortMenuStyle.Gold);
        dismissLabel = dismiss.GetComponentInChildren<TMP_Text>();
        move.onClick.AddListener(() => { if (target.HasValue) openWorkers(target.Value); });
        energy.onClick.AddListener(() => { if (target.HasValue) controller.TryBoost(target.Value); });
        dismiss.onClick.AddListener(() =>
        {
            controller.RushDismissed = true;
            Clear();
        });
        Clear();
    }

    public void Show(ResortNeed need)
    {
        target = need;
        nextEnergyRefresh = 0f;
        controller.TryGetServicePerformance(need, out ServicePerformance rate);
        staffed = rate.Staffed;
        boosted = rate.EnergyBoosted;
        title.text = "SUDDEN RUSH  •  " + WaveNeedPresentation.NameFor(need);
    }

    public void Clear()
    {
        target = null;
        feedback = null;
        panel.gameObject.SetActive(false);
    }

    public void HandlePerformanceChanged(ServicePerformance rate)
    {
        if (rate.Need != target) return;
        if ((!staffed && rate.Staffed) || (!boosted && rate.EnergyBoosted))
        {
            feedback = rate.Staffed && !staffed ? "Worker assigned. Service is faster."
                : "Energy boost active. Service is faster.";
            feedbackUntil = Time.unscaledTime + 4f;
        }
        staffed = rate.Staffed;
        boosted = rate.EnergyBoosted;
        nextEnergyRefresh = 0f;
    }

    public void Refresh(bool menuOpen)
    {
        bool showFeedback = feedback != null && Time.unscaledTime < feedbackUntil;
        if (target.HasValue && !showFeedback && !controller.IsRushQueueActive(target.Value))
        {
            controller.RushDismissed = true;
            Clear();
        }
        panel.gameObject.SetActive(target.HasValue && !menuOpen && controller.CurrentState != GuestWaveState.Paused);
        if (!IsVisible) return;
        if (panel.parent is RectTransform canvas)
        {
            Rect safe = ResortMenuStyle.SafeBounds(canvas);
            panel.anchoredPosition = safe.max - canvas.rect.max - new Vector2(24f, 116f);
            float fit = Mathf.Min(1f, (safe.width - 48f) / panel.rect.width, (safe.height - 164f) / panel.rect.height);
            panel.localScale = Vector3.one * Mathf.Max(0.1f, fit);
        }
        move.interactable = !staffed;
        if (Time.unscaledTime >= nextEnergyRefresh)
        {
            energy.interactable = controller.CanBoost(target.Value);
            nextEnergyRefresh = Time.unscaledTime + 0.2f;
        }
        detail.text = showFeedback ? feedback : "Extra demand at " + WaveNeedPresentation.BuildingNameFor(target.Value);
        dismissLabel.text = showFeedback ? "Close" : "Ignore";
    }
}
