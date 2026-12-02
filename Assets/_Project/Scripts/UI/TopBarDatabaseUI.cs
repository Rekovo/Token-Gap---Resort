using UnityEngine;
using TMPro;
using UnityEngine.UI;

public class TopBarDatabaseUI : MonoBehaviour
{
    [SerializeField] private TMP_Text moneyText;
    [SerializeField] private TMP_Text energyText;
    [SerializeField] private TMP_Text guestsText;
    [SerializeField] private TMP_Text waveRewardText;
    [SerializeField] private GuestWaveController waveController;

    private ResortDatabase database;
    private string playerId = "test-player-001";
    private TMP_Text generatedRewardText;
    private TMP_Text generatedEnergyText;

    private void EnsureDatabase()
    {
        if (database != null) return;
        if (waveController == null) waveController = FindAnyObjectByType<GuestWaveController>();
        if (waveController != null) playerId = waveController.PlayerId;
        database = new ResortDatabase();
        database.CreateNewPlayer(playerId);
    }

    private void Awake()
    {
        EnsureDatabase();
        if (energyText == null && moneyText != null)
        {
            energyText = CreateResourceLabel("EnergyText", moneyText,
                moneyText.transform.GetSiblingIndex() + 1);
            generatedEnergyText = energyText;
        }
        if (waveRewardText == null && moneyText != null)
        {
            GameObject rewardObject = new GameObject("WaveRewardText", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            rewardObject.transform.SetParent(moneyText.transform.parent, false);
            RectTransform rewardRect = (RectTransform)rewardObject.transform;
            RectTransform moneyRect = moneyText.rectTransform;
            rewardRect.anchorMin = moneyRect.anchorMin;
            rewardRect.anchorMax = moneyRect.anchorMax;
            rewardRect.pivot = moneyRect.pivot;
            rewardRect.sizeDelta = moneyRect.sizeDelta;
            rewardRect.anchoredPosition = moneyRect.anchoredPosition + Vector2.down * (moneyRect.rect.height + 4f);
            waveRewardText = rewardObject.GetComponent<TMP_Text>();
            waveRewardText.font = moneyText.font;
            waveRewardText.fontSize = moneyText.fontSize;
            waveRewardText.color = moneyText.color;
            waveRewardText.alignment = moneyText.alignment;
            generatedRewardText = waveRewardText;
        }
    }

    /// <summary>Matches a resource label to the existing HUD layout and text style.</summary>
    private static TMP_Text CreateResourceLabel(string labelName, TMP_Text template, int siblingIndex)
    {
        GameObject labelObject = new GameObject(labelName, typeof(RectTransform),
            typeof(CanvasRenderer), typeof(TextMeshProUGUI), typeof(LayoutElement));
        labelObject.transform.SetParent(template.transform.parent, false);
        labelObject.transform.SetSiblingIndex(siblingIndex);
        TMP_Text label = labelObject.GetComponent<TMP_Text>();
        label.font = template.font;
        label.fontSize = template.fontSize;
        label.fontStyle = template.fontStyle;
        label.color = template.color;
        label.alignment = template.alignment;
        label.enableAutoSizing = true;
        label.fontSizeMin = 24f;
        label.fontSizeMax = template.fontSize;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.overflowMode = TextOverflowModes.Ellipsis;
        label.raycastTarget = false;
        LayoutElement layout = labelObject.GetComponent<LayoutElement>();
        LayoutElement sourceLayout = template.GetComponent<LayoutElement>();
        layout.preferredWidth = sourceLayout != null ? sourceLayout.preferredWidth : 250f;
        layout.preferredHeight = sourceLayout != null ? sourceLayout.preferredHeight : 60f;
        return label;
    }

    private void OnEnable()
    {
        EnsureDatabase();
        if (waveController == null) waveController = FindAnyObjectByType<GuestWaveController>();
        if (waveController != null)
        {
            waveController.OnWaveResult += HandleWaveResult;
            waveController.OnWaveStarted += HandleWaveStarted;
            waveController.OnWaveStateChanged += HandleWaveStateChanged;
            waveController.OnGuestCountChanged += HandleGuestCountChanged;
            waveController.OnCurrencyChanged += UpdateMoney;
        }
        UpdateMoney();
    }

    private void OnDisable()
    {
        if (waveController != null)
        {
            waveController.OnWaveResult -= HandleWaveResult;
            waveController.OnWaveStarted -= HandleWaveStarted;
            waveController.OnWaveStateChanged -= HandleWaveStateChanged;
            waveController.OnGuestCountChanged -= HandleGuestCountChanged;
            waveController.OnCurrencyChanged -= UpdateMoney;
        }
    }

    private void HandleWaveResult(float satisfaction, int rating, int coins)
    {
        if (waveRewardText != null) waveRewardText.text = $"+{coins}";
    }

    private void HandleWaveStarted(int _) 
    {
        if (waveRewardText != null) waveRewardText.text = string.Empty;
        UpdateGuests();
    }

    private void HandleWaveStateChanged(GuestWaveState _) => UpdateGuests();
    private void HandleGuestCountChanged(int _, int __) => UpdateGuests();

    public void UpdateMoney()
    {
        EnsureDatabase();
        int coins = database.GetCurrencyAmount(playerId, "COINS");
        int energy = database.GetCurrencyAmount(playerId, "ENERGY");
        if (moneyText != null) moneyText.text = "Coins: " + coins;
        if (energyText != null) energyText.text = "Energy: " + energy;
        UpdateGuests();
    }

    private void UpdateGuests()
    {
        if (guestsText != null && waveController != null)
            guestsText.text = $"Guests: {waveController.GuestsArrived}/{waveController.TotalGuests}";
    }

    private void OnDestroy()
    {
        database?.Dispose();
        if (generatedRewardText != null) Destroy(generatedRewardText.gameObject);
        if (generatedEnergyText != null) Destroy(generatedEnergyText.gameObject);
    }
}
