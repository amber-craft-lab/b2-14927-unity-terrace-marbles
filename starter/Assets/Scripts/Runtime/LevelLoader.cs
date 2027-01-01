using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace Marble
{
    public sealed class LevelLoadException : Exception
    {
        public readonly string Code;

        public LevelLoadException(string code, string message) : base(code + ": " + message) => Code = code;
    }

    /// <summary>Parses level JSON and validates field types, coordinate ranges and item names.</summary>
    public static class LevelLoader
    {
        public const string BadJson = "BAD_JSON";
        public const string BadType = "BAD_TYPE";
        public const string MissingField = "MISSING_FIELD";
        public const string OutOfRange = "OUT_OF_RANGE";
        public const string UnknownItem = "UNKNOWN_ITEM";
        public const string UnknownFixed = "UNKNOWN_FIXED";
        public const string BadLayout = "BAD_LAYOUT";
        public const string NotFound = "NOT_FOUND";

        public const float MaxX = 8.9f;
        public const float MaxY = 5f;

        public static readonly string[] LevelIds = { "L01", "L02", "L03", "L04", "L05", "L06" };

        static readonly string[] FixedTypes = { "spawn", "wall", "cup", "seesaw", "plate", "gate", "spring", "pot" };

        public static string PathFor(string id) => Application.streamingAssetsPath + "/levels/" + id + ".json";

        public static LevelData LoadFile(string id)
        {
            if (Array.IndexOf(LevelIds, id) < 0) throw new LevelLoadException(NotFound, "unknown level id " + id);
            string path = PathFor(id);
            if (!File.Exists(path)) throw new LevelLoadException(NotFound, "level file missing for " + id);
            return Parse(File.ReadAllText(path));
        }

        /// <summary>Asynchronous load that also works on WebGL, where StreamingAssets are served over HTTP.</summary>
        public static IEnumerator LoadAsync(string id, Action<LevelData> onLoaded, Action<string> onError)
        {
            string path = PathFor(id);
            string text;
            if (path.Contains("://"))
            {
                using (var request = UnityWebRequest.Get(path))
                {
                    yield return request.SendWebRequest();
                    if (request.result != UnityWebRequest.Result.Success)
                    {
                        onError(NotFound + ": " + id + " " + request.error);
                        yield break;
                    }
                    text = request.downloadHandler.text;
                }
            }
            else
            {
                if (!File.Exists(path)) { onError(NotFound + ": level file missing for " + id); yield break; }
                text = File.ReadAllText(path);
            }

            LevelData level;
            try { level = Parse(text); }
            catch (LevelLoadException e) { onError(e.Message); yield break; }
            onLoaded(level);
        }

        public static LevelData Parse(string json)
        {
            object root;
            try { root = MiniJson.Parse(json); }
            catch (FormatException e) { throw new LevelLoadException(BadJson, e.Message); }

            var map = AsMap(root, "level");
            var level = new LevelData
            {
                id = Str(map, "id", "level"),
                name = Str(map, "name", "level"),
                par = Int(map, "par", "level", 1, 20)
            };
            if (map.ContainsKey("hint")) level.hint = Str(map, "hint", "level");

            var fixedList = AsList(Req(map, "fixed", "level"), "fixed");
            for (int i = 0; i < fixedList.Count; i++) level.fixedElements.Add(ReadFixed(fixedList[i], "fixed[" + i + "]"));

            foreach (var pair in AsMap(Req(map, "inventory", "level"), "inventory"))
            {
                if (!Items.IsKnown(pair.Key)) throw new LevelLoadException(UnknownItem, "inventory." + pair.Key);
                level.inventory[pair.Key] = ToInt(pair.Value, "inventory." + pair.Key, 0, 9);
            }

            level.solution = ReadMoves(Req(map, "solution", "level"), "solution");
            level.decoys = ReadSets(Req(map, "decoys", "level"), "decoys");
            if (map.TryGetValue("altSolutions", out object alt)) level.altSolutions = ReadSets(alt, "altSolutions");

            ValidateLayout(level);
            return level;
        }

        static void ValidateLayout(LevelData level)
        {
            int spawns = 0, cups = 0;
            var gates = new HashSet<string>();
            var ids = new HashSet<string>();
            foreach (var f in level.fixedElements)
            {
                if (f.type == "spawn") spawns++;
                if (f.type == "cup") cups++;
                if (f.id != null && !ids.Add(f.id)) throw new LevelLoadException(BadLayout, "duplicate id " + f.id);
                if (f.type == "gate" && f.id != null) gates.Add(f.id);
            }
            if (spawns != 1 || cups != 1) throw new LevelLoadException(BadLayout, "a level needs exactly one spawn and one cup");
            foreach (var f in level.fixedElements)
                if (f.type == "plate" && (f.gate == null || !gates.Contains(f.gate)))
                    throw new LevelLoadException(BadLayout, "plate must reference an existing gate");
        }

        static FixedDef ReadFixed(object value, string where)
        {
            var map = AsMap(value, where);
            var f = new FixedDef { type = Str(map, "type", where) };
            if (Array.IndexOf(FixedTypes, f.type) < 0) throw new LevelLoadException(UnknownFixed, where + " type " + f.type);
            f.x = Num(map, "x", where, -MaxX, MaxX);
            f.y = Num(map, "y", where, -MaxY, MaxY);
            if (map.ContainsKey("w")) f.w = Num(map, "w", where, 0.05f, 18f);
            if (map.ContainsKey("h")) f.h = Num(map, "h", where, 0.05f, 10f);
            if (map.ContainsKey("angle")) f.angle = Num(map, "angle", where, -180f, 180f);
            if (map.ContainsKey("id")) f.id = Str(map, "id", where);
            if (map.ContainsKey("gate")) f.gate = Str(map, "gate", where);
            bool sized = f.type == "wall" || f.type == "cup" || f.type == "plate" || f.type == "gate";
            if (sized && (f.w <= 0f || f.h <= 0f)) throw new LevelLoadException(MissingField, where + " needs w and h");
            if (f.type == "seesaw" && f.w <= 0f) throw new LevelLoadException(MissingField, where + " needs w");
            return f;
        }

        static List<MoveDef> ReadMoves(object value, string where)
        {
            var list = AsList(value, where);
            var moves = new List<MoveDef>();
            for (int i = 0; i < list.Count; i++)
            {
                string at = where + "[" + i + "]";
                var map = AsMap(list[i], at);
                string item = Str(map, "item", at);
                if (!Items.IsKnown(item)) throw new LevelLoadException(UnknownItem, at + " " + item);
                moves.Add(new MoveDef(item, Num(map, "x", at, -MaxX, MaxX), Num(map, "y", at, -MaxY, MaxY),
                    map.ContainsKey("angle") ? Num(map, "angle", at, -180f, 180f) : 0f));
            }
            return moves;
        }

        static List<MoveSet> ReadSets(object value, string where)
        {
            var list = AsList(value, where);
            var sets = new List<MoveSet>();
            for (int i = 0; i < list.Count; i++)
            {
                string at = where + "[" + i + "]";
                var map = AsMap(list[i], at);
                sets.Add(new MoveSet { name = Str(map, "name", at), moves = ReadMoves(Req(map, "moves", at), at + ".moves") });
            }
            return sets;
        }

        static object Req(Dictionary<string, object> map, string key, string where)
        {
            if (!map.TryGetValue(key, out object value)) throw new LevelLoadException(MissingField, where + "." + key);
            return value;
        }

        static Dictionary<string, object> AsMap(object value, string where) =>
            value as Dictionary<string, object> ?? throw new LevelLoadException(BadType, where + " must be an object");

        static List<object> AsList(object value, string where) =>
            value as List<object> ?? throw new LevelLoadException(BadType, where + " must be an array");

        static string Str(Dictionary<string, object> map, string key, string where) =>
            Req(map, key, where) as string ?? throw new LevelLoadException(BadType, where + "." + key + " must be a string");

        static float Num(Dictionary<string, object> map, string key, string where, float min, float max)
        {
            if (!(Req(map, key, where) is double d)) throw new LevelLoadException(BadType, where + "." + key + " must be a number");
            if (d < min - 1e-6 || d > max + 1e-6) throw new LevelLoadException(OutOfRange, where + "." + key + " = " + d);
            return (float)d;
        }

        static int Int(Dictionary<string, object> map, string key, string where, int min, int max) =>
            ToInt(Req(map, key, where), where + "." + key, min, max);

        static int ToInt(object value, string where, int min, int max)
        {
            if (!(value is double d) || Math.Floor(d) != d) throw new LevelLoadException(BadType, where + " must be an integer");
            if (d < min || d > max) throw new LevelLoadException(OutOfRange, where + " = " + d);
            return (int)d;
        }
    }
}
