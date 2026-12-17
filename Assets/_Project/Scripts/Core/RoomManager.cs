using System.Collections;
using Firstgame.Player;
using Unity.Cinemachine;
using UnityEngine;

namespace Firstgame.Core
{
    /// <summary>
    /// Makes the camera of the room the player is in live; the Cinemachine Brain on the main
    /// camera then blends to it. Rooms may overlap (a shared wall or doorway): the current room
    /// stays active until the player has fully left it, so the camera doesn't flicker between them.
    /// While the camera moves to the next room the game is frozen (player, enemies, traps), so
    /// nothing can happen to the player during the transition.
    /// </summary>
    public class RoomManager : MonoBehaviour
    {
        [SerializeField] Transform player;
        [SerializeField] Room[] rooms;
        [Tooltip("Priority given to the current room's camera; the others get 0.")]
        [SerializeField] int livePriority = 10;
        [Tooltip("Stop the game while the camera blends to the next room.")]
        [SerializeField] bool freezeDuringTransition = true;
        [Tooltip("Never freeze longer than this, in case the blend never reports finishing.")]
        [SerializeField] float maxFreezeTime = 1.5f;

        Room current;
        Coroutine freezeRoutine;
        PlayerHealth playerHealth;

        public Room Current => current;
        /// <summary>The room manager of the loaded level, if any.</summary>
        public static RoomManager Instance { get; private set; }

        void Awake() => Instance = this;
        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Start()
        {
            if (player != null) playerHealth = player.GetComponent<PlayerHealth>();
            UpdateRoom(first: true);
        }

        void LateUpdate() => UpdateRoom(first: false);

        void OnDisable()
        {
            if (freezeRoutine == null) return;
            StopCoroutine(freezeRoutine);
            freezeRoutine = null;
            EndFreeze();
        }

        void UpdateRoom(bool first)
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

            bool walkedIn = current != null && !first;
            current = next;
            foreach (Room room in rooms)
            {
                if (room == null || room.Camera == null) continue;
                room.Camera.Priority.Enabled = true;
                room.Camera.Priority.Value = room == current ? livePriority : 0;
            }

            // No freeze when respawning into another room: the screen is black anyway.
            bool respawning = playerHealth != null && playerHealth.IsRespawning;
            if (walkedIn && freezeDuringTransition && !respawning)
            {
                if (freezeRoutine != null) StopCoroutine(freezeRoutine);
                freezeRoutine = StartCoroutine(FreezeWhileBlending());
            }
        }

        IEnumerator FreezeWhileBlending()
        {
            GamePause.Freeze();
            PlayerInputHandler.Blocked = true;

            var brain = Camera.main != null ? Camera.main.GetComponent<CinemachineBrain>() : null;
            float start = Time.unscaledTime;
            yield return null;   // the brain starts the blend on its next update
            yield return null;
            while (brain != null && brain.IsBlending && Time.unscaledTime - start < maxFreezeTime)
                yield return null;

            EndFreeze();
            freezeRoutine = null;
        }

        static void EndFreeze()
        {
            GamePause.Unfreeze();
            // Held keys keep working (you keep walking into the room); only presses made during
            // the freeze are dropped.
            if (!GamePause.IsPaused) PlayerInputHandler.Blocked = false;
        }
    }
}
