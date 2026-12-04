using UnityEngine;
using UnityEngine.Events;

// Ready-to-use interactable that fires UnityEvents wired up in the inspector.
// Subclass Interactable instead when the behaviour belongs in code.
public class EventInteractable : Interactable
{
    [SerializeField] private UnityEvent onInteract;
    [SerializeField] private UnityEvent onFocused;
    [SerializeField] private UnityEvent onUnfocused;

    protected override void OnInteract(InteractionController source)
    {
        onInteract?.Invoke();
    }

    public override void OnFocused(InteractionController source)
    {
        onFocused?.Invoke();
    }

    public override void OnUnfocused(InteractionController source)
    {
        onUnfocused?.Invoke();
    }
}
