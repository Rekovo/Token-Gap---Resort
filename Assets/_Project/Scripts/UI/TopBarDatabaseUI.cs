using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class TopBarDatabaseUI : MonoBehaviour
{
    private static readonly Color ResortValueColor = new Color(1f, 0.83f, 0.43f);

    [SerializeField] private TMP_Text resortValueText;
    [SerializeField] private TMP_Text moneyText;
    [SerializeField] private TMP_Text energyText;
    [SerializeField] private TMP_Text guestsText;
    [SerializeField] private TMP_Text waveRewardText;
    [SerializeField] private GuestWaveController waveController;

    private TMP_Text generatedRewardText;
    private TMP_Text generatedEnergyText;
    private Coroutine resortValuePulse;
    private int displayedResortValue;
    private bool hasDisplayedResortValue;

    private void Awake()
    {
        FindController();
        ConfigureLabel(resortValueText, 430f, 42f, 24f);
        if (resortValueText != null) resortValueText.color = ResortValueColor;
        ConfigureLabel(moneyText, 300f, 34f, 22f);
        ConfigureLabel(guestsText, 260f, 32f, 21f);

        if (energyText == null && moneyText != null)
        {
            energyText = CreateResourceLabel("EnergyText", moneyText,
                moneyText.transform.GetSiblingIndex() + 1);
            generatedEnergyText = energyText;
        }
        ConfigureLabel(energyText, 270f, 34f, 22f);

        if (waveRewardText == null && moneyText != null)
        {
            // Keep the existing reward cue beneath Coins, outside the layout's item count.
            GameObject rewardObject = new GameObject("WaveRewardText", typeof(RectTransform),
                typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            rewardObject.transform.SetParent(moneyText.transform, false);
            RectTransform rewardRect = (RectTransform)rewardObject.transform;
            rewardRect.anchorMin = rewardRect.anchorMax = new Vector2(0f, 0f);
            rewardRect.pivot = new Vector2(0f, 1f);
            rewardRect.anchoredPosition = new Vector2(0f, -3f);
            rewardRect.sizeDelta = new Vector2(300f, 30f);
            waveRewardText = rewardObject.GetComponent<TMP_Text>();
            waveRewardText.font = moneyText.font;
            waveRewardText.fontSize = 25f;
            waveRewardText.color = new Color(0.68f, 0.95f, 0.72f);
            waveRewardText.alignment = TextAlignmentOptions.MidlineLeft;
            waveRewardText.raycastTarget = false;
            waveRewardText.text = string.Empty;
            generatedRewardText = waveRewardText;
        }
    }

    private void FindController()
    {
        if (waveController == null) waveController = FindAnyObjectByType<GuestWaveController>();
    }

    private static void ConfigureLabel(TMP_Text label, float width, float fontSize, float minimumFontSize)
    {
        if (label == null) return;
        label.fontSize = fontSize;
        label.enableAutoSizing = true;
        label.fontSizeMin = minimumFontSize;
        label.fontSizeMax = fontSize;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.overflowMode = TextOverflowModes.Ellipsis;
        label.raycastTarget = false;
        if (label.TryGetComponent(out LayoutElement layout))
        {
            layout.preferredWidth = width;
            layout.preferredHeight = 60f;
        }
    }

    private static TMP_Text CreateResourceLabel(string labelName, TMP_Text template, int siblingIndex)
    {
        GameObject labelObject = new GameObject(labelName, typeof(RectTransform),
            typeof(CanvasRenderer), typeof(TextMeshProUGUI), typeof(LayoutElement));
        labelObject.transform.SetParent(template.transform.parent, false);
        labelObject.transform.SetSiblingIndex(siblingIndex);
        TMP_Text label = labelObject.GetComponent<TMP_Text>();
        label.font = template.font;
        label.fontStyle = template.fontStyle;
        label.color = template.color;
        label.alignment = template.alignment;
        return label;
    }

    private void OnEnable()
    {
        FindController();
        if (waveController != null)
        {
            waveController.OnWaveResult += HandleWaveResult;
            waveController.OnWaveStarted += HandleWaveStarted;
            waveController.OnWaveStateChanged += HandleWaveStateChanged;
            waveController.OnGuestCountChanged += HandleGuestCountChanged;
            waveController.OnCurrencyChanged += UpdateMoney;
            waveController.OnResortValueChanged += HandleResortValueChanged;
        }
        // Reading a save establishes the baseline and must never play the gain cue.
        hasDisplayedResortValue = false;
        RefreshBalances();
    }

    private void Start() => RefreshBalances();

    private void OnDisable()
    {
        if (waveController != null)
        {
            waveController.OnWaveResult -= HandleWaveResult;
            waveController.OnWaveStarted -= HandleWaveStarted;
            waveController.OnWaveStateChanged -= HandleWaveStateChanged;
            waveController.OnGuestCountChanged -= HandleGuestCountChanged;
            waveController.OnCurrencyChanged -= UpdateMoney;
            waveController.OnResortValueChanged -= HandleResortValueChanged;
        }
        if (resortValuePulse != null) StopCoroutine(resortValuePulse);
        resortValuePulse = null;
        if (resortValueText != null)
        {
            resortValueText.color = ResortValueColor;
            resortValueText.rectTransform.localScale = Vector3.one;
        }
    }

    private void HandleWaveResult(float satisfaction, int rating, int coins)
    {
        if (waveRewardText != null) waveRewardText.text = $"+{coins:N0}";
    }

    private void HandleWaveStarted(int _)
    {
        if (waveRewardText != null) waveRewardText.text = string.Empty;
        UpdateGuests();
    }

    private void HandleWaveStateChanged(GuestWaveState _) => UpdateGuests();
    private void HandleGuestCountChanged(int _, int __) => UpdateGuests();

    private void RefreshBalances()
    {
        UpdateMoney();
        UpdateResortValue(waveController != null ? waveController.CurrentResortValue : 0, false);
    }

    public void UpdateMoney()
    {
        FindController();
        if (waveController == null) return;
        if (moneyText != null) moneyText.text = "Coins: " + waveController.CurrentCoins.ToString("N0");
        if (energyText != null) energyText.text = "Energy: " + waveController.CurrentEnergy.ToString("N0");
        UpdateGuests();
    }

    private void HandleResortValueChanged(int value) => UpdateResortValue(value, true);

    private void UpdateResortValue(int value, bool allowFeedback)
    {
        if (resortValueText == null) return;
        bool increased = hasDisplayedResortValue && value > displayedResortValue;
        displayedResortValue = value;
        hasDisplayedResortValue = true;
        resortValueText.text = "RESORT VALUE  " + value.ToString("N0");
        if (!allowFeedback || !increased) return;
        if (resortValuePulse != null) StopCoroutine(resortValuePulse);
        resortValuePulse = StartCoroutine(PulseResortValue());
    }

    private IEnumerator PulseResortValue()
    {
        const float duration = 0.7f;
        Color highlight = new Color(1f, 0.96f, 0.68f);
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float pulse = Mathf.Sin(Mathf.Clamp01(elapsed / duration) * Mathf.PI);
            resortValueText.color = Color.Lerp(ResortValueColor, highlight, pulse);
            resortValueText.rectTransform.localScale = Vector3.one * (1f + 0.06f * pulse);
            yield return null;
        }
        resortValueText.color = ResortValueColor;
        resortValueText.rectTransform.localScale = Vector3.one;
        resortValuePulse = null;
    }

    private void UpdateGuests()
    {
        if (guestsText != null && waveController != null)
            guestsText.text = $"Guests: {waveController.GuestsArrived}/{waveController.TotalGuests}";
    }

    private void OnDestroy()
    {
        if (generatedRewardText != null) Destroy(generatedRewardText.gameObject);
        if (generatedEnergyText != null) Destroy(generatedEnergyText.gameObject);
    }
}
