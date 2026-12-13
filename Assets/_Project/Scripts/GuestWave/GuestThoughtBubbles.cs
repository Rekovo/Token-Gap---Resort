using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Cosmetic, pooled reactions for visible walkers. It reads wave state but never changes it.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(GuestSpawner))]
public sealed class GuestThoughtBubbles : MonoBehaviour
{
    [Header("Art")]
    [SerializeField] private Sprite bubbleSprite;
    [SerializeField] private Sprite happyIcon;
    [SerializeField] private Sprite heartIcon;
    [SerializeField] private Sprite waitingIcon;
    [SerializeField] private Sprite unhappyIcon;

    [Header("Reaction tuning")]
    [SerializeField, Range(0f, 1f)] private float reactionProbability = 0.25f;
    [Tooltip("Waiting opportunities are rarer than successful service reactions.")]
    [SerializeField, Range(0f, 1f)] private float negativeProbabilityMultiplier = 0.5f;
    [SerializeField, Min(1)] private int maxVisibleBubbles = 3;
    [SerializeField, Min(0.1f)] private float displayDuration = 2.5f;
    [SerializeField, Min(0f)] private float guestCooldown = 20f;
    [SerializeField, Min(0.01f)] private float fadeSeconds = 0.2f;

    [Header("Camera and placement")]
    [Tooltip("Show at or below this orthographic size; hide at or above the hide size.")]
    [SerializeField, Min(0.1f)] private float zoomShowSize = 5.3f;
    [SerializeField, Min(0.1f)] private float zoomHideSize = 5.65f;
    [SerializeField, Min(0f)] private float heightAboveGuest = 1.18f;

    private sealed class GuestState
    {
        public GuestMovement Guest;
        public float LastReactionAt = float.NegativeInfinity;
        public float VisitAssignedAt = float.NegativeInfinity;
        public int VisitUnit = -1;
        public ResortNeed VisitNeed;
        public bool TriedWaiting;
        public bool TriedUnhappy;
    }

    private sealed class Bubble
    {
        public GameObject Root;
        public CanvasGroup Group;
        public Image Icon;
        public GuestMovement Guest;
        public float StartedAt;
    }

    private readonly List<GuestState> guests = new List<GuestState>();
    private readonly List<Bubble> bubbles = new List<Bubble>();
    private readonly WaveNeedSnapshot[] needSnapshots = new WaveNeedSnapshot[5];
    private readonly bool[] hasSnapshot = new bool[5];
    private GuestWaveController controller;
    private Camera viewCamera;
    private bool zoomVisible;
    private float nextWaitingCheck;

    private void OnEnable()
    {
        controller = FindAnyObjectByType<GuestWaveController>();
        viewCamera = Camera.main;
        if (controller != null) controller.OnNeedStateChanged += HandleNeedStateChanged;
    }

    private void OnDisable()
    {
        if (controller != null) controller.OnNeedStateChanged -= HandleNeedStateChanged;
        ClearGuests();
    }

    private void OnValidate()
    {
        zoomHideSize = Mathf.Max(zoomHideSize, zoomShowSize + 0.05f);
        fadeSeconds = Mathf.Min(fadeSeconds, displayDuration * 0.5f);
    }

    public void RegisterGuest(GuestMovement guest)
    {
        if (guest == null) return;
        guests.Add(new GuestState { Guest = guest });
        guest.ServiceReactionOpportunity += HandleServiceOpportunity;
    }

    public void HideAll()
    {
        foreach (Bubble bubble in bubbles) Release(bubble);
    }

    public void ClearGuests()
    {
        HideAll();
        foreach (GuestState state in guests)
            if (state.Guest != null) state.Guest.ServiceReactionOpportunity -= HandleServiceOpportunity;
        guests.Clear();
        for (int i = 0; i < hasSnapshot.Length; i++) hasSnapshot[i] = false;
    }

    private void HandleNeedStateChanged(WaveNeedSnapshot snapshot)
    {
        int index = (int)snapshot.Need;
        if (index < 0 || index >= needSnapshots.Length) return;
        needSnapshots[index] = snapshot;
        hasSnapshot[index] = true;
    }

    private void HandleServiceOpportunity(GuestMovement guest)
    {
        if (!CanShow(guest) || Time.unscaledTime - guest.LastServiceReactionAt > displayDuration) return;
        GuestState state = FindState(guest);
        if (state == null) return;
        TryShow(state, Random.value < 0.3f ? heartIcon : happyIcon);
    }

    private void LateUpdate()
    {
        if (viewCamera == null) viewCamera = Camera.main;
        if (!IsZoomNear())
        {
            zoomVisible = false;
            HideAll();
            return;
        }
        zoomVisible = true;

        float now = Time.unscaledTime;
        foreach (Bubble bubble in bubbles)
        {
            if (bubble.Guest == null)
            {
                Release(bubble);
                continue;
            }
            float age = now - bubble.StartedAt;
            if (age >= displayDuration || !bubble.Guest.IsVisuallyPresent
                || !IsInSafeView(bubble.Guest.transform.position + Vector3.up * heightAboveGuest))
            {
                Release(bubble);
                continue;
            }
            bubble.Root.transform.SetPositionAndRotation(
                bubble.Guest.transform.position + Vector3.up * heightAboveGuest,
                viewCamera.transform.rotation);
            bubble.Group.alpha = Mathf.Min(1f, Mathf.Min(age / fadeSeconds,
                (displayDuration - age) / fadeSeconds));
        }

        // Waiting is checked at intervals. Each threshold can generate at most one opportunity per visit.
        if (controller == null || controller.CurrentState != GuestWaveState.Active || now < nextWaitingCheck) return;
        nextWaitingCheck = now + 0.25f;
        foreach (GuestState state in guests) CheckWaiting(state);
    }

    private void CheckWaiting(GuestState state)
    {
        GuestMovement guest = state.Guest;
        if (guest == null || !guest.HasUnservedVisit) return;
        if (state.VisitAssignedAt != guest.CurrentVisitAssignedAt
            || state.VisitUnit != guest.CurrentVisitUnitIndex || state.VisitNeed != guest.CurrentVisitNeed)
        {
            state.VisitAssignedAt = guest.CurrentVisitAssignedAt;
            state.VisitUnit = guest.CurrentVisitUnitIndex;
            state.VisitNeed = guest.CurrentVisitNeed;
            state.TriedWaiting = false;
            state.TriedUnhappy = false;
        }
        if (!CanShow(guest)) return;
        int index = (int)guest.CurrentVisitNeed;
        if (index < 0 || index >= needSnapshots.Length || !hasSnapshot[index]) return;
        WaveNeedSnapshot snapshot = needSnapshots[index];
        // Simulation dispatches queue units in arrival order. Only unassigned units are waiting.
        bool inQueue = snapshot.Waiting > 0 && guest.CurrentVisitUnitIndex < snapshot.Arrived
            && guest.CurrentVisitUnitIndex >= snapshot.Completed + snapshot.Processing;
        if (!inQueue) return;
        float waited = controller.Elapsed - guest.CurrentVisitAssignedAt;
        if (!state.TriedWaiting && waited >= controller.PatienceGrace)
        {
            state.TriedWaiting = true;
            TryShow(state, waitingIcon, true);
        }
        if (!state.TriedUnhappy && waited >= controller.PatienceFloorAfter)
        {
            state.TriedUnhappy = true;
            TryShow(state, unhappyIcon, true);
        }
    }

    private bool CanShow(GuestMovement guest)
    {
        if (viewCamera == null) viewCamera = Camera.main;
        if (!IsZoomNear()) return false;
        zoomVisible = true;
        return isActiveAndEnabled && guest != null && guest.IsVisuallyPresent
            && controller != null && (controller.CurrentState == GuestWaveState.Active
                || controller.CurrentState == GuestWaveState.Resolving)
            && IsInSafeView(guest.transform.position + Vector3.up * heightAboveGuest);
    }

    private bool IsZoomNear() => viewCamera != null && viewCamera.orthographic
        && viewCamera.orthographicSize <= (zoomVisible ? zoomHideSize : zoomShowSize);

    private bool IsInSafeView(Vector3 position)
    {
        if (viewCamera == null) return false;
        Vector3 point = viewCamera.WorldToViewportPoint(position);
        // Reserve the HUD edges and avoid reactions where management controls sit.
        return point.z > 0f && point.x > 0.08f && point.x < 0.92f
            && point.y > 0.18f && point.y < 0.82f;
    }

    private GuestState FindState(GuestMovement guest)
    {
        foreach (GuestState state in guests) if (state.Guest == guest) return state;
        return null;
    }

    private void TryShow(GuestState state, Sprite icon, bool negative = false)
    {
        if (bubbleSprite == null || icon == null || Time.unscaledTime - state.LastReactionAt < guestCooldown)
            return;
        foreach (Bubble bubble in bubbles) if (bubble.Guest == state.Guest) return;
        Bubble free = null;
        foreach (Bubble bubble in bubbles)
            if (bubble.Guest == null) { free = bubble; break; }
        if (free == null && bubbles.Count >= maxVisibleBubbles) return;
        if (Random.value >= reactionProbability * (negative ? negativeProbabilityMultiplier : 1f)) return;
        if (free == null)
        {
            free = CreateBubble();
            bubbles.Add(free);
        }
        free.Guest = state.Guest;
        free.StartedAt = Time.unscaledTime;
        free.Icon.sprite = icon;
        free.Group.alpha = 0f;
        free.Root.transform.SetPositionAndRotation(
            state.Guest.transform.position + Vector3.up * heightAboveGuest,
            viewCamera.transform.rotation);
        free.Root.SetActive(true);
        state.LastReactionAt = Time.unscaledTime;
    }

    private Bubble CreateBubble()
    {
        var root = new GameObject("GuestThoughtBubble", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
        root.layer = 2; // Ignore Raycast, including world selection.
        root.transform.SetParent(transform, false);
        root.transform.localScale = Vector3.one * 0.0036f;
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.overrideSorting = true;
        canvas.sortingOrder = -10; // Management indicators keep their own higher-priority canvases.
        var rect = (RectTransform)root.transform;
        rect.sizeDelta = new Vector2(88f, 84f);
        Image background = AddImage("Bubble", rect, bubbleSprite, new Vector2(88f, 84f));
        background.rectTransform.anchoredPosition = Vector2.zero;
        Image icon = AddImage("ReactionIcon", rect, happyIcon, new Vector2(42f, 42f));
        icon.rectTransform.anchoredPosition = new Vector2(0f, 8f);
        root.SetActive(false);
        return new Bubble { Root = root, Group = root.GetComponent<CanvasGroup>(), Icon = icon };
    }

    private static Image AddImage(string name, RectTransform parent, Sprite sprite, Vector2 size)
    {
        var gameObject = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        gameObject.layer = 2;
        var rect = (RectTransform)gameObject.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = size;
        Image image = gameObject.GetComponent<Image>();
        image.sprite = sprite;
        image.type = Image.Type.Simple;
        image.preserveAspect = true;
        image.raycastTarget = false;
        return image;
    }

    private static void Release(Bubble bubble)
    {
        bubble.Guest = null;
        if (bubble.Root != null) bubble.Root.SetActive(false);
    }
}
