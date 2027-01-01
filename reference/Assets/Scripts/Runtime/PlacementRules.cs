using System.Collections.Generic;
using UnityEngine;

namespace Marble
{
    public enum GameState { Boot, Build, Simulate, Win, Fail }

    public static class PlacementCodes
    {
        public const string Ok = "OK";
        public const string NotInBuild = "NOT_IN_BUILD";
        public const string UnknownItem = "UNKNOWN_ITEM";
        public const string InventoryEmpty = "INVENTORY_EMPTY";
        public const string OverlapFixed = "OVERLAP_FIXED";
        public const string OverlapItem = "OVERLAP_ITEM";
        public const string OutOfBounds = "OUT_OF_BOUNDS";
        public const string SlotOccupied = "SLOT_OCCUPIED";
        public const string NotFound = "NOT_FOUND";
    }

    public sealed class Placement
    {
        public int id;
        public string item;
        public float x, y, angle;
        /// <summary>Set when a weight hangs in a seesaw slot.</summary>
        public string seesawId;
        public int side;
        public int slot;

        public bool OnSeesaw => seesawId != null;
    }

    /// <summary>State machine Boot -> Build -> Simulate -> Win | Fail -> Build, plus placement validation.</summary>
    public sealed class PlacementRules
    {
        public const float AngleStep = 15f;
        public const float PlankFriction = 0.4f;
        public const float SlotSnapRadius = 0.3f;

        readonly LevelData level;
        readonly List<Placement> placements = new List<Placement>();
        int nextId = 1;

        public GameState State { get; private set; } = GameState.Boot;
        public bool Paused { get; private set; }
        public IReadOnlyList<Placement> Placements => placements;

        public PlacementRules(LevelData level) => this.level = level;

        public static float SnapAngle(float degrees)
        {
            float snapped = Mathf.Round(degrees / AngleStep) * AngleStep;
            snapped = Mathf.Repeat(snapped + 180f, 360f) - 180f;
            return snapped;
        }

        public bool FinishBoot() => Move(GameState.Boot, GameState.Build);

        public bool Run()
        {
            Paused = false;
            return Move(GameState.Build, GameState.Simulate);
        }

        public bool Resolve(bool win)
        {
            Paused = false;
            return Move(GameState.Simulate, win ? GameState.Win : GameState.Fail);
        }

        public bool BackToBuild()
        {
            if (State == GameState.Boot) return false;
            Paused = false;
            State = GameState.Build;
            return true;
        }

        public bool SetPaused(bool paused)
        {
            if (State != GameState.Simulate) return false;
            Paused = paused;
            return true;
        }

        bool Move(GameState from, GameState to)
        {
            if (State != from) return false;
            State = to;
            return true;
        }

        public int Remaining(string item)
        {
            level.inventory.TryGetValue(item, out int total);
            foreach (var p in placements)
                if (p.item == item) total--;
            return total;
        }

        /// <summary>Validates a placement without committing it. The candidate carries the snapped pose.</summary>
        public string Probe(string item, float x, float y, float angle, out Placement candidate)
        {
            candidate = null;
            if (State != GameState.Build) return PlacementCodes.NotInBuild;
            if (!Items.IsKnown(item)) return PlacementCodes.UnknownItem;
            if (Remaining(item) <= 0) return PlacementCodes.InventoryEmpty;

            candidate = new Placement { item = item, x = x, y = y, angle = SnapAngle(angle) };
            return Validate(candidate, null);
        }

        public string TryPlace(string item, float x, float y, float angle, out Placement placement)
        {
            placement = null;
            string code = Probe(item, x, y, angle, out var candidate);
            if (code != PlacementCodes.Ok) return code;
            candidate.id = nextId++;
            placements.Add(candidate);
            placement = candidate;
            return PlacementCodes.Ok;
        }

        public string TryRotate(int id, float angle)
        {
            if (State != GameState.Build) return PlacementCodes.NotInBuild;
            var target = Get(id);
            if (target == null) return PlacementCodes.NotFound;
            if (target.OnSeesaw) return PlacementCodes.Ok;
            var candidate = new Placement { item = target.item, x = target.x, y = target.y, angle = SnapAngle(angle) };
            string code = Validate(candidate, target);
            if (code == PlacementCodes.Ok) target.angle = candidate.angle;
            return code;
        }

        public string TryRemove(int id)
        {
            if (State != GameState.Build) return PlacementCodes.NotInBuild;
            var target = Get(id);
            if (target == null) return PlacementCodes.NotFound;
            placements.Remove(target);
            return PlacementCodes.Ok;
        }

        public void Clear()
        {
            if (State != GameState.Build) return;
            placements.Clear();
            nextId = 1;
        }

        public Placement Get(int id)
        {
            foreach (var p in placements)
                if (p.id == id) return p;
            return null;
        }

        string Validate(Placement c, Placement self)
        {
            if (Mathf.Abs(c.x) > LevelLoader.MaxX || Mathf.Abs(c.y) > LevelLoader.MaxY) return PlacementCodes.OutOfBounds;

            if (Items.IsWeight(c.item) && TrySnapToSlot(c))
            {
                foreach (var p in placements)
                    if (p != self && p.seesawId == c.seesawId && p.side == c.side && p.slot == c.slot)
                        return PlacementCodes.SlotOccupied;
                return PlacementCodes.Ok;
            }

            var box = new Box(new Vector2(c.x, c.y), Items.Size(c.item), c.angle);
            foreach (var f in level.fixedElements)
                foreach (var solid in Geometry.Solids(f))
                    if (box.Overlaps(solid)) return PlacementCodes.OverlapFixed;

            foreach (var p in placements)
            {
                if (p == self || p.OnSeesaw) continue;
                if (box.Overlaps(new Box(new Vector2(p.x, p.y), Items.Size(p.item), p.angle))) return PlacementCodes.OverlapItem;
            }
            return PlacementCodes.Ok;
        }

        bool TrySnapToSlot(Placement c)
        {
            float best = SlotSnapRadius;
            bool found = false;
            Vector2 at = new Vector2(c.x, c.y);
            foreach (var f in level.fixedElements)
            {
                if (f.type != "seesaw") continue;
                for (int side = -1; side <= 1; side += 2)
                    for (int slot = 0; slot < Geometry.SlotArms.Length; slot++)
                    {
                        Vector2 position = Geometry.SlotPosition(f, side, slot);
                        float distance = Vector2.Distance(at, position);
                        if (distance > best) continue;
                        best = distance;
                        found = true;
                        c.seesawId = f.id;
                        c.side = side;
                        c.slot = slot;
                    }
            }
            if (!found) return false;
            foreach (var f in level.fixedElements)
                if (f.type == "seesaw" && f.id == c.seesawId)
                {
                    Vector2 snapped = Geometry.SlotPosition(f, c.side, c.slot);
                    c.x = snapped.x;
                    c.y = snapped.y;
                    c.angle = 0f;
                }
            return true;
        }
    }
}
