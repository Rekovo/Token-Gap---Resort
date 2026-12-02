using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class AreaPurchasePanel : MonoBehaviour
{
    private GuestWaveController controller;
    private Button pool, bungalows;

    public void Initialize(GuestWaveController waves)
    {
        controller = waves;
        pool = AddOffer("Pool", "POOL", 68f);
        bungalows = AddOffer("Bungalows", "BUNGALOWS", -42f);
    }

    private Button AddOffer(string title, string key, float y)
    {
        Button button = UpcomingWavePanelUI.AddButton(title, (RectTransform)transform,
            new Vector2(0f, y), new Vector2(580f, 90f), title, new Color(0.08f, 0.34f, 0.34f));
        button.onClick.AddListener(() => controller.TryUnlockServiceBuilding(key));
        return button;
    }

    private void OnEnable()
    {
        if (controller == null) return;
        controller.OnCurrencyChanged += Refresh;
        controller.OnWaveStateChanged += HandlePhase;
        Refresh();
    }

    private void OnDisable()
    {
        if (controller == null) return;
        controller.OnCurrencyChanged -= Refresh;
        controller.OnWaveStateChanged -= HandlePhase;
    }

    private void HandlePhase(GuestWaveState state) => Refresh();

    private void Refresh()
    {
        ShowOffer(pool, "POOL", "Pool", ResortNeed.Relax, "Relax");
        ShowOffer(bungalows, "BUNGALOWS", "Bungalows", ResortNeed.OceanView, "Ocean View");
    }

    private void ShowOffer(Button button, string key, string title, ResortNeed need, string service)
    {
        TMP_Text label = button.GetComponentInChildren<TMP_Text>();
        button.interactable = controller.CanPurchaseArea(key);
        if (controller.IsNeedUnlocked(need))
        {
            label.text = $"{title} is open\n{service} service unlocked · 1 Worker added";
            return;
        }
        int cost = controller.GetBuildingUnlockCost(key);
        string action = $"Buy for {cost:N0} Coins";
        if (!controller.IsAreaEligible(key)) action = $"Available after Wave {controller.GetAreaUnlockWave(key)}";
        else if (controller.CurrentCoins < cost) action = $"{cost:N0} Coins needed";
        else if (!button.interactable) action = "Purchase between waves";
        label.text = $"{title}  ·  {service} + 1 Worker\n{action}";
    }
}
