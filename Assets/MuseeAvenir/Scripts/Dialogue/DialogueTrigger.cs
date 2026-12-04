using UnityEngine;

// Starts a dialogue or a bubble without the player pressing anything.
//
// - As a volume: give the object a trigger Collider and leave Trigger On Player Enter
//   ticked. Narration, a story beat, the companion commenting on a room.
// - As a reaction: untick it and call Trigger() from any UnityEvent - an
//   EventInteractable's On Interact, a door opening - so the companion reacts.
public class DialogueTrigger : MonoBehaviour
{
    [SerializeField] private DialogueSequence dialogue;
    [Tooltip("Sign: this object speaks. Companion: the companion says it from wherever it is.")]
    [SerializeField] private DialogueSource spokenBy = DialogueSource.Companion;
    [Tooltip("Full box, or a bubble that goes away on its own (good for hints and reactions).")]
    [SerializeField] private DialoguePresentation presentation = DialoguePresentation.Dialogue;

    [Header("When")]
    [Tooltip("Fire when the player walks into this object's trigger collider.")]
    [SerializeField] private bool triggerOnPlayerEnter = true;
    [SerializeField] private bool onlyOnce = true;
    [Tooltip("Chance to fire each time, so a hint does not repeat like clockwork.")]
    [SerializeField, Range(0f, 1f)] private float chance = 1f;
    [Tooltip("Seconds before it can fire again. Ignored when Only Once is ticked.")]
    [SerializeField, Min(0f)] private float cooldown = 5f;

    [Header("Events")]
    [SerializeField] private DialogueEvents events = new();

    private bool fired;
    private float lastAttempt = float.NegativeInfinity;

    // For UnityEvents.
    public void Trigger()
    {
        TryTrigger(null);
    }

    public bool TryTrigger(Transform listener)
    {
        if (dialogue == null || (onlyOnce && fired) || Time.time - lastAttempt < cooldown)
        {
            return false;
        }

        // the companion's optional chatter (bubbles) follows its talk mode: muted when
        // asked to be quiet, never skipped by the dice in Clippy mode
        var companionBubble = spokenBy == DialogueSource.Companion && presentation != DialoguePresentation.Dialogue;
        if (companionBubble && CompanionChatter.Mode == CompanionTalkMode.Quiet)
        {
            return false;
        }

        var roll = companionBubble && CompanionChatter.Mode == CompanionTalkMode.Chatty ? 1f : chance;

        // a lost roll counts as an attempt, otherwise re-entering spams the dice
        if (roll < 1f && Random.value > roll)
        {
            lastAttempt = Time.time;
            return false;
        }

        var speaker = DialogueSpeaker.Resolve(spokenBy, gameObject);
        if (speaker == null)
        {
            Debug.LogWarning($"{name}: no DialogueSpeaker to say this line.", this);
            return false;
        }

        if (listener == null)
        {
            var player = PlayerLocator.FindInScene();
            listener = player != null ? player.transform : null;
        }

        // refused (something else talking) is not an attempt: the next entry may retry
        if (!events.Say(speaker, dialogue, presentation, listener))
        {
            return false;
        }

        fired = true;
        lastAttempt = Time.time;
        return true;
    }

    void OnTriggerEnter(Collider other)
    {
        if (!triggerOnPlayerEnter)
        {
            return;
        }

        var player = PlayerLocator.Find(other);
        if (player != null)
        {
            TryTrigger(player.transform);
        }
    }

    void OnValidate()
    {
        if (!triggerOnPlayerEnter)
        {
            return;
        }

        foreach (var collider in GetComponents<Collider>())
        {
            if (collider.isTrigger)
            {
                return;
            }
        }

        Debug.LogWarning($"{name}: Trigger On Player Enter needs a Collider with Is Trigger enabled.", this);
    }
}
