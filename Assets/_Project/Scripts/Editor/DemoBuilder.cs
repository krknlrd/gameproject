using System.Collections.Generic;
using System.IO;
using Firstgame.Core;
using Firstgame.Enemies;
using Firstgame.Level;
using Firstgame.Player;
using Firstgame.UI;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering.Universal;
using UnityEngine.Tilemaps;
using UnityEngine.UI;

namespace Firstgame.EditorTools
{
    /// <summary>
    /// Menu: Tools > Firstgame > Build Demo.
    /// Builds the presentation demo: a main menu scene and a five-room cave level with a
    /// parallax background, scorpions, spikes, gems, campfire checkpoints, 2D lights, a HUD,
    /// a pause menu and a "Demo complete" screen. The level layout is the BuildLevel method:
    /// edit the numbers there and run the menu again (it rebuilds both scenes from scratch;
    /// hand edits to those two scenes are lost, the Player prefab is kept).
    /// Needs the "Cave Platformer Tileset" pack from the Asset Store (My Assets) in the project.
    /// </summary>
    public static class DemoBuilder
    {
        const string DemoScenePath = "Assets/_Project/Scenes/Demo.unity";
        const string MenuScenePath = "Assets/_Project/Scenes/MainMenu.unity";
        const string TestScenePath = "Assets/_Project/Scenes/TestRoom.unity";
        const string TemplateScenePath = "Assets/Scenes/SampleScene.unity";
        const string PlayerPrefabPath = "Assets/_Project/Prefabs/Player.prefab";
        const string GemPrefabPath = "Assets/_Project/Prefabs/Gem.prefab";
        const string GemDropPrefabPath = "Assets/_Project/Prefabs/Gem Drop.prefab";
        const string ParticleMaterialPath = "Assets/_Project/Art/Materials/Particles.mat";
        const string RogueControllerPath = "Assets/_Project/Art/Characters/Rogue/Animations/Rogue.controller";

        // Sorting orders (one sorting layer): background < decoration < tiles < hazards < player < enemies < pickups < particles.
        const int OrderDecor = -1;
        const int OrderSpikes = 1;
        const int OrderEnemy = 3;

        static readonly Color ButtonColor = new(0.12f, 0.1f, 0.18f, 0.92f);
        static readonly Color PanelColor = new(0.05f, 0.04f, 0.09f, 0.85f);
        static readonly Color TextColor = new(0.92f, 0.9f, 0.98f);
        static readonly Color AccentColor = new(0.78f, 0.5f, 1f);

        // Filled in by Build() for the helpers.
        static int groundLayer, oneWayLayer, playerLayer, enemyLayer, hazardLayer;
        static RuleTile stone, planks;
        static Tilemap solid, platforms;
        static PhysicsMaterial2D noFriction;
        static GameObject gemPrefab, gemDropPrefab;
        static Transform levelRoot;
        static Font fontSmall;   // m5x7 by Daniel Linssen: body text, buttons (sizes 16, 32...)
        static Font fontBig;     // m6x11 by Daniel Linssen: titles (sizes 16, 32...)
        const string FontSmallPath = "Assets/_Project/Art/Fonts/m5x7.ttf";
        const string FontBigPath = "Assets/_Project/Art/Fonts/m6x11.ttf";

        [MenuItem("Tools/Firstgame/Build Demo")]
        public static void Build()
        {
            if (!PackArt.PackInstalled)
            {
                EditorUtility.DisplayDialog("Asset pack missing",
                    "The demo uses the free \"Cave Platformer Tileset\" pack. Import it from Window > Package Manager > My Assets, then run this again.", "OK");
                return;
            }
            // The demo scenes are rebuilt anyway, so only ask about unsaved changes in other scenes.
            var active = EditorSceneManager.GetActiveScene();
            bool ownScene = active.path == DemoScenePath || active.path == MenuScenePath;
            if (!ownScene && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            groundLayer = TestRoomBuilder.EnsureLayer("Ground");
            oneWayLayer = TestRoomBuilder.EnsureLayer("OneWayPlatform");
            playerLayer = TestRoomBuilder.EnsureLayer("Player");
            enemyLayer = TestRoomBuilder.EnsureLayer("Enemy");
            hazardLayer = TestRoomBuilder.EnsureLayer("Hazard");
            // The player walks through enemies (touching them hurts instead), and enemies through each other.
            Physics2D.IgnoreLayerCollision(playerLayer, enemyLayer, true);
            Physics2D.IgnoreLayerCollision(enemyLayer, enemyLayer, true);

            // Keep playing when the window loses focus (handy when presenting, and needed for the
            // smoke test, which drives the game while the editor is in the background).
            PlayerSettings.runInBackground = true;

            if (!TilesetSetup.Setup()) return;
            stone = TilesetSetup.LoadStone();
            planks = TilesetSetup.LoadPlanks();
            noFriction = TestRoomBuilder.GetOrCreateNoFriction();
            fontSmall = LoadPixelFont(FontSmallPath);
            fontBig = LoadPixelFont(FontBigPath);
            if (fontSmall == null || fontBig == null) return;

            UpdatePlayerPrefab();
            Material particles = GetOrCreateParticleMaterial();
            gemPrefab = CreateGemPrefab(GemPrefabPath, placed: true);
            gemDropPrefab = CreateGemPrefab(GemDropPrefabPath, placed: false);

            BuildMenuScene();
            BuildDemoScene(particles);

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(MenuScenePath, true),
                new EditorBuildSettingsScene(DemoScenePath, true),
                new EditorBuildSettingsScene(TestScenePath, true),
            };
            AssetDatabase.SaveAssets();
            Debug.Log("Demo built: " + MenuScenePath + " and " + DemoScenePath + ". Open MainMenu and press Play.");
        }

        // =====================================================================================
        // Level layout. Coordinates are tiles; each room is painted from its bottom-left corner.
        // Every room has a 4-tile-deep floor (its top at y = 4), a 2-tile ceiling and 2-tile
        // walls; neighbouring rooms share a wall, with a doorway carved through it.
        // Jumps: a single jump climbs 4 tiles, a double jump about 7.
        // =====================================================================================
        static List<(string name, RectInt rect)> BuildLevel()
        {
            var rooms = new List<(string, RectInt)>();

            // ---- Room 1: Cave Entrance — learn to move, jump and attack ----
            var r = AddRoom(rooms, "1 Cave Entrance", 0, 0, 44, 24);
            PlaceCheckpoint(r, 3, 4);
            PlayerStart = At(r, 6, 4);
            Block(r, 18, 4, 3, 3);                   // a 3-high rock to jump over
            Block(r, 10, 21, 4, 1); Block(r, 28, 20, 3, 2); Block(r, 36, 21, 2, 1); // stalactites
            Ledge(r, 10, 7, 5); Ledge(r, 24, 10, 6); Ledge(r, 33, 7, 4);
            PlaceGem(r, 12, 8); PlaceGem(r, 19, 8); PlaceGem(r, 26, 11); PlaceGem(r, 35, 8);
            PlaceScorpion(r, 30, 4);
            Crate(r, 7, 4); Crate(r, 8, 4, broken: true); Rock(r, 15, 4, 7); Plant(r, 23, 4, 17); Rock(r, 38, 4, 6); Plant(r, 40, 4, 16);

            // ---- Room 2: Spike Hall — pits, a spike trap, two scorpions ----
            r = AddRoom(rooms, "2 Spike Hall", 42, 0, 60, 24);
            Pit(r, 12, 5);                           // single jump
            Pit(r, 30, 10); Ledge(r, 33, 7, 4);      // wide pit with a stepping plank
            Pit(r, 46, 7);
            SpikeTrap(r, 25, 4, startTime: 0.4f); SpikeTrap(r, 24, 4, startTime: 0f); // the right one erupts first
            PlaceCheckpoint(r, 42, 4);
            PlaceScorpion(r, 21, 4); PlaceScorpion(r, 55, 4);
            Ledge(r, 6, 11, 6); Ledge(r, 20, 11, 6); // upper route
            PlaceGem(r, 15, 7); PlaceGem(r, 34, 9); PlaceGem(r, 22, 12); PlaceGem(r, 49, 8);
            Block(r, 16, 21, 5, 1); Block(r, 40, 20, 3, 2);
            Rock(r, 4, 4, 8); Plant(r, 27, 4, 18); Crate(r, 56, 4);

            // ---- Room 3: The Shaft — climb the zigzag of planks to the door at the top right ----
            r = AddRoom(rooms, "3 The Shaft", 100, 0, 44, 50);   // wider than the 40-tile screen, so the camera can follow up and down
            PlaceCheckpoint(r, 8, 4);
            Block(r, 36, 26, 6, 4);                  // landing under the upper door (top at y = 30)
            Ledge(r, 6, 7, 6); Ledge(r, 14, 10, 6); Ledge(r, 22, 13, 6); Ledge(r, 14, 16, 6);
            Ledge(r, 6, 19, 6); Ledge(r, 14, 22, 6); Ledge(r, 22, 25, 6); Ledge(r, 31, 28, 4);
            PlaceGem(r, 16, 11); PlaceGem(r, 24, 14); PlaceGem(r, 8, 20); PlaceGem(r, 24, 26); PlaceGem(r, 39, 32);
            PlaceScorpion(r, 26, 4, elite: true);
            Block(r, 16, 47, 6, 1); Block(r, 30, 46, 3, 2);
            Rock(r, 37, 4, 9); Plant(r, 4, 4, 19); Crate(r, 40, 4);

            // ---- Room 4: Upper Gallery — spike floor, an arena, a double-jump wall ----
            r = AddRoom(rooms, "4 Upper Gallery", 142, 26, 60, 24);
            PlaceCheckpoint(r, 5, 4);
            PlaceSpikes(r, 14, 4, 14);               // spike floor, cross on the planks
            Ledge(r, 15, 7, 4); Ledge(r, 22, 7, 4);
            PlaceScorpion(r, 23, 7);                 // patrols the second plank
            PlaceGem(r, 17, 9); PlaceGem(r, 24, 10);
            Block(r, 31, 4, 2, 2);
            PlaceScorpion(r, 36, 4); PlaceScorpion(r, 42, 4, elite: true);
            Block(r, 47, 4, 3, 6);                   // 6 high: needs the double jump
            PlaceGem(r, 48, 11); PlaceGem(r, 38, 9); Ledge(r, 36, 8, 5);
            Block(r, 12, 21, 4, 1); Block(r, 44, 20, 3, 2);
            Crate(r, 8, 4); Crate(r, 9, 4); Rock(r, 54, 4, 6); Plant(r, 33, 4, 16);

            // ---- Room 5: Treasure Room — the goal ----
            r = AddRoom(rooms, "5 Treasure Room", 200, 26, 42, 24);
            Block(r, 24, 4, 10, 1);                  // a low dais for the chest
            Goal(r, 29, 5);
            Fire(r, 12, 4); Fire(r, 35, 4);
            PlaceGem(r, 16, 7); PlaceGem(r, 20, 7);
            Chest(r, 25, 5, 6); Chest(r, 33, 5, 8);
            Crate(r, 4, 4); Crate(r, 5, 4, broken: true); Rock(r, 9, 4, 7); Plant(r, 18, 4, 17);

            // Doorways (world tiles): 4 high, through the shared walls.
            Carve(42, 4, 2, 4);
            Carve(100, 4, 2, 4);
            Carve(142, 30, 2, 4);
            Carve(200, 30, 2, 4);
            return rooms;
        }

        static Vector2 PlayerStart;

        // ---------- Layout helpers (x, y relative to the room's bottom-left tile) ----------

        static RectInt AddRoom(List<(string, RectInt)> rooms, string name, int x, int y, int w, int h)
        {
            var rect = new RectInt(x, y, w, h);
            rooms.Add((name, rect));
            TestRoomBuilder.Fill(solid, stone, x, y, w, 4);            // floor
            TestRoomBuilder.Fill(solid, stone, x, y + h - 2, w, 2);    // ceiling
            TestRoomBuilder.Fill(solid, stone, x, y, 2, h);            // left wall
            TestRoomBuilder.Fill(solid, stone, x + w - 2, y, 2, h);    // right wall
            return rect;
        }

        static Vector2 At(RectInt room, float x, float y) => new(room.x + x, room.y + y);

        static void Block(RectInt room, int x, int y, int w, int h) =>
            TestRoomBuilder.Fill(solid, stone, room.x + x, room.y + y, w, h);

        static void Carve(int x, int y, int w, int h)
        {
            for (int i = x; i < x + w; i++)
                for (int j = y; j < y + h; j++)
                    solid.SetTile(new Vector3Int(i, j, 0), null);
        }

        /// <summary>A one-way plank whose top surface is at <paramref name="top"/>.</summary>
        static void Ledge(RectInt room, int x, int top, int w) =>
            TestRoomBuilder.Fill(platforms, planks, room.x + x, room.y + top - 1, w, 1);

        /// <summary>A 2-deep gap in the floor lined with spikes.</summary>
        static void Pit(RectInt room, int x, int w)
        {
            for (int i = 0; i < w; i++)
                for (int j = 2; j < 4; j++)
                    solid.SetTile(new Vector3Int(room.x + x + i, room.y + j, 0), null);
            PlaceSpikes(room, x, 2, w);
        }

        static void PlaceSpikes(RectInt room, int x, int y, int w)
        {
            for (int i = 0; i < w; i++)
            {
                GameObject go = Prop("Spikes", At(room, x + i + 0.5f, y), PackArt.Misc(15), OrderSpikes);
                go.layer = hazardLayer;
                var box = go.AddComponent<BoxCollider2D>();
                box.isTrigger = true;
                box.size = new Vector2(0.9f, 0.45f);
                box.offset = new Vector2(0f, 0.25f);
                go.AddComponent<Spikes>();
            }
        }

        /// <summary>
        /// A 1.8 s cycle: 1.2 s resting on small spikes (a warning), then the eruption. Traps with
        /// a larger startTime are further into their cycle, so they erupt earlier.
        /// </summary>
        static void SpikeTrap(RectInt room, int x, int y, float startTime)
        {
            // Rest on the small spikes (a warning), then erupt; it hurts only while tall.
            var idle = PackArt.Animated(1, 1)[0];
            Sprite[] erupt = PackArt.Animated(2, 7);
            var frames = new List<Sprite>();
            for (int i = 0; i < 12; i++) frames.Add(idle);
            frames.AddRange(erupt);

            GameObject go = Prop("Spike Trap", At(room, x + 0.5f, y), idle, OrderSpikes);
            go.layer = hazardLayer;
            var box = go.AddComponent<BoxCollider2D>();
            box.isTrigger = true;
            box.size = new Vector2(0.9f, 0.8f);
            box.offset = new Vector2(0f, 0.4f);
            SpriteFrameAnimator anim = AddFrameAnimator(go, ("cycle", frames.ToArray(), 10f, true));
            var aso = new SerializedObject(anim);
            aso.FindProperty("randomStartFrame").boolValue = false;   // fixed, learnable timing
            aso.FindProperty("startTime").floatValue = startTime;
            aso.ApplyModifiedPropertiesWithoutUndo();
            var spikes = go.AddComponent<Spikes>();
            var so = new SerializedObject(spikes);
            so.FindProperty("trapAnimator").objectReferenceValue = anim;
            so.FindProperty("rollDodgeable").boolValue = true;
            so.FindProperty("activeFrames").vector2IntValue = new Vector2Int(13, 16); // erupt frames 3-6
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void PlaceGem(RectInt room, float x, float y)
        {
            var gem = (GameObject)PrefabUtility.InstantiatePrefab(gemPrefab, levelRoot);
            gem.transform.position = At(room, x + 0.5f, y + 0.5f);
        }

        static void PlaceScorpion(RectInt room, float x, float y, bool elite = false)
        {
            string color = elite ? "red" : "brown";
            var go = new GameObject(elite ? "Scorpion (elite)" : "Scorpion") { layer = enemyLayer };
            go.transform.SetParent(levelRoot, false);
            go.transform.position = At(room, x + 0.5f, y + 0.02f);

            var rb = go.AddComponent<Rigidbody2D>();
            rb.gravityScale = 3f;
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            var box = go.AddComponent<BoxCollider2D>();
            box.size = new Vector2(0.75f, 0.45f);
            box.offset = new Vector2(0f, 0.225f);
            box.sharedMaterial = noFriction;

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = OrderEnemy;
            sr.sprite = PackArt.Scorpion(color, 0, 0)[0];

            SpriteFrameAnimator anim = AddFrameAnimator(go,
                ("idle", PackArt.Scorpion(color, 0, 5), 8f, true),
                ("walk", PackArt.Scorpion(color, 6, 9), 10f, true),
                ("attack", PackArt.Scorpion(color, 10, 14), 12f, false),
                ("hurt", PackArt.Scorpion(color, 15, 17), 12f, false),
                ("death", PackArt.Scorpion(color, 18, 24), 12f, false));

            // A faint glow so the small, dark scorpions read against the dark floor.
            AddLight(go.transform, new Vector2(0f, 0.3f), elite ? new Color(1f, 0.35f, 0.3f) : new Color(1f, 0.6f, 0.45f), 0.7f, 1.8f, flicker: false);

            var health = go.AddComponent<EnemyHealth>();
            var so = new SerializedObject(health);
            so.FindProperty("maxHealth").intValue = elite ? 5 : 3;
            so.ApplyModifiedPropertiesWithoutUndo();

            var ai = go.AddComponent<Scorpion>();
            so = new SerializedObject(ai);
            so.FindProperty("groundLayers").intValue = (1 << groundLayer) | (1 << oneWayLayer);
            so.FindProperty("body").objectReferenceValue = sr;
            so.FindProperty("anim").objectReferenceValue = anim;
            so.FindProperty("dropOnDeath").objectReferenceValue = gemDropPrefab;
            if (elite)
            {
                so.FindProperty("chaseSpeed").floatValue = 3.4f;
                so.FindProperty("attackCooldown").floatValue = 0.6f;
                so.FindProperty("deathPuffColor").colorValue = new Color(0.7f, 0.25f, 0.25f);
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void PlaceCheckpoint(RectInt room, float x, float y)
        {
            GameObject fire = Campfire("Checkpoint (campfire)", At(room, x + 0.5f, y));
            var box = fire.AddComponent<BoxCollider2D>();
            box.isTrigger = true;
            box.size = new Vector2(1.4f, 2f);
            box.offset = new Vector2(0f, 1f);

            fire.AddComponent<Checkpoint>();
        }

        static void Fire(RectInt room, float x, float y) => Campfire("Campfire", At(room, x + 0.5f, y));

        static GameObject Campfire(string name, Vector2 position)
        {
            Sprite[] frames = PackArt.Animated(22, 27);
            GameObject go = Prop(name, position, frames[0], OrderDecor);
            AddFrameAnimator(go, ("burn", frames, 10f, true));
            AddLight(go.transform, new Vector2(0f, 0.5f), new Color(1f, 0.6f, 0.28f), 1.5f, 7f, flicker: true);
            return go;
        }

        static void Goal(RectInt room, float x, float y)
        {
            Sprite[] frames = PackArt.BigChest(7, 13);
            GameObject go = Prop("Goal (big chest)", At(room, x + 1f, y), frames[0], OrderDecor + 1);
            SpriteFrameAnimator anim = AddFrameAnimator(go, ("closed", new[] { frames[0] }, 1f, true), ("open", frames, 10f, false));
            var box = go.AddComponent<BoxCollider2D>();
            box.isTrigger = true;
            box.size = new Vector2(2.2f, 2f);
            box.offset = new Vector2(0f, 1f);
            AddLight(go.transform, new Vector2(0f, 0.6f), new Color(1f, 0.85f, 0.45f), 0.9f, 4f, flicker: false);

            var goal = go.AddComponent<LevelGoal>();
            var so = new SerializedObject(goal);
            so.FindProperty("chest").objectReferenceValue = anim;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void Crate(RectInt room, float x, float y, bool broken = false) =>
            Prop(broken ? "Broken Crate" : "Crate", At(room, x + 0.5f, y), PackArt.Misc(broken ? 4 : (int)(x * 7 + y) % 4), OrderDecor);

        static void Chest(RectInt room, float x, float y, int index) =>
            Prop("Chest", At(room, x + 0.5f, y), PackArt.Misc(index), OrderDecor);

        static void Rock(RectInt room, float x, float y, int index) =>
            Prop("Rock", At(room, x + 0.5f, y), PackArt.BgObject(index), OrderDecor);

        static void Plant(RectInt room, float x, float y, int index) =>
            Prop("Plant", At(room, x + 0.5f, y), PackArt.BgObject(index), OrderDecor);

        static GameObject Prop(string name, Vector2 position, Sprite sprite, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(levelRoot, false);
            go.transform.position = position;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = order;
            return go;
        }

        static SpriteFrameAnimator AddFrameAnimator(GameObject go, params (string name, Sprite[] frames, float fps, bool loop)[] clips)
        {
            var anim = go.AddComponent<SpriteFrameAnimator>();
            var so = new SerializedObject(anim);
            so.FindProperty("target").objectReferenceValue = go.GetComponent<SpriteRenderer>();
            so.FindProperty("randomStartFrame").boolValue = true;
            SerializedProperty list = so.FindProperty("clips");
            list.arraySize = clips.Length;
            for (int i = 0; i < clips.Length; i++)
            {
                SerializedProperty c = list.GetArrayElementAtIndex(i);
                c.FindPropertyRelative("name").stringValue = clips[i].name;
                c.FindPropertyRelative("fps").floatValue = clips[i].fps;
                c.FindPropertyRelative("loop").boolValue = clips[i].loop;
                SerializedProperty frames = c.FindPropertyRelative("frames");
                frames.arraySize = clips[i].frames.Length;
                for (int f = 0; f < clips[i].frames.Length; f++)
                    frames.GetArrayElementAtIndex(f).objectReferenceValue = clips[i].frames[f];
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            return anim;
        }

        static Light2D AddLight(Transform parent, Vector2 offset, Color color, float intensity, float radius, bool flicker)
        {
            var go = new GameObject("Light");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = offset;
            var light = go.AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.pointLightOuterRadius = radius;
            light.pointLightInnerRadius = radius * 0.15f;
            light.falloffIntensity = 0.6f;
            if (flicker) go.AddComponent<LightFlicker>();
            return light;
        }

        /// <summary>
        /// Builds the tilemap's merged collider now. Otherwise the scene is saved before Unity
        /// gets round to it, with an empty collider that never fills in at runtime (no floor).
        /// </summary>
        static void BakeColliders(Tilemap map)
        {
            var tileCollider = map.GetComponent<TilemapCollider2D>();
            var composite = map.GetComponent<CompositeCollider2D>();
            tileCollider.ProcessTilemapChanges();
            composite.GenerateGeometry();
            if (composite.pathCount == 0) Debug.LogWarning($"Demo builder: {map.name} collider is still empty.");
            else Debug.Log($"Demo builder: {map.name} collider has {composite.pathCount} paths.");
        }

        // =====================================================================================
        // Scenes
        // =====================================================================================

        static void BuildDemoScene(Material particleMaterial)
        {
            var scene = OpenFromTemplate(DemoScenePath);
            if (!scene.IsValid()) return;

            // ----- Level geometry -----
            var grid = new GameObject("Level", typeof(Grid)).transform;
            solid = TestRoomBuilder.CreateTilemap(grid, "Solid", groundLayer, oneWay: false);
            platforms = TestRoomBuilder.CreateTilemap(grid, "Platforms", oneWayLayer, oneWay: true);
            levelRoot = new GameObject("Level Objects").transform;
            List<(string name, RectInt rect)> rooms = BuildLevel();
            BakeColliders(solid);
            BakeColliders(platforms);

            // ----- Player -----
            var playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            var player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab);
            player.transform.position = PlayerStart + new Vector2(0f, 1.1f);

            // ----- Camera, rooms, lighting -----
            Camera cam = SetUpCamera(PlayerStart + new Vector2(0f, 2.5f), cinemachine: true);
            var roomComponents = new List<Room>();
            foreach ((string name, RectInt rect) in rooms)
            {
                Rect worldRect = new(rect.x, rect.y, rect.width, rect.height);
                Room room = TestRoomBuilder.BuildRoom("Room " + name, worldRect, player.transform, roomComponents.Count == 0 ? 10 : 0);
                roomComponents.Add(room);
            }
            var manager = new GameObject("Room Manager").AddComponent<RoomManager>();
            var so = new SerializedObject(manager);
            so.FindProperty("player").objectReferenceValue = player.transform;
            SerializedProperty roomList = so.FindProperty("rooms");
            roomList.arraySize = roomComponents.Count;
            for (int i = 0; i < roomComponents.Count; i++)
                roomList.GetArrayElementAtIndex(i).objectReferenceValue = roomComponents[i];
            so.ApplyModifiedPropertiesWithoutUndo();

            SetGlobalLight(0.45f, new Color(0.75f, 0.78f, 1f));
            BuildParallax(cam.transform);

            // ----- Effects -----
            var feedback = new GameObject("Feedback").AddComponent<Feedback>();
            so = new SerializedObject(feedback);
            so.FindProperty("particleMaterial").objectReferenceValue = particleMaterial;
            so.ApplyModifiedPropertiesWithoutUndo();

            // ----- UI -----
            (Canvas canvas, RectTransform frame) = CreateCanvas("UI");
            BuildHud(frame, player.GetComponent<PlayerHealth>());
            BuildPauseMenu(frame);
            var levelController = new GameObject("Level Controller").AddComponent<LevelController>();
            BuildCompletePanel(frame, levelController);
            CreateFader(canvas.transform);
            CreateEventSystem();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        static void BuildMenuScene()
        {
            var scene = OpenFromTemplate(MenuScenePath);
            if (!scene.IsValid()) return;

            // The camera stays still (a moving camera made the pixel-snapped ledge wobble); the
            // background layers scroll on their own instead.
            Camera cam = SetUpCamera(new Vector2(0f, 6f), cinemachine: false);
            SetGlobalLight(0.6f, new Color(0.78f, 0.8f, 1f));
            BuildParallax(cam.transform, autoScroll: 1.5f);

            // A little scene: the rogue by a campfire on a rock ledge.
            var stage = new GameObject("Stage");
            stage.transform.position = new Vector3(-7f, 0f, 0f);
            var grid = new GameObject("Ledge", typeof(Grid)).transform;
            grid.SetParent(stage.transform, false);
            var ledgeMap = new GameObject("Tiles").AddComponent<Tilemap>();
            ledgeMap.transform.SetParent(grid, false);
            ledgeMap.gameObject.AddComponent<TilemapRenderer>();
            TestRoomBuilder.Fill(ledgeMap, stone, -6, -6, 12, 6);

            var rogue = new GameObject("Rogue");
            rogue.transform.SetParent(stage.transform, false);
            rogue.transform.localPosition = new Vector3(0f, 17f / 16f, 0f); // the sprite pivot is 17 px above the feet
            var sr = rogue.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 2;
            sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Art/Characters/Rogue/Rogue_Front.png");
            var animator = rogue.AddComponent<Animator>();
            animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(RogueControllerPath);

            levelRoot = stage.transform;
            GameObject fire = Campfire("Campfire", Vector2.zero);
            fire.transform.SetParent(stage.transform, false);
            fire.transform.localPosition = new Vector3(2.5f, 0f, 0f);
            AddLight(rogue.transform, Vector2.zero, new Color(1f, 0.92f, 0.8f), 0.4f, 4f, flicker: false);

            // ----- UI -----
            (Canvas canvas, RectTransform frame) = CreateCanvas("UI");
            var menu = canvas.gameObject.AddComponent<MainMenu>();

            RectTransform main = MakeRect("Main", frame, new Vector2(0.5f, 0f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero);
            Text title = Label(main, "UNTITLED", 48, TextAnchor.MiddleCenter, AccentColor, big: true);
            Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -76f), new Vector2(300f, 60f));
            title.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(2f, -2f);
            Text subtitle = Label(main, "work in progress", 16, TextAnchor.MiddleCenter, TextColor);
            Place(subtitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -112f), new Vector2(300f, 24f));

            Button start = MenuButton(main, "Start", new Vector2(0f, 18f));
            Button controls = MenuButton(main, "Controls", new Vector2(0f, -12f));
            Button credits = MenuButton(main, "Credits", new Vector2(0f, -42f));
            Button quit = MenuButton(main, "Quit", new Vector2(0f, -72f));

            (GameObject controlsPanel, Button controlsBack) = ControlsPanel(frame);
            (GameObject creditsPanel, Button creditsBack) = CreditsPanel(frame);

            var so = new SerializedObject(menu);
            so.FindProperty("mainPanel").objectReferenceValue = main.gameObject;
            so.FindProperty("controlsPanel").objectReferenceValue = controlsPanel;
            so.FindProperty("creditsPanel").objectReferenceValue = creditsPanel;
            so.FindProperty("startButton").objectReferenceValue = start;
            so.FindProperty("controlsButton").objectReferenceValue = controls;
            so.FindProperty("creditsButton").objectReferenceValue = credits;
            so.FindProperty("quitButton").objectReferenceValue = quit;
            so.FindProperty("controlsBackButton").objectReferenceValue = controlsBack;
            so.FindProperty("creditsBackButton").objectReferenceValue = creditsBack;
            so.ApplyModifiedPropertiesWithoutUndo();

            CreateFader(canvas.transform);
            CreateEventSystem();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        static UnityEngine.SceneManagement.Scene OpenFromTemplate(string path)
        {
            if (!File.Exists(TemplateScenePath))
            {
                Debug.LogError("Template scene not found: " + TemplateScenePath);
                return default;
            }
            var scene = EditorSceneManager.OpenScene(TemplateScenePath, OpenSceneMode.Single);
            if (!EditorSceneManager.SaveScene(scene, path))
            {
                Debug.LogError("Could not save " + path);
                return default;
            }
            return scene;
        }

        static Camera SetUpCamera(Vector2 position, bool cinemachine)
        {
            Camera cam = Object.FindAnyObjectByType<Camera>();
            PixelPerfectSetup.Apply(cam);
            cam.transform.position = new Vector3(position.x, position.y, -10f);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.16f, 0.17f, 0.27f);
            if (!cinemachine) return cam;
            var brain = cam.GetComponent<CinemachineBrain>();
            if (brain == null) brain = cam.gameObject.AddComponent<CinemachineBrain>();
            brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, 0.5f);
            // The game is frozen (time scale 0) while the camera moves between rooms, so the
            // camera has to run on real time.
            brain.IgnoreTimeScale = true;
            return cam;
        }

        static void SetGlobalLight(float intensity, Color color)
        {
            foreach (Light2D light in Object.FindObjectsByType<Light2D>(FindObjectsSortMode.None))
            {
                if (light.lightType != Light2D.LightType.Global) continue;
                light.intensity = intensity;
                light.color = color;
            }
        }

        /// <summary>Sky, mountains, hills, cliffs and the cave wall: far to near.</summary>
        static void BuildParallax(Transform cam, float autoScroll = 0f)
        {
            var root = new GameObject("Background (parallax)").transform;
            (string file, float fx, float fy, Color tint)[] layers =
            {
                ("bg_01_sky", 0.98f, 1f, new Color(0.8f, 0.83f, 1f)),
                ("bg_02_mountains", 0.9f, 0.97f, new Color(0.76f, 0.79f, 0.95f)),
                ("bg_03_hills_b", 0.8f, 0.95f, new Color(0.7f, 0.72f, 0.88f)),
                ("bg_04_dungeon_b", 0.7f, 0.93f, new Color(0.64f, 0.65f, 0.8f)),
                ("bg_05_cave_b", 0.55f, 0.9f, new Color(0.55f, 0.55f, 0.68f)),
            };
            const float referenceCameraY = 20f;   // layers sit right for a camera around this height
            for (int i = 0; i < layers.Length; i++)
            {
                Sprite sprite = PackArt.Layer(layers[i].file);
                var go = new GameObject(layers[i].file);
                go.transform.SetParent(root, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = sprite;
                sr.drawMode = SpriteDrawMode.Tiled;
                sr.tileMode = SpriteTileMode.Continuous;
                sr.size = new Vector2(sprite.bounds.size.x * 3f, sprite.bounds.size.y);
                sr.sortingOrder = -100 + i;
                sr.color = layers[i].tint;

                var layer = go.AddComponent<ParallaxLayer>();
                var lso = new SerializedObject(layer);
                lso.FindProperty("followX").floatValue = layers[i].fx;
                lso.FindProperty("followY").floatValue = layers[i].fy;
                // Put the top of the image a little above the top of the screen.
                lso.FindProperty("origin").vector2Value = new Vector2(0f, referenceCameraY * (1f - layers[i].fy) - 4f);
                lso.FindProperty("autoScroll").floatValue = autoScroll;
                lso.ApplyModifiedPropertiesWithoutUndo();
                go.transform.position = new Vector3(cam.position.x, cam.position.y - 4f, 0f);
            }
        }

        // =====================================================================================
        // Prefabs & assets
        // =====================================================================================

        static void UpdatePlayerPrefab()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            try
            {
                if (root.GetComponent<PlayerEffects>() == null) root.AddComponent<PlayerEffects>();

                var health = root.GetComponent<PlayerHealth>();
                var hso = new SerializedObject(health);
                hso.FindProperty("showDebugHud").boolValue = false;
                hso.ApplyModifiedPropertiesWithoutUndo();

                // A soft light around the rogue so he reads in the dark cave.
                Transform old = root.transform.Find("Player Light");
                if (old != null) Object.DestroyImmediate(old.gameObject);
                Light2D light = AddLight(root.transform, new Vector2(0f, 0.3f), new Color(1f, 0.93f, 0.82f), 0.65f, 6f, flicker: false);
                light.gameObject.name = "Player Light";

                PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static GameObject CreateGemPrefab(string path, bool placed)
        {
            var root = new GameObject(placed ? "Gem" : "Gem Drop");
            var circle = root.AddComponent<CircleCollider2D>();
            circle.isTrigger = true;
            circle.radius = 0.45f;
            var gem = root.AddComponent<Gem>();

            var visual = new GameObject("Visual");
            visual.transform.SetParent(root.transform, false);
            var sr = visual.AddComponent<SpriteRenderer>();
            sr.sprite = PackArt.Own("Pickups/Gem.png");
            sr.sortingOrder = 4;
            AddLight(root.transform, Vector2.zero, new Color(0.8f, 0.45f, 1f), 0.7f, 1.6f, flicker: false);

            var gso = new SerializedObject(gem);
            gso.FindProperty("placed").boolValue = placed;
            gso.FindProperty("groundLayers").intValue = (1 << groundLayer) | (1 << oneWayLayer);
            gso.ApplyModifiedPropertiesWithoutUndo();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        static Material GetOrCreateParticleMaterial()
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(ParticleMaterialPath);
            if (mat != null) return mat;
            Directory.CreateDirectory(Path.GetDirectoryName(ParticleMaterialPath)!);
            mat = new Material(Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default"));
            mat.mainTexture = PackArt.Own("UI/White.png").texture;
            AssetDatabase.CreateAsset(mat, ParticleMaterialPath);
            return mat;
        }

        // =====================================================================================
        // UI (uGUI, laid out for a 640 x 360 reference screen, scaled to fit)
        // =====================================================================================

        /// <summary>
        /// A canvas whose Frame child is kept on the game's 640 x 360 box (see GameFrameCanvas).
        /// Put UI in the frame; only the screen fader covers the whole window.
        /// </summary>
        static (Canvas canvas, RectTransform frame) CreateCanvas(string name)
        {
            var go = new GameObject(name);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = true;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            go.AddComponent<GraphicRaycaster>();

            RectTransform frame = MakeRect("Frame", go.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var fit = go.AddComponent<GameFrameCanvas>();
            var fso = new SerializedObject(fit);
            fso.FindProperty("frame").objectReferenceValue = frame;
            fso.ApplyModifiedPropertiesWithoutUndo();
            return (canvas, frame);
        }

        static void CreateEventSystem()
        {
            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
            go.AddComponent<InputSystemUIInputModule>();
            go.AddComponent<MenuKeys>();   // Space presses buttons too
        }

        /// <summary>Pixel fonts: no smoothing, so they stay crisp at whole-number sizes.</summary>
        static Font LoadPixelFont(string path)
        {
            if (AssetImporter.GetAtPath(path) is not TrueTypeFontImporter importer)
            {
                Debug.LogError("Font not found: " + path);
                return null;
            }
            if (importer.fontRenderingMode != FontRenderingMode.HintedRaster)
            {
                importer.fontRenderingMode = FontRenderingMode.HintedRaster;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Font>(path);
        }

        static void CreateFader(Transform canvas)
        {
            RectTransform rt = MakeRect("Screen Fader", canvas, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var image = rt.gameObject.AddComponent<Image>();
            image.color = Color.black;
            rt.gameObject.AddComponent<ScreenFader>();
            rt.SetAsLastSibling();
        }

        static void BuildHud(Transform canvas, PlayerHealth player)
        {
            RectTransform hud = MakeRect("HUD", canvas, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            RectTransform hearts = MakeRect("Hearts", hud, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(12f, -12f), new Vector2(200f, 16f));
            hearts.pivot = new Vector2(0f, 1f);
            var layout = hearts.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 3f;
            layout.childAlignment = TextAnchor.UpperLeft;
            layout.childControlWidth = layout.childControlHeight = false;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;

            Sprite full = PackArt.Own("UI/Heart_Full.png");
            Sprite empty = PackArt.Own("UI/Heart_Empty.png");
            RectTransform heart = MakeRect("Heart", hearts, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(18f, 16f));
            var heartImage = heart.gameObject.AddComponent<Image>();
            heartImage.sprite = full;

            RectTransform gemIcon = MakeRect("Gem Icon", hud, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(19f, -42f), new Vector2(14f, 22f));
            gemIcon.gameObject.AddComponent<Image>().sprite = PackArt.Own("UI/Gem_Icon.png");
            Text gemText = Label(hud, "0", 32, TextAnchor.MiddleLeft, TextColor);   // m5x7 at 32: a bit smaller than the m6x11 titles
            Place(gemText.rectTransform, new Vector2(0f, 1f), new Vector2(66f, -41f), new Vector2(60f, 22f));
            gemText.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(1f, -1f);

            Text message = Label(hud, "", 32, TextAnchor.MiddleCenter, new Color(1f, 0.85f, 0.55f), big: true);
            Place(message.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(400f, 30f));
            message.gameObject.name = "Message";
            message.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(1f, -1f);

            var hudComponent = hud.gameObject.AddComponent<HUD>();
            var hso = new SerializedObject(hudComponent);
            hso.FindProperty("player").objectReferenceValue = player;
            hso.FindProperty("heartTemplate").objectReferenceValue = heartImage;
            hso.FindProperty("heartFull").objectReferenceValue = full;
            hso.FindProperty("heartEmpty").objectReferenceValue = empty;
            hso.FindProperty("gemText").objectReferenceValue = gemText;
            hso.FindProperty("gemIcon").objectReferenceValue = gemIcon;
            hso.FindProperty("messageText").objectReferenceValue = message;
            hso.ApplyModifiedPropertiesWithoutUndo();
        }

        static void BuildPauseMenu(Transform canvas)
        {
            RectTransform root = MakeRect("Pause Menu", canvas, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var pause = root.gameObject.AddComponent<PauseMenu>();

            RectTransform panel = Panel("Panel", root, new Vector2(170f, 180f));
            Text title = Label(panel, "Paused", 32, TextAnchor.MiddleCenter, AccentColor, big: true);
            Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -26f), new Vector2(160f, 32f));
            Button resume = MenuButton(panel, "Resume", new Vector2(0f, 26f));
            Button restart = MenuButton(panel, "Restart", new Vector2(0f, -4f));
            Button controls = MenuButton(panel, "Controls", new Vector2(0f, -34f));
            Button menu = MenuButton(panel, "Main Menu", new Vector2(0f, -64f));

            (GameObject controlsPanel, Button back) = ControlsPanel(root);

            var pso = new SerializedObject(pause);
            pso.FindProperty("panel").objectReferenceValue = panel.gameObject;
            pso.FindProperty("controlsPanel").objectReferenceValue = controlsPanel;
            pso.FindProperty("resumeButton").objectReferenceValue = resume;
            pso.FindProperty("restartButton").objectReferenceValue = restart;
            pso.FindProperty("controlsButton").objectReferenceValue = controls;
            pso.FindProperty("mainMenuButton").objectReferenceValue = menu;
            pso.FindProperty("controlsBackButton").objectReferenceValue = back;
            pso.ApplyModifiedPropertiesWithoutUndo();
        }

        static void BuildCompletePanel(Transform canvas, LevelController controller)
        {
            RectTransform panel = Panel("Demo Complete", canvas, new Vector2(260f, 190f));
            Text title = Label(panel, "Demo complete!", 32, TextAnchor.MiddleCenter, AccentColor, big: true);
            Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -28f), new Vector2(240f, 32f));
            Text thanks = Label(panel, "Thanks for playing.", 16, TextAnchor.MiddleCenter, TextColor);
            Place(thanks.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -54f), new Vector2(240f, 20f));
            Text stats = Label(panel, "", 16, TextAnchor.MiddleCenter, TextColor);
            Place(stats.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 8f), new Vector2(240f, 44f));
            Button again = MenuButton(panel, "Play again", new Vector2(0f, -40f));
            Button menu = MenuButton(panel, "Main Menu", new Vector2(0f, -72f));

            var cso = new SerializedObject(controller);
            cso.FindProperty("completePanel").objectReferenceValue = panel.gameObject;
            cso.FindProperty("statsText").objectReferenceValue = stats;
            cso.FindProperty("playAgainButton").objectReferenceValue = again;
            cso.FindProperty("mainMenuButton").objectReferenceValue = menu;
            cso.ApplyModifiedPropertiesWithoutUndo();
        }

        static (GameObject panel, Button back) ControlsPanel(Transform parent)
        {
            RectTransform panel = Panel("Controls", parent, new Vector2(360f, 240f));
            Text title = Label(panel, "Controls", 32, TextAnchor.MiddleCenter, AccentColor, big: true);
            Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(320f, 30f));
            const string keys =
                "Move\nJump (twice in the air)\nAttack (again to combo)\nRoll\nDrop through planks\nWall jump\nPause";
            const string binds =
                "A / D  or  arrows\nSpace / Z\nJ / X / left click\nK / C / Shift\nDown + Jump\nJump on a wall\nEsc";
            Text left = Label(panel, keys, 16, TextAnchor.UpperLeft, TextColor);
            Place(left.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(-75f, 4f), new Vector2(170f, 120f));
            Text right = Label(panel, binds, 16, TextAnchor.UpperLeft, AccentColor);
            Place(right.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(95f, 4f), new Vector2(150f, 120f));
            Text pad = Label(panel, "Gamepad: stick, A jump, X attack, B roll, Start pause", 16, TextAnchor.MiddleCenter, new Color(0.7f, 0.68f, 0.78f));
            Place(pad.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 50f), new Vector2(340f, 16f));
            Button back = MenuButton(panel, "Back", new Vector2(0f, -94f));
            panel.gameObject.SetActive(false);
            return (panel.gameObject, back);
        }

        /// <summary>Third-party assets used while they're in the project.</summary>
        static (GameObject panel, Button back) CreditsPanel(Transform parent)
        {
            RectTransform panel = Panel("Credits", parent, new Vector2(360f, 200f));
            Text title = Label(panel, "Credits", 32, TextAnchor.MiddleCenter, AccentColor, big: true);
            Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(320f, 30f));
            const string credits =
                "Fonts\n" +
                "m5x7 and m6x11 by Daniel Linssen\n" +
                "managore.itch.io\n" +
                "\n" +
                "Cave art, props and scorpions\n" +
                "Cave Platformer Tileset by Iphigenia Pixels\n" +
                "Unity Asset Store";
            Text body = Label(panel, credits, 16, TextAnchor.UpperCenter, TextColor);
            Place(body.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 6f), new Vector2(340f, 110f));
            Button back = MenuButton(panel, "Back", new Vector2(0f, -74f));
            panel.gameObject.SetActive(false);
            return (panel.gameObject, back);
        }

        // ---------- Small UI builders ----------

        static RectTransform MakeRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            return rt;
        }

        static void Place(RectTransform rt, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
        }

        static RectTransform Panel(string name, Transform parent, Vector2 size)
        {
            RectTransform rt = MakeRect(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size);
            var image = rt.gameObject.AddComponent<Image>();
            image.sprite = PackArt.Own("UI/White.png");
            image.color = PanelColor;
            rt.gameObject.AddComponent<Outline>().effectColor = new Color(0.55f, 0.35f, 0.75f, 0.9f);
            return rt;
        }

        /// <summary>Pixel-font text. Sizes must be multiples of 16 for the fonts to stay crisp.</summary>
        static Text Label(Transform parent, string text, int size, TextAnchor anchor, Color color, bool big = false)
        {
            RectTransform rt = MakeRect("Text", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(200f, 30f));
            var t = rt.gameObject.AddComponent<Text>();
            t.font = big ? fontBig : fontSmall;
            t.text = text;
            t.fontSize = size;
            t.alignment = anchor;
            t.color = color;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        static Button MenuButton(Transform parent, string text, Vector2 position)
        {
            RectTransform rt = MakeRect(text + " Button", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), position, new Vector2(120f, 24f));
            var image = rt.gameObject.AddComponent<Image>();
            image.sprite = PackArt.Own("UI/White.png");
            image.color = Color.white;
            var button = rt.gameObject.AddComponent<Button>();
            ColorBlock colors = button.colors;
            colors.normalColor = ButtonColor;
            colors.highlightedColor = new Color(0.42f, 0.24f, 0.58f, 1f);
            colors.selectedColor = new Color(0.42f, 0.24f, 0.58f, 1f);
            colors.pressedColor = new Color(0.6f, 0.38f, 0.8f, 1f);
            colors.fadeDuration = 0.05f;
            button.colors = colors;
            Text label = Label(rt, text, 16, TextAnchor.MiddleCenter, TextColor);
            Place(label.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, rt.sizeDelta);
            return button;
        }
    }
}
