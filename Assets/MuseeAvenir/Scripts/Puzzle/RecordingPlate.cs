using UnityEngine;
using UnityEngine.Events;

// A plate the player records a clone from. Stand on it and interact to arm it; the take
// starts when you move. Each plate holds one take: recording again replaces its clone.
// Needs a trigger Collider covering the plate (the interaction range) and a ClonePuzzle
// on a parent.
public class RecordingPlate : Interactable
{
    [Tooltip("Optional renderer tinted to show the plate's state.")]
    [SerializeField] private Renderer indicator;
    [SerializeField] private Color emptyColor = new(0.35f, 0.35f, 0.4f);
    [SerializeField] private Color armedColor = new(1f, 0.3f, 0.25f);
    [SerializeField] private Color recordedColor = new(0.3f, 0.8f, 1f);

    [Header("Events")]
    [SerializeField] private UnityEvent onArmed;
    [SerializeField] private UnityEvent onDisarmed;
    [SerializeField] private UnityEvent onTakeSaved;

    private PuzzleTake take;
    private MaterialPropertyBlock block;
    private bool armed;

    internal ClonePuzzle Puzzle { get; set; }

    public bool IsArmed => armed;
    public bool HasTake => take != null;

    public PuzzleTake Take
    {
        get => take;
        internal set
        {
            take = value;
            if (take != null)
            {
                onTakeSaved?.Invoke();
            }

            Refresh();
        }
    }

    void Start()
    {
        if (Puzzle == null)
        {
            Debug.LogWarning($"{name}: RecordingPlate needs a ClonePuzzle on a parent object.", this);
        }

        Refresh();
    }

    protected override void OnInteract(InteractionController source)
    {
        if (Puzzle != null)
        {
            Puzzle.OnPlateInteract(this, source.transform);
        }
    }

    internal void SetArmed(bool value)
    {
        if (armed == value)
        {
            return;
        }

        armed = value;
        (armed ? onArmed : onDisarmed)?.Invoke();
        Refresh();
    }

    void Refresh()
    {
        if (indicator == null)
        {
            return;
        }

        block ??= new MaterialPropertyBlock();
        var color = armed ? armedColor : take != null ? recordedColor : emptyColor;
        indicator.GetPropertyBlock(block);
        block.SetColor("_BaseColor", color);
        block.SetColor("_Color", color);
        indicator.SetPropertyBlock(block);
    }
}
