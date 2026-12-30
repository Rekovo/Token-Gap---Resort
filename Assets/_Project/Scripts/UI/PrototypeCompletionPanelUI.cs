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
    private ResortCelebration celebration;
    private TMP_Text resortValue;
    private TMP_Text coins;
    private TMP_Text energy;
    private TMP_Text reputation;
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
        celebration.Play();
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
        resortValue.text = $"{controller.CurrentResortValue:N0}";
        coins.text = $"{controller.CurrentCoins:N0}";
        energy.text = $"{controller.CurrentEnergy:N0}";
        reputation.text = $"{controller.CurrentReputation:N0}";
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
        ResortMenuStyle.FitDialog(card);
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
        card = AddImage("CompletionCard", backdrop, Vector2.zero,
            new Vector2(CardWidth, CardHeight), ResortMenuStyle.Cream);
        ResortMenuStyle.Panel(card.GetComponent<Image>());
        RectTransform hero = AddImage("CompletionHeader", card, new Vector2(0f, 195f),
            new Vector2(820f, 192f), ResortMenuStyle.Teal);
        TMP_Text heading = Text("CompletionHeading", hero, new Vector2(0f, 20f),
            new Vector2(760f, 72f), 53f, ResortMenuStyle.Paper);
        heading.text = "All waves complete!";
        heading.fontStyle = FontStyles.Bold;
        Text("CompletedWaves", hero, new Vector2(0f, -45f), new Vector2(720f, 36f),
            26f, ResortMenuStyle.Mint).text = "8 of 8 waves completed";
        AddImage("CompletedProgress", hero, new Vector2(0f, -73f),
            new Vector2(320f, 8f), ResortMenuStyle.Gold);

        RectTransform valueCard = AddImage("ResortValueCard", card, new Vector2(0f, 34f),
            new Vector2(800f, 104f), ResortMenuStyle.Mint);
        Text("ResortValueLabel", valueCard, new Vector2(0f, 25f), new Vector2(760f, 28f),
            21f, ResortMenuStyle.Success).text = "Resort value";
        resortValue = Text("FinalResortValue", valueCard, new Vector2(0f, -16f),
            new Vector2(760f, 52f), 42f, ResortMenuStyle.Ink);
        resortValue.fontStyle = FontStyles.Bold;

        coins = AddStat("Coins", -272f, ResortMenuStyle.Gold);
        energy = AddStat("Energy", 0f, ResortMenuStyle.Sky);
        reputation = AddStat("Reputation", 272f, ResortMenuStyle.Lilac);

        returnButton = UpcomingWavePanelUI.AddButton("ReturnToResort", card,
            new Vector2(0f, -241f), new Vector2(680f, 82f), "Return to Resort",
            ResortMenuStyle.Action);
        TMP_Text buttonLabel = returnButton.GetComponentInChildren<TMP_Text>();
        buttonLabel.fontSize = 29f;
        buttonLabel.fontSizeMin = 26f;
        buttonLabel.fontSizeMax = 29f;
        returnButton.onClick.AddListener(Return);
        OnRectTransformDimensionsChange();
    }

    private TMP_Text AddStat(string name, float x, Color color)
    {
        RectTransform stat = AddImage(name + "Card", card, new Vector2(x, -106f),
            new Vector2(256f, 82f), color);
        Text(name + "Label", stat, new Vector2(0f, -22f), new Vector2(224f, 22f),
            18f, ResortMenuStyle.Ink).text = name;
        TMP_Text value = Text(name + "Value", stat, new Vector2(0f, 8f),
            new Vector2(224f, 36f), 30f, ResortMenuStyle.Ink);
        value.fontStyle = FontStyles.Bold;
        return value;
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
