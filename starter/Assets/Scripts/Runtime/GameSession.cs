using System;
using System.Collections.Generic;
using UnityEngine;

namespace Marble
{
    public static class FailReasons
    {
        public const string None = "";
        public const string OutOfBounds = "OUT_OF_BOUNDS";
        public const string AllAsleep = "ALL_ASLEEP";
        public const string Timeout = "TIMEOUT";
    }

    /// <summary>Owns one level attempt: builds the physics world, steps it and decides the outcome.</summary>
    public sealed class GameSession : IDisposable
    {
        public const int TimeoutSteps = 750;
        public const int SleepSteps = 100;
        public const float BoundX = 9.2f;
        public const float BoundBottom = -5.4f;
        public const float BoundTop = 9f;

        readonly List<Rigidbody2D> dynamicBodies = new List<Rigidbody2D>();
        readonly List<BodyTracker> trackers = new List<BodyTracker>();
        readonly Dictionary<string, float> seesawAngles = new Dictionary<string, float>();
        readonly Dictionary<string, GameObject> gates = new Dictionary<string, GameObject>();
        PhysicsMaterial2D woodMaterial, marbleMaterial, weightMaterial, springMaterial;
        GameObject world;
        int asleepSteps;

        public LevelData Level { get; private set; }
        public PlacementRules Rules { get; private set; }
        public SimClock Clock { get; private set; }
        public Rigidbody2D Marble { get; private set; }
        public GoalJudge Goal { get; private set; }
        public List<Seesaw> Seesaws { get; } = new List<Seesaw>();
        public List<PressurePlate> Plates { get; } = new List<PressurePlate>();
        public List<SpringPad> Springs { get; } = new List<SpringPad>();
        public int Steps { get; private set; }
        public string FailReason { get; private set; } = FailReasons.None;

        public GameState State => Rules.State;

        public event Action Bounced;
        public event Action GateOpened;

        public GameSession(LevelData level)
        {
            SimClock.UseScriptedPhysics();
            Level = level;
            Rules = new PlacementRules(level);
            Clock = new SimClock(StepOnce);
            woodMaterial = Material("wood", PlacementRules.PlankFriction, 0f);
            marbleMaterial = Material("glass", 0.4f, 0f);
            weightMaterial = Material("stone", 0.7f, 0f);
            springMaterial = Material("spring", 0f, 0f);
            Rules.FinishBoot();
            Rebuild();
        }

        static PhysicsMaterial2D Material(string name, float friction, float bounciness) =>
            new PhysicsMaterial2D(name) { friction = friction, bounciness = bounciness };

        public string Place(string item, float x, float y, float angle, out Placement placement)
        {
            string code = Rules.TryPlace(item, x, y, angle, out placement);
            if (code == PlacementCodes.Ok) Rebuild();
            return code;
        }

        public string Rotate(int id, float angle)
        {
            string code = Rules.TryRotate(id, angle);
            if (code == PlacementCodes.Ok) Rebuild();
            return code;
        }

        public string Remove(int id)
        {
            string code = Rules.TryRemove(id);
            if (code == PlacementCodes.Ok) Rebuild();
            return code;
        }

        /// <summary>Places every move of a set and returns the first error code, or OK.</summary>
        public string PlaceAll(IEnumerable<MoveDef> moves)
        {
            foreach (var m in moves)
            {
                string code = Place(m.item, m.x, m.y, m.angle, out _);
                if (code != PlacementCodes.Ok) return code;
            }
            return PlacementCodes.Ok;
        }

        public bool Run()
        {
            if (State != GameState.Build) return false;
            Rebuild();
            Rules.Run();
            return true;
        }

        public void ResetToBuild()
        {
            Rules.BackToBuild();
            Rebuild();
        }

        /// <summary>Feeds rendered frame time into the fixed-step clock.</summary>
        public void Advance(float frameDelta)
        {
            if (State == GameState.Simulate && !Rules.Paused) Clock.Advance(frameDelta);
        }

        /// <summary>Runs from Build until the attempt resolves. Returns true on a win.</summary>
        public bool RunToEnd()
        {
            if (State == GameState.Build) Run();
            for (int i = 0; i <= TimeoutSteps && State == GameState.Simulate; i++) StepOnce(SimClock.Step);
            return State == GameState.Win;
        }

        public void StepOnce(float delta)
        {
            if (State != GameState.Simulate) return;
            foreach (var t in trackers) t.Capture();
            Physics2D.Simulate(delta);
            Steps++;
            foreach (var plate in Plates) plate.Evaluate();
            if (Goal.Evaluate(Marble.position, Marble.linearVelocity.magnitude))
            {
                Rules.Resolve(true);
                return;
            }

            bool asleep = true;
            foreach (var body in dynamicBodies)
                if (!body.IsSleeping()) asleep = false;
            asleepSteps = asleep ? asleepSteps + 1 : 0;

            Vector2 p = Marble.position;
            if (Mathf.Abs(p.x) > BoundX || p.y < BoundBottom || p.y > BoundTop) Fail(FailReasons.OutOfBounds);
            else if (asleepSteps > SleepSteps) Fail(FailReasons.AllAsleep);
            else if (Steps >= TimeoutSteps) Fail(FailReasons.Timeout);
        }

        void Fail(string reason)
        {
            FailReason = reason;
            Rules.Resolve(false);
        }

        void Teardown()
        {
            foreach (var seesaw in Seesaws)
                if (seesaw != null && seesaw.Body != null) seesawAngles[seesaw.Id] = seesaw.Angle;
            if (world != null) UnityEngine.Object.DestroyImmediate(world);
            world = null;
            Marble = null;
            Seesaws.Clear();
            Plates.Clear();
            Springs.Clear();
            gates.Clear();
            dynamicBodies.Clear();
            trackers.Clear();
        }

        /// <summary>Destroys and recreates every body in a fixed order, clearing velocities and joint state.</summary>
        public void Rebuild()
        {
            Teardown();
            Steps = 0;
            asleepSteps = 0;
            FailReason = FailReasons.None;
            Clock.Reset();
            world = new GameObject("World " + Level.id);

            foreach (var f in Level.fixedElements) BuildFixed(f);
            foreach (var p in Rules.Placements)
                if (!p.OnSeesaw) BuildItem(p);
            BuildMarble(Level.Find("spawn"));

            foreach (var plate in Plates)
            {
                var current = plate;
                current.Opened += () => OpenGate(current.GateId);
            }
            Goal = new GoalJudge(Level.Find("cup"));
            Physics2D.SyncTransforms();
        }

        void OpenGate(string id)
        {
            if (gates.TryGetValue(id, out var gate)) gate.SetActive(false);
            foreach (var body in dynamicBodies) body.WakeUp();
            GateOpened?.Invoke();
        }

        GameObject Child(string name, float x, float y, float angle)
        {
            var go = new GameObject(name);
            go.transform.SetParent(world.transform, false);
            go.transform.position = new Vector3(x, y, 0f);
            go.transform.rotation = Quaternion.Euler(0f, 0f, angle);
            return go;
        }

        static BoxCollider2D Solid(GameObject go, Vector2 size, PhysicsMaterial2D material)
        {
            var box = go.AddComponent<BoxCollider2D>();
            box.size = size;
            box.sharedMaterial = material;
            return box;
        }

        void BuildFixed(FixedDef f)
        {
            var size = new Vector2(f.w, f.h);
            switch (f.type)
            {
                case "wall":
                {
                    var go = Child("wall", f.x, f.y, f.angle);
                    Solid(go, size, woodMaterial);
                    Art.Attach(go.transform, "stone", size, Vector2.zero, 1);
                    break;
                }
                case "gate":
                {
                    var go = Child("gate " + f.id, f.x, f.y, f.angle);
                    Solid(go, size, woodMaterial);
                    Art.Attach(go.transform, "gate", size, Vector2.zero, 3);
                    gates[f.id] = go;
                    break;
                }
                case "plate":
                {
                    var go = Child("plate " + f.id, f.x, f.y, f.angle);
                    Solid(go, size, woodMaterial);
                    var plate = go.AddComponent<PressurePlate>();
                    plate.Configure(f);
                    Art.Attach(go.transform, "plate", size, Vector2.zero, 2);
                    Plates.Add(plate);
                    break;
                }
                case "spring":
                    BuildSpring(f.x, f.y, f.angle);
                    break;
                case "cup":
                {
                    var go = Child("cup", 0f, 0f, 0f);
                    foreach (var part in Geometry.CupParts(f))
                    {
                        var box = Solid(go, part.size, woodMaterial);
                        box.offset = part.center;
                        Art.Attach(go.transform, "clay", part.size, part.center, 6);
                    }
                    break;
                }
                case "seesaw":
                {
                    var go = Child("seesaw " + f.id, f.x, f.y, 0f);
                    seesawAngles.TryGetValue(f.id ?? "", out float previous);
                    var seesaw = go.AddComponent<Seesaw>();
                    seesaw.Build(f, Rules.Placements, previous, woodMaterial);
                    Seesaws.Add(seesaw);
                    if (seesaw.Body != null) dynamicBodies.Add(seesaw.Body);
                    var post = Child("post", f.x, f.y - 0.22f, 0f);
                    Art.Attach(post.transform, "post", new Vector2(0.34f, 0.34f), Vector2.zero, 2);
                    break;
                }
                case "pot":
                {
                    var go = Child("pot", f.x, f.y, 0f);
                    Art.Attach(go.transform, "pot", new Vector2(0.9f, 1.1f), Vector2.zero, 0);
                    break;
                }
            }
        }

        void BuildSpring(float x, float y, float angle)
        {
            var go = Child("spring", x, y, angle);
            Vector2 size = Items.Size(Items.Spring);
            Solid(go, size, springMaterial);
            var spring = go.AddComponent<SpringPad>();
            spring.Bounced += () => Bounced?.Invoke();
            Art.Attach(go.transform, "spring", size, Vector2.zero, 3);
            Springs.Add(spring);
        }

        void BuildItem(Placement p)
        {
            Vector2 size = Items.Size(p.item);
            if (p.item == Items.Spring)
            {
                BuildSpring(p.x, p.y, p.angle);
                return;
            }
            var go = Child(p.item + " " + p.id, p.x, p.y, p.angle);
            if (p.item == Items.Plank)
            {
                Solid(go, size, woodMaterial);
                Art.Attach(go.transform, "plank", size, Vector2.zero, 3);
                return;
            }
            var body = go.AddComponent<Rigidbody2D>();
            Solid(go, size, weightMaterial);
            body.mass = Items.Mass(p.item);
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            Track(go, body);
            Art.Attach(go.transform, p.item, size, Vector2.zero, 5);
        }

        void BuildMarble(FixedDef spawn)
        {
            var go = Child("marble", spawn.x, spawn.y, 0f);
            Marble = go.AddComponent<Rigidbody2D>();
            var circle = go.AddComponent<CircleCollider2D>();
            circle.radius = Geometry.MarbleRadius;
            circle.sharedMaterial = marbleMaterial;
            Marble.mass = 1f;
            Marble.angularDamping = 0.4f;
            Marble.linearDamping = 0.05f;
            Marble.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            Track(go, Marble);
            Art.Attach(go.transform, "marble", Vector2.one * (Geometry.MarbleRadius * 2f), Vector2.zero, 8);
        }

        void Track(GameObject go, Rigidbody2D body)
        {
            var tracker = go.AddComponent<BodyTracker>();
            tracker.Body = body;
            trackers.Add(tracker);
            dynamicBodies.Add(body);
        }

        public void Dispose()
        {
            Teardown();
            foreach (var m in new[] { woodMaterial, marbleMaterial, weightMaterial, springMaterial })
                if (m != null) UnityEngine.Object.DestroyImmediate(m);
        }
    }
}
