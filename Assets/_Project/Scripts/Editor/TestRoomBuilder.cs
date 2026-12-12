using System.IO;
using Firstgame.Core;
using Firstgame.Enemies;
using Firstgame.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Firstgame.EditorTools
{
    /// <summary>
    /// Menu: Tools > Firstgame > Build Test Room.
    /// Creates the physics layers, a placeholder square sprite, a no-friction material,
    /// the TestRoom scene (blocks, one-way platforms, dummies, projectile shooter) and the Player prefab.
    /// Safe to run again; it rebuilds the scene from scratch.
    /// </summary>
    public static class TestRoomBuilder
    {
        const string ScenePath = "Assets/_Project/Scenes/TestRoom.unity";
        const string TemplateScenePath = "Assets/Scenes/SampleScene.unity";
        const string SpritePath = "Assets/_Project/Art/Placeholder/Square.png";
        const string NoFrictionPath = "Assets/_Project/Art/Placeholder/NoFriction.physicsMaterial2D";
        const string PlayerPrefabPath = "Assets/_Project/Prefabs/Player.prefab";

        const float PlatformThickness = 0.3f;

        static readonly Color SolidColor = new(0.33f, 0.36f, 0.44f);
        static readonly Color PlatformColor = new(0.62f, 0.52f, 0.33f);
        static readonly Color PlayerColor = new(0.88f, 0.92f, 1f);
        static readonly Color DummyColor = new(0.78f, 0.36f, 0.36f);
        static readonly Color SlashColor = new(1f, 1f, 1f, 0.45f);

        [MenuItem("Tools/Firstgame/Build Test Room")]
        public static void Build()
        {
            if (File.Exists(ScenePath) &&
                !EditorUtility.DisplayDialog("Rebuild test room?",
                    $"This overwrites {ScenePath} and {PlayerPrefabPath}.", "Rebuild", "Cancel"))
                return;

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            int groundLayer = EnsureLayer("Ground");
            int oneWayLayer = EnsureLayer("OneWayPlatform");
            int playerLayer = EnsureLayer("Player");
            int enemyLayer = EnsureLayer("Enemy");
            int hazardLayer = EnsureLayer("Hazard");
            if (groundLayer < 0 || oneWayLayer < 0 || playerLayer < 0 || enemyLayer < 0 || hazardLayer < 0) return;

            Sprite square = GetOrCreateSquareSprite();
            PhysicsMaterial2D noFriction = GetOrCreateNoFriction();

            // Start from a copy of the template scene so the URP 2D camera and Global Light 2D come along.
            if (File.Exists(ScenePath)) AssetDatabase.DeleteAsset(ScenePath);
            if (!AssetDatabase.CopyAsset(TemplateScenePath, ScenePath))
            {
                Debug.LogError($"Could not copy {TemplateScenePath}.");
                return;
            }
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            int solidMask = 1 << groundLayer;
            int oneWayMask = 1 << oneWayLayer;
            int enemyMask = 1 << enemyLayer;

            // ----- Level geometry (floor top is y = 0, 1 unit = 1 tile) -----
            Transform level = new GameObject("Level").transform;

            Block(level, "Floor", new Vector2(0f, -1f), new Vector2(64f, 2f), groundLayer, square);
            Block(level, "Ceiling", new Vector2(0f, 25f), new Vector2(64f, 2f), groundLayer, square);
            Block(level, "Wall Left", new Vector2(-31f, 12f), new Vector2(2f, 26f), groundLayer, square);
            Block(level, "Wall Right", new Vector2(31f, 12f), new Vector2(2f, 26f), groundLayer, square);

            // Needs a double jump to get on top (5 high, single jump is 4).
            Block(level, "Tall Block", new Vector2(-10f, 2.5f), new Vector2(3f, 5f), groundLayer, square);
            Block(level, "Step", new Vector2(14f, 0.5f), new Vector2(4f, 1f), groundLayer, square);

            // Wall-jump shaft: walk under the pillar, then wall-jump between it and the right wall.
            Block(level, "Shaft Pillar", new Vector2(25f, 12f), new Vector2(2f, 16f), groundLayer, square);

            // One-way platforms (jump up through them, Down + Jump to drop).
            Platform(level, "Platform A", new Vector2(-4f, 3f), 4f, oneWayLayer, square);
            Platform(level, "Platform B", new Vector2(2f, 6f), 4f, oneWayLayer, square);
            Platform(level, "Platform C", new Vector2(-3f, 9f), 5f, oneWayLayer, square);
            Platform(level, "Platform D", new Vector2(18f, 4f), 4f, oneWayLayer, square);
            Platform(level, "Platform E", new Vector2(-22f, 3.5f), 5f, oneWayLayer, square);

            // ----- Things to hit / dodge -----
            Dummy(square, enemyLayer, new Vector2(6f, 1f));
            Dummy(square, enemyLayer, new Vector2(-3f, 9f + PlatformThickness * 0.5f + 1f));
            Shooter(square, solidMask, new Vector2(-29.4f, 0.9f));

            // ----- Player -----
            GameObject player = BuildPlayer(square, noFriction, playerLayer, solidMask, oneWayMask, enemyMask, new Vector2(-5f, 1f));

            // ----- Camera -----
            Camera cam = Object.FindFirstObjectByType<Camera>();
            if (cam != null)
            {
                cam.orthographic = true;
                cam.orthographicSize = 8f;
                cam.transform.position = new Vector3(-5f, 2.5f, -10f);
                var follow = cam.GetComponent<CameraFollow>();
                if (follow == null) follow = cam.gameObject.AddComponent<CameraFollow>();
                follow.SetTarget(player.transform);
                EditorUtility.SetDirty(follow);
            }

            // Save Player as a prefab (the scene instance stays connected to it).
            PrefabUtility.SaveAsPrefabAssetAndConnect(player, PlayerPrefabPath, InteractionMode.AutomatedAction);
            // Swap the placeholder for the rogue sprite and animations, if the art is in the project.
            RogueArtSetup.ApplyToPlayerPrefab();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(ScenePath, true),
                new EditorBuildSettingsScene(TemplateScenePath, false),
            };

            AssetDatabase.SaveAssets();
            Selection.activeGameObject = player;
            Debug.Log("Test room built: " + ScenePath + ". Press Play to try it.");
        }

        // ---------- Builders ----------

        static GameObject BuildPlayer(Sprite sprite, PhysicsMaterial2D material, int layer,
            int solidMask, int oneWayMask, int enemyMask, Vector2 position)
        {
            var go = new GameObject("Player") { layer = layer };
            go.transform.position = position;

            var rb = go.AddComponent<Rigidbody2D>();
            rb.gravityScale = 0f;
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            var capsule = go.AddComponent<CapsuleCollider2D>();
            capsule.direction = CapsuleDirection2D.Vertical;
            capsule.size = new Vector2(0.75f, 1.8f);
            capsule.sharedMaterial = material;

            GameObject visual = Child(go.transform, "Visual", Vector2.zero, new Vector2(0.75f, 1.8f), sprite, PlayerColor, 2);
            // Small marker so you can see which way the player faces (local to the Visual's scale).
            Child(visual.transform, "Facing Marker", new Vector2(0.3f, 0.22f), new Vector2(0.4f, 0.06f), sprite, new Color(0.15f, 0.15f, 0.2f), 3);

            SpriteRenderer side = Child(go.transform, "Slash Side", Vector2.zero, Vector2.one, sprite, SlashColor, 5).GetComponent<SpriteRenderer>();
            SpriteRenderer up = Child(go.transform, "Slash Up", Vector2.zero, Vector2.one, sprite, SlashColor, 5).GetComponent<SpriteRenderer>();
            SpriteRenderer down = Child(go.transform, "Slash Down", Vector2.zero, Vector2.one, sprite, SlashColor, 5).GetComponent<SpriteRenderer>();
            side.enabled = up.enabled = down.enabled = false;

            go.AddComponent<PlayerInputHandler>();
            var controller = go.AddComponent<PlayerController>();
            var combat = go.AddComponent<PlayerCombat>();
            var health = go.AddComponent<PlayerHealth>();

            var so = new SerializedObject(controller);
            so.FindProperty("visual").objectReferenceValue = visual.transform;
            so.FindProperty("solidLayers").intValue = solidMask;
            so.FindProperty("oneWayLayers").intValue = oneWayMask;
            so.ApplyModifiedPropertiesWithoutUndo();

            so = new SerializedObject(combat);
            so.FindProperty("hittableLayers").intValue = enemyMask;
            so.FindProperty("sideSlash").objectReferenceValue = side;
            so.FindProperty("upSlash").objectReferenceValue = up;
            so.FindProperty("downSlash").objectReferenceValue = down;
            so.ApplyModifiedPropertiesWithoutUndo();

            so = new SerializedObject(health);
            so.FindProperty("bodyRenderer").objectReferenceValue = visual.GetComponent<SpriteRenderer>();
            so.ApplyModifiedPropertiesWithoutUndo();

            return go;
        }

        static void Dummy(Sprite sprite, int layer, Vector2 position)
        {
            var go = new GameObject("Training Dummy") { layer = layer };
            go.transform.position = position;

            var box = go.AddComponent<BoxCollider2D>();
            box.size = new Vector2(1f, 2f);
            box.isTrigger = true; // the player can walk through it

            GameObject bodyGo = Child(go.transform, "Body", Vector2.zero, new Vector2(1f, 2f), sprite, DummyColor, 1);

            var dummy = go.AddComponent<TrainingDummy>();
            var so = new SerializedObject(dummy);
            so.FindProperty("body").objectReferenceValue = bodyGo.GetComponent<SpriteRenderer>();
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void Shooter(Sprite sprite, int solidMask, Vector2 position)
        {
            var go = new GameObject("Projectile Shooter");
            go.transform.position = position;
            Child(go.transform, "Visual", Vector2.zero, new Vector2(0.8f, 0.8f), sprite, new Color(0.9f, 0.3f, 0.2f), 1);

            var shooter = go.AddComponent<ProjectileShooter>();
            var so = new SerializedObject(shooter);
            so.FindProperty("projectileSprite").objectReferenceValue = sprite;
            so.FindProperty("direction").vector2Value = Vector2.right;
            so.FindProperty("solidLayers").intValue = solidMask;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static GameObject Block(Transform parent, string name, Vector2 center, Vector2 size, int layer, Sprite sprite, bool solid = true)
        {
            var go = new GameObject(name) { layer = layer };
            go.transform.SetParent(parent, false);
            go.transform.position = center;
            go.transform.localScale = new Vector3(size.x, size.y, 1f);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = solid ? SolidColor : PlatformColor;

            var box = go.AddComponent<BoxCollider2D>();
            box.size = Vector2.one;
            return go;
        }

        static void Platform(Transform parent, string name, Vector2 center, float width, int layer, Sprite sprite)
        {
            GameObject go = Block(parent, name, center, new Vector2(width, PlatformThickness), layer, sprite, solid: false);
            go.GetComponent<BoxCollider2D>().usedByEffector = true;
            var effector = go.AddComponent<PlatformEffector2D>();
            effector.useOneWay = true;
            effector.surfaceArc = 160f;
        }

        static GameObject Child(Transform parent, string name, Vector2 localPosition, Vector2 localScale,
            Sprite sprite, Color color, int sortingOrder)
        {
            var go = new GameObject(name) { layer = parent.gameObject.layer };
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = new Vector3(localScale.x, localScale.y, 1f);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = color;
            sr.sortingOrder = sortingOrder;
            return go;
        }

        // ---------- Assets & settings ----------

        static int EnsureLayer(string name)
        {
            int existing = LayerMask.NameToLayer(name);
            if (existing >= 0) return existing;

            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            SerializedProperty layers = tagManager.FindProperty("layers");
            for (int i = 6; i < layers.arraySize; i++)
            {
                SerializedProperty layer = layers.GetArrayElementAtIndex(i);
                if (!string.IsNullOrEmpty(layer.stringValue)) continue;
                layer.stringValue = name;
                tagManager.ApplyModifiedPropertiesWithoutUndo();
                return i;
            }

            Debug.LogError($"No free layer slot for '{name}'.");
            return -1;
        }

        static Sprite GetOrCreateSquareSprite()
        {
            if (!File.Exists(SpritePath))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(SpritePath)!);
                var tex = new Texture2D(16, 16, TextureFormat.RGBA32, false);
                var pixels = new Color32[16 * 16];
                for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(255, 255, 255, 255);
                tex.SetPixels32(pixels);
                tex.Apply();
                File.WriteAllBytes(SpritePath, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(SpritePath);
            }

            var importer = (TextureImporter)AssetImporter.GetAtPath(SpritePath);
            if (importer.textureType != TextureImporterType.Sprite || !Mathf.Approximately(importer.spritePixelsPerUnit, 16f))
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 16f; // 16 px = 1 unit = 1 tile
                importer.filterMode = FilterMode.Point;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(SpritePath);
        }

        static PhysicsMaterial2D GetOrCreateNoFriction()
        {
            var material = AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>(NoFrictionPath);
            if (material != null) return material;

            material = new PhysicsMaterial2D("NoFriction") { friction = 0f, bounciness = 0f };
            AssetDatabase.CreateAsset(material, NoFrictionPath);
            return material;
        }
    }
}
