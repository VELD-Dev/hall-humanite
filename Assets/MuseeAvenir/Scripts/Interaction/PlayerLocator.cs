using UnityEngine;

// Single definition of "this collider belongs to the player", shared by the interaction
// triggers and the companion zones. The player is whatever object carries the
// InteractionController; its colliders may sit on children of that object.
public static class PlayerLocator
{
    public static InteractionController Find(Collider other)
    {
        var root = other.attachedRigidbody != null ? other.attachedRigidbody.transform : other.transform;
        return root.GetComponentInParent<InteractionController>();
    }

    public static bool IsPlayer(Collider other)
    {
        return Find(other) != null;
    }

    // Used as a fallback when a reference was left empty in the inspector.
    public static InteractionController FindInScene()
    {
        return Object.FindFirstObjectByType<InteractionController>();
    }
}
