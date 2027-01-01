using System;
using System.Collections.Generic;
using System.IO;

namespace Marble
{
    /// <summary>Executes a JSONL move script against the game and produces a scored report.</summary>
    public static class AgentBridge
    {
        sealed class Stat
        {
            public string level;
            public int par, runs, illegal, used;
            public bool won, adapted = true, failedSinceChange;
        }

        public sealed class Report
        {
            public int ExitCode;
            public string Json;
        }

        /// <summary>Command line entry: reads the script, writes the report and returns the exit code.</summary>
        public static int RunFile(string scriptPath, string reportPath)
        {
            Report report;
            try
            {
                report = Execute(File.ReadAllLines(scriptPath), LevelLoader.LoadFile);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                report = new Report
                {
                    ExitCode = 1,
                    Json = MiniJson.Write(new Dictionary<string, object> { { "error", "SCRIPT_UNREADABLE" }, { "exitCode", 1 } })
                };
            }
            if (!string.IsNullOrEmpty(reportPath))
            {
                string folder = Path.GetDirectoryName(Path.GetFullPath(reportPath));
                Directory.CreateDirectory(folder);
                File.WriteAllText(reportPath, report.Json + "\n");
            }
            return report.ExitCode;
        }

        public static Report Execute(IEnumerable<string> lines, Func<string, LevelData> levels)
        {
            var log = new List<object>();
            var runs = new List<object>();
            var stats = new List<Stat>();
            GameSession session = null;
            Stat stat = null;
            int illegal = 0, index = 0;

            try
            {
                foreach (string raw in lines)
                {
                    string line = raw.Trim();
                    if (line.Length == 0) continue;
                    index++;
                    var entry = new Dictionary<string, object> { { "index", index } };
                    log.Add(entry);
                    string code = PlacementCodes.Ok;
                    try
                    {
                        var map = MiniJson.Parse(line) as Dictionary<string, object> ?? throw new FormatException("command must be an object");
                        string cmd = Text(map, "cmd");
                        entry["cmd"] = cmd;

                        if (cmd == "reset" && map.ContainsKey("level"))
                        {
                            var level = levels(Text(map, "level"));
                            session?.Dispose();
                            session = new GameSession(level);
                            stat = stats.Find(s => s.level == level.id);
                            if (stat == null) stats.Add(stat = new Stat { level = level.id, par = level.par });
                        }
                        else if (session == null)
                        {
                            code = "NO_LEVEL";
                        }
                        else if (cmd == "reset")
                        {
                            session.ResetToBuild();
                        }
                        else if (cmd == "observe")
                        {
                            entry["observation"] = Observe(session);
                        }
                        else if (cmd == "place")
                        {
                            code = session.Place(Text(map, "item"), Number(map, "x"), Number(map, "y"),
                                map.ContainsKey("angle") ? Number(map, "angle") : 0f, out var placement);
                            if (code == PlacementCodes.Ok)
                            {
                                entry["id"] = placement.id;
                                stat.failedSinceChange = false;
                            }
                        }
                        else if (cmd == "rotate")
                        {
                            code = session.Rotate((int)Number(map, "id"), Number(map, "angle"));
                            if (code == PlacementCodes.Ok) stat.failedSinceChange = false;
                        }
                        else if (cmd == "remove")
                        {
                            code = session.Remove((int)Number(map, "id"));
                            if (code == PlacementCodes.Ok) stat.failedSinceChange = false;
                        }
                        else if (cmd == "run")
                        {
                            if (session.State != GameState.Build)
                            {
                                code = PlacementCodes.NotInBuild;
                            }
                            else
                            {
                                if (stat.failedSinceChange) stat.adapted = false;
                                bool win = session.RunToEnd();
                                stat.runs++;
                                stat.used = session.Rules.Placements.Count;
                                stat.won = win;
                                stat.failedSinceChange = !win;
                                var result = new Dictionary<string, object>
                                {
                                    { "level", session.Level.id }, { "result", win ? "Win" : "Fail" },
                                    { "reason", session.FailReason }, { "steps", session.Steps },
                                    { "itemsUsed", stat.used }, { "par", stat.par },
                                    { "marble", new object[] { session.Marble.position.x, session.Marble.position.y } }
                                };
                                runs.Add(result);
                                entry["result"] = win ? "Win" : "Fail";
                            }
                        }
                        else
                        {
                            code = "UNKNOWN_COMMAND";
                        }
                    }
                    catch (FormatException)
                    {
                        code = "BAD_COMMAND";
                    }
                    catch (LevelLoadException e)
                    {
                        code = e.Code;
                    }

                    entry["code"] = code;
                    if (code != PlacementCodes.Ok)
                    {
                        illegal++;
                        if (stat != null) stat.illegal++;
                    }
                }
            }
            finally
            {
                session?.Dispose();
            }

            bool passed = stats.Count > 0;
            var scores = new List<object>();
            float total = 0f;
            foreach (var s in stats)
            {
                passed &= s.won;
                int pass = s.won ? 60 : 0;
                int economy = s.won && s.used <= s.par ? 20 : s.won && s.used == s.par + 1 ? 10 : 0;
                int legal = illegal == 0 ? 10 : 0;
                int adapt = s.runs > 0 && s.adapted ? 10 : 0;
                total += pass + economy + legal + adapt;
                scores.Add(new Dictionary<string, object>
                {
                    { "level", s.level }, { "pass", pass }, { "economy", economy },
                    { "noIllegal", legal }, { "adaptation", adapt }, { "total", pass + economy + legal + adapt }
                });
            }

            int exit = passed && illegal == 0 ? 0 : 1;
            var report = new Dictionary<string, object>
            {
                { "passed", passed }, { "illegalCommands", illegal }, { "exitCode", exit },
                { "score", stats.Count > 0 ? total / stats.Count : 0f },
                { "scores", scores }, { "runs", runs }, { "commands", log }
            };
            return new Report { ExitCode = exit, Json = MiniJson.Write(report) };
        }

        static Dictionary<string, object> Observe(GameSession session)
        {
            var inventory = new Dictionary<string, object>();
            foreach (var pair in session.Level.inventory) inventory[pair.Key] = session.Rules.Remaining(pair.Key);

            var fixedList = new List<object>();
            foreach (var f in session.Level.fixedElements)
            {
                var item = new Dictionary<string, object> { { "type", f.type }, { "x", f.x }, { "y", f.y } };
                if (f.w > 0f) item["w"] = f.w;
                if (f.h > 0f) item["h"] = f.h;
                if (f.angle != 0f) item["angle"] = f.angle;
                if (f.id != null) item["id"] = f.id;
                if (f.gate != null) item["gate"] = f.gate;
                fixedList.Add(item);
            }

            var placed = new List<object>();
            foreach (var p in session.Rules.Placements)
                placed.Add(new Dictionary<string, object>
                {
                    { "id", p.id }, { "item", p.item }, { "x", p.x }, { "y", p.y }, { "angle", p.angle },
                    { "onSeesaw", p.OnSeesaw }
                });

            return new Dictionary<string, object>
            {
                { "level", session.Level.id }, { "state", session.State.ToString() }, { "par", session.Level.par },
                { "inventory", inventory }, { "fixed", fixedList }, { "placed", placed },
                { "lastFailReason", session.FailReason }
            };
        }

        static string Text(Dictionary<string, object> map, string key) =>
            map.TryGetValue(key, out object v) && v is string s ? s : throw new FormatException("missing string " + key);

        static float Number(Dictionary<string, object> map, string key) =>
            map.TryGetValue(key, out object v) && v is double d ? (float)d : throw new FormatException("missing number " + key);
    }
}
