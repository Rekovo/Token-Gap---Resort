using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Shows saved staffing plus live service occupancy and bottleneck status.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(BuildingSlot))]
public class BuildingWorkerIndicator : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private BuildingSlot building;
    [SerializeField] private GameObject staffedMarker;
    [SerializeField] private GameObject unstaffedMarker;
    [Header("Capacity ring")]
    [SerializeField, Min(48f)] private float ringDiameter = 116f;
    [SerializeField, Min(2f)] private float ringThickness = 8f;
    [SerializeField, Range(0f, 0.1f)] private float bottleneckPulse = 0.035f;

    private readonly List<WaveNeedSnapshot> snapshots = new List<WaveNeedSnapshot>(5);
    private readonly List<float> placeProgress = new List<float>(7);
    private readonly QueueTrendPresentation queueTrend = new QueueTrendPresentation();
    private GuestWaveController controller;
    private SegmentedCapacityRingGraphic staffedRing;
    private SegmentedCapacityRingGraphic unstaffedRing;
    private RectTransform staffedRingRect;
    private RectTransform unstaffedRingRect;
    private GameObject trendBadge;
    private QueueDirectionGraphic trendArrow;
    private GameObject boostBadge;
    private bool boostActive;
    private Camera viewCamera;
    private bool? lastUnlocked;
    private bool? lastStaffed;
    private ResortNeed need;
    private bool hasNeed;
    private int capacity;
    private int inService;
    private int waiting;
    private bool isBottleneck;

    private void Awake()
    {
        if (building == null) building = GetComponent<BuildingSlot>();
        hasNeed = TryNeedForBuilding(building != null ? building.BuildingKey : null, out need);
    }

    private IEnumerator Start()
    {
        controller = FindAnyObjectByType<GuestWaveController>();
        CreateCapacityRings();
        CreateTrendBadge();
        CreateBoostBadge();
        if (controller != null)
        {
            controller.OnWaveStateChanged += HandleWaveStateChanged;
            controller.OnNeedStateChanged += HandleNeedStateChanged;
            controller.OnNeedStatusChanged += HandleNeedStatusChanged;
            controller.OnBuildingUpgraded += HandleBuildingUpgraded;
            controller.OnServicePerformanceChanged += HandlePerformanceChanged;
        }
        // All BuildingSlot.Start calls finish before the first delayed refresh.
        yield return null;
        RefreshFromSave();
        RefreshLiveSnapshot();
        RefreshBoostState();
    }

    private void OnDestroy()
    {
        if (controller == null) return;
        controller.OnWaveStateChanged -= HandleWaveStateChanged;
        controller.OnNeedStateChanged -= HandleNeedStateChanged;
        controller.OnNeedStatusChanged -= HandleNeedStatusChanged;
        controller.OnBuildingUpgraded -= HandleBuildingUpgraded;
        controller.OnServicePerformanceChanged -= HandlePerformanceChanged;
    }

    private void LateUpdate()
    {
        bool unlocked = building != null && building.IsUnlocked;
        bool staffed = building != null && building.HasWorker;
        if (lastUnlocked != unlocked || lastStaffed != staffed)
        {
            lastUnlocked = unlocked;
            lastStaffed = staffed;
            ShowWorkerState(unlocked, staffed);
        }

        float scale = isBottleneck
            ? 1f + Mathf.Sin(Time.unscaledTime * 3.3f) * bottleneckPulse
            : 1f;
        if (staffedRingRect != null) staffedRingRect.localScale = Vector3.one * scale;
        if (unstaffedRingRect != null) unstaffedRingRect.localScale = Vector3.one * scale;
        UpdateZoomVisibility();
    }

    /// <summary>Can be called after loading or changing saved assignments.</summary>
    public void RefreshFromSave()
    {
        if (building == null) return;
        building.RefreshPersistedState();
        lastUnlocked = null;
        lastStaffed = null;
        RefreshCapacityFromSave();
    }

    private void CreateCapacityRings()
    {
        staffedRing = CreateRing(staffedMarker, "StaffedCapacityRing", out staffedRingRect);
        unstaffedRing = CreateRing(unstaffedMarker, "UnstaffedCapacityRing", out unstaffedRingRect);
        RefreshCapacityFromSave();
    }

    private void CreateTrendBadge()
    {
        Transform parent = staffedMarker != null ? staffedMarker.transform.parent
            : unstaffedMarker != null ? unstaffedMarker.transform.parent : null;
        if (parent == null) return;
        trendBadge = new GameObject("QueueTrend", typeof(RectTransform),
            typeof(CanvasRenderer), typeof(QueueDirectionGraphic));
        RectTransform rect = (RectTransform)trendBadge.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(90f, 0f);
        rect.sizeDelta = new Vector2(44f, 48f);
        trendArrow = trendBadge.GetComponent<QueueDirectionGraphic>();
        trendArrow.raycastTarget = false;
        trendBadge.SetActive(false);
    }

    private void CreateBoostBadge()
    {
        Transform parent = staffedMarker != null ? staffedMarker.transform.parent
            : unstaffedMarker != null ? unstaffedMarker.transform.parent : null;
        if (parent == null) return;
        boostBadge = new GameObject("ActiveBoost", typeof(RectTransform),
            typeof(CanvasRenderer), typeof(Image));
        RectTransform rect = (RectTransform)boostBadge.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(-86f, 0f);
        rect.sizeDelta = new Vector2(68f, 36f);
        Image background = boostBadge.GetComponent<Image>();
        background.color = new Color(0.15f, 0.43f, 0.32f, 0.98f);
        background.raycastTarget = false;
        TMP_Text label = WaveNeedRowUI.CreateText("BoostLabel", rect, Vector2.zero,
            rect.sizeDelta, 18f, TextAlignmentOptions.Center);
        label.text = "BOOST";
        label.color = new Color(1f, 0.87f, 0.56f);
        label.raycastTarget = false;
        boostBadge.SetActive(false);
    }

    private void UpdateZoomVisibility()
    {
        if (viewCamera == null) viewCamera = Camera.main;
        RectTransform ringRect = building != null && building.HasWorker ? staffedRingRect : unstaffedRingRect;
        bool enoughPixels = true;
        if (viewCamera != null && ringRect != null)
        {
            Vector3 center = viewCamera.WorldToScreenPoint(ringRect.position);
            Vector3 edge = viewCamera.WorldToScreenPoint(
                ringRect.TransformPoint(new Vector3(0f, ringDiameter * 0.5f, 0f)));
            enoughPixels = Vector2.Distance(center, edge) * 2f >= 55f;
        }
        staffedRing?.SetDetailedProgress(enoughPixels);
        unstaffedRing?.SetDetailedProgress(enoughPixels);
        if (boostBadge != null)
        {
            bool wavePresent = controller != null && (controller.CurrentState == GuestWaveState.Active
                || controller.CurrentState == GuestWaveState.Resolving
                || controller.CurrentState == GuestWaveState.Paused);
            boostBadge.SetActive(wavePresent && boostActive && enoughPixels);
        }
        if (trendBadge == null) return;
        int direction = queueTrend.Direction;
        bool live = controller != null && (controller.CurrentState == GuestWaveState.Active
            || controller.CurrentState == GuestWaveState.Resolving);
        bool show = live && building != null && building.IsUnlocked && waiting > 0
            && direction != 0 && enoughPixels;
        trendBadge.SetActive(show);
        if (!show) return;
        trendArrow.SetDirection(direction, WaveNeedPresentation.QueueTrendColor(direction));
    }

    private SegmentedCapacityRingGraphic CreateRing(GameObject marker, string objectName,
        out RectTransform ringRect)
    {
        ringRect = null;
        if (marker == null) return null;

        GameObject ringObject = new GameObject(objectName,
            typeof(RectTransform), typeof(CanvasRenderer), typeof(SegmentedCapacityRingGraphic));
        ringObject.transform.SetParent(marker.transform, false);
        ringRect = (RectTransform)ringObject.transform;
        ringRect.anchorMin = ringRect.anchorMax = new Vector2(0.5f, 0.5f);
        ringRect.pivot = new Vector2(0.5f, 0.5f);
        ringRect.anchoredPosition = new Vector2(4f, 8f);
        ringRect.sizeDelta = new Vector2(ringDiameter, ringDiameter);
        ringRect.SetSiblingIndex(Mathf.Min(1, marker.transform.childCount - 1));

        SegmentedCapacityRingGraphic graphic = ringObject.GetComponent<SegmentedCapacityRingGraphic>();
        graphic.raycastTarget = false;
        graphic.Thickness = ringThickness;
        return graphic;
    }

    private void ShowWorkerState(bool unlocked, bool staffed)
    {
        if (staffedMarker != null) staffedMarker.SetActive(unlocked && staffed);
        if (unstaffedMarker != null) unstaffedMarker.SetActive(unlocked && !staffed);
    }

    private void RefreshLiveSnapshot()
    {
        if (controller == null || !hasNeed)
        {
            inService = 0;
            waiting = 0;
            queueTrend.Reset();
            isBottleneck = false;
            RefreshCapacityRing();
            return;
        }

        if (controller.CurrentState == GuestWaveState.Ready || controller.CurrentState == GuestWaveState.Completed)
        {
            inService = 0;
            waiting = 0;
            queueTrend.Reset();
            isBottleneck = false;
            RefreshCapacityRing();
            return;
        }

        controller.GetNeedSnapshots(snapshots);
        foreach (WaveNeedSnapshot snapshot in snapshots)
        {
            if (snapshot.Need != need) continue;
            ApplySnapshot(snapshot);
            return;
        }
        inService = 0;
        waiting = 0;
        queueTrend.Reset();
        isBottleneck = false;
        RefreshCapacityRing();
    }

    private void ApplySnapshot(WaveNeedSnapshot snapshot)
    {
        inService = snapshot.Processing;
        waiting = snapshot.Waiting;
        queueTrend.Observe(waiting);
        isBottleneck = snapshot.Status == WaveNeedStatus.Bottleneck;
        RefreshCapacityRing();
    }

    private void RefreshCapacityRing()
    {
        bool unlocked = building != null && building.IsUnlocked;
        inService = Mathf.Clamp(inService, 0, capacity);
        placeProgress.Clear();
        if (unlocked && controller != null && hasNeed && controller.CurrentState != GuestWaveState.Ready
            && controller.CurrentState != GuestWaveState.Completed)
            controller.GetServicePlaceProgress(need, placeProgress);
        if (staffedRing != null)
        {
            staffedRing.gameObject.SetActive(unlocked);
            staffedRing.SetState(capacity, inService, isBottleneck, placeProgress);
        }
        if (unstaffedRing != null)
        {
            unstaffedRing.gameObject.SetActive(unlocked);
            unstaffedRing.SetState(capacity, inService, isBottleneck, placeProgress);
        }
    }

    private void RefreshCapacityFromSave()
    {
        bool unlocked = building != null && building.IsUnlocked;
        capacity = unlocked && controller != null && hasNeed
            && controller.TryGetServicePlaces(need, out int count) ? count : 0;
        RefreshCapacityRing();
    }

    private void HandleNeedStateChanged(WaveNeedSnapshot snapshot)
    {
        if (hasNeed && snapshot.Need == need) ApplySnapshot(snapshot);
    }

    private void HandleNeedStatusChanged(ResortNeed changedNeed, WaveNeedStatus status, int _)
    {
        if (!hasNeed || changedNeed != need) return;
        isBottleneck = status == WaveNeedStatus.Bottleneck;
        RefreshCapacityRing();
    }

    private void HandleBuildingUpgraded(BuildingUpgradeInfo info)
    {
        if (building == null || info.BuildingKey != building.BuildingKey) return;
        building.RefreshPersistedState();
        RefreshCapacityFromSave();
    }

    private void HandlePerformanceChanged(ServicePerformance performance)
    {
        if (!hasNeed || performance.Need != need) return;
        boostActive = performance.EnergyBoosted && performance.BoostSecondsRemaining > 0f;
        RefreshCapacityRing();
    }

    private void RefreshBoostState()
    {
        boostActive = controller != null && hasNeed
            && controller.TryGetServicePerformance(need, out ServicePerformance performance)
            && performance.EnergyBoosted && performance.BoostSecondsRemaining > 0f;
    }

    private void HandleWaveStateChanged(GuestWaveState state)
    {
        if (state == GuestWaveState.Active || state == GuestWaveState.Ready
            || state == GuestWaveState.Completed)
            queueTrend.Reset();
        if (state == GuestWaveState.Ready || state == GuestWaveState.Completed)
        {
            boostActive = false;
            inService = 0;
            waiting = 0;
            isBottleneck = false;
            RefreshCapacityRing();
        }
        else
        {
            RefreshLiveSnapshot();
            RefreshBoostState();
        }
    }

    private static bool TryNeedForBuilding(string key, out ResortNeed serviceNeed)
    {
        switch (key)
        {
            case "RECEPTION": serviceNeed = ResortNeed.Rooms; return true;
            case "BEACH_BAR": serviceNeed = ResortNeed.Drinks; return true;
            case "RESTAURANT": serviceNeed = ResortNeed.Food; return true;
            case "POOL": serviceNeed = ResortNeed.Relax; return true;
            case "BUNGALOWS": serviceNeed = ResortNeed.OceanView; return true;
            default: serviceNeed = default; return false;
        }
    }
}

/// <summary>Bold, background-free world queue arrow with an outline for contrast.</summary>
public sealed class QueueDirectionGraphic : MaskableGraphic
{
    private static readonly Color OutlineColor = new Color(0.08f, 0.17f, 0.15f, 1f);
    private int direction;

    public void SetDirection(int value, Color fill)
    {
        int next = value > 0 ? 1 : value < 0 ? -1 : 0;
        if (direction == next && color == fill) return;
        direction = next;
        color = fill;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vertexHelper)
    {
        vertexHelper.Clear();
        if (direction == 0) return;
        Vector2 center = GetPixelAdjustedRect().center;
        float sign = direction;
        AddQuad(vertexHelper, center, -8f, 8f, -21f * sign, 4f * sign, OutlineColor);
        AddHead(vertexHelper, center, 16f, 2f * sign, 21f * sign, OutlineColor);
        AddQuad(vertexHelper, center, -5f, 5f, -18f * sign, 4f * sign, color);
        AddHead(vertexHelper, center, 12f, 4f * sign, 17f * sign, color);
    }

    private static void AddQuad(VertexHelper vertices, Vector2 center, float left, float right,
        float bottom, float top, Color tint)
    {
        float low = Mathf.Min(bottom, top);
        float high = Mathf.Max(bottom, top);
        int start = vertices.currentVertCount;
        vertices.AddVert(center + new Vector2(left, low), tint, Vector2.zero);
        vertices.AddVert(center + new Vector2(right, low), tint, Vector2.zero);
        vertices.AddVert(center + new Vector2(right, high), tint, Vector2.zero);
        vertices.AddVert(center + new Vector2(left, high), tint, Vector2.zero);
        vertices.AddTriangle(start, start + 1, start + 2);
        vertices.AddTriangle(start, start + 2, start + 3);
    }

    private static void AddHead(VertexHelper vertices, Vector2 center, float halfWidth,
        float baseY, float tipY, Color tint)
    {
        int start = vertices.currentVertCount;
        vertices.AddVert(center + new Vector2(-halfWidth, baseY), tint, Vector2.zero);
        if (tipY > baseY)
        {
            vertices.AddVert(center + new Vector2(halfWidth, baseY), tint, Vector2.zero);
            vertices.AddVert(center + new Vector2(0f, tipY), tint, Vector2.zero);
        }
        else
        {
            vertices.AddVert(center + new Vector2(0f, tipY), tint, Vector2.zero);
            vertices.AddVert(center + new Vector2(halfWidth, baseY), tint, Vector2.zero);
        }
        vertices.AddTriangle(start, start + 1, start + 2);
    }
}

/// <summary>Low-cost segmented occupancy ring for the world-space worker marker.</summary>
public sealed class SegmentedCapacityRingGraphic : MaskableGraphic
{
    private static readonly Color EmptyColor = new Color(0.79f, 0.65f, 0.45f, 0.88f);
    private static readonly Color ProcessingTrackColor = new Color(0.18f, 0.45f, 0.30f, 1f);
    private static readonly Color OccupiedColor = new Color(0.39f, 0.69f, 0.45f, 1f);
    private static readonly Color BottleneckColor = new Color(0.84f, 0.36f, 0.31f, 1f);
    private static readonly Color BottleneckEmptyColor = new Color(0.66f, 0.39f, 0.35f, 0.9f);
    private static readonly Color BottleneckProcessingTrackColor = new Color(0.44f, 0.24f, 0.22f, 1f);

    public float Thickness { get; set; } = 8f;
    private readonly float[] progress = new float[15];
    private int segments = 3;
    private int occupied;
    private bool bottleneck;
    private bool detailedProgress = true;

    public void SetState(int capacity, int inService, bool isBottleneck,
        IReadOnlyList<float> serviceProgress = null)
    {
        int nextSegments = Mathf.Clamp(capacity, 0, 15);
        int nextOccupied = Mathf.Clamp(inService, 0, nextSegments);
        bool changed = segments != nextSegments || occupied != nextOccupied || bottleneck != isBottleneck;
        for (int i = 0; i < nextSegments; i++)
        {
            float value = serviceProgress != null && i < serviceProgress.Count
                ? serviceProgress[i] : i < nextOccupied ? 1f : -1f;
            if (value >= 0f) value = Mathf.Clamp01(value);
            if (Mathf.Abs(progress[i] - value) > 0.002f) changed = true;
            progress[i] = value;
        }
        if (!changed) return;
        segments = nextSegments;
        occupied = nextOccupied;
        bottleneck = isBottleneck;
        SetVerticesDirty();
    }

    public void SetDetailedProgress(bool visible)
    {
        if (detailedProgress == visible) return;
        detailedProgress = visible;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vertexHelper)
    {
        vertexHelper.Clear();
        if (segments <= 0) return;

        Rect rect = GetPixelAdjustedRect();
        float outerRadius = Mathf.Min(rect.width, rect.height) * 0.5f - 1f;
        float innerRadius = Mathf.Max(0f, outerRadius - Thickness);
        float step = Mathf.PI * 2f / segments;
        float gap = Mathf.Min(0.11f, step * 0.18f);
        const int arcSubdivisions = 5;

        for (int segment = 0; segment < segments; segment++)
        {
            float segmentStart = Mathf.PI * 0.5f - segment * step - gap * 0.5f;
            float segmentEnd = Mathf.PI * 0.5f - (segment + 1) * step + gap * 0.5f;
            bool isOccupied = progress[segment] >= 0f;
            Color track = !isOccupied ? bottleneck ? BottleneckEmptyColor : EmptyColor
                : bottleneck ? BottleneckProcessingTrackColor : ProcessingTrackColor;
            DrawArc(vertexHelper, rect.center, innerRadius, outerRadius,
                segmentStart, segmentEnd, track, arcSubdivisions);
            if (!isOccupied) continue;
            float fill = detailedProgress ? progress[segment] : 1f;
            if (fill <= 0f) continue;
            DrawArc(vertexHelper, rect.center, innerRadius, outerRadius, segmentStart,
                Mathf.Lerp(segmentStart, segmentEnd, fill),
                bottleneck ? BottleneckColor : OccupiedColor, arcSubdivisions);
        }
    }

    private static void DrawArc(VertexHelper vertexHelper, Vector2 center, float innerRadius,
        float outerRadius, float start, float end, Color color, int subdivisions)
    {
        for (int part = 0; part < subdivisions; part++)
        {
            float a0 = Mathf.Lerp(start, end, (float)part / subdivisions);
            float a1 = Mathf.Lerp(start, end, (float)(part + 1) / subdivisions);
            AddArcQuad(vertexHelper, center, innerRadius, outerRadius, a0, a1, color);
        }
    }

    private static void AddArcQuad(VertexHelper vh, Vector2 center, float innerRadius,
        float outerRadius, float startAngle, float endAngle, Color segmentColor)
    {
        int first = vh.currentVertCount;
        vh.AddVert(Point(center, outerRadius, startAngle), segmentColor, Vector2.zero);
        vh.AddVert(Point(center, outerRadius, endAngle), segmentColor, Vector2.zero);
        vh.AddVert(Point(center, innerRadius, endAngle), segmentColor, Vector2.zero);
        vh.AddVert(Point(center, innerRadius, startAngle), segmentColor, Vector2.zero);
        vh.AddTriangle(first, first + 1, first + 2);
        vh.AddTriangle(first, first + 2, first + 3);
    }

    private static Vector2 Point(Vector2 center, float radius, float angle) =>
        center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
}
