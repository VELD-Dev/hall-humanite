using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

// Plays one dialogue at a time: types the text out, loops the speaker's blip while it
// types, and waits for the player to advance. Undertale rules - the first press finishes
// the line instantly, the next one moves on.
//
// You do not have to place one: the first speaker that talks creates a runner. It does
// need a DialogueView (a PanelRenderer with DialogueBox.uxml) somewhere in the scene.
public class DialogueRunner : MonoBehaviour
{
    public static DialogueRunner Active { get; private set; }

    // True while a dialogue is playing, and briefly after it ends so that the key press
    // which closed the box cannot immediately trigger whatever is in front of the player.
    public static bool IsBusy =>
        Active != null && (Active.IsPlaying || Time.unscaledTime - Active.finishedAt < Active.advanceLockout);

    [Tooltip("The box to drive. Left empty, the first DialogueView in the scene is used.")]
    [SerializeField] private DialogueView view;
    [Tooltip("Used when a dialogue asset does not set its own speed.")]
    [SerializeField, Min(1f)] private float defaultCharactersPerSecond = 32f;
    [Tooltip("How long after a dialogue ends before interaction is allowed again.")]
    [SerializeField] private float advanceLockout = 0.25f;

    private GameActionMap input;
    private Coroutine routine;
    private DialogueSpeaker currentSpeaker;
    private bool advanceRequested;
    private float finishedAt;

    public bool IsPlaying { get; private set; }

    private System.Action pendingFinished;
    public DialogueSequence Current { get; private set; }

    public event Action<DialogueSequence> DialogueStarted;
    public event Action<DialogueSequence> DialogueFinished;

    // Finds the runner in the scene, or makes one. Speakers call this for you.
    public static DialogueRunner Ensure()
    {
        if (Active != null)
        {
            return Active;
        }

        var existing = FindFirstObjectByType<DialogueRunner>();
        if (existing != null)
        {
            return existing;
        }

        return new GameObject("Dialogue Runner (generated)").AddComponent<DialogueRunner>();
    }

    void Awake()
    {
        if (Active == null)
        {
            Active = this;
        }

        input = new GameActionMap();

        // DialogueNext has priority here: the player only jumps with it while IsBusy is false
        input.Player.DialogueNext.performed += OnAdvance;
    }

    void OnDestroy()
    {
        if (Active == this)
        {
            Active = null;
        }

        input.Player.DialogueNext.performed -= OnAdvance;
        input.Dispose();
    }

    // Returns false when the sequence is empty or something else is already talking.
    // onFinished runs when the box closes, whether read to the end or stopped.
    public bool Play(DialogueSequence sequence, DialogueSpeaker speaker, Transform listener,
        System.Action onFinished = null)
    {
        if (IsPlaying || sequence == null || sequence.LineCount == 0)
        {
            return false;
        }

        var box = ResolveView();
        if (box == null)
        {
            Debug.LogError("DialogueRunner: no DialogueView in the scene. Add a PanelRenderer " +
                           "with DialogueBox.uxml and a DialogueView component.", this);
            return false;
        }

        // the box takes over: a hint bubble would talk over it, and share its voice
        WorldBubble.CancelAll();

        pendingFinished = onFinished;
        routine = StartCoroutine(Run(sequence, speaker, listener, box));
        return true;
    }

    public void Stop()
    {
        if (routine != null)
        {
            StopCoroutine(routine);
            routine = null;
        }

        Finish(Current);
    }

    // Lets a UI button or another input path advance the box.
    public void RequestAdvance()
    {
        advanceRequested = true;
    }

    void OnAdvance(InputAction.CallbackContext context)
    {
        advanceRequested = true;
    }

    IEnumerator Run(DialogueSequence sequence, DialogueSpeaker speaker, Transform listener, DialogueView box)
    {
        IsPlaying = true;
        Current = sequence;
        currentSpeaker = speaker;
        advanceRequested = false;
        input.Player.Enable();

        box.SetVisible(true);
        box.SetContinueHint(false);

        if (speaker != null)
        {
            speaker.BeginSpeaking(listener);
        }

        DialogueStarted?.Invoke(sequence);

        foreach (var line in sequence.Lines)
        {
            if (line == null)
            {
                continue;
            }

            // per line, because a reveal can change the name mid-conversation
            box.SetSpeaker(ResolveSpeakerName(sequence, speaker));

            yield return TypeLine(line, sequence, speaker, box);

            if (line.RevealsSpeakerName && speaker != null && !speaker.IsNameRevealed)
            {
                speaker.RevealName();
                box.SetSpeaker(ResolveSpeakerName(sequence, speaker));
            }

            box.SetContinueHint(true);

            // wait for a fresh press before moving on
            advanceRequested = false;
            while (!advanceRequested)
            {
                yield return null;
            }

            advanceRequested = false;
            box.SetContinueHint(false);
        }

        routine = null;
        Finish(sequence);
    }

    IEnumerator TypeLine(DialogueLine line, DialogueSequence sequence, DialogueSpeaker speaker, DialogueView box)
    {
        var text = line.Text.Resolve();
        var speed = line.CharactersPerSecond > 0f
            ? line.CharactersPerSecond
            : (sequence.CharactersPerSecond > 0f ? sequence.CharactersPerSecond : defaultCharactersPerSecond);

        var clip = line.Voice != null ? line.Voice
            : (sequence.Voice != null ? sequence.Voice : speaker != null ? speaker.Voice : null);

        // the whole line goes in at once, tags and all; the reveal hides what is not typed yet
        box.SetBody(text, 0);

        if (speaker != null)
        {
            speaker.PlayVoice(clip);
        }

        var shown = 0;
        var pending = 0f;

        // BodyLength is read every frame: it is corrected once the label lays the line out
        while (shown < box.BodyLength)
        {
            if (advanceRequested)
            {
                // first press dumps the rest of the line
                advanceRequested = false;
                break;
            }

            // unscaled, so dialogue still reads if you pause the game behind it
            pending += Time.unscaledDeltaTime * speed;
            var step = Mathf.FloorToInt(pending);
            if (step > 0)
            {
                shown += step;
                pending -= step;
                box.SetBodyRevealed(shown);
            }

            yield return null;
        }

        box.SetBodyRevealed(int.MaxValue);

        if (speaker != null)
        {
            speaker.StopVoice();
        }
    }

    // Also the cancel path, so it has to stop the voice and release the gaze itself.
    void Finish(DialogueSequence sequence)
    {
        if (currentSpeaker != null)
        {
            currentSpeaker.EndSpeaking();
            currentSpeaker = null;
        }

        if (view != null)
        {
            view.SetContinueHint(false);
            view.SetVisible(false);
        }

        input.Player.Disable();
        IsPlaying = false;
        Current = null;
        finishedAt = Time.unscaledTime;
        advanceRequested = false;

        DialogueFinished?.Invoke(sequence);

        var callback = pendingFinished;
        pendingFinished = null;
        callback?.Invoke();
    }

    string ResolveSpeakerName(DialogueSequence sequence, DialogueSpeaker speaker)
    {
        return speaker != null ? speaker.ResolveName(sequence) : sequence.SpeakerName.Resolve();
    }

    DialogueView ResolveView()
    {
        if (view == null)
        {
            view = FindFirstObjectByType<DialogueView>();
        }

        return view;
    }
}
