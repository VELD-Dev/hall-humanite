using UnityEngine;
using UnityEngine.Events;

// A door that slides open while all of its buttons are pressed, and slides shut as soon
// as one is released. When its puzzle is completed it stays open for good.
public class SlidingDoor : MonoBehaviour
{
    [Tooltip("Every one of these must be pressed for the door to open.")]
    [SerializeField] private PuzzleButton[] requiredButtons;
    [Tooltip("The moving part. Defaults to this object.")]
    [SerializeField] private Transform panel;
    [Tooltip("Where the panel goes when open, relative to its closed position (local space).")]
    [SerializeField] private Vector3 openOffset = new(0f, 3f, 0f);
    [SerializeField, Min(0.01f)] private float openSpeed = 4f;
    [SerializeField, Min(0.01f)] private float closeSpeed = 6f;

    [Header("Events")]
    [SerializeField] private UnityEvent onOpening;
    [SerializeField] private UnityEvent onClosing;

    private Vector3 closedPosition;
    private bool latched;
    private bool wantOpen;

    public bool IsOpen => wantOpen;

    void Awake()
    {
        if (panel == null)
        {
            panel = transform;
        }

        closedPosition = panel.localPosition;
    }

    // Keeps the door open whatever the buttons do. Called when the puzzle is completed.
    public void LatchOpen()
    {
        latched = true;
    }

    void FixedUpdate()
    {
        var open = latched || AllPressed();
        if (open != wantOpen)
        {
            wantOpen = open;
            (open ? onOpening : onClosing)?.Invoke();
        }

        var target = closedPosition + (wantOpen ? openOffset : Vector3.zero);
        var speed = wantOpen ? openSpeed : closeSpeed;
        panel.localPosition = Vector3.MoveTowards(panel.localPosition, target, speed * Time.fixedDeltaTime);
    }

    bool AllPressed()
    {
        if (requiredButtons == null || requiredButtons.Length == 0)
        {
            return false;
        }

        foreach (var button in requiredButtons)
        {
            if (button == null || !button.IsPressed)
            {
                return false;
            }
        }

        return true;
    }
}
