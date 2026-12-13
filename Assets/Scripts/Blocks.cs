using UnityEngine;

namespace GoodEnoughCraft
{
    /// <summary>
    /// Block registry: ids, names, graybox vertex colors, and bare-hand
    /// break times. Ids and break times match the Godot original
    /// (scripts/blocks.gd) so parity checks stay simple. Id 0 is air.
    /// </summary>
    public static class Blocks
    {
        public const byte Air = 0;
        public const byte Grass = 1;
        public const byte Stone = 2;
        public const byte Dirt = 3;
        public const byte Cobble = 4;
        public const byte Log = 5;
        public const byte Planks = 6;
        public const byte Leaves = 7;
        public const byte Sand = 8;
        public const byte Brick = 9;
        public const byte Water = 10;
        public const byte CoalOre = 11;
        public const byte IronOre = 12;
        public const byte GoldOre = 13;
        public const byte SnowGrass = 14;
        public const byte Glass = 15;
        public const byte Cactus = 16;

        public static readonly byte[] Hotbar =
            { Grass, Dirt, Stone, Cobble, Log, Planks, Leaves, Sand, Brick, Glass };

        public static string Name(byte id)
        {
            switch (id)
            {
                case Grass: return "Grass";
                case Stone: return "Stone";
                case Dirt: return "Dirt";
                case Cobble: return "Cobblestone";
                case Log: return "Log";
                case Planks: return "Planks";
                case Leaves: return "Leaves";
                case Sand: return "Sand";
                case Brick: return "Brick";
                case Water: return "Water";
                case CoalOre: return "Coal Ore";
                case IronOre: return "Iron Ore";
                case GoldOre: return "Gold Ore";
                case SnowGrass: return "Snowy Grass";
                case Glass: return "Glass";
                case Cactus: return "Cactus";
                default: return "Air";
            }
        }

        /// <summary>Face 0 = side, 1 = top, 2 = bottom.</summary>
        public static Color FaceColor(byte id, int face)
        {
            switch (id)
            {
                case Grass:
                    return face == 1 ? new Color(0.30f, 0.62f, 0.25f)
                         : face == 2 ? new Color(0.45f, 0.32f, 0.20f)
                         : new Color(0.42f, 0.50f, 0.26f);
                case Stone: return new Color(0.55f, 0.55f, 0.58f);
                case Dirt: return new Color(0.45f, 0.32f, 0.20f);
                case Cobble: return new Color(0.38f, 0.38f, 0.41f);
                case Log:
                    return face == 0 ? new Color(0.38f, 0.27f, 0.14f)
                                     : new Color(0.62f, 0.50f, 0.32f);
                case Planks: return new Color(0.65f, 0.49f, 0.29f);
                case Leaves: return new Color(0.20f, 0.44f, 0.17f);
                case Sand: return new Color(0.82f, 0.71f, 0.46f);
                case Brick: return new Color(0.58f, 0.27f, 0.21f);
                case Water: return new Color(0.20f, 0.43f, 0.78f, 0.65f);
                case CoalOre: return new Color(0.34f, 0.34f, 0.36f);
                case IronOre: return new Color(0.66f, 0.56f, 0.48f);
                case GoldOre: return new Color(0.78f, 0.66f, 0.30f);
                case SnowGrass:
                    return face == 1 ? new Color(0.92f, 0.94f, 0.96f)
                         : face == 2 ? new Color(0.45f, 0.32f, 0.20f)
                         : new Color(0.70f, 0.74f, 0.72f);
                case Glass: return new Color(0.81f, 0.91f, 0.93f, 0.45f);
                case Cactus:
                    return face == 0 ? new Color(0.23f, 0.50f, 0.21f)
                                     : new Color(0.30f, 0.58f, 0.26f);
                default: return Color.magenta;
            }
        }

        public static Color HudColor(byte id) => FaceColor(id, 1);

        /// <summary>Bare-hand break seconds (Godot parity). Water/air: unmineable.</summary>
        public static float BreakSeconds(byte id)
        {
            switch (id)
            {
                case Grass: return 0.9f;
                case Stone: return 7.5f;
                case Dirt: return 0.75f;
                case Cobble: return 10.0f;
                case Log: return 3.0f;
                case Planks: return 3.0f;
                case Leaves: return 0.3f;
                case Sand: return 0.75f;
                case Brick: return 10.0f;
                case CoalOre: return 15.0f;
                case IronOre: return 15.0f;
                case GoldOre: return 15.0f;
                case SnowGrass: return 0.9f;
                case Glass: return 0.45f;
                case Cactus: return 0.6f;
                default: return float.PositiveInfinity;
            }
        }

        public static bool IsSolid(byte id) => id != Air && id != Water;

        /// <summary>Opaque blocks hide the faces of their neighbours.</summary>
        public static bool IsOpaque(byte id) =>
            id != Air && id != Water && id != Glass;
    }
}
