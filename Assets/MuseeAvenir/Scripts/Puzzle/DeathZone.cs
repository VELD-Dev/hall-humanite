using UnityEngine;

// A pit, lava, the void. A clone that falls in disappears. The player is put back on
// the respawn point, and a take in progress ends (and is kept, so its clone will fall
// here too). Works outside puzzles as well: give it a respawn point.
[RequireComponent(typeof(Collider))]
public class DeathZone : MonoBehaviour
{
    [Tooltip("Where the player goes. Left empty, the puzzle's respawn point, then the plate " +
             "the take was recorded from.")]
    [SerializeField] private Transform respawnPoint;

    void OnTriggerEnter(Collider other)
    {
        var clone = PuzzleClone.Find(other);
        if (clone != null)
        {
            clone.Die();
            return;
        }

        var player = PlayerLocator.Find(other);
        if (player == null)
        {
            return;
        }

        var puzzle = GetComponentInParent<ClonePuzzle>();
        if (puzzle == null || (ClonePuzzle.Active != null && ClonePuzzle.Active != puzzle))
        {
            // a take recorded elsewhere still ends when its player dies
            puzzle = ClonePuzzle.Active != null ? ClonePuzzle.Active : puzzle;
        }

        var target = puzzle != null ? puzzle.OnPlayerDied(respawnPoint) : respawnPoint;
        if (target == null)
        {
            Debug.LogWarning($"{name}: nowhere to respawn the player. Set a Respawn Point.", this);
            return;
        }

        Respawn(player.transform, target);
    }

    static void Respawn(Transform player, Transform target)
    {
        var body = player.GetComponent<Rigidbody>();
        if (body != null)
        {
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.position = target.position;
        }

        player.position = target.position;
        Physics.SyncTransforms();
    }
}
