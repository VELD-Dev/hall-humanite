using System.Collections.Generic;
using UnityEngine;

// Base class for anything the player can interact with while standing inside its
// trigger collider. Put this (or a subclass) on an object with a trigger Collider:
// the collider's shape is the interaction range.
[RequireComponent(typeof(Collider))]
public abstract class Interactable : MonoBehaviour
{
    [Tooltip("Shown by the UI while this object is the one the interact button would act on.")]
    [SerializeField] private string prompt = "Interact";
    [Tooltip("Optional point used to aim at this object. Defaults to the object's own transform.")]
    [SerializeField] private Transform focusPoint;
    [Tooltip("Blocks interaction without disabling the trigger, so the player stays in range.")]
    [SerializeField] private bool locked;
    [SerializeField] private bool singleUse;

    private readonly List<InteractionController> controllersInRange = new();
    private bool used;

    public string Prompt => prompt;
    public Transform FocusPoint => focusPoint != null ? focusPoint : transform;

    public bool Locked
    {
        get => locked;
        set => locked = value;
    }

    public virtual bool CanInteract => !locked && (!singleUse || !used);

    // Returns false when the object refused the interaction (locked, already used, ...).
    public bool Interact(InteractionController source)
    {
        if (!CanInteract)
        {
            return false;
        }

        used = true;
        OnInteract(source);
        return true;
    }

    protected abstract void OnInteract(InteractionController source);

    // Called when this object becomes / stops being the one the interact button acts on.
    public virtual void OnFocused(InteractionController source) { }
    public virtual void OnUnfocused(InteractionController source) { }

    void OnTriggerEnter(Collider other)
    {
        var controller = FindController(other);
        if (controller == null || controllersInRange.Contains(controller))
        {
            return;
        }

        controllersInRange.Add(controller);
        controller.Register(this);
    }

    void OnTriggerExit(Collider other)
    {
        var controller = FindController(other);
        if (controller == null || !controllersInRange.Remove(controller))
        {
            return;
        }

        controller.Unregister(this);
    }

    void OnDisable()
    {
        foreach (var controller in controllersInRange)
        {
            if (controller != null)
            {
                controller.Unregister(this);
            }
        }

        controllersInRange.Clear();
    }

    // Called by the controller when it goes away, so we don't notify it back.
    internal void ForgetController(InteractionController controller)
    {
        controllersInRange.Remove(controller);
    }

    static InteractionController FindController(Collider other)
    {
        return PlayerLocator.Find(other);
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
            Debug.LogWarning($"{name}: {GetType().Name} needs a Collider with Is Trigger enabled to detect the player.", this);
        }
    }
}
