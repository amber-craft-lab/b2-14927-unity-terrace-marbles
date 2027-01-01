using System;
using System.Collections.Generic;
using UnityEngine;

namespace Marble
{
    /// <summary>
    /// Opens its gate once at least 1.5 kg has rested on it for 10 consecutive physics steps.
    /// Mass is tracked from collision enter/exit callbacks, so sleeping bodies keep counting.
    /// </summary>
    public sealed class PressurePlate : MonoBehaviour
    {
        public const float RequiredMass = 1.5f;
        public const int RequiredSteps = 10;

        readonly Dictionary<Rigidbody2D, int> contacts = new Dictionary<Rigidbody2D, int>();

        public float CurrentMass { get; private set; }
        public int HeldSteps { get; private set; }
        public bool IsOpen { get; private set; }
        public string GateId { get; private set; }

        public float Progress => IsOpen ? 1f : Mathf.Clamp01((float)HeldSteps / RequiredSteps);

        public event Action Opened;

        public void Configure(FixedDef def) => GateId = def.gate;

        void OnCollisionEnter2D(Collision2D collision)
        {
            var body = collision.rigidbody;
            if (body == null || body.bodyType != RigidbodyType2D.Dynamic) return;
            contacts.TryGetValue(body, out int count);
            contacts[body] = count + 1;
        }

        void OnCollisionExit2D(Collision2D collision)
        {
            var body = collision.rigidbody;
            if (body == null || !contacts.TryGetValue(body, out int count)) return;
            if (count <= 1) contacts.Remove(body);
            else contacts[body] = count - 1;
        }

        /// <summary>Called by the session once after every physics step.</summary>
        public void Evaluate()
        {
            float total = 0f;
            foreach (var pair in contacts)
                if (pair.Key != null) total += pair.Key.mass;
            CurrentMass = total;
            if (IsOpen) return;
            HeldSteps = total >= RequiredMass - 1e-4f ? HeldSteps + 1 : 0;
            if (HeldSteps < RequiredSteps) return;
            IsOpen = true;
            Opened?.Invoke();
        }
    }
}
