using UnityEngine;

// A recorded copy of the player, replaying one take. Put this on the clone prefab's root
// along with a Rigidbody (made kinematic here) and a Collider, so buttons and death
// zones can detect it. The collider is solid by default: the player can stand on clones.
[RequireComponent(typeof(Rigidbody))]
public class PuzzleClone : MonoBehaviour
{
    private Rigidbody body;
    private ClonePuzzle puzzle;
    private PuzzleTake take;

    public bool Finished { get; private set; }

    void Awake()
    {
        body = GetComponent<Rigidbody>();
        body.isKinematic = true;
        body.interpolation = RigidbodyInterpolation.Interpolate;
    }

    internal void Begin(ClonePuzzle owner, PuzzleTake recorded)
    {
        puzzle = owner;
        take = recorded;
        body.position = take.StartPosition;
        body.rotation = take.StartRotation;
    }

    // Called by the puzzle each physics step, in step with the player's recording.
    internal void Step(int frame)
    {
        if (take == null)
        {
            return;
        }

        Finished = frame >= take.Length - 1;
        var f = take[frame];
        body.MovePosition(f.Position);
        body.MoveRotation(f.Rotation);

        // it may stop just short of the zone's trigger, so the take says it died
        if (Finished && take.EndedInDeath)
        {
            Die();
        }
    }

    internal void Die()
    {
        if (puzzle != null)
        {
            puzzle.OnCloneDied(this);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    public static PuzzleClone Find(Collider other)
    {
        var root = other.attachedRigidbody != null ? other.attachedRigidbody.transform : other.transform;
        return root.GetComponentInParent<PuzzleClone>();
    }
}
