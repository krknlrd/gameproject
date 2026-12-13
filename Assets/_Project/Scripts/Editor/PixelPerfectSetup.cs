using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Firstgame.EditorTools
{
    /// <summary>
    /// Menu: Tools > Firstgame > Setup Pixel Perfect Camera.
    /// Adds URP's Pixel Perfect Camera to the open scene's main camera: 16 px per unit,
    /// 640 x 360 reference resolution (an exact 3x of 1080p, 4x of 1440p, 6x of 4K),
    /// which shows 40 x 22.5 tiles. TestRoomBuilder calls this too.
    /// </summary>
    public static class PixelPerfectSetup
    {
        public const int AssetsPPU = 16;
        public const int RefWidth = 640;
        public const int RefHeight = 360;

        [MenuItem("Tools/Firstgame/Setup Pixel Perfect Camera")]
        public static void ApplyFromMenu()
        {
            Camera cam = Camera.main != null ? Camera.main : Object.FindAnyObjectByType<Camera>();
            if (cam == null)
            {
                Debug.LogError("No camera in the open scene.");
                return;
            }

            Undo.RecordObject(cam, "Setup Pixel Perfect Camera");
            Apply(cam);
            EditorSceneManager.MarkSceneDirty(cam.gameObject.scene);
            Debug.Log($"Pixel Perfect Camera set on '{cam.name}' ({RefWidth}x{RefHeight}, {AssetsPPU} PPU). Save the scene to keep it.");
        }

        public static void Apply(Camera cam)
        {
            cam.orthographic = true;
            // What the Pixel Perfect Camera will settle on; set here so the edit-time view matches.
            cam.orthographicSize = RefHeight * 0.5f / AssetsPPU;
            cam.allowMSAA = false;
            cam.allowHDR = false;
            cam.allowDynamicResolution = false;

            var ppc = cam.GetComponent<PixelPerfectCamera>();
            if (ppc == null) ppc = Undo.AddComponent<PixelPerfectCamera>(cam.gameObject);
            else Undo.RecordObject(ppc, "Setup Pixel Perfect Camera");

            ppc.assetsPPU = AssetsPPU;
            ppc.refResolutionX = RefWidth;
            ppc.refResolutionY = RefHeight;
            // Sprites snap to the 1/16-unit pixel grid, but the frame is still drawn at screen
            // resolution, so post-processing and UI stay sharp. Switch to UpscaleRenderTexture
            // for a strictly low-res look (rotations and scaling also become chunky).
            ppc.gridSnapping = PixelPerfectCamera.GridSnapping.PixelSnapping;
            // Always show exactly 640 x 360 worth of level, scaled up by the largest whole number
            // that fits. Screens that aren't an exact multiple get black bars instead of seeing
            // more of the level (with None, a 1366 x 768 laptop would show ~85 tiles across).
            ppc.cropFrame = PixelPerfectCamera.CropFrame.Windowbox;
            EditorUtility.SetDirty(ppc);
        }
    }
}
