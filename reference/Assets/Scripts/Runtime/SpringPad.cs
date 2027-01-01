using System;
using UnityEngine;

namespace Marble
{
    /// <summary>Bounces bodies along its normal with min(9, 0.9 * incoming normal speed), keeping tangential speed.</summary>
    public sealed class SpringPad : MonoBehaviour
    {
        public const float Restitution = 0.9f;
        public const float MaxOutSpeed = 9f;
        public const float MinInSpeed = 0.3f;

        public event Action Bounced;

        public static Vector2 Reflect(Vector2 incoming, Vector2 normal)
        {
            normal.Normalize();
            float along = Vector2.Dot(incoming, normal);
            if (along >= 0f) return incoming;
            Vector2 tangent = incoming - normal * along;
            return tangent + normal * Mathf.Min(MaxOutSpeed, Restitution * -along);
        }

        void OnCollisionEnter2D(Collision2D collision)
        {
            var tracker = collision.collider.GetComponent<BodyTracker>();
            if (tracker == null) return;
            Vector2 normal = transform.up;
            Vector2 offset = tracker.Body.position - (Vector2)transform.position;
            if (Vector2.Dot(offset, normal) <= 0f) return;
            if (Vector2.Dot(tracker.PreStepVelocity, normal) > -MinInSpeed) return;
            tracker.Body.linearVelocity = Reflect(tracker.PreStepVelocity, normal);
            Bounced?.Invoke();
        }
    }
}
