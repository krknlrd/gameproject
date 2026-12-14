using System.Collections.Generic;
using System.IO;
using System.Linq;
using Firstgame.Player;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.U2D.Aseprite;
using UnityEngine;

namespace Firstgame.EditorTools
{
    /// <summary>
    /// Menu: Tools > Firstgame > Apply Rogue Art.
    /// Sets pixel-art import settings on the rogue sprites, builds the Idle, Run, jump-pose
    /// (Rise, Apex, Fall, Land) and, if its frames exist, Roll clips and the Animator Controller, and puts the rogue on the Player prefab's Visual child
    /// (replacing the placeholder square) and sizes its box collider to the art. Also builds the combo
    /// swings (Attack1, Attack2) from the Aseprite files in Attack/. Safe to run again; it updates the clips and controller in place.
    /// </summary>
    public static class RogueArtSetup
    {
        const string ArtFolder = "Assets/_Project/Art/Characters/Rogue";
        const string SidePath = ArtFolder + "/Rogue_Side.png";
        const string FrontPath = ArtFolder + "/Rogue_Front.png";
        // Optional: Idle/Rogue_Idle_<n>.png, a breathing loop drawn from the 3/4 front pose.
        // Without the folder, Idle is the single Rogue_Front pose.
        const string IdleFolder = ArtFolder + "/Idle";
        const string RunFolder = ArtFolder + "/Run";
        const string JumpFolder = ArtFolder + "/Jump";
        const string AnimFolder = ArtFolder + "/Animations";
        const string IdleClipPath = AnimFolder + "/Rogue_Idle.anim";
        const string RunClipPath = AnimFolder + "/Rogue_Run.anim";
        // Single-pose air and landing states; each sprite is Jump/Rogue_Jump_<name>.png.
        static readonly string[] JumpPoses = { "Rise", "Apex", "Fall", "Land" };
        // Optional single pose shown while sliding down a wall. Drawn facing right with the wall
        // on its left (the controller faces the player away from the wall), touching column 25,
        // the collider's edge.
        const string WallSlidePath = JumpFolder + "/Rogue_WallSlide.png";
        const string WallSlideClipPath = AnimFolder + "/Rogue_WallSlide.anim";
        // Optional: Roll/Rogue_Roll_<n>.png. Delete the folder and re-run the menu to drop the roll.
        const string RollFolder = ArtFolder + "/Roll";
        const string RollClipPath = AnimFolder + "/Rogue_Roll.anim";
        // Optional combo swings, one Aseprite file each, drawn on a 96 x 96 canvas with the
        // rogue's 64 x 64 canvas at (10, 32) from the top left. The importer merges the layers
        // of each frame into one sprite; the state names must match PlayerAnimation.
        const string AttackFolder = ArtFolder + "/Attack";
        static readonly string[] AttackNames = { "Attack1", "Attack2" };
        // Same spot as Pivot, moved into the bigger canvas: x 10 + 32 px, y 13 + 17 px from the bottom.
        static readonly Vector2 AttackPivot = new(42f / 96f, 30f / 96f);
        // The frames are 83 ms each in Aseprite.
        const float AttackFps = 12f;
        const string ControllerPath = AnimFolder + "/Rogue.controller";
        const string PlayerPrefabPath = "Assets/_Project/Prefabs/Player.prefab";

        // 16 px = 1 unit = 1 tile, the same as the tiles. The rogue (~37 px tall, ~15 px wide)
        // is about 2.3 tiles tall.
        const float PixelsPerUnit = 16f;
        // Player collider, in units: 14 x 34 px, so the hood sticks out ~3 px above it.
        // TestRoomBuilder uses this too, and applying the art sets it on the prefab.
        public static readonly Vector2 ColliderSize = new(14f / 16f, 34f / 16f);
        // Rounds the collider's corners by half a pixel so it glides over seams; the box's size
        // is reduced by twice this, so the outer size stays ColliderSize.
        public const float ColliderEdgeRadius = 1f / 32f;
        // The pivot sits on the collider's centre: the feet end 13 px above the bottom of the
        // 64 px canvas, and the collider's bottom is 17 px (half of 34) below its centre.
        static readonly Vector2 Pivot = new(0.5f, (13f + 17f) / 64f);

        const float RunFps = 12f;
        // 6 frames at 9 fps: one breath every 0.67 s.
        const float IdleFps = 9f;
        // Placeholder speed: 10 frames at 20 fps = 0.5 s. Change it here (and re-run the menu)
        // or directly on Rogue_Roll.anim to match your rollDuration. The clip doesn't loop,
        // so a roll that lasts longer than the clip holds the last (standing) frame.
        const float RollFps = 20f;

        [MenuItem("Tools/Firstgame/Apply Rogue Art")]
        public static void ApplyFromMenu()
        {
            if (ApplyToPlayerPrefab())
                Debug.Log("Rogue art applied to " + PlayerPrefabPath + ". Press Play to try it.");
        }

        /// <summary>Returns false (and logs why) if the art or the prefab is missing.</summary>
        public static bool ApplyToPlayerPrefab()
        {
            if (!File.Exists(SidePath))
            {
                Debug.LogWarning("Rogue art not found at " + SidePath + "; Player keeps the placeholder.");
                return false;
            }

            string[] runPaths = NumberedFrames(RunFolder, "Rogue_Run_");
            string[] rollPaths = Directory.Exists(RollFolder) ? NumberedFrames(RollFolder, "Rogue_Roll_") : new string[0];

            string[] jumpPaths = JumpPoses.Select(p => $"{JumpFolder}/Rogue_Jump_{p}.png").ToArray();
            string missing = jumpPaths.FirstOrDefault(p => !File.Exists(p));
            if (missing != null)
            {
                Debug.LogError("Missing jump sprite: " + missing);
                return false;
            }

            string[] idlePaths = Directory.Exists(IdleFolder) ? NumberedFrames(IdleFolder, "Rogue_Idle_") : new string[0];

            bool hasWallSlide = File.Exists(WallSlidePath);
            string[] extraPaths = hasWallSlide ? new[] { WallSlidePath } : new string[0];

            foreach (string path in runPaths.Concat(jumpPaths).Concat(rollPaths).Concat(idlePaths).Concat(extraPaths).Append(SidePath).Append(FrontPath))
                ConfigureSprite(path);

            // Idle uses the 3/4 front pose. It is turned slightly to the right, so the
            // controller's scale flip works for it just like for the side-view run frames.
            Sprite idle = AssetDatabase.LoadAssetAtPath<Sprite>(FrontPath);
            Sprite[] run = runPaths.Select(AssetDatabase.LoadAssetAtPath<Sprite>).ToArray();

            Directory.CreateDirectory(AnimFolder);
            AnimationClip idleClip = idlePaths.Length > 0
                ? CreateSpriteClip(IdleClipPath, idlePaths.Select(AssetDatabase.LoadAssetAtPath<Sprite>).ToArray(), IdleFps)
                : CreateSpriteClip(IdleClipPath, new[] { idle }, RunFps);
            AnimationClip runClip = CreateSpriteClip(RunClipPath, run, RunFps);

            var states = new List<(string name, AnimationClip clip)> { ("Idle", idleClip), ("Run", runClip) };
            for (int i = 0; i < JumpPoses.Length; i++)
            {
                Sprite pose = AssetDatabase.LoadAssetAtPath<Sprite>(jumpPaths[i]);
                string clipPath = $"{AnimFolder}/Rogue_{JumpPoses[i]}.anim";
                states.Add((JumpPoses[i], CreateSpriteClip(clipPath, new[] { pose }, RunFps)));
            }

            if (hasWallSlide)
            {
                Sprite wallSlide = AssetDatabase.LoadAssetAtPath<Sprite>(WallSlidePath);
                states.Add(("WallSlide", CreateSpriteClip(WallSlideClipPath, new[] { wallSlide }, RunFps)));
            }
            else
            {
                AssetDatabase.DeleteAsset(WallSlideClipPath); // pose removed: drop its clip too
            }

            if (rollPaths.Length > 0)
            {
                Sprite[] roll = rollPaths.Select(AssetDatabase.LoadAssetAtPath<Sprite>).ToArray();
                states.Add(("Roll", CreateSpriteClip(RollClipPath, roll, RollFps, loop: false)));
            }
            else
            {
                AssetDatabase.DeleteAsset(RollClipPath); // roll art removed: drop its clip too
            }

            foreach (string attack in AttackNames)
            {
                string asePath = $"{AttackFolder}/Rogue_{attack}.aseprite";
                string clipPath = $"{AnimFolder}/Rogue_{attack}.anim";
                Sprite[] frames = File.Exists(asePath) ? LoadAsepriteFrames(asePath) : new Sprite[0];
                if (frames.Length > 0)
                    states.Add((attack, CreateSpriteClip(clipPath, frames, AttackFps, loop: false)));
                else
                    AssetDatabase.DeleteAsset(clipPath); // art removed: drop its clip too
            }

            AnimatorController controller = CreateController(states);

            GameObject root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            try
            {
                Transform visual = root.transform.Find("Visual");
                if (visual == null)
                {
                    Debug.LogError("Player prefab has no 'Visual' child.");
                    return false;
                }

                // Older prefabs used a capsule; swap it for the box, keeping its physics material.
                var capsule = root.GetComponent<CapsuleCollider2D>();
                var box = root.GetComponent<BoxCollider2D>();
                if (box == null) box = root.AddComponent<BoxCollider2D>();
                if (capsule != null)
                {
                    if (box.sharedMaterial == null) box.sharedMaterial = capsule.sharedMaterial;
                    Object.DestroyImmediate(capsule, true);
                }
                ConfigureCollider(box);

                // The placeholder square was stretched to the capsule size; the sprite is sized by PPU instead.
                visual.localScale = Vector3.one;

                Transform marker = visual.Find("Facing Marker");
                if (marker != null) Object.DestroyImmediate(marker.gameObject);

                // The placeholder slash boxes are gone: the swings draw their own trails.
                foreach (string slash in new[] { "Slash Side", "Slash Up", "Slash Down" })
                {
                    Transform t = root.transform.Find(slash);
                    if (t != null) Object.DestroyImmediate(t.gameObject);
                }

                var sr = visual.GetComponent<SpriteRenderer>();
                sr.sprite = idle;
                sr.color = Color.white;

                var animator = visual.GetComponent<Animator>();
                if (animator == null) animator = visual.gameObject.AddComponent<Animator>();
                animator.runtimeAnimatorController = controller;

                var playerAnimation = root.GetComponent<PlayerAnimation>();
                if (playerAnimation == null) playerAnimation = root.AddComponent<PlayerAnimation>();
                var so = new SerializedObject(playerAnimation);
                so.FindProperty("animator").objectReferenceValue = animator;
                so.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            AssetDatabase.SaveAssets();
            return true;
        }

        public static void ConfigureCollider(BoxCollider2D box)
        {
            box.edgeRadius = ColliderEdgeRadius;
            box.size = ColliderSize - 2f * ColliderEdgeRadius * Vector2.one;
            box.offset = Vector2.zero;
        }

        /// <summary>All "<prefix><n>.png" files in a folder, ordered by n.</summary>
        static string[] NumberedFrames(string folder, string prefix)
        {
            return Directory.GetFiles(folder, prefix + "*.png")
                .Select(p => p.Replace('\\', '/'))
                .OrderBy(p => int.Parse(Path.GetFileNameWithoutExtension(p).Substring(prefix.Length)))
                .ToArray();
        }

        /// <summary>
        /// Sets pixel-art import settings on an Aseprite file and returns one sprite per frame, in
        /// order. The pivot is placed on the canvas, so trimmed frames still line up.
        /// </summary>
        static Sprite[] LoadAsepriteFrames(string path)
        {
            if (AssetImporter.GetAtPath(path) is not AsepriteImporter importer)
            {
                Debug.LogError("Not imported as an Aseprite file: " + path);
                return new Sprite[0];
            }

            importer.importMode = FileImportModes.AnimatedSprite;
            importer.layerImportMode = LayerImportModes.MergeFrame;
            importer.spritePixelsPerUnit = PixelsPerUnit;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.pivotSpace = PivotSpaces.Canvas;
            importer.pivotAlignment = SpriteAlignment.Custom;
            importer.customPivotPosition = AttackPivot;
            importer.spriteMeshType = SpriteMeshType.FullRect;
            importer.generateAnimationClips = false; // the clip is built here, like the others
            importer.generateModelPrefab = false;
            TextureImporterPlatformSettings platform = importer.GetImporterPlatformSettings(EditorUserBuildSettings.activeBuildTarget);
            platform.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SetImporterPlatformSettings(platform);
            importer.SaveAndReimport();

            // Merged frames are named "Frame_<n>".
            Sprite[] frames = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>()
                .OrderBy(s => int.Parse(s.name.Substring(s.name.LastIndexOf('_') + 1)))
                .ToArray();
            int expected = importer.asepriteFile != null ? importer.asepriteFile.noOfFrames : frames.Length;
            if (frames.Length != expected)
                Debug.LogWarning($"{path}: {frames.Length} sprites for {expected} frames (identical frames may have been merged).");
            return frames;
        }

        static void ConfigureSprite(string path)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer == null)
            {
                AssetDatabase.ImportAsset(path);
                importer = (TextureImporter)AssetImporter.GetAtPath(path);
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = PixelsPerUnit;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)SpriteAlignment.Custom;
            settings.spritePivot = Pivot;
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);

            importer.SaveAndReimport();
        }

        /// <summary>
        /// Builds the clip, or rewrites it in place if it exists. Rewriting (instead of deleting and
        /// re-creating) keeps references from open scenes valid; a re-created asset leaves them pointing
        /// at the destroyed object until the scene is reopened.
        /// </summary>
        static AnimationClip CreateSpriteClip(string path, Sprite[] frames, float fps, bool loop = true)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            bool isNew = clip == null;
            if (isNew) clip = new AnimationClip();
            else
            {
                clip.ClearCurves();
                foreach (EditorCurveBinding old in AnimationUtility.GetObjectReferenceCurveBindings(clip))
                    AnimationUtility.SetObjectReferenceCurve(clip, old, null);
            }
            clip.frameRate = fps;

            var binding = new EditorCurveBinding
            {
                path = "",
                type = typeof(SpriteRenderer),
                propertyName = "m_Sprite",
            };

            // One extra key at the end holds the last frame for its full duration before looping.
            var keys = new ObjectReferenceKeyframe[frames.Length + 1];
            for (int i = 0; i < frames.Length; i++)
                keys[i] = new ObjectReferenceKeyframe { time = i / fps, value = frames[i] };
            keys[frames.Length] = new ObjectReferenceKeyframe { time = frames.Length / fps, value = frames[^1] };
            AnimationUtility.SetObjectReferenceCurve(clip, binding, keys);

            AnimationClipSettings clipSettings = AnimationUtility.GetAnimationClipSettings(clip);
            clipSettings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, clipSettings);

            if (isNew) AssetDatabase.CreateAsset(clip, path);
            else EditorUtility.SetDirty(clip);
            return clip;
        }

        /// <summary>
        /// One state per clip and no transitions: PlayerAnimation picks the state in code
        /// with Animator.Play. The first entry is the default state. An existing controller is
        /// emptied and refilled in place (see CreateSpriteClip for why).
        /// </summary>
        static AnimatorController CreateController(List<(string name, AnimationClip clip)> states)
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null)
                controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);

            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            foreach (ChildAnimatorState child in sm.states)
                sm.RemoveState(child.state);

            for (int i = 0; i < states.Count; i++)
            {
                AnimatorState state = sm.AddState(states[i].name, new Vector3(300f, 60f * i, 0f));
                state.motion = states[i].clip;
                if (i == 0) sm.defaultState = state;
            }

            EditorUtility.SetDirty(controller);
            return controller;
        }
    }
}
