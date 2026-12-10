using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Terminal presentation of the eight-wave prototype; all values come from the save.</summary>
public sealed class PrototypeCompletionPanelUI : MonoBehaviour
{
    private const float CardWidth = 900f;
    private const float CardHeight = 650f;
    private GuestWaveController controller;
    private Action returnToResort;
    private RectTransform card;
    private TMP_Text resortValue;
    private TMP_Text coins;
    private TMP_Text energy;
    private Button returnButton;
    private bool actionPending;

    public bool IsShowing => gameObject.activeSelf;

    public void Initialize(GuestWaveController waves, Action onReturn)
    {
        controller = waves;
        returnToResort = onReturn;
        BuildUI();
    }

    public void Show()
    {
        if (controller == null || !controller.IsPrototypeComplete) return;
        actionPending = false;
        returnButton.interactable = true;
        Refresh();
        transform.SetAsLastSibling();
        gameObject.SetActive(true);
    }

    public void Hide() => gameObject.SetActive(false);

    private void OnEnable()
    {
        if (controller == null) return;
        controller.OnCurrencyChanged += Refresh;
        controller.OnResortValueChanged += HandleResortValueChanged;
        Refresh();
    }

    private void OnDisable()
    {
        if (controller == null) return;
        controller.OnCurrencyChanged -= Refresh;
        controller.OnResortValueChanged -= HandleResortValueChanged;
    }

    private void HandleResortValueChanged(int _) => Refresh();

    private void Refresh()
    {
        if (controller == null || resortValue == null) return;
        resortValue.text = $"RESORT VALUE  •  {controller.CurrentResortValue:N0}";
        coins.text = $"COINS\n{controller.CurrentCoins:N0}";
        energy.text = $"ENERGY\n{controller.CurrentEnergy:N0}";
    }

    private void Return()
    {
        if (actionPending) return;
        actionPending = true;
        returnButton.interactable = false;
        returnToResort?.Invoke();
        if (isActiveAndEnabled)
        {
            actionPending = false;
            returnButton.interactable = true;
        }
    }

    private void OnRectTransformDimensionsChange()
    {
        if (card == null) return;
        Rect bounds = ((RectTransform)transform).rect;
        float scale = Mathf.Min(1.35f, (bounds.width - 40f) / CardWidth,
            (bounds.height - 40f) / CardHeight);
        card.localScale = Vector3.one * Mathf.Max(0.5f, scale);
    }

    private void BuildUI()
    {
        RectTransform backdrop = (RectTransform)transform;
        backdrop.anchorMin = Vector2.zero;
        backdrop.anchorMax = Vector2.one;
        backdrop.offsetMin = Vector2.zero;
        backdrop.offsetMax = Vector2.zero;
        Image shade = GetComponent<Image>();
        shade.color = new Color(0.025f, 0.08f, 0.08f, 0.90f);
        shade.raycastTarget = true;

        card = AddImage("CompletionCard", backdrop, Vector2.zero,
            new Vector2(CardWidth, CardHeight), new Color(0.08f, 0.20f, 0.18f, 1f));
        RectTransform accent = AddImage("GoldAccent", card, new Vector2(0f, 293f),
            new Vector2(810f, 6f), new Color(1f, 0.79f, 0.43f));
        accent.GetComponent<Image>().raycastTarget = false;
        Text("CompletionHeading", card, new Vector2(0f, 239f),
            new Vector2(820f, 62f), 48f, new Color(1f, 0.82f, 0.43f)).text = "Prototype Complete!";
        TMP_Text message = Text("CompletionMessage", card, new Vector2(0f, 168f),
            new Vector2(800f, 66f), 27f, new Color(0.88f, 0.96f, 0.90f));
        message.textWrappingMode = TextWrappingModes.Normal;
        message.text = "Congratulations! You completed all eight waves\nand built a thriving resort.";
        Text("CompletedWaves", card, new Vector2(0f, 101f),
            new Vector2(760f, 38f), 29f, Color.white).text = "WAVES COMPLETED  •  8/8";

        RectTransform valueCard = AddImage("ResortValueCard", card, new Vector2(0f, 10f),
            new Vector2(800f, 92f), new Color(0.22f, 0.36f, 0.27f, 1f));
        resortValue = Text("FinalResortValue", valueCard, Vector2.zero,
            new Vector2(760f, 60f), 35f, new Color(1f, 0.85f, 0.51f));

        RectTransform coinCard = AddImage("CoinBalanceCard", card, new Vector2(-204f, -106f),
            new Vector2(392f, 82f), new Color(0.13f, 0.31f, 0.26f, 1f));
        coins = Text("FinalCoins", coinCard, Vector2.zero,
            new Vector2(360f, 70f), 27f, Color.white);
        coins.textWrappingMode = TextWrappingModes.Normal;
        RectTransform energyCard = AddImage("EnergyBalanceCard", card, new Vector2(204f, -106f),
            new Vector2(392f, 82f), new Color(0.13f, 0.31f, 0.26f, 1f));
        energy = Text("FinalEnergy", energyCard, Vector2.zero,
            new Vector2(360f, 70f), 27f, Color.white);
        energy.textWrappingMode = TextWrappingModes.Normal;

        returnButton = UpcomingWavePanelUI.AddButton("ReturnToResort", card,
            new Vector2(0f, -241f), new Vector2(680f, 82f), "RETURN TO RESORT",
            new Color(0.20f, 0.50f, 0.36f));
        TMP_Text buttonLabel = returnButton.GetComponentInChildren<TMP_Text>();
        buttonLabel.fontSize = 29f;
        buttonLabel.fontSizeMin = 26f;
        buttonLabel.fontSizeMax = 29f;
        returnButton.onClick.AddListener(Return);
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
