using System;
using UnityEngine;

namespace Marble
{
    /// <summary>Accumulates frame time and advances physics only in fixed 0.02 s steps.</summary>
    public sealed class SimClock
    {
        public const float Step = 0.02f;

        readonly Action<float> simulate;
        double accumulator;

        public int StepCount { get; private set; }

        public SimClock(Action<float> simulate = null)
        {
            this.simulate = simulate ?? (dt => Physics2D.Simulate(dt));
        }

        public static void UseScriptedPhysics() => Physics2D.simulationMode = SimulationMode2D.Script;

        /// <summary>Feeds one rendered frame into the clock and returns the number of physics steps taken.</summary>
        public int Advance(float frameDelta)
        {
            if (frameDelta <= 0f) return 0;
            accumulator += frameDelta;
            int taken = 0;
            while (accumulator + 1e-6 >= Step)
            {
                accumulator -= Step;
                simulate(Step);
                StepCount++;
                taken++;
            }
            return taken;
        }

        public void Reset()
        {
            accumulator = 0;
            StepCount = 0;
        }
    }
}
