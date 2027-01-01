using System;
using System.Collections.Generic;
using UnityEngine;

namespace Marble
{
    /// <summary>Local level progress. A damaged record falls back to a fresh start.</summary>
    public sealed class SaveData
    {
        public const string Key = "terrace-marbles-progress";

        public readonly Dictionary<string, int> Stars = new Dictionary<string, int>();
        public bool Recovered { get; private set; }

        public static int StarsFor(int itemsUsed, int par) => itemsUsed <= par ? 3 : itemsUsed == par + 1 ? 2 : 1;

        public static SaveData Parse(string text)
        {
            var data = new SaveData();
            if (string.IsNullOrEmpty(text)) return data;
            try
            {
                var root = MiniJson.Parse(text) as Dictionary<string, object>;
                if (root == null || !root.TryGetValue("version", out object version) || !(version is double v) || v != 1
                    || !root.TryGetValue("stars", out object stars) || !(stars is Dictionary<string, object> map))
                    return new SaveData { Recovered = true };
                foreach (var pair in map)
                {
                    if (Array.IndexOf(LevelLoader.LevelIds, pair.Key) < 0 || !(pair.Value is double n) || n < 1 || n > 3 || Math.Floor(n) != n)
                        return new SaveData { Recovered = true };
                    data.Stars[pair.Key] = (int)n;
                }
                return data;
            }
            catch (FormatException)
            {
                return new SaveData { Recovered = true };
            }
        }

        public string Serialize()
        {
            var map = new Dictionary<string, object>();
            foreach (var pair in Stars) map[pair.Key] = pair.Value;
            return MiniJson.Write(new Dictionary<string, object> { { "version", 1 }, { "stars", map } });
        }

        public void Record(string levelId, int stars)
        {
            Stars.TryGetValue(levelId, out int best);
            if (stars > best) Stars[levelId] = stars;
        }

        public static SaveData Load() => Parse(PlayerPrefs.GetString(Key, ""));

        public void Store()
        {
            PlayerPrefs.SetString(Key, Serialize());
            PlayerPrefs.Save();
        }
    }
}
