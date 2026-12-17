using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Firstgame.EditorTools
{
    /// <summary>
    /// Loads sprites from the "Cave Platformer Tileset" Asset Store pack (kept out of git on
    /// purpose: import it from My Assets on each machine) and our own small UI/pickup art,
    /// setting pixel-art import settings the first time. Indices below match the pack's
    /// "Individual PNG files" folder.
    /// </summary>
    public static class PackArt
    {
        public const string PackRoot = "Assets/Cave Platformer Tileset";
        const string Individual = PackRoot + "/Individual PNG files";
        const string Layers = PackRoot + "/Example stage layers";
        const string OwnArt = "Assets/_Project/Art";

        const float PPU = 16f;
        static readonly Vector2 BottomCenter = new(0.5f, 0f);
        static readonly Vector2 Center = new(0.5f, 0.5f);

        public static bool PackInstalled => Directory.Exists(PackRoot);

        // ---------- Parallax ("b" = the blue colour set) ----------
        public static Sprite Layer(string fileName) => Load($"{Layers}/{fileName}.png", Center, fullRect: true, repeat: true);

        // ---------- Scorpion (16 x 16): 0-5 idle, 6-9 walk, 10-14 attack, 15-17 hurt, 18-24 death ----------
        public static Sprite[] Scorpion(string color, int from, int to) =>
            Range(from, to).Select(i => Load($"{Individual}/Monster/scorpion-{color}/scorpion-{color}-{i}.png", BottomCenter)).ToArray();

        // ---------- objects_misc_animated (1-based): 1-7 white spikes, 8-14 bloody, 15-21 blue,
        // 22-27 campfire, 28-33 brown chest, 34-39 gold, 40-45 red, 46-51 blue ----------
        public static Sprite[] Animated(int from, int to) =>
            Range(from, to).Select(i => Load($"{Individual}/Tileset/objects_misc_animated/object_misc_animated_{i}.png", BottomCenter)).ToArray();

        // ---------- Big chest (32 x 16): 0-6 brown, 7-13 gold, 14-20 red, 21-27 blue ----------
        public static Sprite[] BigChest(int from, int to) =>
            Range(from, to).Select(i => Load($"{Individual}/Tileset/objects_bigchest_animated/objects_bigchest_animated_{i}.png", BottomCenter)).ToArray();

        // ---------- objects_misc: 0-3 crates, 4-5 broken crates, 6-9 chests, 12-14 ladders,
        // 15 white spikes, 16 blue spikes, 17 bloody spikes ----------
        public static Sprite Misc(int index) => Load($"{Individual}/Tileset/object_misc/objects_misc_{index}.png", BottomCenter);

        // ---------- bg_objects (1-based, two digits): 1-5 blue rocks, 6-10 grey rocks,
        // 11-15 blue plants, 16-20 grey plants ----------
        public static Sprite BgObject(int index) => Load($"{Individual}/Tileset/bg_objects/bg_objects_{index:00}.png", BottomCenter);

        // ---------- Our own art (in git) ----------
        public static Sprite Own(string relativePath, bool bottom = false) => Load($"{OwnArt}/{relativePath}", bottom ? BottomCenter : Center);

        static int[] Range(int from, int to) => Enumerable.Range(from, to - from + 1).ToArray();

        static Sprite Load(string path, Vector2 pivot, bool fullRect = false, bool repeat = false)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                Debug.LogError("Sprite not found: " + path);
                return null;
            }

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            bool needsImport = importer.textureType != TextureImporterType.Sprite
                               || importer.spriteImportMode != SpriteImportMode.Single
                               || !Mathf.Approximately(importer.spritePixelsPerUnit, PPU)
                               || importer.filterMode != FilterMode.Point
                               || importer.textureCompression != TextureImporterCompression.Uncompressed
                               || importer.mipmapEnabled
                               || settings.spriteAlignment != (int)SpriteAlignment.Custom
                               || settings.spritePivot != pivot
                               || (fullRect && settings.spriteMeshType != SpriteMeshType.FullRect)
                               || (repeat && importer.wrapMode != TextureWrapMode.Repeat);
            if (needsImport)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = PPU;
                importer.filterMode = FilterMode.Point;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                if (repeat) importer.wrapMode = TextureWrapMode.Repeat;

                importer.ReadTextureSettings(settings);
                settings.spriteAlignment = (int)SpriteAlignment.Custom;
                settings.spritePivot = pivot;
                if (fullRect) settings.spriteMeshType = SpriteMeshType.FullRect;
                importer.SetTextureSettings(settings);
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
    }
}
