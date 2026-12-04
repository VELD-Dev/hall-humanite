using UnityEngine;

// An interactable that starts a dialogue when the player presses interact inside its
// trigger. Tick Single Use on the base class for a one-shot line.
public class DialogueInteractable : Interactable
{
    [Header("Dialogue")]
    [SerializeField] private DialogueSequence dialogue;
    [Tooltip("Sign: this object speaks. Companion: the active companion speaks instead.")]
    [SerializeField] private DialogueSource spokenBy = DialogueSource.Sign;
    [Tooltip("Full box, or a bubble that goes away on its own.")]
    [SerializeField] private DialoguePresentation presentation = DialoguePresentation.Dialogue;
    [SerializeField] private DialogueEvents events = new();

    public override bool CanInteract => base.CanInteract && dialogue != null && !DialogueRunner.IsBusy;

    protected override void OnInteract(InteractionController source)
    {
        var speaker = DialogueSpeaker.Resolve(spokenBy, gameObject);
        if (speaker == null)
        {
            Debug.LogWarning($"{name}: no DialogueSpeaker to say this line.", this);
            return;
        }

        events.Say(speaker, dialogue, presentation, source != null ? source.transform : null);
    }
}
