using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Tilemaps;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Firstgame.EditorTools
{
    /// <summary>
    /// Menu: Tools > Firstgame > Setup Stone Tileset.
    /// Slices Tiles_Stone.png into 16 x 16 sprites, makes a Tile asset per sprite, two Rule Tiles
    /// (Stone: auto-connecting edges and corners; Planks: one-way platform ends) and a Tile Palette.
    /// Safe to run again: existing assets are updated in place, so painted tilemaps keep working.
    /// TestRoomBuilder calls this too.
    /// </summary>
    public static class TilesetSetup
    {
        const string Folder = "Assets/_Project/Art/Tiles/Stone";
        const string SheetPath = Folder + "/Tiles_Stone.png";
        const string TilesFolder = Folder + "/Tiles";
        public const string StoneRulePath = Folder + "/Stone.asset";
        public const string PlanksRulePath = Folder + "/Planks.asset";
        const string PaletteName = "Stone Palette";
        const string PalettePath = Folder + "/" + PaletteName + ".prefab";
        const int TileSize = 16;

        // Sheet layout, top row first (must match the PNG).
        static readonly string[,] Layout =
        {
            { "TL", "T", "TR", "ITL", "ITR", "PL" },
            { "L", "C", "R", "IBL", "IBR", "PM" },
            { "BL", "B", "BR", "C2", "P1", "PR" },
        };

        static bool IsPlank(string name) => name.StartsWith("P");

        [MenuItem("Tools/Firstgame/Setup Stone Tileset")]
        public static void SetupFromMenu()
        {
            if (Setup())
                Debug.Log($"Stone tileset ready: {StoneRulePath}, {PlanksRulePath} and {PalettePath} (Window > 2D > Tile Palette).");
        }

        /// <summary>Returns false (and logs why) if the sheet is missing.</summary>
        public static bool Setup()
        {
            if (!File.Exists(SheetPath))
            {
                Debug.LogError("Tileset sheet not found: " + SheetPath);
                return false;
            }

            Dictionary<string, Sprite> sprites = SliceSheet();
            Directory.CreateDirectory(TilesFolder);

            var tiles = new Dictionary<string, Tile>();
            foreach (var pair in sprites)
                tiles[pair.Key] = GetOrCreateTile(pair.Key, pair.Value);

            RuleTile stone = BuildStoneRule(sprites);
            RuleTile planks = BuildPlanksRule(sprites);
            BuildPalette(stone, planks, tiles);

            AssetDatabase.SaveAssets();
            return true;
        }

        public static RuleTile LoadStone() => AssetDatabase.LoadAssetAtPath<RuleTile>(StoneRulePath);
        public static RuleTile LoadPlanks() => AssetDatabase.LoadAssetAtPath<RuleTile>(PlanksRulePath);

        // ---------- Sprites ----------

        static Dictionary<string, Sprite> SliceSheet()
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(SheetPath);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = TileSize; // 16 px = 1 unit = 1 tile
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteGenerateFallbackPhysicsShape = true; // planks collide with their opaque strip only
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();

            var factory = new SpriteDataProviderFactories();
            factory.Init();
            ISpriteEditorDataProvider provider = factory.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();

            // Keep existing sprite IDs (matched by name) so tiles that use them stay linked.
            Dictionary<string, SpriteRect> existing = provider.GetSpriteRects().ToDictionary(r => r.name);
            int rows = Layout.GetLength(0), cols = Layout.GetLength(1);
            var rects = new List<SpriteRect>();
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    string name = "Stone_" + Layout[r, c];
                    SpriteRect rect = existing.TryGetValue(name, out SpriteRect old) ? old : new SpriteRect { name = name, spriteID = GUID.Generate() };
                    // Sprite rects are measured from the bottom-left of the texture.
                    rect.rect = new Rect(c * TileSize, (rows - 1 - r) * TileSize, TileSize, TileSize);
                    rect.alignment = SpriteAlignment.Center;
                    rect.pivot = new Vector2(0.5f, 0.5f);
                    rect.border = Vector4.zero;
                    rects.Add(rect);
                }
            }
            provider.SetSpriteRects(rects.ToArray());

            var names = provider.GetDataProvider<ISpriteNameFileIdDataProvider>();
            names?.SetNameFileIdPairs(rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)));

            provider.Apply();
            importer.SaveAndReimport();

            return AssetDatabase.LoadAllAssetsAtPath(SheetPath).OfType<Sprite>()
                .ToDictionary(s => s.name.Substring("Stone_".Length));
        }

        static Tile GetOrCreateTile(string name, Sprite sprite)
        {
            string path = $"{TilesFolder}/Stone_{name}.asset";
            var tile = AssetDatabase.LoadAssetAtPath<Tile>(path);
            bool isNew = tile == null;
            if (isNew) tile = ScriptableObject.CreateInstance<Tile>();
            tile.sprite = sprite;
            tile.colliderType = IsPlank(name) ? Tile.ColliderType.Sprite : Tile.ColliderType.Grid;
            if (isNew) AssetDatabase.CreateAsset(tile, path);
            else EditorUtility.SetDirty(tile);
            return tile;
        }

        // ---------- Rule Tiles ----------

        const int This = RuleTile.TilingRuleOutput.Neighbor.This;
        const int NotThis = RuleTile.TilingRuleOutput.Neighbor.NotThis;
        static readonly Vector3Int Up = new(0, 1, 0), Down = new(0, -1, 0), Left = new(-1, 0, 0), Right = new(1, 0, 0);
        static readonly Vector3Int UpLeft = new(-1, 1, 0), UpRight = new(1, 1, 0), DownLeft = new(-1, -1, 0), DownRight = new(1, -1, 0);

        static RuleTile.TilingRule Rule(Tile.ColliderType collider, Sprite[] output, params (Vector3Int pos, int rule)[] neighbors)
        {
            var rule = new RuleTile.TilingRule
            {
                m_Sprites = output,
                m_Output = output.Length > 1 ? RuleTile.TilingRuleOutput.OutputSprite.Random : RuleTile.TilingRuleOutput.OutputSprite.Single,
                m_ColliderType = collider,
            };
            rule.m_Neighbors.Clear();
            rule.m_NeighborPositions.Clear(); // the default list has all 8 positions; "don't care" means left out
            foreach (var (pos, value) in neighbors)
            {
                rule.m_NeighborPositions.Add(pos);
                rule.m_Neighbors.Add(value);
            }
            return rule;
        }

        /// <summary>
        /// The first matching rule wins, so exposed tops come first (a one-tile-thick slab shows
        /// its top lip), then bottoms, sides, inner corners, and finally the plain fill.
        /// </summary>
        static RuleTile BuildStoneRule(Dictionary<string, Sprite> s)
        {
            RuleTile tile = GetOrCreateRuleTile(StoneRulePath);
            var grid = Tile.ColliderType.Grid;
            Sprite[] One(string n) => new[] { s[n] };

            tile.m_DefaultSprite = s["C"];
            tile.m_DefaultColliderType = grid;
            tile.m_TilingRules = new List<RuleTile.TilingRule>
            {
                Rule(grid, One("TL"), (Up, NotThis), (Left, NotThis)),
                Rule(grid, One("TR"), (Up, NotThis), (Right, NotThis)),
                Rule(grid, One("T"), (Up, NotThis)),
                Rule(grid, One("BL"), (Down, NotThis), (Left, NotThis)),
                Rule(grid, One("BR"), (Down, NotThis), (Right, NotThis)),
                Rule(grid, One("B"), (Down, NotThis)),
                Rule(grid, One("L"), (Left, NotThis)),
                Rule(grid, One("R"), (Right, NotThis)),
                // From here all four sides are stone; check the diagonals for inner corners.
                Rule(grid, One("ITL"), (UpLeft, NotThis)),
                Rule(grid, One("ITR"), (UpRight, NotThis)),
                Rule(grid, One("IBL"), (DownLeft, NotThis)),
                Rule(grid, One("IBR"), (DownRight, NotThis)),
                // Plain fill, with the cracked brick mixed in now and then.
                Rule(grid, new[] { s["C"], s["C"], s["C"], s["C"], s["C2"] }),
            };
            EditorUtility.SetDirty(tile);
            return tile;
        }

        static RuleTile BuildPlanksRule(Dictionary<string, Sprite> s)
        {
            RuleTile tile = GetOrCreateRuleTile(PlanksRulePath);
            var shape = Tile.ColliderType.Sprite; // collide with the 5 px plank only, not the whole cell

            tile.m_DefaultSprite = s["P1"];
            tile.m_DefaultColliderType = shape;
            tile.m_TilingRules = new List<RuleTile.TilingRule>
            {
                Rule(shape, new[] { s["PM"] }, (Left, This), (Right, This)),
                Rule(shape, new[] { s["PL"] }, (Left, NotThis), (Right, This)),
                Rule(shape, new[] { s["PR"] }, (Left, This), (Right, NotThis)),
                Rule(shape, new[] { s["P1"] }),
            };
            EditorUtility.SetDirty(tile);
            return tile;
        }

        static RuleTile GetOrCreateRuleTile(string path)
        {
            var tile = AssetDatabase.LoadAssetAtPath<RuleTile>(path);
            if (tile != null) return tile;
            tile = ScriptableObject.CreateInstance<RuleTile>();
            AssetDatabase.CreateAsset(tile, path);
            return tile;
        }

        // ---------- Palette ----------

        /// <summary>The two Rule Tiles on the top row, the individual tiles below in sheet layout.</summary>
        static void BuildPalette(RuleTile stone, RuleTile planks, Dictionary<string, Tile> tiles)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PalettePath) == null)
            {
                GridPaletteUtility.CreateNewPalette(Folder, PaletteName,
                    GridLayout.CellLayout.Rectangle, GridPalette.CellSizing.Automatic, new Vector3(1f, 1f, 0f),
                    GridLayout.CellSwizzle.XYZ, TransparencySortMode.Default, new Vector3(0f, 0f, 1f));
            }

            GameObject root = PrefabUtility.LoadPrefabContents(PalettePath);
            try
            {
                Tilemap map = root.GetComponentInChildren<Tilemap>();
                map.ClearAllTiles();
                map.SetTile(new Vector3Int(0, 1, 0), stone);
                map.SetTile(new Vector3Int(2, 1, 0), planks);
                int rows = Layout.GetLength(0), cols = Layout.GetLength(1);
                for (int r = 0; r < rows; r++)
                    for (int c = 0; c < cols; c++)
                        map.SetTile(new Vector3Int(c, -1 - r, 0), tiles[Layout[r, c]]);
                PrefabUtility.SaveAsPrefabAsset(root, PalettePath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }
}
