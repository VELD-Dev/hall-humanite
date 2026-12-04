using UnityEngine;

public enum CompanionTalkMode
{
    // "Shh": the companion's optional chatter (hint and reaction bubbles) is muted.
    // Full dialogues - the story - still play.
    Quiet,
    Normal,
    // "Clippy mode": every optional line plays (no chance roll), and the companion
    // thinks out loud every now and then.
    Chatty
}

// Goes on the companion, next to its DialogueSpeaker. Holds how talkative it is (set
// from the companion menu) and, in Clippy mode, shows a random thought bubble now and
// then: one line picked at random from Random Thoughts.
public class CompanionChatter : MonoBehaviour
{
    public static CompanionChatter Active { get; private set; }

    // Normal when there is no companion.
    public static CompanionTalkMode Mode => Active != null ? Active.mode : CompanionTalkMode.Normal;

    [SerializeField] private CompanionTalkMode mode = CompanionTalkMode.Normal;

    [Header("Clippy mode")]
    [Tooltip("Each line of this sequence is one thought; a random one is shown each time.")]
    [SerializeField] private DialogueSequence randomThoughts;
    [Tooltip("Seconds between two thoughts, picked at random in this range.")]
    [SerializeField] private Vector2 thoughtInterval = new(15f, 35f);

    private DialogueSpeaker speaker;
    private float nextThought;
    private int lastThought = -1;

    public CompanionTalkMode TalkMode
    {
        get => mode;
        set
        {
            mode = value;
            ScheduleThought();
        }
    }

    void Awake()
    {
        speaker = GetComponent<DialogueSpeaker>();
    }

    void OnEnable()
    {
        Active = this;
        ScheduleThought();
    }

    void OnDisable()
    {
        if (Active == this)
        {
            Active = null;
        }
    }

    void Update()
    {
        if (mode != CompanionTalkMode.Chatty || randomThoughts == null || randomThoughts.LineCount == 0
            || speaker == null || Time.time < nextThought)
        {
            return;
        }

        // wait for a quiet moment: no dialogue, no menu, not already talking
        if (DialogueRunner.IsBusy || CompanionMenuView.IsOpen || speaker.IsShowingBubble)
        {
            return;
        }

        var line = Random.Range(0, randomThoughts.LineCount);
        if (randomThoughts.LineCount > 1 && line == lastThought)
        {
            line = (line + 1) % randomThoughts.LineCount;
        }

        if (speaker.ShowBubble(randomThoughts, thought: true, onlyLine: line))
        {
            lastThought = line;
        }

        ScheduleThought();
    }

    void ScheduleThought()
    {
        var min = Mathf.Max(1f, Mathf.Min(thoughtInterval.x, thoughtInterval.y));
        var max = Mathf.Max(min, thoughtInterval.y);
        nextThought = Time.time + Random.Range(min, max);
    }
}
