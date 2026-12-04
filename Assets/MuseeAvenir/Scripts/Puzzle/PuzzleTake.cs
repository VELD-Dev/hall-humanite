using System.Collections.Generic;
using UnityEngine;

// One recorded run: the player's position and facing at every physics step.
public class PuzzleTake
{
    public readonly struct Frame
    {
        public readonly Vector3 Position;
        public readonly float Yaw;

        public Frame(Vector3 position, Quaternion rotation)
        {
            Position = position;
            Yaw = rotation.eulerAngles.y;
        }

        public Quaternion Rotation => Quaternion.Euler(0f, Yaw, 0f);

        // The Rigidbody's pose when there is one: an interpolated transform lags behind it.
        public static Frame From(Transform t)
        {
            var body = t.GetComponent<Rigidbody>();
            return body != null ? new Frame(body.position, body.rotation) : new Frame(t.position, t.rotation);
        }
    }

    private readonly Frame[] frames;

    public PuzzleTake(List<Frame> source, bool endedInDeath = false)
    {
        frames = source.ToArray();
        EndedInDeath = endedInDeath;
    }

    // The player fell into a DeathZone at the end: the clone disappears there too.
    public bool EndedInDeath { get; }

    public int Length => frames.Length;
    public float Seconds => (frames.Length - 1) * Time.fixedDeltaTime;
    public Vector3 StartPosition => frames[0].Position;
    public Quaternion StartRotation => frames[0].Rotation;

    // Past the end, the last frame: a finished clone stays where it was.
    public Frame this[int index] => frames[Mathf.Clamp(index, 0, frames.Length - 1)];
}
