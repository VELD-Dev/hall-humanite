using UnityEngine;
using UnityEngine.Events;

// Behind the last door. The player walking in completes the puzzle: its doors stay open
// and its plates stop working. Clones do not count.
[RequireComponent(typeof(Collider))]
public class PuzzleWinZone : MonoBehaviour
{
    [Tooltip("Left empty, the ClonePuzzle on a parent object.")]
    [SerializeField] private ClonePuzzle puzzle;
    [SerializeField] private UnityEvent onWin;

    void OnTriggerEnter(Collider other)
    {
        // looked up here rather than in Awake, so the order objects are set up in does not matter
        if (puzzle == null)
        {
            puzzle = GetComponentInParent<ClonePuzzle>();
        }

        if (puzzle == null || puzzle.IsComplete || !PlayerLocator.IsPlayer(other))
        {
            return;
        }

        puzzle.Complete();
        onWin?.Invoke();
    }
}
