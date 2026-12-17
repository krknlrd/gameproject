using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Firstgame.UI
{
    /// <summary>
    /// Keeps the UI inside the game's 640 x 360 frame. The Pixel Perfect Camera draws the game
    /// at a whole-number zoom, centered, with black bars around it; this sizes the Frame child to
    /// exactly that box and scales the canvas by the same zoom. So the HUD sits in the game's
    /// corner on any screen shape, menus scale with the game, and pixel fonts stay crisp.
    /// Lay UI out inside Frame in 640 x 360 units.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(Canvas), typeof(CanvasScaler))]
    public class GameFrameCanvas : MonoBehaviour
    {
        [SerializeField] RectTransform frame;
        [SerializeField] Vector2 referenceSize = new(640f, 360f);

        CanvasScaler scaler;

        void OnEnable()
        {
            scaler = GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            Apply();
        }

        void LateUpdate() => Apply();

        void Apply()
        {
            if (frame == null || scaler == null) return;
            float sw = Screen.width, sh = Screen.height;
            if (sw <= 0f || sh <= 0f) return;

            float zoom = Zoom(sw, sh);
            scaler.scaleFactor = zoom;

            Vector2 size = referenceSize * zoom;
            Vector2 min = new((sw - size.x) * 0.5f, (sh - size.y) * 0.5f);
            frame.anchorMin = new Vector2(min.x / sw, min.y / sh);
            frame.anchorMax = new Vector2((min.x + size.x) / sw, (min.y + size.y) / sh);
            frame.offsetMin = frame.offsetMax = Vector2.zero;
        }

        float Zoom(float sw, float sh)
        {
            Camera cam = Camera.main;
            if (cam != null && cam.TryGetComponent(out PixelPerfectCamera ppc) && ppc.isActiveAndEnabled && ppc.pixelRatio > 0)
                return ppc.pixelRatio;
            float fit = Mathf.Min(sw / referenceSize.x, sh / referenceSize.y);
            return fit >= 1f ? Mathf.Floor(fit) : fit;   // tiny windows: shrink rather than crop
        }
    }
}
