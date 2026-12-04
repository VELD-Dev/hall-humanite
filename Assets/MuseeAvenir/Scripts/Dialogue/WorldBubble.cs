using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

// A speech or thought bubble floating in the world over its speaker, for hints,
// reactions and the companion's random thoughts. Unlike the dialogue box it never waits
// for input or blocks anything: each line types out, stays long enough to read, and the
// bubble then goes away on its own. Every speaker has its own, so several characters can
// talk at once; a full dialogue cancels them all.
//
// Lives on the WorldBubble prefab (Resources/WorldBubble): a world-space PanelRenderer
// with WorldBubble.uxml. DialogueSpeaker spawns one the first time it needs it. The
// bubble is not parented to the speaker - it would inherit its scale - but follows it
// and always faces the camera.
public class WorldBubble : PanelView
{
    const string BubbleName = "bubble";
    const string TextName = "bubble-text";
    const string HiddenClass = "bubble--hidden";
    const string ThoughtClass = "bubble--thought";
    const string PrefabPath = "WorldBubble";

    static readonly List<WorldBubble> all = new();

    [Tooltip("Size in the world. A world-space panel is 1 cm per UI pixel at scale 1; " +
             "0.4 makes the 18 px text about 7 cm tall.")]
    [SerializeField, Min(0.01f)] private float scale = 0.4f;
    [Tooltip("Grow with distance so far bubbles stay readable: the bubble never gets smaller " +
             "on screen than it is at this distance (metres). 0 = fixed world size.")]
    [SerializeField, Min(0f)] private float constantSizeBeyond = 6f;
    [Tooltip("Typing speed when neither the line nor the asset sets one.")]
    [SerializeField, Min(1f)] private float defaultCharactersPerSecond = 40f;
    [Tooltip("Seconds a finished line stays up, plus reading time below.")]
    [SerializeField] private float holdTime = 1.2f;
    [Tooltip("Extra seconds per character, so long lines stay up longer.")]
    [SerializeField] private float readingSecondsPerCharacter = 0.045f;

    private VisualElement bubble;
    private Label text;
    private RichTextTyper typer;
    private Coroutine routine;
    private DialogueSpeaker speaker;
    private bool showingThought;
    private string shownText = string.Empty;
    private int shownRevealed = int.MaxValue;
    private Camera viewCamera;
    private System.Action pendingFinished;
    private Collider panelCollider;

    public bool IsShowing => routine != null;
    public DialogueSpeaker Speaker => speaker;

    // Spawns the bubble for a speaker from Resources/WorldBubble.
    public static WorldBubble Create(DialogueSpeaker owner, WorldBubble prefab = null)
    {
        if (prefab == null)
        {
            prefab = Resources.Load<WorldBubble>(PrefabPath);
        }

        if (prefab == null)
        {
            Debug.LogWarning($"No WorldBubble prefab at Resources/{PrefabPath}.", owner);
            return null;
        }

        var bubble = Instantiate(prefab, owner.BubbleAnchor, Quaternion.identity);
        bubble.name = $"{owner.name} Bubble";
        bubble.speaker = owner;
        return bubble;
    }

    // A full dialogue takes over: nobody talks over it.
    public static void CancelAll()
    {
        foreach (var bubble in all)
        {
            bubble.Cancel();
        }
    }

    public static bool AnyShowing
    {
        get
        {
            foreach (var bubble in all)
            {
                if (bubble.IsShowing)
                {
                    return true;
                }
            }

            return false;
        }
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        all.Add(this);
    }

    protected override void OnDisable()
    {
        Cancel();
        all.Remove(this);
        base.OnDisable();
        typer?.Detach();
        typer = null;
        bubble = null;
        text = null;
    }

    protected override void OnUIReloaded(VisualElement root)
    {
        DisableColliders();

        bubble = root.Q<VisualElement>(BubbleName);
        text = bubble?.Q<Label>(TextName);

        if (bubble == null || text == null)
        {
            Debug.LogWarning($"{name}: the UXML needs '{BubbleName}' with a Label named '{TextName}' inside.", this);
            return;
        }

        typer?.Detach();
        typer = new RichTextTyper(text);

        // a fresh tree starts hidden; restore a bubble that was mid-line
        bubble.EnableInClassList(ThoughtClass, showingThought);
        bubble.EnableInClassList(HiddenClass, routine == null);
        SetText(shownText, shownRevealed);
    }

    // Plays the whole sequence, or only line `onlyLine` when it is 0 or more. onFinished
    // runs when the bubble goes away, read to the end or cut off by another line.
    // Returns false while a full dialogue is playing - bubbles wait their turn.
    public bool Show(DialogueSequence sequence, bool thought, int onlyLine = -1, System.Action onFinished = null)
    {
        if (sequence == null || sequence.LineCount == 0 || speaker == null || onlyLine >= sequence.LineCount)
        {
            return false;
        }

        if (DialogueRunner.Active != null && DialogueRunner.Active.IsPlaying)
        {
            return false;
        }

        Cancel();
        DisableColliders();
        pendingFinished = onFinished;
        routine = StartCoroutine(Run(sequence, thought, onlyLine));
        return true;
    }

    public void Cancel()
    {
        if (routine != null)
        {
            StopCoroutine(routine);
            routine = null;
            speaker?.StopVoice();
        }

        bubble?.AddToClassList(HiddenClass);
        RunFinished();
    }

    void RunFinished()
    {
        var callback = pendingFinished;
        pendingFinished = null;
        callback?.Invoke();
    }

    // A world-space panel adds a solid BoxCollider so it can be clicked: a bubble must not
    // bump into the player or block the interaction ray.
    void DisableColliders()
    {
        foreach (var collider in GetComponents<Collider>())
        {
            collider.enabled = false;
        }
    }

    void LateUpdate()
    {
        if (speaker == null)
        {
            // the speaker is gone: so is its bubble
            Destroy(gameObject);
            return;
        }

        if (routine == null)
        {
            return;
        }

        Follow();
        typer?.Tick();

        // the panel creates its collider late, after the tree is built
        if (panelCollider == null)
        {
            panelCollider = GetComponent<Collider>();
        }

        if (panelCollider != null && panelCollider.enabled)
        {
            panelCollider.enabled = false;
        }
    }

    // Over the speaker's head, turned to face the camera (same tilt, so it reads flat).
    void Follow()
    {
        var anchor = speaker.BubbleAnchor;
        transform.position = anchor;

        var cam = ResolveCamera();
        if (cam == null)
        {
            transform.localScale = Vector3.one * scale;
            return;
        }

        transform.rotation = cam.transform.rotation;

        var size = scale;
        if (constantSizeBeyond > 0f)
        {
            var distance = Vector3.Dot(anchor - cam.transform.position, cam.transform.forward);
            size *= Mathf.Max(1f, distance / constantSizeBeyond);
        }

        transform.localScale = Vector3.one * size;
    }

    IEnumerator Run(DialogueSequence sequence, bool thought, int onlyLine)
    {
        // the tree may not be built on the first frame of a new bubble
        while (bubble == null)
        {
            yield return null;
        }

        showingThought = thought;
        bubble.EnableInClassList(ThoughtClass, thought);
        SetText(string.Empty);
        bubble.RemoveFromClassList(HiddenClass);
        Follow();

        for (var i = 0; i < sequence.LineCount; i++)
        {
            var line = sequence.Lines[i];
            if (line == null || (onlyLine >= 0 && i != onlyLine))
            {
                continue;
            }

            var content = line.Text.Resolve();
            var speed = line.CharactersPerSecond > 0f
                ? line.CharactersPerSecond
                : (sequence.CharactersPerSecond > 0f ? sequence.CharactersPerSecond : defaultCharactersPerSecond);

            // thoughts are silent; spoken bubbles use the same voice chain as the box
            if (!thought)
            {
                speaker.PlayVoice(line.Voice != null ? line.Voice
                    : (sequence.Voice != null ? sequence.Voice : speaker.Voice));
            }

            // the whole line goes in at once; the reveal hides what is not typed yet
            SetText(content, 0);
            var shown = 0;
            var pending = 0f;
            while (shown < Length)
            {
                pending += Time.unscaledDeltaTime * speed;
                var step = Mathf.FloorToInt(pending);
                if (step > 0)
                {
                    shown += step;
                    pending -= step;
                    SetRevealed(shown);
                }

                yield return null;
            }

            SetRevealed(int.MaxValue);
            speaker.StopVoice();

            if (line.RevealsSpeakerName)
            {
                speaker.RevealName();
            }

            yield return new WaitForSecondsRealtime(holdTime + Length * readingSecondsPerCharacter);
        }

        bubble?.AddToClassList(HiddenClass);
        routine = null;
        RunFinished();
    }

    // Characters in the current line once its tags are removed.
    int Length => typer != null ? typer.Length : RichTextTyper.VisibleLength(RichTextTyper.Prepare(shownText));

    void SetText(string value, int visibleCharacters = int.MaxValue)
    {
        shownText = value ?? string.Empty;
        shownRevealed = visibleCharacters;
        typer?.SetText(shownText, shownRevealed);
    }

    void SetRevealed(int visibleCharacters)
    {
        shownRevealed = visibleCharacters;
        typer?.SetRevealed(shownRevealed);
    }

    Camera ResolveCamera()
    {
        if (viewCamera == null || !viewCamera.isActiveAndEnabled)
        {
            viewCamera = Camera.main != null ? Camera.main : FindAnyObjectByType<Camera>();
        }

        return viewCamera;
    }
}
