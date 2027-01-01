using System;
using UnityEngine;

namespace Marble
{
    /// <summary>TODO: open the gate after at least 1.5 kg has rested here for 10 consecutive physics steps.</summary>
    public sealed class PressurePlate : MonoBehaviour
    {
        public const float RequiredMass = 1.5f;
        public const int RequiredSteps = 10;

        public float CurrentMass { get; private set; }
        public int HeldSteps { get; private set; }
        public bool IsOpen { get; private set; }
        public string GateId { get; private set; }

        public float Progress => 0f;

#pragma warning disable 67
        public event Action Opened;
#pragma warning restore 67

        public void Configure(FixedDef def) => GateId = def.gate;

        public void Evaluate() { }
    }
}
