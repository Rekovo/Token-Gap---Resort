using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class GuestWaveUI : MonoBehaviour
{
    [SerializeField] private GuestWaveController controller;
    [SerializeField] private TMP_Text waveStatusText;
    [SerializeField] private TMP_Text waveResultText;
    [SerializeField] private Button startWaveButton;

    private void OnEnable()
    {
        if (controller != null)
        {
            controller.OnWaveStarted += HandleWaveChanged;
            controller.OnWaveCompleted += HandleWaveChanged;
            controller.OnWaveResult += HandleWaveResult;
            controller.OnWaveStateChanged += HandleWaveStateChanged;
            controller.OnPostWaveProgressChanged += HandlePostWaveProgressChanged;
        }
        UpdateWaveUI();
    }

    private void OnDisable()
    {
        if (controller != null)
        {
            controller.OnWaveStarted -= HandleWaveChanged;
            controller.OnWaveCompleted -= HandleWaveChanged;
            controller.OnWaveResult -= HandleWaveResult;
            controller.OnWaveStateChanged -= HandleWaveStateChanged;
            controller.OnPostWaveProgressChanged -= HandlePostWaveProgressChanged;
        }
    }

    private void HandleWaveChanged(int _) => UpdateWaveUI();
    private void HandleWaveChanged() => UpdateWaveUI();
    private void HandlePostWaveProgressChanged(PostWaveProgress _) => UpdateWaveUI();
    private void HandleWaveStateChanged(GuestWaveState state)
    {
        if (state == GuestWaveState.Ready && waveResultText != null)
            waveResultText.text = string.Empty;
        UpdateWaveUI();
    }
    private void HandleWaveResult(float satisfaction, int rating, int coins)
    {
        if (waveResultText != null)
            waveResultText.text = $"Guests served · {(rating == 6 ? "Perfect Stay" : rating + " stars")} · {satisfaction:P0} · +{coins} Coins";
        UpdateWaveUI();
    }

    public void ClearWaveResultFeedback()
    {
        if (waveResultText != null) waveResultText.text = string.Empty;
    }

    private void Start()
    {
        if (startWaveButton != null && controller != null)
            startWaveButton.onClick.AddListener(controller.StartWaveFromButton);
        // All startup load attempts have completed by Start, regardless of Awake order.
        UpdateWaveUI();
    }

    private void UpdateWaveUI()
    {
        if (controller == null)
            return;

        if (waveStatusText == null || startWaveButton == null) return;
        if (!string.IsNullOrEmpty(controller.SaveLoadError))
        {
            waveStatusText.text = "Save unavailable";
            if (waveResultText != null) waveResultText.text = controller.SaveLoadError;
            startWaveButton.interactable = false;
            return;
        }
        switch (controller.CurrentState)
        {
            case GuestWaveState.Ready:
                bool hasNextWave = controller.CurrentWaveDefinition != null;
                waveStatusText.text = hasNextWave ? "Wave: Ready" : "All waves complete";
                startWaveButton.interactable = hasNextWave;
                break;

            case GuestWaveState.Active:
                waveStatusText.text = "Wave: In Progress";
                startWaveButton.interactable = false;
                break;

            case GuestWaveState.Resolving:
                waveStatusText.text = "Wave: Finalizing";
                startWaveButton.interactable = false;
                break;

            case GuestWaveState.Paused:
                waveStatusText.text = "Wave: Paused";
                startWaveButton.interactable = false;
                break;

            case GuestWaveState.Completed:
                waveStatusText.text = controller.IsPrototypeComplete ? "All waves complete" : "Wave: Completed";
                startWaveButton.interactable = false;
                break;
        }
    }

    private void OnDestroy()
    {
        if (startWaveButton != null && controller != null)
            startWaveButton.onClick.RemoveListener(controller.StartWaveFromButton);
    }
}
