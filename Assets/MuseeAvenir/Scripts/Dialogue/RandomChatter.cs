using UnityEngine;

// Makes any object say a random line in a bubble now and then: a talking statue, a
// grumpy vending machine, an easter egg. Each line of Lines is one remark; a random one
// is picked each time (never the same twice in a row).
//
// The object speaks through its DialogueSpeaker (one is added if missing - set its
// Bubble Offset to place the bubble). Nav-E's own random thoughts live on its
// CompanionChatter instead, since they follow the talk mode chosen in the menu.
public class RandomChatter : MonoBehaviour
{
    [Tooltip("Each line of this sequence is one remark.")]
    [SerializeField] private DialogueSequence lines;
    [Tooltip("Thought bubbles are silent; speech bubbles play the speaker's voice.")]
    [SerializeField] private bool asThought = true;
    [Tooltip("Seconds between two remarks, picked at random in this range.")]
    [SerializeField] private Vector2 interval = new(12f, 30f);
    [Tooltip("Seconds before the first remark.")]
    [SerializeField, Min(0f)] private float firstDelay = 3f;

    [Header("Conditions")]
    [Tooltip("Only talk while the player is this close (metres). 0 = from anywhere.")]
    [SerializeField, Min(0f)] private float playerRadius = 8f;
    [Tooltip("Only talk while Nav-E is in Clippy mode - a secret for chatty players.")]
    [SerializeField] private bool onlyInClippyMode;
    [Tooltip("Stay quiet while Nav-E has been asked to be quiet.")]
    [SerializeField] private bool silentWhenQuiet;
    [Tooltip("Stop after this many remarks. 0 = never.")]
    [SerializeField, Min(0)] private int maxRemarks;

    private DialogueSpeaker speaker;
    private Transform player;
    private float nextRemark;
    private int lastLine = -1;
    private int said;

    void Awake()
    {
        speaker = GetComponent<DialogueSpeaker>();
        if (speaker == null)
        {
            speaker = gameObject.AddComponent<DialogueSpeaker>();
        }
    }

    void OnEnable()
    {
        nextRemark = Time.time + firstDelay;
    }

    void Update()
    {
        if (Time.time < nextRemark || lines == null || lines.LineCount == 0 || (maxRemarks > 0 && said >= maxRemarks))
        {
            return;
        }

        if (!CanTalk())
        {
            // check again shortly rather than waiting a whole interval
            nextRemark = Time.time + 1f;
            return;
        }

        var line = Random.Range(0, lines.LineCount);
        if (lines.LineCount > 1 && line == lastLine)
        {
            line = (line + 1) % lines.LineCount;
        }

        if (speaker.ShowBubble(lines, thought: asThought, onlyLine: line))
        {
            lastLine = line;
            said++;
        }

        var min = Mathf.Max(1f, Mathf.Min(interval.x, interval.y));
        nextRemark = Time.time + Random.Range(min, Mathf.Max(min, interval.y));
    }

    bool CanTalk()
    {
        var mode = CompanionChatter.Mode;
        if ((onlyInClippyMode && mode != CompanionTalkMode.Chatty) || (silentWhenQuiet && mode == CompanionTalkMode.Quiet))
        {
            return false;
        }

        if (DialogueRunner.IsBusy || CompanionMenuView.IsOpen || speaker.IsShowingBubble)
        {
            return false;
        }

        if (playerRadius <= 0f)
        {
            return true;
        }

        if (player == null)
        {
            var controller = PlayerLocator.FindInScene();
            player = controller != null ? controller.transform : null;
        }

        return player != null && (player.position - transform.position).sqrMagnitude <= playerRadius * playerRadius;
    }

    // For UnityEvents: say a random line right now (ignores the timer and conditions).
    public void SayNow()
    {
        nextRemark = Time.time + Mathf.Max(1f, Mathf.Min(interval.x, interval.y));
        if (lines != null && lines.LineCount > 0)
        {
            var line = Random.Range(0, lines.LineCount);
            if (speaker.ShowBubble(lines, thought: asThought, onlyLine: line))
            {
                lastLine = line;
                said++;
            }
        }
    }

    void OnDrawGizmosSelected()
    {
        if (playerRadius > 0f)
        {
            Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.5f);
            Gizmos.DrawWireSphere(transform.position, playerRadius);
        }
    }
}
