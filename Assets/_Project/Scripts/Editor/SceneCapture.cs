using System.IO;
using Firstgame.Core;
using UnityEditor;
using UnityEngine;

namespace Firstgame.EditorTools
{
    /// <summary>
    /// Menu: Tools > Firstgame > Debug > Capture Rooms.
    /// Renders the main camera at a few spots in every room of the open scene to PNGs
    /// (640 x 360, the game's pixel resolution) in the project's Captures folder, to check how
    /// rooms look without playing. Also usable in Play mode.
    /// </summary>
    public static class SceneCapture
    {
        const string Folder = "Captures";

        [MenuItem("Tools/Firstgame/Debug/Capture Rooms")]
        public static void CaptureRooms()
        {
            Camera cam = Camera.main;
            if (cam == null) { Debug.LogError("No main camera."); return; }
            Directory.CreateDirectory(Folder);

            var brain = cam.GetComponent<Unity.Cinemachine.CinemachineBrain>();
            bool brainWasEnabled = brain != null && brain.enabled;
            if (brain != null) brain.enabled = false;
            Vector3 original = cam.transform.position;

            Room[] rooms = Object.FindObjectsByType<Room>(FindObjectsSortMode.None);
            System.Array.Sort(rooms, (a, b) => string.CompareOrdinal(a.name, b.name));
            int shot = 0;
            foreach (Room room in rooms)
            {
                Rect r = room.WorldRect;
                float halfW = 20f, halfH = 11.25f;
                float yLow = r.yMin + halfH;
                float yHigh = Mathf.Max(yLow, r.yMax - halfH);
                float xLeft = r.xMin + halfW;
                float xRight = Mathf.Max(xLeft, r.xMax - halfW);
                Vector2[] spots = r.height > 30f
                    ? new[] { new Vector2((xLeft + xRight) * 0.5f, yLow), new Vector2((xLeft + xRight) * 0.5f, (yLow + yHigh) * 0.5f), new Vector2((xLeft + xRight) * 0.5f, yHigh) }
                    : new[] { new Vector2(xLeft, yLow), new Vector2(xRight, yLow) };
                for (int i = 0; i < spots.Length; i++)
                {
                    cam.transform.position = new Vector3(spots[i].x, spots[i].y, original.z);
                    Save(cam, $"{Folder}/{room.name}_{i}.png");
                    shot++;
                }
            }

            cam.transform.position = original;
            if (brain != null) brain.enabled = brainWasEnabled;
            Debug.Log($"Captured {shot} views to {Path.GetFullPath(Folder)}");
        }

        [MenuItem("Tools/Firstgame/Debug/Capture Game View")]
        public static void CaptureCurrent()
        {
            Directory.CreateDirectory(Folder);
            string path = $"{Folder}/view_{System.DateTime.Now:HHmmss}.png";
            Save(Camera.main, path);
            Debug.Log("Captured " + Path.GetFullPath(path));
        }

        static void Save(Camera cam, string path)
        {
            // Let parallax layers catch up with the camera before rendering.
            foreach (ParallaxLayer layer in Object.FindObjectsByType<ParallaxLayer>(FindObjectsSortMode.None))
                layer.SendMessage("Follow", cam.transform.position, SendMessageOptions.DontRequireReceiver);

            var rt = new RenderTexture(640, 360, 24);
            RenderTexture previous = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = previous;

            RenderTexture.active = rt;
            var tex = new Texture2D(640, 360, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 640, 360), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            rt.Release();
            Object.DestroyImmediate(rt);
        }
    }
}
