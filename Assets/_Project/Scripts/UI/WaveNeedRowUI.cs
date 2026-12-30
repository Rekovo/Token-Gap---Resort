using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class WaveNeedRowUI : MonoBehaviour
{
    internal static readonly Color CardCream = new Color32(255, 245, 220, 253);
    internal static readonly Color HeaderTeal = new Color32(23, 100, 91, 255);
    internal static readonly Color ButtonGold = new Color32(255, 222, 153, 255);
    internal static readonly Color CardShadow = new Color32(17, 47, 42, 105);
    internal static readonly Color Ink = new Color32(32, 63, 58, 255);
    internal static readonly Color Muted = new Color32(76, 101, 90, 255);

    private ResortNeed need;
    private Color accent;
    private Image background;
    private Button button;
    private TMP_Text count;
    private Image countBadge;
    private bool finished;
    private int shownCompleted = -1;
    private int shownTotal = -1;
    private TMP_Text status;
    private TMP_Text queue;
    private TMP_Text service;
    private TMP_Text manage;
    private Image track;
    private Image fill;

    public void Initialize(ResortNeed serviceNeed, Texture icon, Action<ResortNeed> onSelected)
    {
        need = serviceNeed;
        accent = WaveNeedPresentation.ColorFor(need);
        background = gameObject.AddComponent<Image>();
        ResortMenuStyle.SetRounded(background, ResortMenuStyle.Paper);
        button = gameObject.AddComponent<Button>();
        button.targetGraphic = background;
        button.onClick.AddListener(() => onSelected(need));

        Image badge = AddImage("NeedBadge", transform, accent);
        ResortMenuStyle.SetRounded(badge, accent, true);
        badge.rectTransform.anchorMin = badge.rectTransform.anchorMax = new Vector2(0f, 1f);
        badge.rectTransform.offsetMin = new Vector2(12f, -45f);
        badge.rectTransform.offsetMax = new Vector2(46f, -11f);

        if (icon != null)
        {
            var iconObject = new GameObject("NeedIcon", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
            var graphic = iconObject.GetComponent<RawImage>();
            graphic.transform.SetParent(badge.transform, false);
            Place(graphic.rectTransform, Vector2.zero, new Vector2(22f, 22f));
            graphic.texture = icon;
            graphic.color = Ink;
            graphic.raycastTarget = false;
        }

        TMP_Text name = AddLabel("NeedName", 22f, TextAlignmentOptions.MidlineLeft, Ink, 56f, -223f, 9f, 35f);
        name.fontStyle = FontStyles.Bold;
        name.text = WaveNeedPresentation.NameFor(need);

        countBadge = AddImage("ProgressBadge", transform, ResortMenuStyle.Paper);
        ResortMenuStyle.SetRounded(countBadge, ResortMenuStyle.Paper, true);
        RectTransform badgeRect = countBadge.rectTransform;
        badgeRect.anchorMin = badgeRect.anchorMax = badgeRect.pivot = Vector2.one;
        badgeRect.anchoredPosition = new Vector2(-12f, -9f);
        badgeRect.sizeDelta = new Vector2(108f, 35f);
        count = ResortMenuStyle.Label("Completion", badgeRect, "", 21f, Ink, 4f);

        status = AddLabel("ServiceStatus", 15f, TextAlignmentOptions.MidlineRight, Muted, 0f, -130f, 11f, 31f);
        status.rectTransform.anchorMin = Vector2.one;
        status.rectTransform.offsetMin = new Vector2(-220f, -42f);

        queue = AddLabel("QueueAndProcessing", 17f, TextAlignmentOptions.MidlineLeft, Muted, 56f, -14f, 46f, 24f);
        service = AddLabel("StaffingAndCapacity", 15f, TextAlignmentOptions.MidlineLeft, Muted, 56f, -108f, 72f, 24f);
        manage = AddLabel("Manage", 15f, TextAlignmentOptions.MidlineRight, ResortMenuStyle.Teal, 0f, -13f, 72f, 24f);
        manage.rectTransform.anchorMin = Vector2.one;
        manage.rectTransform.offsetMin = new Vector2(-102f, -96f);
        manage.text = "Manage >";
        manage.fontStyle = FontStyles.Bold;

        track = AddImage("ProgressTrack", transform, new Color32(221, 225, 214, 255));
        ResortMenuStyle.SetRounded(track, new Color32(221, 225, 214, 255), true);
        fill = AddImage("ProgressFill", track.transform, accent);
        ResortMenuStyle.SetRounded(fill, accent, true);
        SetExpanded(false, false);
    }

    public void SetExpanded(bool expanded, bool managementAvailable)
    {
        queue.gameObject.SetActive(expanded);
        service.gameObject.SetActive(expanded);
        manage.gameObject.SetActive(expanded && managementAvailable);
        button.interactable = !expanded || managementAvailable;
        PlaceTop(track.rectTransform, 56f, -14f, expanded ? 104f : 52f, 7f);
    }

    public void SetSnapshot(WaveNeedSnapshot snapshot)
    {
        int total = Mathf.Max(0, snapshot.Total);
        int completed = Mathf.Clamp(snapshot.Completed, 0, total);
        bool fullyServed = total > 0 && completed == total && snapshot.Arrived >= total
            && snapshot.Waiting == 0 && snapshot.Processing == 0;
        if (finished != fullyServed || (!fullyServed && (shownCompleted != completed || shownTotal != total)))
        {
            finished = fullyServed;
            shownCompleted = completed;
            shownTotal = total;
            count.text = finished ? "Finished" : $"{completed} / {total}";
            count.color = finished ? ResortMenuStyle.Success : ResortMenuStyle.Ink;
            countBadge.color = finished ? ResortMenuStyle.Mint : ResortMenuStyle.Paper;

            RectTransform fillRect = fill.rectTransform;
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = new Vector2(total > 0 ? (float)completed / total : 0f, 1f);
            fillRect.offsetMin = fillRect.offsetMax = Vector2.zero;
            fill.enabled = completed > 0;
        }

        SetStatus(snapshot.Status);
    }

    private void SetStatus(WaveNeedStatus value)
    {
        bool bottleneck = !finished && value == WaveNeedStatus.Bottleneck;
        status.text = bottleneck ? "Bottleneck" : !finished && value == WaveNeedStatus.Recovering ? "Recovering" : string.Empty;
        status.color = bottleneck ? ResortMenuStyle.Warning : ResortMenuStyle.Success;
        fill.color = finished ? ResortMenuStyle.Success : bottleneck ? new Color32(218, 120, 71, 255) : accent;
        Color tint = bottleneck ? new Color32(255, 202, 166, 255) : accent;
        background.color = Color.Lerp(ResortMenuStyle.Paper, tint, 0.24f);
    }

    public void SetQueueFeedback(int waiting, int processing, int trendDirection)
    {
        if (finished)
        {
            queue.text = "All guests served";
            queue.color = ResortMenuStyle.Success;
            return;
        }

        string trend = trendDirection switch { > 0 => "  •  Growing queue", < 0 => "  •  Queue easing", _ => string.Empty };
        queue.text = $"{Mathf.Max(0, waiting)} waiting  •  {Mathf.Max(0, processing)} serving{trend}";
        queue.color = trendDirection > 0 ? new Color32(147, 63, 32, 255) : Muted;
    }

    public void SetServiceInfo(bool staffed, int places, bool boosted)
    {
        service.text = (staffed ? "Staffed" : "No worker")
            + $"  •  {places} seats" + (boosted ? "  •  Boosted" : string.Empty);
    }

    private TMP_Text AddLabel(string objectName, float fontSize, TextAlignmentOptions alignment, Color color,
        float left, float right, float top, float height)
    {
        TMP_Text label = CreateText(objectName, transform, Vector2.zero, Vector2.zero, fontSize, alignment);
        label.color = color;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.overflowMode = TextOverflowModes.Truncate;
        label.enableAutoSizing = true;
        label.fontSizeMin = fontSize - 3f;
        label.fontSizeMax = fontSize;
        PlaceTop(label.rectTransform, left, right, top, height);
        return label;
    }

    internal static void PlaceTop(RectTransform rect, float left, float right, float top, float height)
    {
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(left, -top - height);
        rect.offsetMax = new Vector2(right, -top);
    }

    internal static Image AddImage(string objectName, Transform parent, Color color)
    {
        var obj = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        obj.transform.SetParent(parent, false);
        Image image = obj.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    public static TMP_Text CreateText(string objectName, Transform parent, Vector2 position,
        Vector2 size, float fontSize, TextAlignmentOptions alignment)
    {
        var obj = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        obj.transform.SetParent(parent, false);
        TMP_Text label = obj.GetComponent<TMP_Text>();
        Place(label.rectTransform, position, size);
        label.font = TMP_Settings.defaultFontAsset;
        label.fontSize = fontSize;
        label.alignment = alignment;
        label.raycastTarget = false;
        return label;
    }

    private static void Place(RectTransform rect, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }
}
