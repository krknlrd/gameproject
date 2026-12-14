using System.IO;
using Firstgame.Core;
using Firstgame.Enemies;
using Firstgame.Player;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Firstgame.EditorTools
{
    /// <summary>
    /// Menu: Tools > Firstgame > Build Test Room.
    /// Creates the physics layers, a placeholder square sprite, a no-friction material,
    /// the TestRoom scene and the Player prefab. The scene has two rooms joined by a doorway:
    /// Room A (test room: blocks, one-way planks, dummies, projectile shooter) and Room B (an empty
    /// arena for enemies), each with its own Cinemachine camera kept inside the room.
    /// Safe to run again; it rebuilds the scene from scratch.
    /// </summary>
    public static class TestRoomBuilder
    {
        const string ScenePath = "Assets/_Project/Scenes/TestRoom.unity";
        const string TemplateScenePath = "Assets/Scenes/SampleScene.unity";
        const string SpritePath = "Assets/_Project/Art/Placeholder/Square.png";
        const string NoFrictionPath = "Assets/_Project/Art/Placeholder/NoFriction.physicsMaterial2D";
        const string PlayerPrefabPath = "Assets/_Project/Prefabs/Player.prefab";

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
            if (!TilesetSetup.Setup()) return;
            RuleTile stone = TilesetSetup.LoadStone();
            RuleTile planks = TilesetSetup.LoadPlanks();

            // Start from a copy of the template scene so the URP 2D camera and Global Light 2D come along.
            // Open the template and save it over TestRoom. Overwriting (instead of deleting and
            // copying) keeps the scene's GUID, so Build Settings and references stay valid.
            if (!File.Exists(TemplateScenePath))
            {
                Debug.LogError($"Template scene not found: {TemplateScenePath}.");
                return;
            }
            var scene = EditorSceneManager.OpenScene(TemplateScenePath, OpenSceneMode.Single);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
            {
                Debug.LogError($"Could not save {ScenePath}.");
                return;
            }

            int solidMask = 1 << groundLayer;
            int oneWayMask = 1 << oneWayLayer;
            int enemyMask = 1 << enemyLayer;

            // ----- Level geometry (floor top is y = 0, 1 unit = 1 tile = 16 px) -----
            // Paint more with Window > 2D > Tile Palette ("Stone Palette"): the Stone rule tile on
            // the Solid tilemap, the Planks rule tile on the Platforms tilemap.
            var grid = new GameObject("Level", typeof(Grid)).transform;
            Tilemap solid = CreateTilemap(grid, "Solid", groundLayer, oneWay: false);
            Tilemap platforms = CreateTilemap(grid, "Platforms", oneWayLayer, oneWay: true);

            // Rectangles are (left, bottom, width, height) in cells.
            // Floors are 5 tiles deep and the room bounds include them: the camera can't go below a
            // room's bounds, so a deep floor lets it sit lower, keeping the player about a quarter of
            // the way up the screen instead of pinned to the bottom edge.
            // Room A: x -32..32, y -5..26.
            Fill(solid, stone, -32, -5, 64, 5);  // floor
            Fill(solid, stone, -32, 24, 64, 2);  // ceiling
            Fill(solid, stone, -32, 0, 2, 24);   // left wall
            Fill(solid, stone, 30, 4, 2, 26);    // wall shared with Room B (up to its ceiling); the 4-tile gap below is the doorway
            Fill(solid, stone, -12, 0, 3, 5);    // tall block: needs a double jump (5 high, single jump is 4)
            Fill(solid, stone, 12, 0, 4, 1);     // step
            Fill(solid, stone, 24, 4, 2, 16);    // wall-jump shaft: walk under the pillar, then wall-jump up

            // One-way planks (jump up through them, Down + Jump to drop): left, top surface, width.
            Plank(platforms, planks, -6, 3, 4);
            Plank(platforms, planks, 0, 6, 4);
            Plank(platforms, planks, -5, 9, 5);
            Plank(platforms, planks, 16, 4, 4);
            Plank(platforms, planks, -25, 3, 5);

            // Room B (arena): x 30..80, y -5..30, through the doorway at the bottom of Room A's right wall.
            Fill(solid, stone, 32, -5, 48, 5);   // floor
            Fill(solid, stone, 32, 28, 48, 2);   // ceiling (taller than Room A, so the camera also moves vertically)
            Fill(solid, stone, 78, 0, 2, 28);    // right wall
            Fill(solid, stone, 68, 0, 10, 3);    // raised ledge on the right (3 high: one jump)
            Plank(platforms, planks, 36, 4, 5);
            Plank(platforms, planks, 46, 7, 6);
            Plank(platforms, planks, 40, 11, 4);
            Plank(platforms, planks, 62, 6, 4);

            // ----- Things to hit / dodge -----
            Dummy(square, enemyLayer, new Vector2(6f, 1f));
            Dummy(square, enemyLayer, new Vector2(-3f, 10f)); // on the plank whose top is y = 9
            Shooter(square, solidMask, new Vector2(-29.4f, 0.9f));
            // Where the first real enemy will go, once it exists.
            new GameObject("Enemy Spawn (Room B)").transform.position = new Vector3(52f, 1f, 0f);

            // ----- Player -----
            GameObject player = BuildPlayer(square, noFriction, playerLayer, solidMask, oneWayMask, enemyMask, new Vector2(-5f, 1.1f));

            // ----- Rooms & camera -----
            // The main camera keeps the Pixel Perfect Camera and gets a Cinemachine Brain; each room
            // has its own Cinemachine camera, and RoomManager makes the player's room live.
            Camera cam = Object.FindAnyObjectByType<Camera>();
            if (cam != null)
            {
                PixelPerfectSetup.Apply(cam);
                cam.transform.position = new Vector3(-5f, 2.5f, -10f);
                var brain = cam.GetComponent<CinemachineBrain>();
                if (brain == null) brain = cam.gameObject.AddComponent<CinemachineBrain>();
                brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, 0.6f);
            }

            Room roomA = BuildRoom("Room A (Test Room)", Rect.MinMaxRect(-32f, -5f, 32f, 26f), player.transform, 10);
            Room roomB = BuildRoom("Room B (Arena)", Rect.MinMaxRect(30f, -5f, 80f, 30f), player.transform, 0);
            var manager = new GameObject("Room Manager").AddComponent<RoomManager>();
            var managerSo = new SerializedObject(manager);
            managerSo.FindProperty("player").objectReferenceValue = player.transform;
            SerializedProperty roomList = managerSo.FindProperty("rooms");
            roomList.arraySize = 2;
            roomList.GetArrayElementAtIndex(0).objectReferenceValue = roomA;
            roomList.GetArrayElementAtIndex(1).objectReferenceValue = roomB;
            managerSo.ApplyModifiedPropertiesWithoutUndo();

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

        /// <summary>
        /// A room: disabled box bounds (walls included) plus a Cinemachine camera that follows the
        /// player with a small dead zone and is confined to those bounds.
        /// </summary>
        static Room BuildRoom(string name, Rect rect, Transform target, int priority)
        {
            var root = new GameObject(name);

            var boundsGo = new GameObject("Camera Bounds");
            boundsGo.transform.SetParent(root.transform, false);
            boundsGo.transform.position = rect.center;
            var bounds = boundsGo.AddComponent<BoxCollider2D>();
            bounds.size = rect.size;
            bounds.enabled = false; // only a shape for the confiner, never collides

            var camGo = new GameObject("Room Camera");
            camGo.transform.SetParent(root.transform, false);
            camGo.transform.position = new Vector3(rect.center.x, rect.center.y, -10f);
            var vcam = camGo.AddComponent<CinemachineCamera>();
            vcam.Target.TrackingTarget = target;
            LensSettings lens = vcam.Lens;
            lens.OrthographicSize = PixelPerfectSetup.RefHeight * 0.5f / PixelPerfectSetup.AssetsPPU;
            vcam.Lens = lens;
            vcam.Priority.Enabled = true;
            vcam.Priority.Value = priority;

            var composer = camGo.AddComponent<CinemachinePositionComposer>();
            composer.CameraDistance = 10f;
            composer.TargetOffset = new Vector3(0f, 1.5f, 0f);     // frame a bit above the feet
            composer.Damping = new Vector3(0.3f, 0.5f, 0f);        // follow sideways quicker than up/down
            ScreenComposerSettings composition = composer.Composition;
            composition.DeadZone.Enabled = true;                   // small moves don't move the camera
            composition.DeadZone.Size = new Vector2(0.1f, 0.15f);
            composer.Composition = composition;

            var confiner = camGo.AddComponent<CinemachineConfiner2D>();
            confiner.BoundingShape2D = bounds;
            confiner.Damping = 0f;
            confiner.SlowingDistance = 0f;

            camGo.AddComponent<CinemachinePixelPerfect>();

            var room = root.AddComponent<Room>();
            var so = new SerializedObject(room);
            so.FindProperty("bounds").objectReferenceValue = bounds;
            so.FindProperty("roomCamera").objectReferenceValue = vcam;
            so.ApplyModifiedPropertiesWithoutUndo();
            return room;
        }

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

            var box = go.AddComponent<BoxCollider2D>();
            RogueArtSetup.ConfigureCollider(box);
            box.sharedMaterial = material;

            GameObject visual = Child(go.transform, "Visual", Vector2.zero, RogueArtSetup.ColliderSize, sprite, PlayerColor, 2);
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

        /// <summary>A tilemap with a merged (composite) collider; one-way ones also get a platform effector.</summary>
        static Tilemap CreateTilemap(Transform grid, string name, int layer, bool oneWay)
        {
            var go = new GameObject(name) { layer = layer };
            go.transform.SetParent(grid, false);

            var map = go.AddComponent<Tilemap>();
            go.AddComponent<TilemapRenderer>().sortingOrder = oneWay ? 1 : 0;

            var tileCollider = go.AddComponent<TilemapCollider2D>();
            tileCollider.compositeOperation = Collider2D.CompositeOperation.Merge;
            var rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Static;
            var composite = go.AddComponent<CompositeCollider2D>();
            composite.geometryType = CompositeCollider2D.GeometryType.Polygons;

            if (oneWay)
            {
                composite.usedByEffector = true;
                var effector = go.AddComponent<PlatformEffector2D>();
                effector.useOneWay = true;
                effector.surfaceArc = 160f;
            }
            return map;
        }

        static void Fill(Tilemap map, TileBase tile, int left, int bottom, int width, int height)
        {
            for (int y = bottom; y < bottom + height; y++)
                for (int x = left; x < left + width; x++)
                    map.SetTile(new Vector3Int(x, y, 0), tile);
        }

        /// <summary>The plank sits at the top of its cell, so its top surface is at <paramref name="top"/>.</summary>
        static void Plank(Tilemap map, TileBase tile, int left, int top, int width)
        {
            Fill(map, tile, left, top - 1, width, 1);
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
