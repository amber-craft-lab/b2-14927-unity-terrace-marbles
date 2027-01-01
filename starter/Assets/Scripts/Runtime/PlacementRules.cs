using System.Collections.Generic;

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
        public const string NotImplemented = "NOT_IMPLEMENTED";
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

    /// <summary>TODO: state machine Boot -> Build -> Simulate -> Win | Fail -> Build, plus placement validation.</summary>
    public sealed class PlacementRules
    {
        public const float AngleStep = 15f;
        public const float PlankFriction = 0.4f;
        public const float SlotSnapRadius = 0.3f;

        readonly List<Placement> placements = new List<Placement>();

        public GameState State { get; private set; } = GameState.Boot;
        public bool Paused { get; private set; }
        public IReadOnlyList<Placement> Placements => placements;

        public PlacementRules(LevelData level) { }

        public static float SnapAngle(float degrees) => degrees;

        public bool FinishBoot() => false;

        public bool Run() => false;

        public bool Resolve(bool win) => false;

        public bool BackToBuild() => false;

        public bool SetPaused(bool paused) => false;

        public int Remaining(string item) => 0;

        public string Probe(string item, float x, float y, float angle, out Placement candidate)
        {
            candidate = new Placement { item = item, x = x, y = y, angle = angle };
            return PlacementCodes.NotImplemented;
        }

        public string TryPlace(string item, float x, float y, float angle, out Placement placement)
        {
            placement = null;
            return PlacementCodes.NotImplemented;
        }

        public string TryRotate(int id, float angle) => PlacementCodes.NotImplemented;

        public string TryRemove(int id) => PlacementCodes.NotImplemented;

        public void Clear() { }

        public Placement Get(int id) => null;
    }
}
