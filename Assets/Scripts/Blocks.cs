using UnityEngine;

namespace GoodEnoughCraft
{
    /// <summary>
    /// Block registry: ids, names, graybox vertex colors, and
    /// intentional dig times. Ids match the Godot original
    /// (scripts/blocks.gd); dig times are Wade's Option B
    /// values (2026-12-17), not Godot parity. Id 0 is air.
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
        public const int HotbarSlots = 10;
        public static readonly byte[] AllPlaceable =
            { Grass, Dirt, Stone, Cobble, Log, Planks, Leaves, Sand,
              Brick, Glass, SnowGrass, Cactus, CoalOre, IronOre,
              GoldOre, Water };
        public static readonly string[] Categories =
            { "All", "Building", "Nature", "Ores", "Decor" };

        public static string Category(byte id)
        {
            switch (id)
            {
                case Stone: case Cobble: case Planks: case Brick:
                    return "Building";
                case Grass: case Dirt: case Log: case Leaves:
                case Sand: case SnowGrass: case Cactus: case Water:
                    return "Nature";
                case CoalOre: case IronOre: case GoldOre:
                    return "Ores";
                case Glass:
                    return "Decor";
                default: return "All";
            }
        }

        public static bool IsPlaceable(byte id) =>
            id >= Grass && id <= Cactus;

        /// <summary>Creative-inventory filter. Search text is
        /// untrusted UI input: trimmed and capped before use.</summary>
        public static System.Collections.Generic.List<byte> Filter(
            string category, string search)
        {
            string q = (search ?? "").Trim();
            if (q.Length > 32) q = q.Substring(0, 32);
            var result = new System.Collections.Generic.List<byte>();
            foreach (byte id in AllPlaceable)
            {
                if (!string.IsNullOrEmpty(category) &&
                    category != "All" && Category(id) != category)
                    continue;
                if (q.Length > 0 &&
                    Name(id).IndexOf(q,
                        System.StringComparison.OrdinalIgnoreCase) < 0 &&
                    Category(id).IndexOf(q,
                        System.StringComparison.OrdinalIgnoreCase) < 0)
                    continue;
                result.Add(id);
            }
            return result;
        }

        /// <summary>Per-profile hotbar assignment (Round A),
        /// validated: invalid/missing entries fall back to the
        /// default block for that slot.</summary>
        public static byte HotbarBlock(GameSettings settings, int slot)
        {
            int i = slot < 0 ? 0 : slot >= HotbarSlots
                ? HotbarSlots - 1 : slot;
            if (settings?.hotbarBlocks != null &&
                i < settings.hotbarBlocks.Count &&
                settings.hotbarBlocks[i] >= Grass &&
                settings.hotbarBlocks[i] <= Cactus)
                return (byte)settings.hotbarBlocks[i];
            return Hotbar[i];
        }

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
                case Water: return new Color(0.20f, 0.43f, 0.78f, 0.80f);
                case CoalOre: return new Color(0.34f, 0.34f, 0.36f);
                case IronOre: return new Color(0.66f, 0.56f, 0.48f);
                case GoldOre: return new Color(0.78f, 0.66f, 0.30f);
                case SnowGrass:
                    return face == 1 ? new Color(0.92f, 0.94f, 0.96f)
                         : face == 2 ? new Color(0.45f, 0.32f, 0.20f)
                         : new Color(0.70f, 0.74f, 0.72f);
                case Glass: return new Color(0.81f, 0.91f, 0.93f, 1f); // atlas alpha governs (Loop 4)
                case Cactus:
                    return face == 0 ? new Color(0.23f, 0.50f, 0.21f)
                                     : new Color(0.30f, 0.58f, 0.26f);
                default: return Color.magenta;
            }
        }

        public static Color HudColor(byte id) => FaceColor(id, 1);

        // Texture atlas: 8x4 tiles of 32px (tools/make_atlas.py,
        // ported from the Godot original's procedural art).
        public const int AtlasCols = 8;
        public const int AtlasRows = 4;

        /// <summary>Atlas tile (col,row from top) for a face kind.</summary>
        public static Vector2Int Tile(byte id, int face)
        {
            switch (id)
            {
                case Grass:
                    return face == 1 ? new Vector2Int(0, 0)
                         : face == 2 ? new Vector2Int(2, 0)
                         : new Vector2Int(1, 0);
                case Dirt: return new Vector2Int(2, 0);
                case Stone: return new Vector2Int(3, 0);
                case Cobble: return new Vector2Int(4, 0);
                case Log:
                    return face == 0 ? new Vector2Int(5, 0)
                                     : new Vector2Int(6, 0);
                case Planks: return new Vector2Int(7, 0);
                case Leaves: return new Vector2Int(0, 1);
                case Sand: return new Vector2Int(1, 1);
                case Brick: return new Vector2Int(2, 1);
                case Glass: return new Vector2Int(3, 1);
                case SnowGrass:
                    return face == 1 ? new Vector2Int(4, 1)
                         : face == 2 ? new Vector2Int(2, 0)
                         : new Vector2Int(5, 1);
                case CoalOre: return new Vector2Int(6, 1);
                case IronOre: return new Vector2Int(7, 1);
                case GoldOre: return new Vector2Int(0, 2);
                case Cactus:
                    return face == 0 ? new Vector2Int(1, 2)
                                     : new Vector2Int(2, 2);
                case Water: return new Vector2Int(3, 2);
                default: return new Vector2Int(3, 0);
            }
        }

        /// <summary>
        /// UV for a tile-local point (0..1, v up). Inset by half a
        /// texel so mip levels don't bleed neighbouring tiles.
        /// </summary>
        public static Vector2 TileUv(Vector2Int tile, float u, float v)
        {
            const float insetU = 0.5f / 256f;
            const float insetV = 0.5f / 128f;
            float x0 = tile.x / (float)AtlasCols + insetU;
            float x1 = (tile.x + 1) / (float)AtlasCols - insetU;
            // Atlas rows count from the top; UV v counts from bottom.
            float y1 = 1f - tile.y / (float)AtlasRows - insetV;
            float y0 = 1f - (tile.y + 1) / (float)AtlasRows + insetV;
            return new Vector2(Mathf.Lerp(x0, x1, u), Mathf.Lerp(y0, y1, v));
        }

        /// <summary>
        /// Intentional dig seconds (Wade 2026-12-17, Option B):
        /// short per-material hold-to-dig times with crack
        /// progress — soft 0.25s, wood 0.4s, stone/cobble/
        /// brick/ore 0.8s, glass 0.15s. Replaces both the old
        /// Godot bare-hand times (stone 7.5s, cobble 10s —
        /// "takes a long time") and creative instant break
        /// ("way too fast and way too aggressive... I want it
        /// to be more intentional"). Water/air: unmineable.
        /// </summary>
        public static float DigSeconds(byte id)
        {
            switch (id)
            {
                case Grass: case Dirt: case Sand:
                case Leaves: case SnowGrass: case Cactus:
                    return 0.25f;
                case Log: case Planks:
                    return 0.4f;
                case Stone: case Cobble: case Brick:
                case CoalOre: case IronOre: case GoldOre:
                    return 0.8f;
                case Glass: return 0.15f;
                default: return float.PositiveInfinity;
            }
        }

        /// <summary>Sound/feel family per block (Godot parity,
        /// blocks.gd MATERIAL_FAMILIES): Minecraft gives each
        /// material its own hit/break/place sounds.</summary>
        public static string MaterialFamily(byte id)
        {
            switch (id)
            {
                case Sand: return "sand";
                case Stone: case Cobble: case Brick:
                case CoalOre: case IronOre: case GoldOre:
                    return "stone";
                case Log: case Planks: return "wood";
                case Leaves: case Cactus: return "plant";
                case Glass: return "glass";
                default: return "earth"; // grass/dirt/snow/water/air
            }
        }

        public static bool IsSolid(byte id) => id != Air && id != Water;

        /// <summary>Opaque blocks hide the faces of their neighbours.</summary>
        public static bool IsOpaque(byte id) =>
            id != Air && id != Water && id != Glass;
    }
}
