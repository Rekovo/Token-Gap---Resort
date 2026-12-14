using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class GuestMovement : MonoBehaviour
{
    [Serializable]
    internal sealed class Visit
    {
        public ResortNeed Need;
        public int UnitIndex;
        public Vector3 Destination;
        public bool IsServed;
    }

    [Header("Movement")]
    [SerializeField, Min(0.1f)] private float moveSpeed = 2f;
    [SerializeField, Min(0.1f)] private float returnSpeed = 1.38f;
    [SerializeField, Min(0f)] private float stoppingDistance = 0.1f;

    [Header("Visual (SCRUM-80)")]
    [Tooltip("Add multiple guest visual prefabs here. One will be chosen randomly on spawn.")]
    [SerializeField] private Transform[] visualPrefabs; 
    [SerializeField] private Vector3 visualLocalPosition;
    [SerializeField] private Vector3 visualLocalEulerAngles;
    [SerializeField, Min(0.01f)] private float visualScale = 1f;
    [Serializable]
    private struct WalkProfile
    {
        public float footClearance;
        public float strideSpeed;
    }

    [Tooltip("Sole height above renderer bounds and walk speed at unit scale, in visual prefab order.")]
    [SerializeField] private WalkProfile[] walkProfiles = Array.Empty<WalkProfile>();
    private float strideSpeed;

    public event Action ReturnedToEntrance;
    public event Action StartedWalking;
    /// <summary>A completed service has become visible on this guest's next walk.</summary>
    public event Action<GuestMovement> ServiceReactionOpportunity;
    public bool IsAtEntrance { get; private set; }
    public bool IsVisuallyPresent => visible && isActiveAndEnabled && !IsAtEntrance;
    public bool HasUnservedVisit => currentVisit != null && !currentVisit.IsServed && !isReturning;
    public ResortNeed CurrentVisitNeed => currentVisit != null ? currentVisit.Need : default;
    public int CurrentVisitUnitIndex => currentVisit != null ? currentVisit.UnitIndex : -1;
    public float CurrentVisitAssignedAt { get; private set; }
    public float LastServiceReactionAt { get; private set; }

    private readonly Queue<Visit> queuedVisits = new Queue<Visit>();
    private readonly int[] servedUnits = new int[Enum.GetValues(typeof(ResortNeed)).Length];
    private GuestWaveController waveController;
    private Visit currentVisit;
    private Vector3 entrancePosition;
    private GuestPaths paths;
    private readonly Queue<Vector3> waypoints = new();
    private float walkingSpeed;
    private const float Spacing = .49f;
    private bool visible;
    private float blockedSeconds;
    private Renderer[] guestRenderers;
    private CapsuleCollider body;

    internal void SetPaths(GuestPaths network) => paths = network;
    private float groundY;
    private bool isMoving;
    private bool waitingForService;
    private bool isReturning;
    private bool hasStartedWalking;
    private bool completedServiceAwaitingVisibility;

    // Animation variables (SCRUM-81)
    private Animator animator;
    private static readonly int IsWalkingHash = Animator.StringToHash("IsWalking");

    [Serializable]
    internal sealed class SavedGuest
    {
        public int routeVersion;
        public Vector3 position;
        public Quaternion rotation;
        public int variant;
        public bool walkingStarted, returning, returned, waiting, hasVisit;
        public Visit visit;
        public Visit[] queued;
        public Vector3[] remainingPath;
    }

    private int variant;

    internal SavedGuest Capture() => new SavedGuest
    {
        position = transform.position, rotation = transform.rotation, variant = variant,
        walkingStarted = hasStartedWalking, returning = isReturning, returned = IsAtEntrance,
        waiting = waitingForService, hasVisit = currentVisit != null, visit = currentVisit,
        queued = queuedVisits.ToArray(), remainingPath = waypoints.ToArray(), routeVersion = GuestPaths.Version
    };

    internal void Restore(SavedGuest guest)
    {
        transform.SetPositionAndRotation(guest.position, guest.rotation);
        hasStartedWalking = guest.walkingStarted;
        isReturning = guest.returning;
        IsAtEntrance = guest.returned;
        waitingForService = guest.waiting;
        CurrentVisitAssignedAt = waveController != null ? waveController.Elapsed : 0f;
        completedServiceAwaitingVisibility = false;
        LastServiceReactionAt = float.NegativeInfinity;
        currentVisit = guest.hasVisit ? guest.visit : null;
        foreach (Visit visit in guest.queued) queuedVisits.Enqueue(visit);
        isMoving = isReturning || (currentVisit != null && !waitingForService);
        if (isMoving && guest.routeVersion == GuestPaths.Version && guest.remainingPath != null && guest.remainingPath.Length > 0)
        {
            walkingSpeed = isReturning ? returnSpeed : moveSpeed;
            foreach (Vector3 point in guest.remainingPath) waypoints.Enqueue(point);
        }
        else if (isMoving) SetDestination(currentVisit?.Destination ?? entrancePosition);
        else if (waitingForService && paths != null)
            transform.position = paths.Entrance(currentVisit.Need);
        SetVisualVisible(false);
        UpdateAnimationState(false);
    }

    private void CreateVisual(int savedVariant)
    {
        if (visualPrefabs == null || visualPrefabs.Length == 0)
            return;

        variant = savedVariant >= 0 && savedVariant < visualPrefabs.Length
            ? savedVariant : UnityEngine.Random.Range(0, visualPrefabs.Length);
        Transform selectedPrefab = visualPrefabs[variant];
        
        Transform visual = Instantiate(selectedPrefab, transform, false);
        visual.name = "GuestVisual";
        visual.localPosition = visualLocalPosition; 
        visual.localRotation = Quaternion.Euler(visualLocalEulerAngles);
        visual.localScale = Vector3.Scale(selectedPrefab.localScale, Vector3.one * visualScale);
        AlignVisualFeetToRoot(visual);
        if (variant < walkProfiles.Length)
        {
            WalkProfile profile = walkProfiles[variant];
            visual.position -= Vector3.up * (profile.footClearance * visualScale);
            strideSpeed = profile.strideSpeed * visualScale;
        }

        // Get the animator and ensure animations keep playing when temporarily hidden
        animator = visual.GetComponentInChildren<Animator>();
        if (animator != null)
        {
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.applyRootMotion = false;
        }

        guestRenderers = visual.GetComponentsInChildren<Renderer>(true);
        body = GetComponent<CapsuleCollider>();
        SetVisualVisible(false);
    }

    public void BeginWave(Vector3 returnPosition, GuestWaveController controller, int savedVariant = -1)
    {
        if (controller == null)
            throw new ArgumentNullException(nameof(controller));

        CreateVisual(savedVariant);
        queuedVisits.Clear();
        Array.Clear(servedUnits, 0, servedUnits.Length);
        currentVisit = null;
        entrancePosition = returnPosition;
        groundY = transform.position.y;
        waveController = controller;
        waveController.OnNeedProgressChanged += HandleNeedProgressChanged;
        isMoving = false;
        waitingForService = false;
        isReturning = false;
        IsAtEntrance = false;
        hasStartedWalking = false;
        completedServiceAwaitingVisibility = false;
        LastServiceReactionAt = float.NegativeInfinity;
        CurrentVisitAssignedAt = 0f;
        
        UpdateAnimationState(false);
    }

    public void QueueVisit(ResortNeed need, int unitIndex, Vector3 visitPoint)
    {
        if (IsAtEntrance || isReturning || waveController == null)
            return;

        if (!hasStartedWalking)
        {
            hasStartedWalking = true;
            StartedWalking?.Invoke();
        }

        Visit visit = new Visit
        {
            Need = need,
            UnitIndex = unitIndex,
            Destination = visitPoint,
            IsServed = unitIndex < servedUnits[(int)need]
        };
        if (currentVisit == null && !isMoving && !waitingForService)
            StartVisit(visit);
        else
            queuedVisits.Enqueue(visit);
    }

    public void ReturnToEntrance()
    {
        if (IsAtEntrance || isReturning)
            return;

        // Wave completion can be published before the final need-progress notification.
        // A guest with an assigned visit can celebrate the completed stay on the return walk.
        if (hasStartedWalking)
        {
            completedServiceAwaitingVisibility = true;
            LastServiceReactionAt = Time.unscaledTime;
        }
        queuedVisits.Clear();
        currentVisit = null;
        isMoving = false;
        waitingForService = false;
        isReturning = true;
        SetDestination(entrancePosition);
    }

    private void Update()
    {
        if (IsAtEntrance || waveController == null)
            return;

        if (waveController.CurrentState == GuestWaveState.Paused) 
        {
            UpdateAnimationState(false);
            return;
        }

        if (waitingForService)
        {
            UpdateAnimationState(false);
            if (currentVisit != null && currentVisit.IsServed) StartNextVisit();
            return;
        }

        if (!isMoving) UpdateAnimationState(false);
    }

    internal void Walk(float delta, List<GuestMovement> guests)
    {
        if (!isMoving) return;
        if (!visible)
        {
            if (BlockerAt(transform.position, guests) != null) return;
            SetVisualVisible(true);
        }

        float travel = Mathf.Min(walkingSpeed * delta, Spacing * .3f);
        while (waypoints.Count > 0)
        {
            Vector3 destination = waypoints.Peek();
            // The boat accepts guests across the end of the pier. Once aboard
            // the dock, keep parallel lines instead of converging on one point.
            if (isReturning && paths != null && paths.OnDock(transform.position))
            {
                // A sidestep can cross the landing before reaching its lane marker.
                // Once on the pier, never aim back at that marker.
                while (waypoints.Count > 1) waypoints.Dequeue();
                destination = waypoints.Peek();
                if (transform.position.z <= destination.z + .01f)
                {
                    waypoints.Dequeue();
                    break;
                }
                destination.x = Mathf.Clamp(transform.position.x, -.25f, 1.05f);
            }
            Vector3 direction = destination - transform.position;
            float distance = direction.magnitude;
            if (distance < .01f || (waypoints.Count > 1 && distance < .52f))
            {
                waypoints.Dequeue();
                continue;
            }
            Vector3 forward = direction / distance;
            Vector3 step = forward * Mathf.Min(travel, distance);
            GuestMovement blocker = BlockerAt(transform.position + step, guests);
            if (blocker != null)
            {
                // At a merge, two lines can reach the same corner side by side.
                // Follow the outgoing path instead of both waiting for its center.
                if (waypoints.Count > 2 && distance < Spacing * 3f && blockedSeconds > .25f)
                {
                    waypoints.Dequeue();
                    blockedSeconds = 0f;
                    continue;
                }
                // Slide along the other walker's clearance circle when two paths
                // converge. Both walkers can advance without closing the gap.
                Vector3 separation = transform.position - blocker.transform.position;
                Vector3 tangent = Vector3.ProjectOnPlane(forward, separation);
                bool onDock = paths != null && paths.OnDock(transform.position);
                if (onDock && isReturning)
                    step = Vector3.back * travel;
                else if (tangent.sqrMagnitude > .36f)
                    step = tangent.normalized * travel;
                else if (isReturning || onDock)
                {
                    YieldToGuest(delta);
                    return;
                }
                else
                    step = Vector3.Cross(Vector3.up, forward) * travel;
                if (BlockerAt(transform.position + step, guests) != null)
                {
                    YieldToGuest(delta);
                    return;
                }
            }
            blockedSeconds = 0f;
            UpdateAnimationState(true);
            // Face along the path during a sidestep instead of snapping sideways
            // and back each time a neighbour enters the clearance radius.
            transform.rotation = Quaternion.RotateTowards(transform.rotation,
                Quaternion.LookRotation(forward, Vector3.up), 360f * delta);
            transform.position += step;
            return;
        }

        isMoving = false;
        UpdateAnimationState(false); 

        if (isReturning)
        {
            isReturning = false;
            IsAtEntrance = true;
            SetVisualVisible(false);
            ReturnedToEntrance?.Invoke();
        }
        else
        {
            waitingForService = true;
            SetVisualVisible(false); // Hide guest when they arrive at the building
        }
    }

    private void YieldToGuest(float delta)
    {
        blockedSeconds += delta;
        if (blockedSeconds >= .12f) UpdateAnimationState(false);
    }

    private GuestMovement BlockerAt(Vector3 position, List<GuestMovement> guests)
    {
        foreach (var other in guests)
            if (other != this && other.visible && (position - other.transform.position).sqrMagnitude < Spacing * Spacing)
                return other;
        return null;
    }

    private void HandleNeedProgressChanged(ResortNeed need, int served, int total)
    {
        servedUnits[(int)need] = served;
        if (currentVisit != null && currentVisit.Need == need && currentVisit.UnitIndex < served)
        {
            if (!currentVisit.IsServed)
            {
                completedServiceAwaitingVisibility = true;
                LastServiceReactionAt = Time.unscaledTime;
            }
            currentVisit.IsServed = true;
            if (visible && completedServiceAwaitingVisibility)
            {
                completedServiceAwaitingVisibility = false;
                ServiceReactionOpportunity?.Invoke(this);
            }
        }
        foreach (Visit visit in queuedVisits)
            if (visit.Need == need && visit.UnitIndex < served)
                visit.IsServed = true;
        if (waitingForService && currentVisit != null && currentVisit.IsServed)
            StartNextVisit();
    }

    private void StartVisit(Visit visit)
    {
        currentVisit = visit;
        CurrentVisitAssignedAt = waveController != null ? waveController.Elapsed : 0f;
        waitingForService = false;
        isMoving = true;
        SetDestination(visit.Destination);
    }

    private void StartNextVisit()
    {
        currentVisit = null;
        waitingForService = false;
        if (queuedVisits.Count > 0)
            StartVisit(queuedVisits.Dequeue());
    }

    private void SetDestination(Vector3 point)
    {
        point.y = groundY;
        waypoints.Clear();
        walkingSpeed = moveSpeed;
        isMoving = true;
        if (paths == null)
        {
            if (Vector3.Distance(point, transform.position) > stoppingDistance) waypoints.Enqueue(point);
            return;
        }
        paths.Route(transform.position, currentVisit?.Need, waypoints);
        if (isReturning) walkingSpeed = returnSpeed;
    }

    private void AlignVisualFeetToRoot(Transform visual)
    {
        Renderer[] renderers = visual.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0)
            return;

        float lowestPoint = float.PositiveInfinity;
        foreach (Renderer renderer in renderers)
            lowestPoint = Mathf.Min(lowestPoint, renderer.bounds.min.y);

        visual.position += Vector3.up * (transform.position.y - lowestPoint);
    }

    private void SetVisualVisible(bool show)
    {
        visible = show;
        if (body != null) body.enabled = show;
        if (guestRenderers != null)
            foreach (Renderer renderer in guestRenderers) renderer.enabled = show;
        if (show && completedServiceAwaitingVisibility)
        {
            completedServiceAwaitingVisibility = false;
            ServiceReactionOpportunity?.Invoke(this);
        }
    }

    private void UpdateAnimationState(bool isWalking)
    {
        if (animator == null) return;
        animator.speed = isWalking && strideSpeed > 0f ? walkingSpeed / strideSpeed : 1f;
        if (animator.GetBool(IsWalkingHash) != isWalking)
        {
            animator.SetBool(IsWalkingHash, isWalking);
        }
    }

    private void OnDestroy()
    {
        if (waveController != null)
            waveController.OnNeedProgressChanged -= HandleNeedProgressChanged;
    }
}
