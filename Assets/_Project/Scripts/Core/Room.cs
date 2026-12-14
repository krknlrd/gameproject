using Unity.Cinemachine;
using UnityEngine;

namespace Firstgame.Core
{
    /// <summary>
    /// One room of a level: a rectangle (its bounds, walls included) and the Cinemachine camera
    /// that frames it. The camera's Confiner 2D uses the same bounds, so it never shows outside
    /// the room. RoomManager makes this room's camera live while the player is inside.
    /// </summary>
    public class Room : MonoBehaviour
    {
        [Tooltip("The room's extent, walls included. Keep it disabled: it's only a shape for the camera confiner and RoomManager, not a physics collider.")]
        [SerializeField] BoxCollider2D bounds;
        [SerializeField] CinemachineCamera roomCamera;

        public CinemachineCamera Camera => roomCamera;

        /// <summary>The bounds in world space (computed by hand, since a disabled collider reports empty bounds).</summary>
        public Rect WorldRect
        {
            get
            {
                if (bounds == null) return Rect.zero;
                Transform t = bounds.transform;
                Vector2 size = Vector2.Scale(bounds.size, t.lossyScale);
                Vector2 center = t.TransformPoint(bounds.offset);
                return new Rect(center - size * 0.5f, size);
            }
        }

        public bool Contains(Vector2 point) => WorldRect.Contains(point);

        void OnDrawGizmos()
        {
            Rect r = WorldRect;
            Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.6f);
            Gizmos.DrawWireCube(r.center, r.size);
        }
    }
}
