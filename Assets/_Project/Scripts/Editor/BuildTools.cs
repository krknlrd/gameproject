using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

namespace Firstgame.EditorTools
{
    /// <summary>
    /// Menu: Tools > Firstgame > Build Windows (.exe) / Build Linux.
    /// Builds the main menu and the demo level (not the test room) into Builds/, which git ignores.
    /// The whole output folder is the game; copy all of it (except a folder named
    /// "..._BackUpThisFolder_ButDontShipItWithYourGame", which is debug data).
    ///
    /// Windows: run Builds/Windows/&lt;name&gt;.exe. Prefers Direct3D 11 (widest support).
    /// Linux: run Builds/Linux/&lt;name&gt;.x86_64. After copying it to Linux, mark it executable
    /// once: chmod +x &lt;name&gt;.x86_64. Built with Mono (the installed Linux module).
    /// </summary>
    public static class BuildTools
    {
        static readonly string[] Scenes =
        {
            "Assets/_Project/Scenes/MainMenu.unity",
            "Assets/_Project/Scenes/Demo.unity",
        };

        [MenuItem("Tools/Firstgame/Build Windows (.exe)")]
        public static void BuildWindows()
        {
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64,
                new[] { GraphicsDeviceType.Direct3D11, GraphicsDeviceType.Direct3D12 });
            Build(BuildTarget.StandaloneWindows64, Path.Combine("Builds/Windows", PlayerSettings.productName + ".exe"));
        }

        [MenuItem("Tools/Firstgame/Build Linux")]
        public static void BuildLinux()
        {
            // Windows and Linux share one scripting backend setting. The Linux module installed
            // is Mono, so use Mono for this build and put the setting back afterwards.
            ScriptingImplementation previous = PlayerSettings.GetScriptingBackend(NamedBuildTarget.Standalone);
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            try
            {
                Build(BuildTarget.StandaloneLinux64, Path.Combine("Builds/Linux", PlayerSettings.productName + ".x86_64"));
            }
            finally
            {
                PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, previous);
            }
        }

        static void Build(BuildTarget target, string location)
        {
            string missing = Scenes.FirstOrDefault(s => !File.Exists(s));
            if (missing != null)
            {
                Debug.LogError("Build: scene not found: " + missing + ". Run Tools > Firstgame > Build Demo first.");
                return;
            }

            var options = new BuildPlayerOptions
            {
                scenes = Scenes,
                locationPathName = location,
                target = target,
                options = BuildOptions.None,
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;
            if (summary.result == BuildResult.Succeeded)
                Debug.Log($"Build succeeded ({target}): {Path.GetFullPath(location)} ({summary.totalSize / (1024f * 1024f):0.0} MB, {summary.totalTime.TotalSeconds:0} s)");
            else
                Debug.LogError($"Build {summary.result} ({target}): {summary.totalErrors} errors. See the Console for details.");
        }
    }
}
