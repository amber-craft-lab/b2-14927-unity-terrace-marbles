using System.Collections.Generic;
using System.Globalization;
using NUnit.Framework;

namespace Marble.Tests
{
    public class AgentBridgeTests
    {
        static List<string> Script(string id)
        {
            var lines = new List<string> { "{\"cmd\":\"reset\",\"level\":\"" + id + "\"}", "{\"cmd\":\"observe\"}" };
            foreach (var m in LevelLoader.LoadFile(id).solution)
                lines.Add(string.Format(CultureInfo.InvariantCulture,
                    "{{\"cmd\":\"place\",\"item\":\"{0}\",\"x\":{1},\"y\":{2},\"angle\":{3}}}", m.item, m.x, m.y, m.angle));
            lines.Add("{\"cmd\":\"run\"}");
            return lines;
        }

        [Test]
        public void Agent_SolvedLevelExitsZeroWithFullScore()
        {
            var report = AgentBridge.Execute(Script("L01"), LevelLoader.LoadFile);
            Assert.AreEqual(0, report.ExitCode, report.Json);
            StringAssert.Contains("\"score\":100", report.Json);
        }

        [Test]
        public void Agent_UnsolvedLevelExitsOne()
        {
            var report = AgentBridge.Execute(new[] { "{\"cmd\":\"reset\",\"level\":\"L01\"}", "{\"cmd\":\"run\"}" }, LevelLoader.LoadFile);
            Assert.AreEqual(1, report.ExitCode);
            StringAssert.Contains("\"reason\":\"ALL_ASLEEP\"", report.Json);
        }

        [TestCase("{\"cmd\":\"fly\"}", "UNKNOWN_COMMAND")]
        [TestCase("this is not json", "BAD_COMMAND")]
        [TestCase("{\"cmd\":\"place\",\"item\":\"spring\",\"x\":0,\"y\":0}", "INVENTORY_EMPTY")]
        [TestCase("{\"cmd\":\"remove\",\"id\":99}", "NOT_FOUND")]
        public void Agent_IllegalCommandExitsOne(string command, string code)
        {
            var lines = Script("L01");
            lines.Insert(1, command);
            var report = AgentBridge.Execute(lines, LevelLoader.LoadFile);
            Assert.AreEqual(1, report.ExitCode);
            StringAssert.Contains("\"code\":\"" + code + "\"", report.Json);
            StringAssert.Contains("\"illegalCommands\":1", report.Json);
        }

        [Test]
        public void Agent_RetryAfterFailureWithoutChangeLosesAdaptationPoints()
        {
            var lines = new[] { "{\"cmd\":\"reset\",\"level\":\"L01\"}", "{\"cmd\":\"run\"}", "{\"cmd\":\"reset\"}", "{\"cmd\":\"run\"}" };
            var report = AgentBridge.Execute(lines, LevelLoader.LoadFile);
            StringAssert.Contains("\"adaptation\":0", report.Json);
        }
    }
}
