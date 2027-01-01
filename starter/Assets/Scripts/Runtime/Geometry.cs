using System.Collections.Generic;
using UnityEngine;

namespace Marble
{
    /// <summary>Oriented rectangle with a separating-axis overlap test.</summary>
    public struct Box
    {
        public Vector2 center, size;
        public float angle;

        public Box(Vector2 center, Vector2 size, float angle)
        {
            this.center = center;
            this.size = size;
            this.angle = angle;
        }

        public Vector2 Right => new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));
        public Vector2 Up => new Vector2(-Mathf.Sin(angle * Mathf.Deg2Rad), Mathf.Cos(angle * Mathf.Deg2Rad));

        float HalfExtent(Vector2 axis) =>
            Mathf.Abs(Vector2.Dot(Right, axis)) * size.x * 0.5f + Mathf.Abs(Vector2.Dot(Up, axis)) * size.y * 0.5f;

        /// <summary>True when the rectangles penetrate by more than a small tolerance; touching is allowed.</summary>
        public bool Overlaps(Box other)
        {
            const float tolerance = 0.01f;
            Vector2 delta = other.center - center;
            foreach (var axis in new[] { Right, Up, other.Right, other.Up })
                if (Mathf.Abs(Vector2.Dot(delta, axis)) >= HalfExtent(axis) + other.HalfExtent(axis) - tolerance)
                    return false;
            return true;
        }
    }

    /// <summary>Shared shapes of fixed elements, used by both placement checks and world building.</summary>
    public static class Geometry
    {
        public const float MarbleRadius = 0.22f;
        public const float BeamThickness = 0.16f;
        public const float CupWall = 0.1f;
        public const float CupFloor = 0.12f;
        public const float SlotDrop = 0.36f;

        public static readonly float[] SlotArms = { 0.5f, 1.0f, 1.5f };

        /// <summary>World position of a weight slot below a level seesaw beam. side is -1 (left) or +1 (right).</summary>
        public static Vector2 SlotPosition(FixedDef seesaw, int side, int slot) =>
            new Vector2(seesaw.x + side * SlotArms[slot], seesaw.y - SlotDrop);

        public static IEnumerable<Box> CupParts(FixedDef cup)
        {
            yield return new Box(new Vector2(cup.x, cup.y - CupFloor * 0.5f), new Vector2(cup.w + CupWall * 2f, CupFloor), 0f);
            yield return new Box(new Vector2(cup.x - (cup.w + CupWall) * 0.5f, cup.y + cup.h * 0.5f), new Vector2(CupWall, cup.h), 0f);
            yield return new Box(new Vector2(cup.x + (cup.w + CupWall) * 0.5f, cup.y + cup.h * 0.5f), new Vector2(CupWall, cup.h), 0f);
        }

        /// <summary>Rectangles a placed item may not overlap.</summary>
        public static IEnumerable<Box> Solids(FixedDef f)
        {
            var at = new Vector2(f.x, f.y);
            switch (f.type)
            {
                case "wall":
                case "plate":
                case "gate":
                    yield return new Box(at, new Vector2(f.w, f.h), f.angle);
                    break;
                case "spring":
                    yield return new Box(at, Items.Size(Items.Spring), f.angle);
                    break;
                case "cup":
                    yield return new Box(new Vector2(f.x, f.y + f.h * 0.5f), new Vector2(f.w + CupWall * 2f, f.h), 0f);
                    break;
                case "seesaw":
                    yield return new Box(at, new Vector2(f.w, BeamThickness), 0f);
                    break;
                case "spawn":
                    yield return new Box(at, Vector2.one * (MarbleRadius * 2f), 0f);
                    break;
            }
        }
    }
}
