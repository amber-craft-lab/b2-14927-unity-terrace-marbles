using System.Collections.Generic;
using UnityEngine;

namespace Marble
{
    /// <summary>Beam on a HingeJoint2D limited to +/-20 degrees. Weights in slots change mass, balance and inertia.</summary>
    public sealed class Seesaw : MonoBehaviour
    {
        public const float LimitDegrees = 20f;
        public const float BeamMass = 1f;
        public const float BeamDamping = 0.5f;

        public string Id { get; private set; }
        public Rigidbody2D Body { get; private set; }
        public HingeJoint2D Joint { get; private set; }

        public float Angle => Mathf.DeltaAngle(0f, Body.rotation);

        /// <summary>Angle a freshly rebuilt beam starts at. Restarting always returns it to level.</summary>
        public static float RestAngle(float previousAngle) => 0f;

        /// <summary>Sum of mass times arm, positive when the right side is heavier.</summary>
        public static float Moment(IEnumerable<Placement> weights, string seesawId)
        {
            float moment = 0f;
            foreach (var w in weights)
                if (w.seesawId == seesawId) moment += Items.Mass(w.item) * Geometry.SlotArms[w.slot] * w.side;
            return moment;
        }

        public void Build(FixedDef def, IReadOnlyList<Placement> placements, float previousAngle, PhysicsMaterial2D material)
        {
            Id = def.id;
            float start = RestAngle(previousAngle);
            transform.position = new Vector3(def.x, def.y, 0f);
            transform.rotation = Quaternion.Euler(0f, 0f, start);

            Body = gameObject.AddComponent<Rigidbody2D>();
            var beam = gameObject.AddComponent<BoxCollider2D>();
            beam.size = new Vector2(def.w, Geometry.BeamThickness);
            beam.sharedMaterial = material;
            Art.Attach(transform, "beam", beam.size, Vector2.zero, 4);

            float mass = BeamMass;
            float weighted = 0f;
            float inertia = BeamMass * (def.w * def.w + Geometry.BeamThickness * Geometry.BeamThickness) / 12f;

            foreach (var p in placements)
            {
                if (p.seesawId != def.id) continue;
                float load = Items.Mass(p.item);
                float arm = Geometry.SlotArms[p.slot] * p.side;
                mass += load;
                weighted += load * arm;
                inertia += load * arm * arm;

                Vector2 size = Items.Size(p.item);
                var hung = gameObject.AddComponent<BoxCollider2D>();
                hung.size = size;
                hung.offset = new Vector2(arm, -Geometry.SlotDrop);
                hung.sharedMaterial = material;
                Art.Attach(transform, p.item, size, hung.offset, 5);
                Art.Attach(transform, "dot", new Vector2(0.05f, Geometry.SlotDrop - size.y * 0.5f),
                    new Vector2(arm, -(Geometry.SlotDrop - size.y * 0.5f) * 0.5f), 3);
            }

            Body.mass = mass;
            Body.centerOfMass = new Vector2(weighted / mass, 0f);
            Body.inertia = inertia;
            Body.angularDamping = BeamDamping;

            Joint = gameObject.AddComponent<HingeJoint2D>();
            Joint.anchor = Vector2.zero;
            Joint.autoConfigureConnectedAnchor = false;
            Joint.connectedAnchor = new Vector2(def.x, def.y);
            Joint.limits = new JointAngleLimits2D { min = -LimitDegrees, max = LimitDegrees };
            Joint.useLimits = true;
        }
    }
}
