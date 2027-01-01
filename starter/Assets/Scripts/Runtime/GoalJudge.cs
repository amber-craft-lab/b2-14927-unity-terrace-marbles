using UnityEngine;

namespace Marble
{
    /// <summary>TODO: the marble must stay inside the cup below 0.3 m/s for 25 consecutive steps.</summary>
    public sealed class GoalJudge
    {
        public const float MaxSpeed = 0.3f;
        public const int RequiredSteps = 25;

        readonly Rect zone;

        public int HeldSteps { get; private set; }
        public bool Won { get; private set; }
        public Rect Zone => zone;

        public float Progress => 0f;

        public GoalJudge(FixedDef cup)
        {
            zone = new Rect(cup.x - cup.w * 0.5f, cup.y, cup.w, cup.h);
        }

        public bool Evaluate(Vector2 position, float speed) => false;
    }
}
