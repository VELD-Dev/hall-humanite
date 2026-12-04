using System;
using System.Collections.Generic;
using UnityEngine;

public enum CompanionState
{
    Following,
    GoingToSpot,
    AtSpot
}

// Goes on the companion. A hovering object: it trails the player at hoverHeight above
// the floor, and flies to a CompanionSpot whenever the player stands in a CompanionZone
// that points at one.
//
// It steers straight at its destination with no pathfinding, so keep the flight lines
// between spots clear of walls.
public class CompanionFollower : MonoBehaviour
{
    // Lets CompanionZone find the companion without a reference per zone.
    public static CompanionFollower Active { get; private set; }

    [Header("Target")]
    [Tooltip("The player. Left empty, it looks for the object with the InteractionController.")]
    [SerializeField] private Transform target;

    [Header("Following")]
    [Tooltip("Starts following again once the player is this far away, measured on the floor plane.")]
    [SerializeField] private float followDistance = 3f;
    [Tooltip("Stops this far from the player. Keep it below followDistance.")]
    [SerializeField] private float stopDistance = 1.75f;
    [SerializeField] private float moveSpeed = 6f;
    [Tooltip("Speed when flying to a CompanionSpot (a zone sends it there): faster, so the " +
             "player is not kept waiting while the controls are locked.")]
    [SerializeField] private float spotMoveSpeed = 12f;
    [Tooltip("Degrees per second.")]
    [SerializeField] private float turnSpeed = 540f;

    [Header("Hovering")]
    [Tooltip("How high above the floor it rides while following. Spots override this with their own height.")]
    [SerializeField] private float hoverHeight = 1.6f;
    [Tooltip("How fast it climbs and descends.")]
    [SerializeField] private float verticalSpeed = 2f;
    [Tooltip("Which surfaces count as the floor. Narrow this to your floor layer so it " +
             "does not ride up over props it passes.")]
    [SerializeField] private LayerMask groundMask = ~0;
    [Tooltip("How far above and below itself to look for the floor.")]
    [SerializeField] private float groundProbe = 6f;

    [Header("Idle bob")]
    [Tooltip("Height of the hover bob. 0 holds a dead-still altitude.")]
    [SerializeField] private float bobAmplitude = 0.12f;
    [Tooltip("Bobs per second.")]
    [SerializeField] private float bobFrequency = 0.6f;

    private readonly List<CompanionZone> activeZones = new();
    private readonly RaycastHit[] groundHits = new RaycastHit[8];
    private Rigidbody body;
    private CompanionSpot manualSpot;
    private CompanionSpot holdSpot;
    private bool moving;
    private float bobOffset;

    public CompanionState State { get; private set; } = CompanionState.Following;

    // The spot it is flying to or holding at, null while following.
    public CompanionSpot CurrentSpot { get; private set; }

    public bool IsMoving => moving;

    // Set while speaking, so the companion turns to whoever it is talking to
    // instead of its usual idle facing. Null hands facing back to the normal rules.
    public Transform GazeTarget { get; set; }

    public Transform Target
    {
        get => target;
        set => target = value;
    }

    // Raised once per arrival - the dialogue system can hang off this later.
    public event Action<CompanionSpot> ArrivedAtSpot;
    public event Action<CompanionState> StateChanged;

    void Awake()
    {
        body = GetComponent<Rigidbody>();
        if (body != null)
        {
            // it hovers, and only turns through FaceDirection
            body.useGravity = false;
            body.constraints |= RigidbodyConstraints.FreezeRotation;
        }

        if (target == null)
        {
            var player = PlayerLocator.FindInScene();
            if (player != null)
            {
                target = player.transform;
            }
        }
    }

    void OnEnable()
    {
        Active = this;
    }

    void OnDisable()
    {
        if (Active == this)
        {
            Active = null;
        }

        foreach (var zone in activeZones)
        {
            if (zone != null)
            {
                zone.ForgetCompanion(this);
            }
        }

        activeZones.Clear();
    }

    void Update()
    {
        // a rigidbody has to be moved from FixedUpdate, a bare transform does not care
        if (body == null)
        {
            Tick(Time.deltaTime);
        }
    }

    void FixedUpdate()
    {
        if (body != null)
        {
            // only the steering moves it: a push from the player (or any collision) must
            // not leave a velocity behind, or it drifts forever with no gravity or drag
            if (!body.isKinematic)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }

            Tick(Time.fixedDeltaTime);
        }
    }

    // Sends the companion to a spot regardless of which zone the player is in.
    // Pass null to hand control back to the zones.
    public void SendTo(CompanionSpot spot)
    {
        manualSpot = spot;
        RefreshDestination();
    }

    public void ResumeFollowing()
    {
        SendTo(null);
    }

    // True after Wait(): the companion stays put until Follow().
    public bool IsWaiting => holdSpot != null && manualSpot == holdSpot;

    // "Wait here": hover where it is now, ignoring zones, until Follow().
    public void Wait()
    {
        if (holdSpot == null)
        {
            var go = new GameObject($"{name} Wait Spot");
            holdSpot = go.AddComponent<CompanionSpot>();
        }

        var position = transform.position;
        position.y -= bobOffset;
        holdSpot.transform.SetPositionAndRotation(position, transform.rotation);
        SendTo(holdSpot);
    }

    // "Follow me": back to the player (or to the zone's spot the player stands in).
    public void Follow()
    {
        if (IsWaiting)
        {
            ResumeFollowing();
        }
    }

    void OnDestroy()
    {
        if (holdSpot != null)
        {
            Destroy(holdSpot.gameObject);
        }
    }

    void Tick(float deltaTime)
    {
        if (target == null && CurrentSpot == null)
        {
            return;
        }

        // the bob is cosmetic, so it must not feed back into the steering
        var position = transform.position;
        position.y -= bobOffset;

        Vector3 destination;
        if (CurrentSpot != null)
        {
            // a spot names an exact point in the air, hover height does not apply
            destination = CurrentSpot.Position;
            moving = Vector3.Distance(position, destination) > CurrentSpot.ArriveRadius;

            if (moving)
            {
                SetState(CompanionState.GoingToSpot);
            }
            else if (State == CompanionState.GoingToSpot)
            {
                SetState(CompanionState.AtSpot);
                ArrivedAtSpot?.Invoke(CurrentSpot);
            }
        }
        else
        {
            destination = target.position;
            destination.y = DesiredAltitude(position);

            var flatDistance = Vector2.Distance(
                new Vector2(position.x, position.z),
                new Vector2(destination.x, destination.z));

            // hysteresis, so it does not stutter at the edge of its stop distance
            if (moving && flatDistance <= Mathf.Min(stopDistance, followDistance))
            {
                moving = false;
            }
            else if (!moving && flatDistance > followDistance)
            {
                moving = true;
            }
        }

        var speed = CurrentSpot != null ? spotMoveSpeed : moveSpeed;
        var horizontalStep = moving ? speed * deltaTime : 0f;
        var next = Vector3.MoveTowards(
            position,
            new Vector3(destination.x, position.y, destination.z),
            horizontalStep);

        // altitude is always corrected, even while holding station; it climbs as fast as it
        // flies when heading to a spot, so it does not arrive and then slowly sink
        var climb = CurrentSpot != null ? Mathf.Max(verticalSpeed, spotMoveSpeed) : verticalSpeed;
        next.y = Mathf.MoveTowards(position.y, destination.y, climb * deltaTime);

        bobOffset = bobAmplitude * Mathf.Sin(Time.time * bobFrequency * 2f * Mathf.PI);
        next.y += bobOffset;

        if (body != null)
        {
            body.MovePosition(next);
        }
        else
        {
            transform.position = next;
        }

        if (moving)
        {
            FaceDirection(destination - position, deltaTime);
        }
        else if (GazeTarget != null)
        {
            FaceDirection(GazeTarget.position - position, deltaTime);
        }
        else if (CurrentSpot != null && CurrentSpot.FaceSpotDirection)
        {
            FaceDirection(CurrentSpot.Forward, deltaTime);
        }
        else if (target != null)
        {
            FaceDirection(target.position - position, deltaTime);
        }
    }

    // Floor height under the companion plus hoverHeight, falling back to the player's
    // own height when there is nothing below (over a stairwell, off the edge of the map).
    float DesiredAltitude(Vector3 position)
    {
        if (TryGetGroundHeight(position, out var groundHeight))
        {
            return groundHeight + hoverHeight;
        }

        return target != null ? target.position.y + hoverHeight : position.y;
    }

    // Probes downwards from above the companion, skipping its own colliders so it
    // cannot sit on top of itself.
    bool TryGetGroundHeight(Vector3 position, out float height)
    {
        height = position.y;

        var origin = position + Vector3.up * groundProbe;
        var count = Physics.RaycastNonAlloc(origin, Vector3.down, groundHits,
            groundProbe * 2f, groundMask, QueryTriggerInteraction.Ignore);

        var closest = float.PositiveInfinity;
        for (var i = 0; i < count; i++)
        {
            var hit = groundHits[i];
            if (hit.collider.transform.IsChildOf(transform) || hit.distance >= closest)
            {
                continue;
            }

            closest = hit.distance;
            height = hit.point.y;
        }

        return closest < float.PositiveInfinity;
    }

    // Yaw only - a hovering object that pitches at its destination reads as falling.
    void FaceDirection(Vector3 direction, float deltaTime)
    {
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.0001f)
        {
            return;
        }

        var wanted = Quaternion.LookRotation(direction.normalized, Vector3.up);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, wanted, turnSpeed * deltaTime);
    }

    internal void EnterZone(CompanionZone zone)
    {
        if (!activeZones.Contains(zone))
        {
            activeZones.Add(zone);
        }

        RefreshDestination();
    }

    internal void ExitZone(CompanionZone zone)
    {
        if (activeZones.Remove(zone))
        {
            RefreshDestination();
        }
    }

    void RefreshDestination()
    {
        var spot = manualSpot != null ? manualSpot : PickZoneSpot();
        if (spot == CurrentSpot)
        {
            return;
        }

        CurrentSpot = spot;
        moving = true;
        SetState(spot != null ? CompanionState.GoingToSpot : CompanionState.Following);
    }

    // Highest priority wins; between equal priorities the zone entered most recently wins,
    // which is what you want for a small zone nested inside a big one.
    CompanionSpot PickZoneSpot()
    {
        CompanionSpot best = null;
        var bestPriority = int.MinValue;

        for (var i = activeZones.Count - 1; i >= 0; i--)
        {
            var zone = activeZones[i];
            if (zone == null)
            {
                activeZones.RemoveAt(i);
                continue;
            }

            if (!zone.isActiveAndEnabled || zone.Spot == null)
            {
                continue;
            }

            if (zone.Priority > bestPriority)
            {
                bestPriority = zone.Priority;
                best = zone.Spot;
            }
        }

        return best;
    }

    void SetState(CompanionState next)
    {
        if (State == next)
        {
            return;
        }

        State = next;
        StateChanged?.Invoke(State);
    }

    void OnValidate()
    {
        stopDistance = Mathf.Min(stopDistance, followDistance);
    }
}
