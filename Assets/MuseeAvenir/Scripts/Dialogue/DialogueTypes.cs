// Who says a line.
public enum DialogueSource
{
    // The object itself talks: a sign, a plaque, an exhibit label, a narrating volume.
    Sign,
    // The companion says it instead, wherever it happens to be.
    Companion
}

// How a line is shown.
public enum DialoguePresentation
{
    // The full box: blocks interaction, the player advances each line.
    Dialogue,
    // A bubble over the speaker that types out, lingers, and goes away on its own.
    SpeechBubble,
    // Same, styled as a thought, and silent.
    ThoughtBubble
}

// Inspector hooks around one dialogue: chain a tutorial by enabling the next trigger's
// GameObject in On Finished (drag it in, pick GameObject > SetActive, tick the box),
// hide a door, start a sound... On Finished also runs when the dialogue or bubble is cut
// off, so a chain never gets stuck.
[System.Serializable]
public class DialogueEvents
{
    public UnityEngine.Events.UnityEvent onStarted = new();
    public UnityEngine.Events.UnityEvent onFinished = new();

    // Says the line and fires the events around it. Returns what Say returned.
    // alsoOnFinished: code that needs to know too (it runs before the UnityEvent).
    public bool Say(DialogueSpeaker speaker, DialogueSequence sequence, DialoguePresentation presentation,
        UnityEngine.Transform listener, System.Action alsoOnFinished = null)
    {
        if (speaker == null || !speaker.Say(sequence, presentation, listener, () =>
            {
                alsoOnFinished?.Invoke();
                onFinished?.Invoke();
            }))
        {
            return false;
        }

        onStarted?.Invoke();
        return true;
    }
}
