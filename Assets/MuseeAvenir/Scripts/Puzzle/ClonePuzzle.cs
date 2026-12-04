using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

// One clone puzzle: the plates, buttons, doors and win zones placed under this object.
//
// How a round goes:
// - The player stands on a RecordingPlate and interacts: the plate is armed.
// - The take starts as soon as the player moves. Every plate that already has a take
//   spawns its clone, and all of them replay from the start, in step with the player.
// - A clone whose take is over stops where it was and stays there (still pressing a
//   button, if it ended on one). A clone that falls into a DeathZone disappears.
// - The take ends on the CloneEndRecord action, when Max Take Seconds runs out, when the
//   player leaves the puzzle's Zone, when the player falls into a DeathZone, or when they interact on a plate (which arms that plate
//   for the next take straight away). It is saved on the plate (replacing the
//   plate's previous clone), the clones vanish and the doors close. After the
//   end-record action or the time limit the player is put back on the plate they
//   recorded from; otherwise they stay put.
// - The player entering a PuzzleWinZone completes the puzzle: the doors stay open and
//   the plates stop working.
//
// Layout: put this on an empty parent; plates, buttons, doors, death and win zones
// below it are found on their own.
public class ClonePuzzle : MonoBehaviour
{
    enum State { Idle, Armed, Recording, Complete }

    // The puzzle that is armed or recording, so the end-record action can stop it from anywhere.
    public static ClonePuzzle Active { get; private set; }

    [Tooltip("Spawned once per recorded plate while a take plays. Needs a PuzzleClone component.")]
    [SerializeField] private PuzzleClone clonePrefab;
    [Tooltip("Seconds before a take ends on its own. 0 = until the player uses the end-record action.")]
    [SerializeField, Min(0f)] private float maxTakeSeconds = 30f;
    [Tooltip("How far the player has to move off the armed spot for the take to start.")]
    [SerializeField, Min(0.001f)] private float startMoveThreshold = 0.05f;
    [Tooltip("The puzzle's area: a take ends (and is kept) as soon as the player leaves it. " +
             "Left empty, the trigger colliders on this object are used; none at all = no limit.")]
    [SerializeField] private Collider[] zone;
    [Tooltip("Where the player goes after falling into a DeathZone that has no respawn point of " +
             "its own. Left empty, the plate the take was recorded from is used.")]
    [SerializeField] private Transform respawnPoint;

    [Header("Events")]
    [SerializeField] private UnityEvent onArmed;
    [SerializeField] private UnityEvent onRecordingStarted;
    [SerializeField] private UnityEvent onRecordingEnded;
    [SerializeField] private UnityEvent onCompleted;

    private readonly List<RecordingPlate> plates = new();
    private readonly List<SlidingDoor> doors = new();
    private readonly List<PuzzleClone> clones = new();
    private readonly List<PuzzleTake.Frame> currentFrames = new();

    private State state;
    private RecordingPlate activePlate;
    private Transform recordedPlayer;
    private Vector3 armedPosition;
    private int frame;

    public bool IsComplete => state == State.Complete;
    public bool IsRecording => state == State.Recording;
    public bool IsArmed => state == State.Armed;
    public RecordingPlate ActivePlate => activePlate;
    public float TakeSeconds => frame * Time.fixedDeltaTime;
    public float MaxTakeSeconds => maxTakeSeconds;

    void Awake()
    {
        if (zone == null || zone.Length == 0)
        {
            zone = System.Array.FindAll(GetComponents<Collider>(), c => c.isTrigger);
        }

        GetComponentsInChildren(true, plates);
        GetComponentsInChildren(true, doors);
        foreach (var plate in plates)
        {
            plate.Puzzle = this;
        }
    }

    void OnDisable()
    {
        if (state == State.Armed || state == State.Recording)
        {
            EndTake(save: false);
        }
    }

    // Called by a plate when the player interacts on it.
    internal void OnPlateInteract(RecordingPlate plate, Transform player)
    {
        switch (state)
        {
            case State.Complete:
                return;
            case State.Recording:
                // re-record from here right away: save the take in progress, then arm this plate
                EndTake(save: true);
                break;
            case State.Armed when plate == activePlate:
                // second press before moving: cancel
                Disarm();
                return;
        }

        // another puzzle may be armed or recording: only one take at a time
        if (Active != null && Active != this)
        {
            Active.EndTakeInPlace();
        }

        activePlate = plate;
        recordedPlayer = player;
        armedPosition = player.position;
        state = State.Armed;
        Active = this;
        activePlate.SetArmed(true);
        onArmed?.Invoke();
    }

    // The end-record action. Ends the take (saving it) or cancels an armed plate.
    // Returns false when there was nothing to stop.
    public bool StopTake()
    {
        switch (state)
        {
            case State.Recording:
                EndTakeAndReturn();
                return true;
            case State.Armed:
                Disarm();
                return true;
            default:
                return false;
        }
    }

    // Called by a DeathZone. Returns where to put the player back.
    internal Transform OnPlayerDied(Transform zoneRespawn)
    {
        var target = zoneRespawn != null ? zoneRespawn
            : respawnPoint != null ? respawnPoint
            : activePlate != null ? activePlate.transform
            : null;

        if (state == State.Recording)
        {
            // the take is kept: its clone will fall in the same place and disappear. The
            // last sample is a physics step old and stops short of the zone, so add the
            // position the player died at.
            if (recordedPlayer != null)
            {
                currentFrames.Add(PuzzleTake.Frame.From(recordedPlayer));
            }

            EndTake(save: true, died: true);
        }
        else if (state == State.Armed)
        {
            Disarm();
        }

        return target;
    }

    // Called by a win zone when the player walks in.
    internal void Complete()
    {
        if (state == State.Complete)
        {
            return;
        }

        // freeze the doors open first: removing the clones must not close them
        foreach (var door in doors)
        {
            door.LatchOpen();
        }

        if (state == State.Armed || state == State.Recording)
        {
            EndTake(save: false);
        }

        state = State.Complete;
        foreach (var plate in plates)
        {
            plate.Locked = true;
        }

        onCompleted?.Invoke();
    }

    internal void OnCloneDied(PuzzleClone clone)
    {
        clones.Remove(clone);
        Destroy(clone.gameObject);
    }

    void FixedUpdate()
    {
        if (state == State.Armed)
        {
            if (recordedPlayer == null)
            {
                Disarm();
                return;
            }

            var moved = recordedPlayer.position - armedPosition;
            if (moved.sqrMagnitude >= startMoveThreshold * startMoveThreshold)
            {
                BeginTake();
            }

            return;
        }

        if (state != State.Recording)
        {
            return;
        }

        if (recordedPlayer == null)
        {
            EndTake(save: false);
            return;
        }

        if (!IsInZone(recordedPlayer))
        {
            EndTake(save: true);
            return;
        }

        currentFrames.Add(PuzzleTake.Frame.From(recordedPlayer));
        frame++;

        // backwards: a clone whose take ended in death removes itself during Step
        for (var i = clones.Count - 1; i >= 0; i--)
        {
            clones[i].Step(frame);
        }

        if (maxTakeSeconds > 0f && frame * Time.fixedDeltaTime >= maxTakeSeconds)
        {
            EndTakeAndReturn();
        }
    }

    void BeginTake()
    {
        state = State.Recording;
        frame = 0;
        currentFrames.Clear();

        // the take starts where the player was when they interacted
        currentFrames.Add(new PuzzleTake.Frame(armedPosition, recordedPlayer.rotation));

        foreach (var plate in plates)
        {
            // the armed plate's old clone is being replaced, so it does not play
            if (plate == activePlate || plate.Take == null || clonePrefab == null)
            {
                continue;
            }

            var clone = Instantiate(clonePrefab, plate.Take.StartPosition, plate.Take.StartRotation);
            clone.Begin(this, plate.Take);
            clones.Add(clone);
        }

        if (clonePrefab == null && HasAnyTake())
        {
            Debug.LogWarning($"{name}: no Clone Prefab set, recorded takes cannot replay.", this);
        }

        onRecordingStarted?.Invoke();
    }

    void EndTake(bool save, bool died = false)
    {
        if (save && state == State.Recording && activePlate != null && currentFrames.Count > 0)
        {
            activePlate.Take = new PuzzleTake(currentFrames, died);
        }

        var wasRecording = state == State.Recording;

        foreach (var clone in clones)
        {
            if (clone != null)
            {
                Destroy(clone.gameObject);
            }
        }

        clones.Clear();
        currentFrames.Clear();
        frame = 0;
        Disarm();

        if (wasRecording)
        {
            onRecordingEnded?.Invoke();
        }
    }

    // Ends the take (saving it) or cancels an armed plate, leaving the player where they are.
    void EndTakeInPlace()
    {
        if (state == State.Recording)
        {
            EndTake(save: true);
        }
        else if (state == State.Armed)
        {
            Disarm();
        }
    }

    // A take stopped on purpose or by the time limit: save it and put the player back on
    // the spot of the plate they recorded from. (A win, leaving the zone or interacting
    // on another plate ends the take without moving them; a death respawns them.)
    void EndTakeAndReturn()
    {
        var player = recordedPlayer;
        var spot = armedPosition;
        EndTake(save: true);

        if (player == null)
        {
            return;
        }

        var body = player.GetComponent<Rigidbody>();
        if (body != null)
        {
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.position = spot;
        }

        player.position = spot;
        Physics.SyncTransforms();
    }

    void Disarm()
    {
        if (activePlate != null)
        {
            activePlate.SetArmed(false);
        }

        activePlate = null;
        recordedPlayer = null;

        if (state != State.Complete)
        {
            state = State.Idle;
        }

        if (Active == this)
        {
            Active = null;
        }
    }

    bool IsInZone(Transform player)
    {
        if (zone == null || zone.Length == 0)
        {
            return true;
        }

        var body = player.GetComponent<Rigidbody>();
        var point = body != null ? body.position : player.position;
        foreach (var area in zone)
        {
            // ClosestPoint returns the point itself when it is inside (box, sphere,
            // capsule and convex mesh colliders)
            if (area != null && area.enabled && (area.ClosestPoint(point) - point).sqrMagnitude < 0.0001f)
            {
                return true;
            }
        }

        return false;
    }

    bool HasAnyTake()
    {
        foreach (var plate in plates)
        {
            if (plate.Take != null)
            {
                return true;
            }
        }

        return false;
    }

    // Forgets every recorded take, e.g. for a "reset puzzle" lever.
    public void ClearTakes()
    {
        StopTake();
        foreach (var plate in plates)
        {
            plate.Take = null;
        }
    }
}
