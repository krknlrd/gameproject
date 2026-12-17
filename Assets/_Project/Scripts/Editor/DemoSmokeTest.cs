using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Firstgame.Core;
using Firstgame.Enemies;
using Firstgame.Level;
using Firstgame.Player;
using Firstgame.UI;
using UnityEditor;
using UnityEngine;

namespace Firstgame.EditorTools
{
    /// <summary>
    /// Menu: Tools > Firstgame > Debug > Run Smoke Test (in Play mode, Demo scene).
    /// Drives the demo without a keyboard: teleports the player, fakes button presses and checks
    /// that damage, attacks, enemy death and drops, gems, spikes, checkpoints, pause and the goal
    /// work. Results go to the Console ("SMOKE" lines) and screenshots to the Captures folder.
    /// </summary>
    public static class DemoSmokeTest
    {
        static readonly List<(float delay, string name, Action action)> steps = new();
        static int index;
        static double nextTime;
        static int failures;

        static PlayerHealth health;
        static PlayerController controller;
        static PlayerInputHandler input;

        [MenuItem("Tools/Firstgame/Debug/Physics Report (Play mode)")]
        public static void PhysicsReport()
        {
            var p = UnityEngine.Object.FindAnyObjectByType<PlayerController>();
            Log($"player at {p.transform.position}, grounded {p.IsGrounded}, velocity {p.GetComponent<Rigidbody2D>().linearVelocity}, rb sim {p.GetComponent<Rigidbody2D>().simulated}, frozen {p.Frozen}");
            foreach (var comp in UnityEngine.Object.FindObjectsByType<CompositeCollider2D>(FindObjectsSortMode.None))
                Log($"composite {comp.name}: paths {comp.pathCount}, points {comp.pointCount}, enabled {comp.enabled}, layer {LayerMask.LayerToName(comp.gameObject.layer)}, bounds {comp.bounds}");
            foreach (var tc in UnityEngine.Object.FindObjectsByType<UnityEngine.Tilemaps.TilemapCollider2D>(FindObjectsSortMode.None))
                Log($"tilemap collider {tc.name}: shapes {tc.shapeCount}, composite op {tc.compositeOperation}");
            foreach (var tc in UnityEngine.Object.FindObjectsByType<UnityEngine.Tilemaps.TilemapCollider2D>(FindObjectsSortMode.None))
            {
                var map = tc.GetComponent<UnityEngine.Tilemaps.Tilemap>();
                var tile = map.GetTile(new Vector3Int(6, 2, 0));
                Log($"{tc.name}: tiles {map.GetUsedTilesCount()}, tile at (6,2) {(tile != null ? tile.name : "none")}, collider type there {map.GetColliderType(new Vector3Int(6, 2, 0))}, hasChanges {tc.hasTilemapChanges}");
                tc.ProcessTilemapChanges();
                Log($"{tc.name}: shapes after ProcessTilemapChanges {tc.shapeCount}");
            }
            Collider2D floor = Physics2D.OverlapPoint(new Vector2(6.5f, 3.5f));
            Log($"overlap at (6.5,3.5): {(floor != null ? floor.name : "nothing")}; simulationMode {Physics2D.simulationMode}; gravity {Physics2D.gravity}");
        }

        [MenuItem("Tools/Firstgame/Debug/Camera Test Room 3 (Play mode)")]
        public static void CameraTestRoom3()
        {
            health = UnityEngine.Object.FindAnyObjectByType<PlayerHealth>();
            controller = health.GetComponent<PlayerController>();
            input = health.GetComponent<PlayerInputHandler>();
            failures = 0;
            steps.Clear();
            Step(0f, "walk in", () => Teleport(new Vector3(98f, 5.1f)));       // room 2, by the door
            Step(1.5f, "enter shaft", () => Teleport(new Vector3(104f, 5.1f)));
            for (int i = 0; i < 6; i++)
            {
                int n = i;
                Step(0.5f, "sample " + n, () =>
                {
                    var brain = Camera.main.GetComponent<Unity.Cinemachine.CinemachineBrain>();
                    var live = brain.ActiveVirtualCamera as Component;
                    Log($"t+{n * 0.5f:0.0}s camera {Camera.main.transform.position}, live {(live != null ? live.transform.parent.name + " at " + live.transform.position : "none")}, blending {brain.IsBlending}, player {health.transform.position}");
                });
            }
            Step(0.1f, "shot", () => Shot("cam_room3"));
            index = 0;
            nextTime = EditorApplication.timeSinceStartup + 0.2;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
        }

        [MenuItem("Tools/Firstgame/Debug/Aspect Captures (Play mode)")]
        public static void AspectCaptures()
        {
            Type gameViewType = typeof(Editor).Assembly.GetType("UnityEditor.GameView");
            Type sizesType = typeof(Editor).Assembly.GetType("UnityEditor.GameViewSizes");
            object sizes = sizesType.BaseType!.GetProperty("instance")!.GetValue(null);
            object group = sizesType.GetProperty("currentGroup")!.GetValue(sizes);
            var texts = (string[])group.GetType().GetMethod("GetDisplayTexts")!.Invoke(group, null);
            EditorWindow gameView = EditorWindow.GetWindow(gameViewType, false, null, false);
            MethodInfo select = gameViewType.GetMethod("SizeSelectionCallback", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            int original = (int)gameViewType.GetProperty("selectedSizeIndex", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!.GetValue(gameView);

            steps.Clear();
            failures = 0;
            var wanted = new List<int>();
            for (int i = 0; i < texts.Length; i++)
                if (texts[i].Contains("Free Aspect") || texts[i].Contains("4:3") || texts[i].Contains("16:10") || texts[i].Contains("5:4") || texts[i].Contains("1600x1200"))
                    wanted.Add(i);
            foreach (int i in wanted)
            {
                int n = i;
                string label = texts[i].Split(' ')[0].Replace(":", "x");
                Step(0.3f, "size " + texts[i], () => { select.Invoke(gameView, new object[] { n, null }); gameView.Repaint(); });
                Step(0.8f, "shot " + texts[i], () => { Shot("aspect_" + n + "_" + label); Log("captured " + texts[n] + " at " + Screen.width + "x" + Screen.height); });
            }
            if (wanted.Count > 0)
            {
                int last = wanted[wanted.Count - 1];
                Step(0.3f, "pause", () =>
                {
                    var pause = UnityEngine.Object.FindAnyObjectByType<PauseMenu>();
                    if (pause != null) typeof(PauseMenu).GetMethod("Open", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(pause, null);
                });
                Step(0.6f, "pause shot", () => Shot("aspect_pause_" + last));
                Step(0.3f, "unpause", () =>
                {
                    var pause = UnityEngine.Object.FindAnyObjectByType<PauseMenu>();
                    if (pause != null) typeof(PauseMenu).GetMethod("Close", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(pause, null);
                });
            }
            Step(0.3f, "restore", () => select.Invoke(gameView, new object[] { original, null }));
            index = 0;
            nextTime = EditorApplication.timeSinceStartup + 0.2;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            Log("aspect sizes: " + string.Join(" | ", texts));
        }

        [MenuItem("Tools/Firstgame/Debug/Run Smoke Test (Play mode)")]
        public static void Run()
        {
            if (!EditorApplication.isPlaying) { Debug.LogError("SMOKE: enter Play mode in the Demo scene first."); return; }
            health = UnityEngine.Object.FindAnyObjectByType<PlayerHealth>();
            controller = health.GetComponent<PlayerController>();
            input = health.GetComponent<PlayerInputHandler>();
            failures = 0;
            Directory.CreateDirectory("Captures");
            BuildSteps();
            index = 0;
            nextTime = EditorApplication.timeSinceStartup + 0.5;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            Log("started");
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying) { EditorApplication.update -= Tick; return; }
            // An unfocused editor doesn't run game frames on its own; ask for one every editor tick.
            if (EditorApplication.isPaused) EditorApplication.isPaused = false;
            EditorApplication.QueuePlayerLoopUpdate();
            if (EditorApplication.timeSinceStartup < nextTime) return;
            if (index >= steps.Count)
            {
                EditorApplication.update -= Tick;
                Log(failures == 0 ? "ALL PASSED" : $"{failures} FAILED");
                return;
            }
            (float _, string name, Action action) = steps[index++];
            try { action(); }
            catch (Exception e) { Fail($"{name}: exception {e.Message}"); }
            if (index < steps.Count) nextTime = EditorApplication.timeSinceStartup + steps[index].delay;
        }

        static void Step(float delay, string name, Action action) => steps.Add((delay, name, action));

        static void BuildSteps()
        {
            steps.Clear();
            int hpBefore = 0, gemsBefore = 0;
            Scorpion target = null;
            Vector3 safeSpot = default;

            Step(0f, "start", () =>
            {
                Check(health.Current == health.Max, $"full health at start ({health.Current}/{health.Max})");
                Shot("01_start");
            });

            // --- A scorpion hurts the player ---
            Step(0.2f, "meet scorpion", () =>
            {
                target = Nearest<Scorpion>(health.transform.position);
                hpBefore = health.Current;
                Teleport(target.transform.position + Vector3.left * 1.2f + Vector3.up * 0.1f);
            });
            Step(2.0f, "scorpion hurt player", () =>
            {
                Check(health.Current < hpBefore, $"scorpion damaged the player ({hpBefore} -> {health.Current})");
                Shot("02_hurt");
            });

            // --- The player kills it with the combo ---
            Step(1.2f, "attack", () =>
            {
                if (target == null) target = Nearest<Scorpion>(health.transform.position);
                AttackAt(target);
            });
            Step(0.45f, "hit sparks", () => Shot("03a_hit"));
            for (int i = 2; i <= 7; i++) Step(i == 2 ? 0.3f : 0.75f, "attack " + i, () => AttackAt(target));
            Step(1.5f, "scorpion died", () =>
            {
                Check(target == null, "scorpion killed by attacks");
                Shot("03_after_kill");
            });
            Step(0.8f, "collect drop", () =>
            {
                gemsBefore = Gem.Collected;
                Gem drop = Nearest<Gem>(health.transform.position);
                Check(drop != null, "a gem exists near the kill (drop or placed)");
                if (drop != null) Teleport(drop.transform.position + Vector3.down * 0.5f);
            });
            Step(0.6f, "gem collected", () => Check(Gem.Collected == gemsBefore + 1, $"gem collected ({gemsBefore} -> {Gem.Collected})"));

            // --- Spikes put you back on safe ground ---
            Step(0.5f, "go to spikes", () =>
            {
                Spikes spikes = Nearest<Spikes>(new Vector3(60f, 2f));
                safeSpot = spikes.transform.position + new Vector3(-8f, 3.2f, 0f); // floor left of the pit
                Teleport(safeSpot);
            });
            Step(1.0f, "step on spikes", () =>
            {
                health.Heal(health.Max);   // so the spike hit isn't fatal
                hpBefore = health.Current;
                Spikes spikes = Nearest<Spikes>(new Vector3(60f, 2f));
                Teleport(spikes.transform.position + Vector3.up * 1.2f);
            });
            Step(1.5f, "spike respawn", () =>
            {
                Check(health.Current == hpBefore - 1, $"spikes cost 1 HP ({hpBefore} -> {health.Current})");
                Check(Vector2.Distance(health.transform.position, safeSpot) < 2.5f, $"back on safe ground (at {health.transform.position}, safe {safeSpot})");
                Shot("04_after_spikes");
            });

            // --- Room 4: fall off the first plank onto the spike floor ---
            Step(0.5f, "room 4 floor", () => Teleport(new Vector3(152f, 31.2f)));
            Step(1.0f, "room 4 plank", () => Teleport(new Vector3(158.5f, 34.2f)));
            Step(1.0f, "fall on spikes", () =>
            {
                health.Heal(health.Max);
                hpBefore = health.Current;
                Teleport(new Vector3(158.5f, 31.3f));
            });
            Step(2.5f, "no spike loop", () =>
            {
                Check(health.Current == hpBefore - 1, $"one spike hit only ({hpBefore} -> {health.Current})");
                Check(health.transform.position.x < 155.6f && health.transform.position.y > 30f,
                    $"respawned on the floor before the spikes (at {health.transform.position})");
                Shot("04b_room4_spikes");
            });

            // --- Checkpoint heals and sets respawn ---
            Step(0.5f, "checkpoint", () =>
            {
                Checkpoint cp = Nearest<Checkpoint>(new Vector3(84f, 4f));
                Teleport(cp.transform.position + Vector3.up * 1.1f);
            });
            Step(0.8f, "checkpoint healed", () =>
            {
                Check(health.Current == health.Max, $"checkpoint healed to full ({health.Current})");
                Shot("05_checkpoint");
            });

            // --- Pause ---
            Step(0.5f, "pause", () =>
            {
                var pause = UnityEngine.Object.FindAnyObjectByType<PauseMenu>();
                typeof(PauseMenu).GetMethod("Open", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(pause, null);
            });
            Step(0.5f, "paused", () =>
            {
                Check(Time.timeScale == 0f && GamePause.IsPaused, "pause freezes time");
                Shot("06_pause");
            });
            Step(0.5f, "unpause", () =>
            {
                var pause = UnityEngine.Object.FindAnyObjectByType<PauseMenu>();
                typeof(PauseMenu).GetMethod("Close", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(pause, null);
            });
            Step(0.3f, "unpaused", () => Check(Time.timeScale == 1f && !PlayerInputHandler.Blocked, "resume restores time and input"));

            // --- Walking into the next room freezes the game while the camera moves ---
            Step(0.5f, "stand by door", () => Teleport(new Vector3(39f, 5.1f)));
            Step(1.0f, "walk through", () => Teleport(new Vector3(45f, 5.1f)));
            Step(0.15f, "frozen", () => Check(GamePause.IsFrozen && Time.timeScale == 0f && PlayerInputHandler.Blocked,
                "game frozen during room transition"));
            Step(1.2f, "unfrozen", () => Check(!GamePause.IsFrozen && Time.timeScale == 1f && !PlayerInputHandler.Blocked,
                "game runs again after the transition"));

            // --- Rooms: visit each and screenshot ---
            foreach (Room room in UnityEngine.Object.FindObjectsByType<Room>(FindObjectsSortMode.None))
            {
                Room r = room;
                Step(0.4f, "visit " + r.name, () =>
                {
                    Rect rect = r.WorldRect;
                    Teleport(new Vector3(rect.xMin + 5f, rect.yMin + 5.2f));
                });
                Step(1.6f, "shot " + r.name, () =>
                {
                    var manager = UnityEngine.Object.FindAnyObjectByType<RoomManager>();
                    Check(manager.Current == r, $"room camera switched to {r.name}");
                    Shot("07_" + r.name);
                });
            }

            // --- Scorpions stayed in their rooms, away from the doorways ---
            Step(0.2f, "scorpions in rooms", () =>
            {
                Room[] rooms = UnityEngine.Object.FindObjectsByType<Room>(FindObjectsSortMode.None);
                int outside = 0, total = 0;
                foreach (Scorpion sc in UnityEngine.Object.FindObjectsByType<Scorpion>(FindObjectsSortMode.None))
                {
                    total++;
                    bool ok = false;
                    foreach (Room room in rooms)
                    {
                        Rect r = room.WorldRect;
                        float x = sc.transform.position.x;
                        if (r.Contains(sc.transform.position) && x >= r.xMin + 2.4f && x <= r.xMax - 2.4f) ok = true;
                    }
                    if (!ok) { outside++; Log($"scorpion out of place at {sc.transform.position}"); }
                }
                Check(outside == 0, $"all {total} scorpions inside their rooms");
            });

            // --- Doorway between room 2 and the shaft, with the camera on room 2 ---
            Scorpion hallScorpion = null;
            Step(0.3f, "approach doorway", () =>
            {
                health.Heal(health.Max);
                Teleport(new Vector3(96f, 5.1f));
            });
            Step(1.2f, "set up doorway", () =>
            {
                hallScorpion = null;
                Scorpion shaftScorpion = null;
                foreach (Scorpion sc in UnityEngine.Object.FindObjectsByType<Scorpion>(FindObjectsSortMode.None))
                {
                    float x = sc.transform.position.x;
                    if (x > 80f && x < 101f) hallScorpion = sc;
                    if (x > 101f && x < 144f && sc.transform.position.y < 10f) shaftScorpion = sc;
                }
                if (hallScorpion != null) hallScorpion.enabled = false;      // only the shaft one can act
                if (shaftScorpion != null) shaftScorpion.transform.position = new Vector3(104f, 4.05f);
                hpBefore = health.Current;
                Teleport(new Vector3(101.2f, 5.1f));                         // in the doorway, camera still on room 2
            });
            Step(3.0f, "shaft scorpion ignores", () =>
            {
                Check(RoomManager.Instance.Current != null && RoomManager.Instance.Current.name.Contains("Spike Hall"), "camera still on room 2 in the doorway");
                Check(health.Current == hpBefore, $"shaft scorpion doesn't hit a player in room 2's view ({hpBefore} -> {health.Current})");
                if (hallScorpion != null) hallScorpion.enabled = true;
                hpBefore = health.Current;
                Teleport(new Vector3(101.2f, 5.1f));
            });
            Step(4.0f, "hall scorpion reaches", () =>
            {
                Check(health.Current < hpBefore, $"room 2 scorpion reaches into the doorway ({hpBefore} -> {health.Current})");
                Shot("07b_doorway");
            });

            // --- Death respawns at the checkpoint ---
            Step(0.5f, "die", () =>
            {
                for (int i = 0; i < 10 && health.Current > 0; i++)
                {
                    typeof(PlayerHealth).GetField("invulnerableUntil", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(health, 0f);
                    health.TakeDamage(1, health.transform.position + Vector3.right);
                }
            });
            Step(2.0f, "respawned", () => Check(health.Current == health.Max && !health.IsRespawning, $"respawned with full health ({health.Current})"));

            // --- Goal ---
            Step(0.5f, "goal", () =>
            {
                LevelGoal goal = UnityEngine.Object.FindAnyObjectByType<LevelGoal>();
                Teleport(goal.transform.position + Vector3.up * 1.1f);
            });
            Step(1.0f, "chest opening", () => Shot("08_goal"));
            Step(3.5f, "complete screen", () =>
            {
                Check(LevelController.IsComplete, "level complete");
                Shot("09_complete");
            });

            // --- End screen -> main menu -> Start -> back in the level ---
            Step(0.5f, "to main menu", () => ClickButton("Main Menu Button", inside: "Demo Complete"));
            Step(2.5f, "main menu loaded", () =>
            {
                Check(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "MainMenu", "main menu loaded");
                Shot("10_main_menu");
            });
            Step(1.5f, "controls", () => ClickButton("Controls Button", inside: "Main"));
            Step(0.6f, "controls shown", () => Shot("11_controls"));
            Step(0.3f, "back", () => ClickButton("Back Button", inside: "Controls"));
            Step(0.5f, "start", () => ClickButton("Start Button", inside: "Main"));
            Step(2.5f, "demo loaded again", () =>
            {
                Check(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "Demo", "Start loads the demo");
                var p = UnityEngine.Object.FindAnyObjectByType<PlayerHealth>();
                Check(p != null && p.Current == p.Max && Gem.Collected == 0, "fresh level after reload (full health, 0 gems)");
                Shot("12_reloaded");
            });
        }

        // ---------- Helpers ----------

        static void Teleport(Vector3 position)
        {
            if (controller == null)   // after a scene reload
            {
                health = UnityEngine.Object.FindAnyObjectByType<PlayerHealth>();
                controller = health.GetComponent<PlayerController>();
                input = health.GetComponent<PlayerInputHandler>();
            }
            controller.ResetTo(position);
        }

        static void ClickButton(string name, string inside)
        {
            foreach (var b in UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsSortMode.None))
            {
                if (b.name == name && b.transform.parent != null && b.transform.parent.name == inside)
                {
                    b.onClick.Invoke();
                    Log("clicked " + name);
                    return;
                }
            }
            Fail($"button {name} in {inside} not found");
        }

        // Stand just left of the target, face it and press attack.
        static void AttackAt(Scorpion target)
        {
            if (target == null) return;
            Teleport(target.transform.position + Vector3.left * 1.2f + Vector3.up * 0.1f);
            controller.TurnTo(1);
            PressAttack();
        }

        static void PressAttack()
        {
            typeof(PlayerInputHandler).GetField("lastAttackPress", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(input, Time.time);
        }

        static T Nearest<T>(Vector3 from) where T : Component
        {
            T best = null;
            float bestDistance = float.MaxValue;
            foreach (T c in UnityEngine.Object.FindObjectsByType<T>(FindObjectsSortMode.None))
            {
                float d = (c.transform.position - from).sqrMagnitude;
                if (d < bestDistance) { bestDistance = d; best = c; }
            }
            return best;
        }

        static void Shot(string name) => ScreenCapture.CaptureScreenshot($"Captures/smoke_{name}.png");

        static void Check(bool ok, string what)
        {
            if (ok) Log("PASS " + what);
            else Fail(what);
        }

        static void Fail(string what)
        {
            failures++;
            Debug.LogWarning("SMOKE: FAIL " + what);
        }

        static void Log(string what) => Debug.Log($"SMOKE: {what}   [frame {Time.frameCount}, t {Time.time:0.0}, timeScale {Time.timeScale}, focused {UnityEditorInternal.InternalEditorUtility.isApplicationActive}, paused {EditorApplication.isPaused}]");
    }
}
