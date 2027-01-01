using System.Globalization;
using NUnit.Framework;
using UnityEngine;

namespace Marble.Tests
{
    public class MechanismTests
    {
        GameSession session;

        [TearDown]
        public void TearDown()
        {
            session?.Dispose();
            session = null;
        }

        static string Num(float v) => v.ToString(CultureInfo.InvariantCulture);

        /// <summary>Builds a bench level: a floor, a cup far right and whatever the test adds.</summary>
        GameSession Bench(float spawnX, float spawnY, string extra = "", string inventory = "\"weight1\":2,\"weight2\":2,\"weight4\":2,\"plank\":2")
        {
            string json = "{\"id\":\"T\",\"name\":\"bench\",\"par\":5,\"fixed\":[" +
                "{\"type\":\"spawn\",\"x\":" + Num(spawnX) + ",\"y\":" + Num(spawnY) + "}," +
                "{\"type\":\"wall\",\"x\":0,\"y\":-4.4,\"w\":17.6,\"h\":0.4}," +
                "{\"type\":\"cup\",\"x\":7,\"y\":-3,\"w\":0.9,\"h\":0.5}" + extra +
                "],\"inventory\":{" + inventory + "},\"solution\":[],\"decoys\":[]}";
            session?.Dispose();
            session = new GameSession(LevelLoader.Parse(json));
            return session;
        }

        const string FlatPlate = ",{\"type\":\"plate\",\"id\":\"p\",\"gate\":\"g\",\"x\":0,\"y\":-1,\"w\":3,\"h\":0.2}," +
            "{\"type\":\"gate\",\"id\":\"g\",\"x\":2,\"y\":-0.2,\"w\":0.16,\"h\":1.4}";

        void Place(string item, float x, float y) => Assert.AreEqual(PlacementCodes.Ok, session.Place(item, x, y, 0f, out _), item);

        void Step(int count)
        {
            for (int i = 0; i < count; i++) session.StepOnce(SimClock.Step);
        }

        [Test]
        public void Plate_ClosedAtStepNineOpenAtStepTen()
        {
            Bench(-6f, -3.9f, FlatPlate);
            Place(Items.Weight2, 0f, -0.715f);
            Assert.IsTrue(session.Run());
            var plate = session.Plates[0];
            var gate = GameObject.Find("gate g");
            Step(1);
            Assert.AreEqual(1, plate.HeldSteps, "the resting weight registers on the first step");
            Step(8);
            Assert.IsFalse(plate.IsOpen, "still closed at step 9");
            Assert.IsTrue(gate.activeSelf);
            Step(1);
            Assert.IsTrue(plate.IsOpen, "open at step 10");
            Assert.IsFalse(gate.activeSelf);
        }

        [Test]
        public void Plate_SingleMarbleNeverOpens()
        {
            Bench(0f, -0.675f, FlatPlate);
            session.Run();
            Step(60);
            Assert.AreEqual(1f, session.Plates[0].CurrentMass, 1e-4f);
            Assert.IsFalse(session.Plates[0].IsOpen);
        }

        [Test]
        public void Plate_MarbleAndOneKilogramWeightOpens()
        {
            Bench(-0.5f, -0.675f, FlatPlate);
            Place(Items.Weight1, 0.6f, -0.755f);
            session.Run();
            Step(12);
            Assert.AreEqual(2f, session.Plates[0].CurrentMass, 1e-4f);
            Assert.IsTrue(session.Plates[0].IsOpen);
        }

        [Test]
        public void Goal_FastPassAtOneMetrePerSecondDoesNotSettle()
        {
            Bench(6.4f, -2.75f);
            session.Run();
            var marble = session.Marble;
            marble.GetComponent<Collider2D>().isTrigger = true;
            marble.gravityScale = 0f;
            marble.linearDamping = 0f;
            marble.linearVelocity = Vector2.right;
            int inside = 0;
            for (int i = 0; i < 80 && session.State == GameState.Simulate; i++)
            {
                session.StepOnce(SimClock.Step);
                if (session.Goal.Zone.Contains(marble.position)) inside++;
            }
            Assert.GreaterOrEqual(inside, GoalJudge.RequiredSteps, "the pass really crossed the cup");
            Assert.AreNotEqual(GameState.Win, session.State);
            Assert.Greater(marble.position.x, session.Goal.Zone.xMax);
        }

        [Test]
        public void Goal_RestingMarbleWinsAfterTwentyFiveSteps()
        {
            Bench(7f, -2.775f);
            session.Run();
            Step(24);
            Assert.AreEqual(GameState.Simulate, session.State);
            Step(3);
            Assert.AreEqual(GameState.Win, session.State);
        }

        const string FlatSpring = ",{\"type\":\"spring\",\"x\":0,\"y\":-2,\"angle\":0}";

        [TestCase(3f, -6f, 5.4f)]
        [TestCase(0f, -5f, 4.5f)]
        [TestCase(0f, -12f, 9f)]
        public void Spring_BounceSpeedIsCappedAndTangentKept(float inX, float inY, float outY)
        {
            Bench(0f, -1f, FlatSpring);
            session.Run();
            var marble = session.Marble;
            marble.gravityScale = 0f;
            marble.linearDamping = 0f;
            marble.linearVelocity = new Vector2(inX, inY);
            for (int i = 0; i < 40 && marble.linearVelocity.y <= 0f; i++) session.StepOnce(SimClock.Step);
            Assert.AreEqual(outY, marble.linearVelocity.y, 0.05f);
            Assert.AreEqual(inX, marble.linearVelocity.x, 0.05f);
        }

        const string Beam = ",{\"type\":\"seesaw\",\"id\":\"s\",\"x\":0,\"y\":0,\"w\":3.6}";

        float Settle(string left, float leftArm, string right, float rightArm)
        {
            Bench(-6f, -3.9f, Beam);
            if (left != null) Place(left, -leftArm, -Geometry.SlotDrop);
            if (right != null) Place(right, rightArm, -Geometry.SlotDrop);
            session.Run();
            Step(90);
            return session.Seesaws[0].Angle;
        }

        [Test]
        public void Seesaw_HeavierMomentDropsAndStopsAtLimit()
        {
            Assert.AreEqual(Seesaw.LimitDegrees, Settle(Items.Weight1, 1f, null, 0f), 1f, "left side down");
            Assert.AreEqual(-Seesaw.LimitDegrees, Settle(Items.Weight4, 0.5f, Items.Weight2, 1.5f), 1f, "3 on the right beats 2 on the left");
            Assert.AreEqual(Seesaw.LimitDegrees, Settle(Items.Weight4, 1f, Items.Weight2, 1.5f), 1f, "4 on the left beats 3 on the right");
            Assert.AreEqual(0f, Settle(Items.Weight4, 0.5f, Items.Weight2, 1f), 1f, "equal moments stay level");
        }

        [Test]
        public void Reset_RestoresJointAngleAndVelocities()
        {
            Assert.AreNotEqual(0f, Settle(null, 0f, Items.Weight2, 1f));
            session.ResetToBuild();
            var seesaw = session.Seesaws[0];
            Assert.AreEqual(0f, seesaw.Angle, 1e-3f);
            Assert.AreEqual(0f, seesaw.Joint.jointAngle, 1e-3f);
            Assert.AreEqual(0f, seesaw.Body.angularVelocity, 1e-3f);
            Assert.AreEqual(Vector2.zero, session.Marble.linearVelocity);
            Assert.AreEqual(new Vector2(-6f, -3.9f), session.Marble.position);
            Assert.AreEqual(0, session.Steps);
        }

        [Test]
        public void Plank_FrictionIsPointFour()
        {
            Bench(-6f, -3.9f);
            Place(Items.Plank, 0f, 0f);
            var plank = GameObject.Find("plank 1").GetComponent<Collider2D>();
            Assert.AreEqual(PlacementRules.PlankFriction, plank.sharedMaterial.friction, 1e-4f);
            Assert.AreEqual(0.4f, plank.sharedMaterial.friction, 1e-4f);
        }

        [Test]
        public void Pause_HoldsTheSimulation()
        {
            Bench(0f, 2f);
            session.Run();
            session.Advance(0.1f);
            int taken = session.Steps;
            Assert.That(taken, Is.InRange(4, 5));
            session.Rules.SetPaused(true);
            session.Advance(0.5f);
            Assert.AreEqual(taken, session.Steps);
            session.Rules.SetPaused(false);
            session.Advance(0.1f);
            Assert.Greater(session.Steps, taken);
        }

        [Test]
        public void Fail_RestingMarbleReportsAllAsleep()
        {
            Bench(0f, -3.9f);
            session.RunToEnd();
            Assert.AreEqual(FailReasons.AllAsleep, session.FailReason);
            Assert.Greater(session.Steps, GameSession.SleepSteps);
        }

        [Test]
        public void Fail_LeavingTheFieldReportsOutOfBounds()
        {
            Bench(8.9f, -3.9f);
            session.Run();
            session.Marble.linearVelocity = new Vector2(8f, 0f);
            session.RunToEnd();
            Assert.AreEqual(FailReasons.OutOfBounds, session.FailReason);
        }

        [Test]
        public void Fail_TimesOutAtStepSevenHundredFifty()
        {
            Bench(0f, 2f);
            session.Run();
            session.Marble.gravityScale = 0f;
            session.Marble.linearDamping = 0f;
            session.Marble.sleepMode = RigidbodySleepMode2D.NeverSleep;
            session.RunToEnd();
            Assert.AreEqual(FailReasons.Timeout, session.FailReason);
            Assert.AreEqual(GameSession.TimeoutSteps, session.Steps);
        }
    }
}
