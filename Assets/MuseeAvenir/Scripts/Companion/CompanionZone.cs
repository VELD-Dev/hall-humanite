using System.Collections.Generic;
using UnityEngine;

// A trigger volume that parks the companion on a spot while the player is inside it.
// Put it on an object with a trigger Collider and point it at a CompanionSpot;
// the companion goes back to following as soon as the player leaves.
//
// Trigger() plays the zone right away wherever the player is - wire it to an event
// (a plate's On Take Saved, a dialogue's On Finished) for a tutorial step that must
// happen at that moment, not when the player next walks into the volume.
[RequireComponent(typeof(Collider))]
public class CompanionZone : MonoBehaviour
{
    [Tooltip("Where the companion waits while the player is in this volume.")]
    [SerializeField] private CompanionSpot spot;
    [Tooltip("Wins over lower-priority volumes the player is also standing in. " +
             "Between equal priorities the volume entered most recently wins.")]
    [SerializeField] private int priority;
    [Tooltip("Left empty, it uses whichever CompanionFollower is active in the scene.")]
    [SerializeField] private CompanionFollower companion;

    [Header("Dialogue on arrival")]
    [Tooltip("Spoken by the companion once it reaches the spot. Optional.")]
    [SerializeField] private DialogueSequence dialogue;
    [Tooltip("Say it the first time only, instead of on every visit.")]
    [SerializeField] private bool speakOnlyOnce = true;
    [SerializeField] private DialogueEvents events = new();
    [Tooltip("When the arrival dialogue will play: block the player's controls the moment they " +
             "enter and turn the camera toward the companion, until the dialogue ends.")]
    [SerializeField] private bool lockPlayerOnEnter = true;
    [Tooltip("Gives the controls back if the companion has not arrived after this many seconds.")]
    [SerializeField, Min(0.5f)] private float maxWaitSeconds = 6f;

    [Tooltip("With Speak Only Once: once that dialogue has been heard, this zone stops " +
             "sending the companion to its spot, for good.")]
    [SerializeField] private bool releaseAfterDialogue = true;

    private bool retired;
    private PlayerBehaviour lockedPlayer;
    private Coroutine lockTimeout;

    private readonly List<CompanionFollower> notified = new();
    private Transform listener;
    private bool spoken;
    private bool playerInside;

    public CompanionSpot Spot => spot;
    public int Priority => priority;

    void OnTriggerEnter(Collider other)
    {
        var player = PlayerLocator.Find(other);
        if (player == null)
        {
            return;
        }

        playerInside = true;
        Enter(player);
    }

    // Plays this zone now, wherever the player is: enables it if needed, locks the
    // controls, sends the companion to the spot and says the dialogue. If the player is
    // not inside the volume, the companion goes back to following once it is done.
    public void Trigger()
    {
        if (!gameObject.activeSelf)
        {
            gameObject.SetActive(true);
        }

        if (!isActiveAndEnabled)
        {
            Debug.LogWarning($"{name}: Trigger() needs the zone and its parents active.", this);
            return;
        }

        var player = PlayerLocator.FindInScene();
        if (player != null)
        {
            Enter(player);
        }
    }

    void Enter(InteractionController player)
    {
        if (retired)
        {
            return;
        }

        listener = player.transform;

        var follower = ResolveCompanion();
        if (follower == null || notified.Contains(follower))
        {
            return;
        }

        notified.Add(follower);
        follower.ArrivedAtSpot += OnCompanionArrived;

        if (lockPlayerOnEnter && WillSpeak)
        {
            LockPlayer(player.GetComponent<PlayerBehaviour>(), follower.transform);
        }

        follower.EnterZone(this);

        // already waiting on our spot (re-entering): no arrival will come, talk now
        if (follower.CurrentSpot == spot && follower.State == CompanionState.AtSpot)
        {
            OnCompanionArrived(spot);
        }
    }

    bool WillSpeak => dialogue != null && spot != null && !(speakOnlyOnce && spoken);

    void LockPlayer(PlayerBehaviour player, Transform companion)
    {
        if (player == null)
        {
            return;
        }

        lockedPlayer = player;
        player.BeginFocus(companion);
        if (lockTimeout != null)
        {
            StopCoroutine(lockTimeout);
        }

        lockTimeout = StartCoroutine(UnlockAfter(maxWaitSeconds));
    }

    System.Collections.IEnumerator UnlockAfter(float seconds)
    {
        yield return new WaitForSeconds(seconds);
        lockTimeout = null;

        // still waiting for the companion: give up
        if (!DialogueRunner.IsBusy)
        {
            UnlockPlayer();
        }
    }

    void UnlockPlayer()
    {
        if (lockTimeout != null)
        {
            StopCoroutine(lockTimeout);
            lockTimeout = null;
        }

        if (lockedPlayer != null)
        {
            var follower = ResolveCompanion();
            lockedPlayer.EndFocus(follower != null ? follower.transform : null);
            lockedPlayer = null;
        }
    }

    void OnTriggerExit(Collider other)
    {
        if (!PlayerLocator.IsPlayer(other))
        {
            return;
        }

        playerInside = false;

        // a triggered zone holds the companion until its dialogue is over
        if (lockedPlayer != null || (DialogueRunner.Active != null && DialogueRunner.Active.IsPlaying && spoken))
        {
            return;
        }

        var follower = ResolveCompanion();
        if (follower == null || !notified.Remove(follower))
        {
            return;
        }

        follower.ArrivedAtSpot -= OnCompanionArrived;
        follower.ExitZone(this);
    }

    void OnDisable()
    {
        UnlockPlayer();

        foreach (var follower in notified)
        {
            if (follower != null)
            {
                follower.ArrivedAtSpot -= OnCompanionArrived;
                follower.ExitZone(this);
            }
        }

        notified.Clear();
    }

    // Fires for every spot the companion reaches while the player is in this volume,
    // so check it is ours before talking.
    void OnCompanionArrived(CompanionSpot arrived)
    {
        if (dialogue == null || arrived != spot || (speakOnlyOnce && spoken))
        {
            return;
        }

        var follower = ResolveCompanion();
        var speaker = follower != null ? follower.GetComponent<DialogueSpeaker>() : null;
        if (speaker == null)
        {
            Debug.LogWarning($"{name}: the companion needs a DialogueSpeaker to say this line.", this);
            return;
        }

        if (events.Say(speaker, dialogue, DialoguePresentation.Dialogue, listener, OnDialogueFinished))
        {
            spoken = true;
            if (lockTimeout != null)
            {
                StopCoroutine(lockTimeout);
                lockTimeout = null;
            }
        }
        else
        {
            UnlockPlayer();
        }
    }

    void OnDialogueFinished()
    {
        UnlockPlayer();

        if (speakOnlyOnce && releaseAfterDialogue)
        {
            Release(retire: true);
        }
        else if (!playerInside)
        {
            // played through Trigger() from outside the volume
            Release(retire: false);
        }
    }

    // Sends the companion back to following; retire = never come back here.
    void Release(bool retire)
    {
        retired |= retire;
        foreach (var follower in notified)
        {
            if (follower != null)
            {
                follower.ArrivedAtSpot -= OnCompanionArrived;
                follower.ExitZone(this);
            }
        }

        notified.Clear();
    }

    // Called by the companion when it goes away, so we don't notify it back.
    internal void ForgetCompanion(CompanionFollower follower)
    {
        if (notified.Remove(follower))
        {
            follower.ArrivedAtSpot -= OnCompanionArrived;
        }
    }

    CompanionFollower ResolveCompanion()
    {
        return companion != null ? companion : CompanionFollower.Active;
    }

    void OnDrawGizmos()
    {
        if (spot == null)
        {
            return;
        }

        Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.6f);
        Gizmos.DrawLine(transform.position, spot.Position);
    }

    void OnValidate()
    {
        var colliders = GetComponents<Collider>();
        foreach (var collider in colliders)
        {
            if (collider.isTrigger)
            {
                return;
            }
        }

        if (colliders.Length > 0)
        {
            Debug.LogWarning($"{name}: CompanionZone needs a Collider with Is Trigger enabled to detect the player.", this);
        }
    }
}
