using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Marble.Tests
{
    public class LevelTests
    {
        GameSession session;

        [TearDown]
        public void TearDown()
        {
            session?.Dispose();
            session = null;
        }

        bool Attempt(string id, IEnumerable<MoveDef> moves, float dx = 0f, float dy = 0f)
        {
            session?.Dispose();
            session = new GameSession(LevelLoader.LoadFile(id));
            foreach (var m in moves)
                Assert.AreEqual(PlacementCodes.Ok, session.Place(m.item, m.x + dx, m.y + dy, m.angle, out _),
                    id + " placement of " + m.item + " must be legal");
            return session.RunToEnd();
        }

        string Outcome() => session.State + " " + session.FailReason + " steps=" + session.Steps + " marble=" + session.Marble.position;

        [TestCaseSource(typeof(LevelLoader), nameof(LevelLoader.LevelIds))]
        public void Solution_Wins(string id)
        {
            Assert.IsTrue(Attempt(id, LevelLoader.LoadFile(id).solution), Outcome());
        }

        [Test]
        public void Solution_SecondRouteOfLevelSixWins()
        {
            var level = LevelLoader.LoadFile("L06");
            foreach (var route in level.altSolutions)
                Assert.IsTrue(Attempt("L06", route.moves), route.name + " " + Outcome());
        }

        [TestCaseSource(typeof(LevelLoader), nameof(LevelLoader.LevelIds))]
        public void Decoys_AllFail(string id)
        {
            var level = LevelLoader.LoadFile(id);
            Assert.GreaterOrEqual(level.decoys.Count, 2);
            foreach (var decoy in level.decoys)
            {
                Assert.IsFalse(Attempt(id, decoy.moves), id + " decoy " + decoy.name + " must not win");
                Assert.AreEqual(GameState.Fail, session.State, decoy.name);
            }
        }

        [TestCaseSource(typeof(LevelLoader), nameof(LevelLoader.LevelIds))]
        public void Perturbation_AtLeastSevenOfNine(string id)
        {
            var level = LevelLoader.LoadFile(id);
            var routes = new List<List<MoveDef>> { level.solution };
            foreach (var alt in level.altSolutions) routes.Add(alt.moves);
            foreach (var route in routes)
            {
                int wins = 0;
                for (int x = -1; x <= 1; x++)
                    for (int y = -1; y <= 1; y++)
                        if (Attempt(id, route, x * 0.05f, y * 0.05f)) wins++;
                TestContext.WriteLine(id + " perturbation wins " + wins + "/9");
                Assert.GreaterOrEqual(wins, 7, id);
            }
        }

        [TestCaseSource(typeof(LevelLoader), nameof(LevelLoader.LevelIds))]
        public void Restart_TwentyTimesSameOutcome(string id)
        {
            Assert.IsTrue(Attempt(id, LevelLoader.LoadFile(id).solution), Outcome());
            int steps = session.Steps;
            Vector2 end = session.Marble.position;
            for (int i = 0; i < 20; i++)
            {
                session.ResetToBuild();
                foreach (var seesaw in session.Seesaws) Assert.AreEqual(0f, seesaw.Angle, 1e-3f, "restart " + i + " starts level");
                Assert.IsTrue(session.RunToEnd(), "restart " + i + " " + Outcome());
                Assert.AreEqual(steps, session.Steps, "restart " + i);
                Assert.Less(Vector2.Distance(end, session.Marble.position), 1e-3f, "restart " + i);
            }
        }
    }
}
