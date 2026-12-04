using UnityEngine;

// A place the companion can be sent to hover. Put this on an empty GameObject:
// its position is the exact point in the air it holds - height included, so the
// hover height from CompanionFollower does not apply here. Its blue forward arrow
// is the direction it faces once there (when faceSpotDirection is on).
public class CompanionSpot : MonoBehaviour
{
    [Tooltip("How close it has to get before it counts as arrived.")]
    [SerializeField] private float arriveRadius = 0.35f;
    [Tooltip("Face this object's forward direction on arrival instead of looking at the player.")]
    [SerializeField] private bool faceSpotDirection;

    public Vector3 Position => transform.position;
    public Vector3 Forward => transform.forward;
    public float ArriveRadius => Mathf.Max(0.05f, arriveRadius);
    public bool FaceSpotDirection => faceSpotDirection;

    void OnDrawGizmos()
    {
        var position = transform.position;

        Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.9f);
        Gizmos.DrawWireSphere(position, ArriveRadius);

        if (faceSpotDirection)
        {
            Gizmos.DrawRay(position, transform.forward);
        }

        // a plumb line to the floor, so the hover height is readable while placing spots
        Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.35f);
        var drop = Physics.Raycast(position, Vector3.down, out var hit, 50f, ~0, QueryTriggerInteraction.Ignore)
            ? hit.point
            : position + Vector3.down * 2f;
        Gizmos.DrawLine(position, drop);
    }
}
