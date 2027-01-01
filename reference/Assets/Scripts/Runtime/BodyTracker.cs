using UnityEngine;

namespace Marble
{
    /// <summary>Remembers a dynamic body's velocity from just before the current physics step.</summary>
    public sealed class BodyTracker : MonoBehaviour
    {
        public Rigidbody2D Body;
        public Vector2 PreStepVelocity;

        public void Capture() => PreStepVelocity = Body.linearVelocity + Physics2D.gravity * (Body.gravityScale * SimClock.Step);
    }
}
