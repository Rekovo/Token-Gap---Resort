using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class TopBarDatabaseUI : MonoBehaviour
{
    private static readonly Color ResortValueColor = new Color32(119, 68, 16, 255);

    [SerializeField] private TMP_Text resortValueText;
    [SerializeField] private TMP_Text moneyText;
    [SerializeField] private TMP_Text energyText;
    [SerializeField] private TMP_Text guestsText;
    [SerializeField] private GuestWaveController waveController;

    private readonly List<RectTransform> controls = new List<RectTransform>(8);
    private readonly Vector3[] corners = new Vector3[4];
    private UIManager menu;
    private RectTransform layout;
    private RectTransform left;
    private RectTransform right;
    private RectTransform navigation;
    private RectTransform primary;
    private TMP_Text primaryLabel;
    private TMP_Text resortValueLabel;
    private TMP_Text moneyLabel;
    private TMP_Text energyLabel;
    private TMP_Text guestsLabel;
    private TMP_Text reputationText;
    private Image statusFace;
    private bool canStartWave;
    private bool canShowSummary;
    private Coroutine resortValuePulse;
    private int displayedResortValue;
    private bool hasDisplayedResortValue;

    private void Awake()
    {
        FindController();
        menu = FindAnyObjectByType<UIManager>();
        if (menu != null) BuildLayout();
    }

    private void BuildLayout()
    {
        controls.Clear();
        layout = ResortMenuStyle.Group("Floating HUD", transform, Vector2.zero, Vector2.zero, Vector2.zero);
        ResortMenuStyle.Stretch(layout);
        left = ResortMenuStyle.Group("Resort Status", layout, new Vector2(0f, 1f),
            new Vector2(28f, -24f), new Vector2(545f, 122f));
        right = ResortMenuStyle.Group("Resources", layout, Vector2.one,
            new Vector2(-28f, -24f), new Vector2(510f, 60f));
        navigation = ResortMenuStyle.Group("Island Actions", layout, Vector2.zero,
            new Vector2(28f, 26f), new Vector2(356f, 64f));
        primary = ResortMenuStyle.Group("Wave Action", layout, new Vector2(0.5f, 0f),
            new Vector2(0f, 23f), new Vector2(290f, 72f));

        resortValueLabel = CreateChip(resortValueText, "Resort Value", left, Vector2.one * 0.5f,
            new Vector2(-130.5f, 32f), new Vector2(284f, 58f), 29f, ResortValueColor, out _);
        reputationText = CreateChip(null, "Reputation", left, Vector2.one * 0.5f,
            new Vector2(149f, 32f), new Vector2(247f, 58f), 26f, ResortMenuStyle.Ink, out Image reputationFace);
        reputationFace.color = ResortMenuStyle.Lilac;
        guestsLabel = CreateChip(guestsText, "Wave Status", left, Vector2.one * 0.5f,
            new Vector2(-97.5f, -36f), new Vector2(350f, 50f), 24f, ResortMenuStyle.Ink, out statusFace);
        moneyLabel = CreateChip(moneyText, "Coins", right, Vector2.one * 0.5f,
            new Vector2(-153f, 0f), new Vector2(204f, 58f), 27f, ResortMenuStyle.Ink, out _);
        energyLabel = CreateChip(energyText, "Energy", right, Vector2.one * 0.5f,
            new Vector2(43f, 0f), new Vector2(160f, 58f), 27f, ResortMenuStyle.Ink, out _);
        AddButton("Settings", right, new Vector2(196f, 0f), new Vector2(118f, 58f), 23f, menu != null ? menu.OpenSettingsMenu : null);
        AddButton("Build", navigation, new Vector2(-96f, 0f), new Vector2(164f, 62f), 28f, menu != null ? menu.OpenBuildMenu : null);
        AddButton("Workers", navigation, new Vector2(90f, 0f), new Vector2(176f, 62f), 28f, menu != null ? menu.OpenWorkersMenu : null);
        primaryLabel = ResortMenuStyle.Button(primary, "Start Wave", 35f, ResortMenuStyle.Coral,
            Color.white, menu != null ? menu.OpenGuestsMenu : null).GetComponentInChildren<TMP_Text>();
        controls.Add(primary);
        primary.gameObject.SetActive(false);
        UpdateLayout();
    }

    private void FindController()
    {
        if (waveController == null) waveController = FindAnyObjectByType<GuestWaveController>();
    }

    private TMP_Text CreateChip(TMP_Text fontSource, string name, Transform parent, Vector2 anchor, Vector2 offset,
        Vector2 size, float fontSize, Color color, out Image face)
    {
        RectTransform chip = ResortMenuStyle.Group(name, parent, anchor, offset, size);
        face = ResortMenuStyle.Plate(chip, ResortMenuStyle.Cream);
        TMP_Text label = ResortMenuStyle.Label("Label", chip, "", fontSize, color);
        if (fontSource != null) label.font = fontSource.font;
        controls.Add(chip);
        return label;
    }

    private void AddButton(string label, Transform group, Vector2 offset, Vector2 size, float font, UnityEngine.Events.UnityAction onClick)
    {
        RectTransform rect = ResortMenuStyle.Group(label, group, Vector2.one * 0.5f, offset, size);
        ResortMenuStyle.Button(rect, label, font, ResortMenuStyle.Cream, ResortMenuStyle.Ink, onClick);
        controls.Add(rect);
    }

    private void LateUpdate()
    {
        if (layout == null) return;
        UpdateLayout();
        bool show = (canStartWave || canShowSummary) && !menu.IsAnyMenuOpen;
        if (primary.gameObject.activeSelf != show) primary.gameObject.SetActive(show);
    }

    private void UpdateLayout()
    {
        if (Application.isPlaying) ResortMenuStyle.ApplySafeArea(layout);
        float width = layout.rect.width;
        if (width <= 0f) return;
        const float sideMargin = 28f;
        const float gap = 20f;
        // Leave a clear channel between the two HUD corners, even in a narrow Game view.
        float scale = Mathf.Clamp01((width - 2f * sideMargin - gap) / (left.rect.width + right.rect.width));
        Vector3 groupScale = Vector3.one * Mathf.Max(0.1f, scale);
        left.localScale = right.localScale = navigation.localScale = primary.localScale = groupScale;
        float navigationRight = sideMargin + navigation.rect.width * groupScale.x;
        float primaryLeft = (width - primary.rect.width * groupScale.x) * 0.5f;
        float primaryBottom = navigationRight + gap <= primaryLeft
            ? 26f : 26f + navigation.rect.height * groupScale.y + 12f;
        primary.anchoredPosition = new Vector2(0f, primaryBottom);
    }

    internal bool OverlapsControls(Rect screenRect)
    {
        foreach (RectTransform control in controls)
        {
            if (!control.gameObject.activeInHierarchy) continue;
            control.GetWorldCorners(corners);
            Rect ui = Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
            if (ui.Overlaps(screenRect)) return true;
        }
        return false;
    }

    private void OnEnable()
    {
        FindController();
        if (waveController != null)
        {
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
            waveController.OnWaveStateChanged -= HandleWaveStateChanged;
            waveController.OnPostWaveProgressChanged -= HandlePostWaveProgressChanged;
            waveController.OnGuestCountChanged -= HandleGuestCountChanged;
            waveController.OnCurrencyChanged -= UpdateMoney;
            waveController.OnResortValueChanged -= HandleResortValueChanged;
        }
        if (resortValuePulse != null) StopCoroutine(resortValuePulse);
        resortValuePulse = null;
        if (resortValueLabel != null)
        {
            resortValueLabel.color = ResortValueColor;
            resortValueLabel.rectTransform.localScale = Vector3.one;
        }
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
        if (moneyLabel != null) moneyLabel.text = $"Coins: {waveController.CurrentCoins:N0}";
        if (energyLabel != null) energyLabel.text = "Energy: " + waveController.CurrentEnergy.ToString("N0");
        if (reputationText != null) reputationText.text = $"Reputation {waveController.CurrentReputation:N0}";
        UpdateResortStatus();
    }

    private void HandleResortValueChanged(int value) => UpdateResortValue(value, true);

    private void UpdateResortValue(int value, bool allowFeedback)
    {
        if (resortValueLabel == null) return;
        bool increased = hasDisplayedResortValue && value > displayedResortValue;
        displayedResortValue = value;
        hasDisplayedResortValue = true;
        resortValueLabel.text = "Resort Value  " + value.ToString("N0");
        if (!allowFeedback || !increased) return;
        if (resortValuePulse != null) StopCoroutine(resortValuePulse);
        resortValuePulse = StartCoroutine(PulseResortValue());
    }

    private IEnumerator PulseResortValue()
    {
        const float duration = 0.7f;
        Color highlight = new Color32(211, 105, 21, 255);
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float pulse = Mathf.Sin(Mathf.Clamp01(elapsed / duration) * Mathf.PI);
            resortValueLabel.color = Color.Lerp(ResortValueColor, highlight, pulse);
            resortValueLabel.rectTransform.localScale = Vector3.one * (1f + 0.06f * pulse);
            yield return null;
        }
        resortValueLabel.color = ResortValueColor;
        resortValueLabel.rectTransform.localScale = Vector3.one;
        resortValuePulse = null;
    }

    private void UpdateResortStatus()
    {
        if (guestsLabel == null || waveController == null) return;

        if (!string.IsNullOrEmpty(waveController.SaveLoadError))
        {
            guestsLabel.text = "Save unavailable";
            guestsLabel.color = ResortMenuStyle.Ink;
            if (statusFace != null) statusFace.color = WaveNeedRowUI.ButtonGold;
            canStartWave = canShowSummary = false;
            return;
        }

        string guestCount = $"{waveController.GuestsArrived}/{waveController.TotalGuests} guests";
        GuestWaveState state = waveController.CurrentState;
        bool ready = state == GuestWaveState.Ready && waveController.CurrentWaveDefinition != null
            && waveController.NextAvailableWaveNumber > 0;
        canStartWave = ready;
        canShowSummary = state != GuestWaveState.Active && state != GuestWaveState.Resolving
            && state != GuestWaveState.Paused && waveController.IsPrototypeComplete;
        if (primaryLabel != null) primaryLabel.text = canShowSummary ? "Resort Summary" : "Start Wave";
        if (statusFace != null) statusFace.color = ready ? ResortMenuStyle.Mint : ResortMenuStyle.Cream;
        guestsLabel.color = ResortMenuStyle.Ink;
        guestsLabel.text = state switch
        {
            GuestWaveState.Ready when ready => "Ready for Guests",
            GuestWaveState.Active => $"Wave in progress  ·  {guestCount}",
            GuestWaveState.Resolving => $"Finishing wave  ·  {guestCount}",
            GuestWaveState.Paused => $"Wave paused  ·  {guestCount}",
            _ when canShowSummary => "All waves complete",
            GuestWaveState.Completed => "Wave complete",
            _ => "Waiting for next wave"
        };
    }

#if UNITY_EDITOR
    private float previewWidth = -1f;

    public void RefreshEditorPreview()
    {
        if (Application.isPlaying) return;
        if (layout == null)
        {
            BuildLayout();
            layout.gameObject.name = "Floating HUD (preview)";
            foreach (Transform element in layout.GetComponentsInChildren<Transform>(true))
                element.gameObject.hideFlags = HideFlags.HideAndDontSave;

            var preview = layout.gameObject.AddComponent<CanvasGroup>();
            preview.interactable = false;
            preview.blocksRaycasts = false;
            resortValueLabel.text = "Resort Value  0";
            reputationText.text = "Reputation 0";
            guestsLabel.text = "Ready for Guests";
            statusFace.color = ResortMenuStyle.Mint;
            moneyLabel.text = "Coins: 1,000";
            energyLabel.text = "Energy: 20";
            primary.gameObject.SetActive(true);
            previewWidth = -1f;
        }

        if (Mathf.Approximately(previewWidth, layout.rect.width)) return;
        previewWidth = layout.rect.width;
        UpdateLayout();
    }

    public void ClearEditorPreview()
    {
        if (Application.isPlaying || layout == null) return;
        DestroyImmediate(layout.gameObject);
        layout = null;
        controls.Clear();
    }
#endif
}
