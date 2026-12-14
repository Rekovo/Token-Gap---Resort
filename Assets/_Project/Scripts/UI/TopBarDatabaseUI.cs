using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class TopBarDatabaseUI : MonoBehaviour
{
    private static readonly Color ResortValueColor = new Color(1f, 0.83f, 0.43f);
    private static readonly Color ReadyStatusColor = new Color32(210, 242, 226, 255);

    [SerializeField] private TMP_Text resortValueText;
    [SerializeField] private TMP_Text moneyText;
    [SerializeField] private TMP_Text energyText;
    [SerializeField] private TMP_Text guestsText;
    [SerializeField] private GuestWaveController waveController;

    private TMP_Text generatedEnergyText;
    private int? waveRewardCoins;
    private Coroutine resortValuePulse;
    private int displayedResortValue;
    private bool hasDisplayedResortValue;

    private void Awake()
    {
        FindController();
        ConfigureLabel(resortValueText, 430f, 42f, 24f);
        if (resortValueText != null) resortValueText.color = ResortValueColor;
        ConfigureLabel(moneyText, 300f, 34f, 22f);
        if (moneyText != null) moneyText.richText = true;
        ConfigureLabel(guestsText, 430f, 28f, 21f);

        if (energyText == null && moneyText != null)
        {
            energyText = CreateResourceLabel("EnergyText", moneyText,
                moneyText.transform.GetSiblingIndex() + 1);
            generatedEnergyText = energyText;
        }
        ConfigureLabel(energyText, 270f, 34f, 22f);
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
        label.overflowMode = TextOverflowModes.Truncate;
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
            waveController.OnPostWaveProgressChanged += HandlePostWaveProgressChanged;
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
            waveController.OnPostWaveProgressChanged -= HandlePostWaveProgressChanged;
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
        waveRewardCoins = coins;
        UpdateMoney();
    }

    private void HandleWaveStarted(int _)
    {
        waveRewardCoins = null;
        UpdateMoney();
    }

    public void ClearWaveRewardFeedback()
    {
        waveRewardCoins = null;
        UpdateMoney();
    }

    private void HandleWaveStateChanged(GuestWaveState _) => UpdateResortStatus();
    private void HandlePostWaveProgressChanged(PostWaveProgress _) => UpdateResortStatus();
    private void HandleGuestCountChanged(int _, int __) => UpdateResortStatus();

    private void RefreshBalances()
    {
        UpdateMoney();
        UpdateResortValue(waveController != null ? waveController.CurrentResortValue : 0, false);
    }

    public void UpdateMoney()
    {
        FindController();
        if (waveController == null) return;
        if (moneyText != null)
        {
            string balance = $"Coins: {waveController.CurrentCoins:N0}";
            if (waveRewardCoins.HasValue)
                balance += $"  <color=#AEF2B8><size=75%>+{waveRewardCoins.Value:N0}</size></color>";
            moneyText.text = balance;
        }
        if (energyText != null) energyText.text = "Energy: " + waveController.CurrentEnergy.ToString("N0");
        UpdateResortStatus();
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

    private void UpdateResortStatus()
    {
        if (guestsText == null || waveController == null) return;

        if (!string.IsNullOrEmpty(waveController.SaveLoadError))
        {
            guestsText.text = "Save unavailable";
            guestsText.color = WaveNeedRowUI.ButtonGold;
            return;
        }

        string guestCount = $"{waveController.GuestsArrived}/{waveController.TotalGuests} guests";
        GuestWaveState state = waveController.CurrentState;
        bool ready = state == GuestWaveState.Ready && waveController.CurrentWaveDefinition != null
            && waveController.NextAvailableWaveNumber > 0;
        guestsText.color = ready ? ReadyStatusColor : Color.white;
        guestsText.text = state switch
        {
            GuestWaveState.Ready when ready => "Ready for Guests",
            GuestWaveState.Active => $"Wave in progress  ·  {guestCount}",
            GuestWaveState.Resolving => $"Finishing wave  ·  {guestCount}",
            GuestWaveState.Paused => $"Wave paused  ·  {guestCount}",
            _ when waveController.IsPrototypeComplete => "All waves complete",
            GuestWaveState.Completed => "Wave complete",
            _ => "Waiting for next wave"
        };
    }

    private void OnDestroy()
    {
        if (generatedEnergyText != null) Destroy(generatedEnergyText.gameObject);
    }
}
