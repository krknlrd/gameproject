using Unity.Cinemachine;
using UnityEngine;

namespace Firstgame.Core
{
    /// <summary>
    /// One background layer that scrolls slower than the camera and repeats sideways forever.
    /// The SpriteRenderer is drawn Tiled, three images wide, and jumps by one image width
    /// whenever the camera has moved that far, so it never runs out.
    /// Follow 0 = fixed in the world (like the level), 1 = glued to the camera (infinitely far).
    /// Positions snap to whole pixels relative to the camera so the layer doesn't shimmer.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class ParallaxLayer : MonoBehaviour
    {
        [Tooltip("How much of the camera's sideways movement the layer copies. Far layers: close to 1.")]
        [Range(0f, 1f)] [SerializeField] float followX = 0.8f;
        [Tooltip("How much of the camera's up/down movement the layer copies.")]
        [Range(0f, 1f)] [SerializeField] float followY = 0.9f;
        [Tooltip("Where the layer sits when the camera is at the world origin.")]
        [SerializeField] Vector2 origin;
        [SerializeField] float pixelsPerUnit = 16f;
        [Tooltip("Scroll on its own, as if the camera moved this fast sideways (units/s). For the menu, where the camera stays still.")]
        [SerializeField] float autoScroll;

        SpriteRenderer sr;
        float tileWidth;

        void Awake()
        {
            sr = GetComponent<SpriteRenderer>();
            tileWidth = sr.sprite != null ? sr.sprite.bounds.size.x : 0f;
        }

        void OnEnable() => CinemachineCore.CameraUpdatedEvent.AddListener(OnCameraUpdated);
        void OnDisable() => CinemachineCore.CameraUpdatedEvent.RemoveListener(OnCameraUpdated);

        // Runs right after Cinemachine has moved the camera, so the layer never lags a frame behind.
        void OnCameraUpdated(CinemachineBrain brain) => Follow(brain.transform.position);

        // Also follow in LateUpdate, for scenes without Cinemachine (the main menu).
        void LateUpdate()
        {
            Camera cam = Camera.main;
            if (cam != null && cam.GetComponent<CinemachineBrain>() == null) Follow(cam.transform.position);
        }

        void Follow(Vector3 cam)
        {
            // Auto scroll: place the layer as if the camera were further along, then shift it
            // back by the same amount, so it moves against a still camera (and still snaps to it).
            float scroll = autoScroll * Time.unscaledTime;

            if (tileWidth <= 0f && TryGetComponent(out SpriteRenderer renderer) && renderer.sprite != null)
                tileWidth = renderer.sprite.bounds.size.x;   // also works before Awake (editor captures)

            float x = origin.x + (cam.x + scroll) * followX - scroll;
            float y = origin.y + cam.y * followY;

            // Keep the middle copy under the camera: shift by whole images.
            if (tileWidth > 0f)
            {
                float offset = cam.x - x;
                x += Mathf.Round(offset / tileWidth) * tileWidth;
            }

            // Snap the distance from the camera to whole pixels.
            Vector2 fromCam = new Vector2(x - cam.x, y - cam.y);
            fromCam = new Vector2(Mathf.Round(fromCam.x * pixelsPerUnit), Mathf.Round(fromCam.y * pixelsPerUnit)) / pixelsPerUnit;
            transform.position = new Vector3(cam.x + fromCam.x, cam.y + fromCam.y, transform.position.z);
        }
    }
}
