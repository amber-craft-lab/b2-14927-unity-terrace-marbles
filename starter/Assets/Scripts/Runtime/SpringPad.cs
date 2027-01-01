using System;
using UnityEngine;

namespace Marble
{
    /// <summary>TODO: bounce bodies along the normal with min(9, 0.9 * incoming normal speed).</summary>
    public sealed class SpringPad : MonoBehaviour
    {
        public const float Restitution = 0.9f;
        public const float MaxOutSpeed = 9f;
        public const float MinInSpeed = 0.3f;

#pragma warning disable 67
        public event Action Bounced;
#pragma warning restore 67

        public static Vector2 Reflect(Vector2 incoming, Vector2 normal) => incoming;
    }
}
