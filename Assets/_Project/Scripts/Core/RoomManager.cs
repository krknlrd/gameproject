using UnityEngine;

namespace Firstgame.Core
{
    /// <summary>
    /// Makes the camera of the room the player is in live; the Cinemachine Brain on the main
    /// camera then blends to it. Rooms may overlap (a shared wall or doorway): the current room
    /// stays active until the player has fully left it, so the camera doesn't flicker between them.
    /// </summary>
    public class RoomManager : MonoBehaviour
    {
        [SerializeField] Transform player;
        [SerializeField] Room[] rooms;
        [Tooltip("Priority given to the current room's camera; the others get 0.")]
        [SerializeField] int livePriority = 10;

        Room current;

        public Room Current => current;

        void Start() => UpdateRoom();

        void LateUpdate() => UpdateRoom();

        void UpdateRoom()
        {
            if (player == null || rooms == null) return;
            Vector2 position = player.position;
            if (current != null && current.Contains(position)) return;

            Room next = null;
            foreach (Room room in rooms)
            {
                if (room != null && room.Contains(position))
                {
                    next = room;
                    break;
                }
            }
            if (next == null || next == current) return;

            current = next;
            foreach (Room room in rooms)
            {
                if (room == null || room.Camera == null) continue;
                room.Camera.Priority.Enabled = true;
                room.Camera.Priority.Value = room == current ? livePriority : 0;
            }
        }
    }
}
