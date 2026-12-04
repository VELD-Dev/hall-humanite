using UnityEngine;

// Put this on anything that talks - the companion, a sign, an exhibit. It owns the
// voice blip and the name shown in the box, and turns the companion to face whoever
// it is talking to while it speaks.
public class DialogueSpeaker : MonoBehaviour
{
    [Tooltip("Overrides the name on the dialogue asset. Leave empty to use the asset's.")]
    [SerializeField] private LocalizedText displayName;
    [Tooltip("Default looping blip for this object. A dialogue or a line can override it; " +
             "leave everything empty and this speaker is silent.")]
    [SerializeField] private AudioClip voice;
    [Tooltip("Plays the blip. One is added at runtime if you leave this empty.")]
    [SerializeField] private AudioSource audioSource;
    [Tooltip("Turn to face the player while speaking (companion only).")]
    [SerializeField] private bool lookAtListener = true;
    [Tooltip("Where speech and thought bubbles hang, relative to this object.")]
    [SerializeField] private Vector3 bubbleOffset = new(0f, 0.5f, 0f);
    [Tooltip("Bubble to spawn for this speaker. Left empty, Resources/WorldBubble.")]
    [SerializeField] private WorldBubble bubblePrefab;

    [Header("Name reveal")]
    [Tooltip("Show the hidden name until a line with Reveals Speaker Name ticked is spoken.")]
    [SerializeField] private bool nameStartsHidden;
    [SerializeField] private LocalizedText hiddenName = new() { french = "???", english = "???" };

    private CompanionFollower follower;
    private bool nameRevealed;
    private WorldBubble bubble;
    private DialogueSequence typedLine;

    public LocalizedText DisplayName => displayName;
    public AudioClip Voice => voice;

    // In memory only: a save system should store this and call RevealName() on load.
    public bool IsNameRevealed => !nameStartsHidden || nameRevealed;

    public void RevealName()
    {
        nameRevealed = true;
    }

    // The name to show in the box right now, hidden or not.
    public string ResolveName(DialogueSequence sequence)
    {
        if (!IsNameRevealed)
        {
            return hiddenName.IsEmpty ? "???" : hiddenName.Resolve();
        }

        if (!displayName.IsEmpty)
        {
            return displayName.Resolve();
        }

        return sequence != null ? sequence.SpeakerName.Resolve() : string.Empty;
    }

    void Awake()
    {
        follower = GetComponent<CompanionFollower>();

        if (audioSource == null)
        {
            audioSource = GetComponent<AudioSource>();
        }
    }

    // Starts this object talking. Returns false if something is already talking,
    // or if the sequence is empty.
    public bool Speak(DialogueSequence sequence, Transform listener, System.Action onFinished = null)
    {
        var runner = DialogueRunner.Ensure();
        return runner != null && runner.Play(sequence, this, listener, onFinished);
    }

    // Non-blocking bubble over this object, in the world. Plays the whole sequence, or only
    // line `onlyLine` when it is 0 or more. Returns false while a full dialogue plays.
    public bool ShowBubble(DialogueSequence sequence, bool thought = false, int onlyLine = -1,
        System.Action onFinished = null)
    {
        if (bubble == null)
        {
            bubble = WorldBubble.Create(this, bubblePrefab);
        }

        return bubble != null && bubble.Show(sequence, thought, onlyLine, onFinished);
    }

    // For UnityEvents: a speech bubble with this exact text (rich text tags work).
    // Pick DialogueSpeaker > Say (string) in any event and type the line - a quick
    // reaction to a lever, a door, a pickup. On the companion, these reactions follow the
    // talk mode: muted while it has been asked to be quiet.
    public void Say(string text)
    {
        SayText(text, thought: false);
    }

    // For UnityEvents: same as Say, as a silent thought bubble.
    public void Think(string text)
    {
        SayText(text, thought: true);
    }

    void SayText(string text, bool thought)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        if (follower != null && CompanionChatter.Mode == CompanionTalkMode.Quiet)
        {
            return;
        }

        // one reusable sequence per speaker: each call replaces the line
        if (typedLine == null)
        {
            typedLine = DialogueSequence.Runtime(text);
        }
        else
        {
            typedLine.SetLine(text);
        }

        ShowBubble(typedLine, thought);
    }

    // True while this speaker's bubble is up.
    public bool IsShowingBubble => bubble != null && bubble.IsShowing;

    void OnDestroy()
    {
        if (bubble != null)
        {
            Destroy(bubble.gameObject);
        }

        if (typedLine != null)
        {
            Destroy(typedLine);
        }
    }

    public bool Say(DialogueSequence sequence, DialoguePresentation presentation, Transform listener,
        System.Action onFinished = null)
    {
        switch (presentation)
        {
            case DialoguePresentation.SpeechBubble:
                return ShowBubble(sequence, onFinished: onFinished);
            case DialoguePresentation.ThoughtBubble:
                return ShowBubble(sequence, thought: true, onFinished: onFinished);
            default:
                return Speak(sequence, listener, onFinished);
        }
    }

    public Vector3 BubbleAnchor => transform.position + bubbleOffset;

    // The companion's speaker, or the given object's own - which it is given if it
    // has none, so a sign or a volume needs nothing but its trigger component.
    public static DialogueSpeaker Resolve(DialogueSource source, GameObject self)
    {
        if (source == DialogueSource.Companion)
        {
            var companion = CompanionFollower.Active;
            return companion != null ? companion.GetComponent<DialogueSpeaker>() : null;
        }

        var own = self.GetComponent<DialogueSpeaker>();
        return own != null ? own : self.AddComponent<DialogueSpeaker>();
    }

    internal void BeginSpeaking(Transform listener)
    {
        if (lookAtListener && follower != null)
        {
            follower.GazeTarget = listener;
        }
    }

    internal void EndSpeaking()
    {
        StopVoice();

        if (follower != null)
        {
            follower.GazeTarget = null;
        }
    }

    internal void PlayVoice(AudioClip clip)
    {
        if (clip == null)
        {
            StopVoice();
            return;
        }

        var source = ResolveSource();
        source.clip = clip;
        source.loop = true;
        source.Play();
    }

    internal void StopVoice()
    {
        if (audioSource != null && audioSource.isPlaying)
        {
            audioSource.Stop();
        }
    }

    // A 2D source, so it is audible wherever the speaker is. Add your own AudioSource
    // to the object and set Spatial Blend to 3D if you want it positioned in the room.
    AudioSource ResolveSource()
    {
        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 0f;
        }

        return audioSource;
    }
}
