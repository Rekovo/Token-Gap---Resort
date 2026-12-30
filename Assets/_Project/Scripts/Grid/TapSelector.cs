using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class TapSelector : MonoBehaviour
{
    [Header("Raycast Settings")]
    [SerializeField] Camera mainCamera;
    [SerializeField] LayerMask selectableLayer = Physics.DefaultRaycastLayers;

    [Header("Input")]
    [SerializeField] InputActionReference pointerPress;
    [SerializeField] InputActionReference pointerPosition;
    [SerializeField] InputActionReference touch1Press;

    [Tooltip("Max finger travel to still count as a tap, in millimetres")]
    [SerializeField] float maxMoveMm = 4f;
    [SerializeField] float maxDuration = 0.35f;

    public event Action<BuildingSlot> BuildingTapped;
    public event Action<BuildingSlot> HoveredBuildingChanged;
    public event Action<BuildingSlot> IslandTapped;

    private Vector2 downPos;
    private float downTime;
    private bool tracking;
    
    private BuildingSlot hoveredBuilding;
    private UIManager uiManager;
    private readonly List<RaycastResult> uiHits = new List<RaycastResult>();
    private EventSystem raycastSystem;
    private PointerEventData pointerEvent;

    void Awake()
    {
        if (mainCamera == null) mainCamera = Camera.main;
        uiManager = FindAnyObjectByType<UIManager>();
    }

    void Update()
    {
        if (uiManager != null && uiManager.IsAnyMenuOpen)
        {
            tracking = false;
            SetHoveredBuilding(null);
            return;
        }
        HandleHover();

        if (touch1Press.action.IsPressed()) { tracking = false; return; }

        if (pointerPress.action.WasPressedThisFrame())
        {
            downPos = pointerPosition.action.ReadValue<Vector2>();
            tracking = !PointerIsOverControl(downPos);
            downTime = Time.unscaledTime;
        }

        if (!tracking) return;

        Vector2 pos = pointerPosition.action.ReadValue<Vector2>();

        if (MovedTooFar(pos)) { tracking = false; return; }

        if (pointerPress.action.WasReleasedThisFrame())
        {
            tracking = false;
            if (Time.unscaledTime - downTime <= maxDuration)
                HandleTap(pos);
        }
    }

    void HandleHover()
    {
        // A touch position is not a hover position after the finger is lifted.
        if (pointerPosition.action.activeControl?.device is not Mouse)
        {
            SetHoveredBuilding(null);
            return;
        }
        Vector2 screenPos = pointerPosition.action.ReadValue<Vector2>();
        if (PointerIsOverControl(screenPos))
        {
            SetHoveredBuilding(null);
            return;
        }
        Ray ray = mainCamera.ScreenPointToRay(screenPos);
        
        if (Physics.Raycast(ray, out RaycastHit hit, 1000f, selectableLayer))
        {
            BuildingSlot building = hit.collider.GetComponentInParent<BuildingSlot>();
            SetHoveredBuilding(building);
        }
        else SetHoveredBuilding(null);
    }

    private void SetHoveredBuilding(BuildingSlot building)
    {
        if (building == hoveredBuilding) return;
        if (hoveredBuilding != null) hoveredBuilding.SetHighlight(false);
        hoveredBuilding = building;
        if (hoveredBuilding != null) hoveredBuilding.SetHighlight(true);
        HoveredBuildingChanged?.Invoke(hoveredBuilding);
    }

    bool MovedTooFar(Vector2 pos)
    {
        float dpi = Screen.dpi > 0 ? Screen.dpi : 160f;
        float maxPixels = maxMoveMm / 25.4f * dpi;
        return (pos - downPos).magnitude > maxPixels;
    }

    void HandleTap(Vector2 screenPos)
    {
        if (PointerIsOverControl(screenPos))
        {
            IslandTapped?.Invoke(null);
            return;
        }
        Ray ray = mainCamera.ScreenPointToRay(screenPos);
        BuildingSlot building = null;
        if (Physics.Raycast(ray, out RaycastHit hit, 1000f, selectableLayer))
            building = hit.collider.GetComponentInParent<BuildingSlot>();
        IslandTapped?.Invoke(building);
        if (building != null) BuildingTapped?.Invoke(building);
    }

    public bool BlocksWorldInputAt(Vector2 screenPos) =>
        (uiManager != null && uiManager.IsAnyMenuOpen) || PointerIsOverControl(screenPos);

    private bool PointerIsOverControl(Vector2 screenPos)
    {
        EventSystem current = EventSystem.current;
        if (current == null) return false;
        if (pointerEvent == null || raycastSystem != current)
        {
            raycastSystem = current;
            pointerEvent = new PointerEventData(current);
        }
        uiHits.Clear();
        pointerEvent.position = screenPos;
        current.RaycastAll(pointerEvent, uiHits);
        foreach (RaycastResult hit in uiHits)
        {
            if (hit.module is not GraphicRaycaster raycaster || raycaster == null
                || !raycaster.TryGetComponent(out Canvas canvas)) continue;
            Canvas rootCanvas = canvas.rootCanvas;
            if (rootCanvas != null && rootCanvas.renderMode != RenderMode.WorldSpace) return true;
        }
        return false;
    }
}
