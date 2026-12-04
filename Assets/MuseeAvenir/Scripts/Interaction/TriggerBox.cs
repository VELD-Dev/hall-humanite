using UnityEngine;
using UnityEngine.Events;

// A plain trigger volume: runs UnityEvents when the player walks in or out.
// Wire anything to it in the Inspector - open a door, play a sound, start a
// DialogueTrigger, toggle objects. Create one from GameObject > Musee Avenir > Trigger Box.
[RequireComponent(typeof(Collider))]
public class TriggerBox : MonoBehaviour
{
    [Tooltip("Fire On Player Enter the first time only (On Player Exit only follows an enter that fired).")]
    [SerializeField] private bool onlyOnce;

    [SerializeField] private UnityEvent onPlayerEnter;
    [SerializeField] private UnityEvent onPlayerExit;

    private bool fired;
    private int inside;
    private bool enterFired;

    public bool PlayerInside => inside > 0;

    void OnTriggerEnter(Collider other)
    {
        if (!PlayerLocator.IsPlayer(other))
        {
            return;
        }

        // a player made of several colliders enters once
        if (inside++ > 0 || (onlyOnce && fired))
        {
            return;
        }

        fired = true;
        enterFired = true;
        onPlayerEnter?.Invoke();
    }

    void OnTriggerExit(Collider other)
    {
        if (!PlayerLocator.IsPlayer(other) || inside == 0)
        {
            return;
        }

        if (--inside > 0 || !enterFired)
        {
            return;
        }

        enterFired = false;
        onPlayerExit?.Invoke();
    }

    void OnDisable()
    {
        inside = 0;
        enterFired = false;
    }

    // Lets a TriggerBox fire again after an Only Once, e.g. from a reset.
    public void Rearm()
    {
        fired = false;
    }
}
