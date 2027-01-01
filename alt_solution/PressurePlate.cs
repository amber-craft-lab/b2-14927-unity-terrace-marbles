using System;
using System.Collections.Generic;
using UnityEngine;

namespace Marble
{
    /// <summary>
    /// Alternative implementation: every physics step it sums the mass of the distinct dynamic bodies
    /// found by Physics2D.OverlapBox in a thin strip above the plate. No collision callbacks are used.
    /// </summary>
    public sealed class PressurePlate : MonoBehaviour
    {
        public const float RequiredMass = 1.5f;
        public const int RequiredSteps = 10;
        const float Reach = 0.04f;

        readonly List<Collider2D> hits = new List<Collider2D>();
        readonly HashSet<Rigidbody2D> bodies = new HashSet<Rigidbody2D>();
        Vector2 size;

        public float CurrentMass { get; private set; }
        public int HeldSteps { get; private set; }
        public bool IsOpen { get; private set; }
        public string GateId { get; private set; }

        public float Progress => IsOpen ? 1f : Mathf.Clamp01((float)HeldSteps / RequiredSteps);

        public event Action Opened;

        public void Configure(FixedDef def)
        {
            GateId = def.gate;
            size = new Vector2(def.w, def.h);
        }

        /// <summary>Called by the session once after every physics step.</summary>
        public void Evaluate()
        {
            Vector2 center = (Vector2)transform.position + (Vector2)transform.up * (size.y * 0.5f + Reach * 0.5f);
            Physics2D.OverlapBox(center, new Vector2(size.x, Reach), transform.eulerAngles.z, ContactFilter2D.noFilter, hits);

            bodies.Clear();
            float total = 0f;
            foreach (var hit in hits)
            {
                var body = hit.attachedRigidbody;
                if (body != null && body.bodyType == RigidbodyType2D.Dynamic && bodies.Add(body)) total += body.mass;
            }
            CurrentMass = total;
            if (IsOpen) return;
            HeldSteps = total >= RequiredMass - 1e-4f ? HeldSteps + 1 : 0;
            if (HeldSteps < RequiredSteps) return;
            IsOpen = true;
            Opened?.Invoke();
        }
    }
}
