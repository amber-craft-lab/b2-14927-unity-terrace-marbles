using System.Collections.Generic;
using UnityEngine;

namespace Marble
{
    /// <summary>TODO: beam on a HingeJoint2D limited to +/-20 degrees, with weights that change the balance.</summary>
    public sealed class Seesaw : MonoBehaviour
    {
        public const float LimitDegrees = 20f;
        public const float BeamMass = 1f;
        public const float BeamDamping = 0.5f;

        public string Id { get; private set; }
        public Rigidbody2D Body { get; private set; }
        public HingeJoint2D Joint { get; private set; }

        public float Angle => Body != null ? Mathf.DeltaAngle(0f, Body.rotation) : 0f;

        public static float RestAngle(float previousAngle) => previousAngle;

        public static float Moment(IEnumerable<Placement> weights, string seesawId) => 0f;

        public void Build(FixedDef def, IReadOnlyList<Placement> placements, float previousAngle, PhysicsMaterial2D material)
        {
            Id = def.id;
        }
    }
}
