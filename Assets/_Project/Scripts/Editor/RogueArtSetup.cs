using System.IO;
using System.Linq;
using Firstgame.Player;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Firstgame.EditorTools
{
    /// <summary>
    /// Menu: Tools > Firstgame > Apply Rogue Art.
    /// Sets pixel-art import settings on the rogue sprites, builds the Idle and Run clips and the
    /// Animator Controller, and puts the rogue on the Player prefab's Visual child
    /// (replacing the placeholder square). Safe to run again; it rebuilds the clips and controller.
    /// </summary>
    public static class RogueArtSetup
    {
        const string ArtFolder = "Assets/_Project/Art/Characters/Rogue";
        const string SidePath = ArtFolder + "/Rogue_Side.png";
        const string FrontPath = ArtFolder + "/Rogue_Front.png";
        const string RunFolder = ArtFolder + "/Run";
        const string AnimFolder = ArtFolder + "/Animations";
        const string IdleClipPath = AnimFolder + "/Rogue_Idle.anim";
        const string RunClipPath = AnimFolder + "/Rogue_Run.anim";
        const string ControllerPath = AnimFolder + "/Rogue.controller";
        const string PlayerPrefabPath = "Assets/_Project/Prefabs/Player.prefab";

        // 20 px = 1 unit makes the rogue (~37 px tall, ~15 px wide) match the player's
        // 0.75 x 1.8 capsule. Note: the placeholder tiles use 16 px per unit.
        const float PixelsPerUnit = 20f;
        // The pivot sits on the capsule's centre: the feet end 13 px above the bottom of the
        // 64 px canvas, and the capsule's bottom is 0.9 units (18 px) below its centre.
        static readonly Vector2 Pivot = new(0.5f, 31f / 64f);

        const float RunFps = 12f;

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

            string[] runPaths = Directory.GetFiles(RunFolder, "Rogue_Run_*.png")
                .Select(p => p.Replace('\\', '/'))
                .OrderBy(p => int.Parse(Path.GetFileNameWithoutExtension(p).Substring("Rogue_Run_".Length)))
                .ToArray();

            foreach (string path in runPaths.Append(SidePath).Append(FrontPath))
                ConfigureSprite(path);

            // Idle uses the 3/4 front pose. It is turned slightly to the right, so the
            // controller's scale flip works for it just like for the side-view run frames.
            Sprite idle = AssetDatabase.LoadAssetAtPath<Sprite>(FrontPath);
            Sprite[] run = runPaths.Select(AssetDatabase.LoadAssetAtPath<Sprite>).ToArray();

            Directory.CreateDirectory(AnimFolder);
            AnimationClip idleClip = CreateSpriteClip(IdleClipPath, new[] { idle }, RunFps);
            AnimationClip runClip = CreateSpriteClip(RunClipPath, run, RunFps);
            AnimatorController controller = CreateController(idleClip, runClip);

            GameObject root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            try
            {
                Transform visual = root.transform.Find("Visual");
                if (visual == null)
                {
                    Debug.LogError("Player prefab has no 'Visual' child.");
                    return false;
                }

                // The placeholder square was stretched to the capsule size; the sprite is sized by PPU instead.
                visual.localScale = Vector3.one;

                Transform marker = visual.Find("Facing Marker");
                if (marker != null) Object.DestroyImmediate(marker.gameObject);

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

        static AnimationClip CreateSpriteClip(string path, Sprite[] frames, float fps)
        {
            AssetDatabase.DeleteAsset(path);

            var clip = new AnimationClip { frameRate = fps };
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
            clipSettings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, clipSettings);

            AssetDatabase.CreateAsset(clip, path);
            return clip;
        }

        static AnimatorController CreateController(AnimationClip idleClip, AnimationClip runClip)
        {
            AssetDatabase.DeleteAsset(ControllerPath);

            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            controller.AddParameter("Running", AnimatorControllerParameterType.Bool);

            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            AnimatorState idle = sm.AddState("Idle");
            idle.motion = idleClip;
            AnimatorState run = sm.AddState("Run");
            run.motion = runClip;
            sm.defaultState = idle;

            AnimatorStateTransition toRun = idle.AddTransition(run);
            toRun.hasExitTime = false;
            toRun.duration = 0f;
            toRun.AddCondition(AnimatorConditionMode.If, 0f, "Running");

            AnimatorStateTransition toIdle = run.AddTransition(idle);
            toIdle.hasExitTime = false;
            toIdle.duration = 0f;
            toIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "Running");

            return controller;
        }
    }
}
