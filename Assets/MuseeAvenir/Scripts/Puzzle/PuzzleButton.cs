using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

// A floor button held down by the player or a clone standing in its trigger. Released
// as soon as nobody is on it. Doors list the buttons they need.
[RequireComponent(typeof(Collider))]
public class PuzzleButton : MonoBehaviour
{
    [Tooltip("Optional part that sinks while the button is pressed.")]
    [SerializeField] private Transform cap;
    [SerializeField] private float pressDepth = 0.05f;

    [Header("Events")]
    [SerializeField] private UnityEvent onPressed;
    [SerializeField] private UnityEvent onReleased;

    // the player's and clones' colliders currently on the button
    private readonly List<Collider> occupants = new();
    private Vector3 capRest;

    public bool IsPressed { get; private set; }

    void Awake()
    {
        if (cap != null)
        {
            capRest = cap.localPosition;
        }
    }

    void OnTriggerEnter(Collider other)
    {
        if (Counts(other) && !occupants.Contains(other))
        {
            occupants.Add(other);
        }
    }

    void OnTriggerExit(Collider other)
    {
        occupants.Remove(other);
    }

    void FixedUpdate()
    {
        // a clone removed at the end of a take never sends OnTriggerExit
        for (var i = occupants.Count - 1; i >= 0; i--)
        {
            var c = occupants[i];
            if (c == null || !c.enabled || !c.gameObject.activeInHierarchy)
            {
                occupants.RemoveAt(i);
            }
        }

        SetPressed(occupants.Count > 0);
    }

    void OnDisable()
    {
        occupants.Clear();
        SetPressed(false);
    }

    void SetPressed(bool pressed)
    {
        if (pressed == IsPressed)
        {
            return;
        }

        IsPressed = pressed;
        if (cap != null)
        {
            cap.localPosition = capRest + (pressed ? Vector3.down * pressDepth : Vector3.zero);
        }

        (pressed ? onPressed : onReleased)?.Invoke();
    }

    static bool Counts(Collider other)
    {
        return PlayerLocator.IsPlayer(other) || PuzzleClone.Find(other) != null;
    }

    void OnValidate()
    {
        foreach (var c in GetComponents<Collider>())
        {
            if (c.isTrigger)
            {
                return;
            }
        }

        Debug.LogWarning($"{name}: PuzzleButton needs a Collider with Is Trigger enabled.", this);
    }
}
