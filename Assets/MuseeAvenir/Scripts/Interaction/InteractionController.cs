using System;
using System.Collections.Generic;
using UnityEngine;

// Lives on the player. Keeps track of every Interactable whose trigger the player is
// currently inside and decides which one the interact button acts on.
public class InteractionController : MonoBehaviour
{
    [Tooltip("Used to aim at interactables. Defaults to the first child Camera.")]
    [SerializeField] private Transform view;
    [Tooltip("How much distance counts against aim when several interactables overlap. " +
             "0 = always pick whatever is most in front of the player, high values = always pick the nearest.")]
    [SerializeField] private float distanceBias = 0.05f;

    private readonly List<Interactable> inRange = new();

    // The interactable the interact button would act on right now, or null.
    public Interactable Focused { get; private set; }

    // Raised whenever Focused changes, with the new value (null when nothing is in range).
    public event Action<Interactable> FocusChanged;

    public IReadOnlyList<Interactable> InRange => inRange;

    void Awake()
    {
        if (view == null)
        {
            var cam = GetComponentInChildren<Camera>();
            view = cam != null ? cam.transform : transform;
        }
    }

    void Update()
    {
        SetFocus(PickBest());
    }

    void OnDisable()
    {
        foreach (var interactable in inRange)
        {
            if (interactable != null)
            {
                interactable.ForgetController(this);
            }
        }

        inRange.Clear();
        SetFocus(null);
    }

    // Call this from the interact input. Returns false when nothing accepted it.
    public bool TryInteract()
    {
        // the key press that closed a dialogue box must not open the next one
        if (DialogueRunner.IsBusy)
        {
            return false;
        }

        return Focused != null && Focused.Interact(this);
    }

    internal void Register(Interactable interactable)
    {
        if (!inRange.Contains(interactable))
        {
            inRange.Add(interactable);
        }
    }

    internal void Unregister(Interactable interactable)
    {
        inRange.Remove(interactable);

        if (Focused == interactable)
        {
            SetFocus(null);
        }
    }

    Interactable PickBest()
    {
        Interactable best = null;
        var bestScore = float.NegativeInfinity;

        // backwards so destroyed interactables can be pruned on the way
        for (var i = inRange.Count - 1; i >= 0; i--)
        {
            var candidate = inRange[i];
            if (candidate == null)
            {
                inRange.RemoveAt(i);
                continue;
            }

            if (!candidate.isActiveAndEnabled || !candidate.CanInteract)
            {
                continue;
            }

            var score = Score(candidate);
            if (score > bestScore)
            {
                bestScore = score;
                best = candidate;
            }
        }

        return best;
    }

    // Favours whatever the player is looking at, nearest wins between equally aimed objects.
    float Score(Interactable candidate)
    {
        var offset = candidate.FocusPoint.position - view.position;
        var distance = offset.magnitude;
        if (distance < 0.0001f)
        {
            return float.MaxValue;
        }

        return Vector3.Dot(view.forward, offset / distance) - distance * distanceBias;
    }

    void SetFocus(Interactable next)
    {
        if (next == Focused)
        {
            return;
        }

        if (Focused != null)
        {
            Focused.OnUnfocused(this);
        }

        Focused = next;

        if (Focused != null)
        {
            Focused.OnFocused(this);
        }

        FocusChanged?.Invoke(Focused);
    }
}
