using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Marble.Tests
{
    public class RulesTests
    {
        static PlacementRules Booted(string id)
        {
            var rules = new PlacementRules(LevelLoader.LoadFile(id));
            rules.FinishBoot();
            return rules;
        }

        [TestCaseSource(typeof(LevelLoader), nameof(LevelLoader.LevelIds))]
        public void Level_LoadsAndValidates(string id)
        {
            var level = LevelLoader.LoadFile(id);
            Assert.AreEqual(id, level.id);
            Assert.IsNotEmpty(level.name);
            Assert.IsNotEmpty(level.solution);
            Assert.GreaterOrEqual(level.decoys.Count, 2, "each level ships at least two decoys");
            Assert.LessOrEqual(level.solution.Count, level.par);
        }

        [Test]
        public void Level_SixHasTwoRoutes()
        {
            Assert.GreaterOrEqual(1 + LevelLoader.LoadFile("L06").altSolutions.Count, 2);
        }

        const string Minimal = "{\"id\":\"T\",\"name\":\"t\",\"par\":1,\"fixed\":[{\"type\":\"spawn\",\"x\":0,\"y\":0}," +
            "{\"type\":\"cup\",\"x\":2,\"y\":-2,\"w\":0.9,\"h\":0.5}],\"inventory\":{\"plank\":1},\"solution\":[],\"decoys\":[]}";

        [TestCase("\"par\":1", "\"par\":\"one\"", LevelLoader.BadType)]
        [TestCase("\"x\":2", "\"x\":40", LevelLoader.OutOfRange)]
        [TestCase("\"plank\":1", "\"rocket\":1", LevelLoader.UnknownItem)]
        [TestCase("\"type\":\"cup\"", "\"type\":\"tube\"", LevelLoader.UnknownFixed)]
        [TestCase("\"decoys\":[]", "\"decoys\":[", LevelLoader.BadJson)]
        [TestCase("\"name\":\"t\",", "", LevelLoader.MissingField)]
        public void Loader_RejectsBadInput(string find, string replace, string code)
        {
            Assert.DoesNotThrow(() => LevelLoader.Parse(Minimal));
            var error = Assert.Throws<LevelLoadException>(() => LevelLoader.Parse(Minimal.Replace(find, replace)));
            Assert.AreEqual(code, error.Code);
        }

        [TestCase("not json at all")]
        [TestCase("{\"version\":1,\"stars\":{\"L01\":9}}")]
        [TestCase("{\"version\":2,\"stars\":{}}")]
        [TestCase("[1,2,3]")]
        public void Save_DamagedRecordFallsBackToFreshProgress(string text)
        {
            var data = SaveData.Parse(text);
            Assert.IsTrue(data.Recovered);
            Assert.IsEmpty(data.Stars);
        }

        [Test]
        public void Save_RoundTripKeepsStars()
        {
            var data = new SaveData();
            data.Record("L02", SaveData.StarsFor(2, 2));
            data.Record("L02", 1);
            var read = SaveData.Parse(data.Serialize());
            Assert.IsFalse(read.Recovered);
            Assert.AreEqual(3, read.Stars["L02"]);
        }

        [Test]
        public void State_FullCycle()
        {
            var rules = new PlacementRules(LevelLoader.LoadFile("L01"));
            Assert.AreEqual(GameState.Boot, rules.State);
            Assert.IsFalse(rules.Run(), "cannot run while booting");
            Assert.IsTrue(rules.FinishBoot());
            Assert.AreEqual(GameState.Build, rules.State);
            Assert.IsFalse(rules.SetPaused(true), "only a simulation can pause");
            Assert.IsTrue(rules.Run());
            Assert.AreEqual(GameState.Simulate, rules.State);
            Assert.IsTrue(rules.SetPaused(true));
            Assert.IsTrue(rules.Paused);
            Assert.AreEqual(PlacementCodes.NotInBuild, rules.TryPlace(Items.Plank, -3f, 0f, 0f, out _));
            Assert.AreEqual(PlacementCodes.NotInBuild, rules.TryRemove(1));
            Assert.IsTrue(rules.Resolve(true));
            Assert.AreEqual(GameState.Win, rules.State);
            Assert.IsTrue(rules.BackToBuild());
            Assert.IsTrue(rules.Run());
            Assert.IsTrue(rules.Resolve(false));
            Assert.AreEqual(GameState.Fail, rules.State);
            Assert.IsTrue(rules.BackToBuild());
            Assert.AreEqual(GameState.Build, rules.State);
        }

        [Test]
        public void Inventory_LimitReturnsInventoryEmpty()
        {
            var rules = Booted("L01");
            Assert.AreEqual(PlacementCodes.Ok, rules.TryPlace(Items.Plank, -5f, 1f, 0f, out _));
            Assert.AreEqual(PlacementCodes.Ok, rules.TryPlace(Items.Plank, -2f, 1f, 0f, out _));
            Assert.AreEqual(PlacementCodes.InventoryEmpty, rules.TryPlace(Items.Plank, -5f, -1f, 0f, out _));
            Assert.AreEqual(PlacementCodes.InventoryEmpty, rules.TryPlace(Items.Spring, -5f, -1f, 0f, out _));
            Assert.AreEqual(2, rules.Placements.Count);
            Assert.AreEqual(PlacementCodes.Ok, rules.TryRemove(rules.Placements[0].id));
            Assert.AreEqual(1, rules.Remaining(Items.Plank));
        }

        [Test]
        public void Overlap_FixedGeometryReturnsOverlapFixed()
        {
            var rules = Booted("L01");
            Assert.AreEqual(PlacementCodes.OverlapFixed, rules.TryPlace(Items.Plank, -4f, -4.4f, 0f, out _), "floor");
            Assert.AreEqual(PlacementCodes.OverlapFixed, rules.TryPlace(Items.Plank, 1f, -2.8f, 0f, out _), "cup");
            Assert.AreEqual(2, rules.Remaining(Items.Plank), "a rejected placement costs nothing");
        }

        [Test]
        public void Overlap_BetweenItemsIsRejected()
        {
            var rules = Booted("L01");
            Assert.AreEqual(PlacementCodes.Ok, rules.TryPlace(Items.Plank, -3f, 0f, 0f, out _));
            Assert.AreEqual(PlacementCodes.OverlapItem, rules.TryPlace(Items.Plank, -3f, 0f, 45f, out _));
        }

        [TestCase(7f, 0f)]
        [TestCase(8f, 15f)]
        [TestCase(-22f, -15f)]
        [TestCase(-23f, -30f)]
        [TestCase(100f, 105f)]
        public void Angle_SnapsTo15Degrees(float input, float expected)
        {
            Assert.AreEqual(expected, PlacementRules.SnapAngle(input), 1e-4f);
            var rules = Booted("L01");
            Assert.AreEqual(PlacementCodes.Ok, rules.TryPlace(Items.Plank, -3f, 0f, input, out var placed));
            Assert.AreEqual(expected, placed.angle, 1e-4f);
        }

        [Test]
        public void SimClock_30And144FpsStepCountsDifferByAtMostOne()
        {
            var slowDeltas = new List<float>();
            var fastDeltas = new List<float>();
            var slow = new SimClock(slowDeltas.Add);
            var fast = new SimClock(fastDeltas.Add);
            for (int i = 0; i < 90; i++) slow.Advance(1f / 30f);
            for (int i = 0; i < 432; i++) fast.Advance(1f / 144f);
            Assert.LessOrEqual(Mathf.Abs(slowDeltas.Count - fastDeltas.Count), 1);
            Assert.That(slowDeltas.Count, Is.InRange(149, 150));
            Assert.That(fastDeltas.Count, Is.InRange(149, 150));
            Assert.AreEqual(slowDeltas.Count, slow.StepCount);
            foreach (float delta in slowDeltas) Assert.AreEqual(0.02f, delta);
            foreach (float delta in fastDeltas) Assert.AreEqual(0.02f, delta);
        }

        [Test]
        public void Goal_NeedsTwentyFiveConsecutiveSlowSteps()
        {
            var judge = new GoalJudge(new FixedDef { type = "cup", x = 0f, y = 0f, w = 1f, h = 0.5f });
            var inside = new Vector2(0f, 0.25f);
            for (int i = 0; i < 24; i++) Assert.IsFalse(judge.Evaluate(inside, 0.29f));
            Assert.IsFalse(judge.Evaluate(inside, 0.31f), "a fast step resets the count");
            for (int i = 0; i < 24; i++) Assert.IsFalse(judge.Evaluate(inside, 0.1f));
            Assert.IsTrue(judge.Evaluate(inside, 0.1f));
        }

        [TestCase(0f, -5f, 0f, 4.5f)]
        [TestCase(3f, -6f, 3f, 5.4f)]
        [TestCase(0f, -12f, 0f, 9f)]
        public void Spring_ReflectFormula(float inX, float inY, float outX, float outY)
        {
            Vector2 result = SpringPad.Reflect(new Vector2(inX, inY), Vector2.up);
            Assert.AreEqual(outX, result.x, 1e-4f);
            Assert.AreEqual(outY, result.y, 1e-4f);
        }

        [Test]
        public void Seesaw_MomentIsMassTimesArm()
        {
            var weights = new[]
            {
                new Placement { item = Items.Weight4, seesawId = "s1", side = -1, slot = 0 },
                new Placement { item = Items.Weight2, seesawId = "s1", side = 1, slot = 2 }
            };
            Assert.AreEqual(2f * 1.5f - 4f * 0.5f, Seesaw.Moment(weights, "s1"), 1e-4f);
        }

        [Test]
        public void Weight_NearSlotSnapsIntoIt()
        {
            var rules = Booted("L03");
            Assert.AreEqual(PlacementCodes.Ok, rules.TryPlace(Items.Weight2, -0.65f, 0.3f, 0f, out var hung));
            Assert.AreEqual("s1", hung.seesawId);
            Assert.AreEqual(1, hung.side);
            Assert.AreEqual(1, hung.slot);
            Assert.AreEqual(PlacementCodes.SlotOccupied, rules.TryPlace(Items.Weight4, -0.6f, 0.24f, 0f, out _));
        }
    }
}
