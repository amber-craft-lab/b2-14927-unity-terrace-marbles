using System;
using UnityEngine;

namespace Marble
{
    /// <summary>TODO: accumulate frame time and advance physics only in fixed 0.02 s steps.</summary>
    public sealed class SimClock
    {
        public const float Step = 0.02f;

        public int StepCount { get; private set; }

        public SimClock(Action<float> simulate = null) { }

        public static void UseScriptedPhysics() => Physics2D.simulationMode = SimulationMode2D.Script;

        /// <summary>TODO: return the number of physics steps taken for this frame.</summary>
        public int Advance(float frameDelta) => 0;

        public void Reset() => StepCount = 0;
    }
}
