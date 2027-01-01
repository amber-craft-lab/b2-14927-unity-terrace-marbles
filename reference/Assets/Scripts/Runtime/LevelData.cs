using System.Collections.Generic;
using UnityEngine;

namespace Marble
{
    public static class Items
    {
        public const string Plank = "plank";
        public const string Spring = "spring";
        public const string Weight1 = "weight1";
        public const string Weight2 = "weight2";
        public const string Weight4 = "weight4";

        public static readonly string[] All = { Plank, Spring, Weight1, Weight2, Weight4 };

        public static bool IsKnown(string item) => System.Array.IndexOf(All, item) >= 0;

        public static bool IsWeight(string item) => item == Weight1 || item == Weight2 || item == Weight4;

        public static float Mass(string item) => item == Weight1 ? 1f : item == Weight2 ? 2f : item == Weight4 ? 4f : 0f;

        public static Vector2 Size(string item)
        {
            switch (item)
            {
                case Plank: return new Vector2(2.0f, 0.2f);
                case Spring: return new Vector2(1.2f, 0.25f);
                case Weight1: return new Vector2(0.3f, 0.3f);
                case Weight2: return new Vector2(0.38f, 0.38f);
                case Weight4: return new Vector2(0.46f, 0.46f);
                default: return Vector2.one;
            }
        }
    }

    /// <summary>A fixed element of a level: spawn, wall, cup, seesaw, plate, gate, spring or pot.</summary>
    public sealed class FixedDef
    {
        public string type;
        public string id;
        public string gate;
        public float x, y, w, h, angle;
    }

    public struct MoveDef
    {
        public string item;
        public float x, y, angle;

        public MoveDef(string item, float x, float y, float angle)
        {
            this.item = item;
            this.x = x;
            this.y = y;
            this.angle = angle;
        }
    }

    public sealed class MoveSet
    {
        public string name;
        public List<MoveDef> moves = new List<MoveDef>();
    }

    public sealed class LevelData
    {
        public string id;
        public string name;
        public string hint = "";
        public int par;
        public List<FixedDef> fixedElements = new List<FixedDef>();
        public Dictionary<string, int> inventory = new Dictionary<string, int>();
        public List<MoveDef> solution = new List<MoveDef>();
        public List<MoveSet> decoys = new List<MoveSet>();
        public List<MoveSet> altSolutions = new List<MoveSet>();

        public FixedDef Find(string type)
        {
            foreach (var f in fixedElements)
                if (f.type == type) return f;
            return null;
        }
    }
}
