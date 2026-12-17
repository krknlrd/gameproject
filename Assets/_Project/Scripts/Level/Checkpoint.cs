using Firstgame.Core;
using Firstgame.Player;
using UnityEngine;

namespace Firstgame.Level
{
    /// <summary>
    /// A campfire checkpoint: touching it sets the respawn point and heals to full.
    /// Shows a short "Checkpoint" message the first time.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class Checkpoint : MonoBehaviour
    {
        [Tooltip("Where the player respawns, relative to the checkpoint.")]
        [SerializeField] Vector2 respawnOffset = new(0f, 1.1f);
        [SerializeField] Color glitterColor = new(1f, 0.7f, 0.3f);
        [Tooltip("Shown at the top of the screen the first time it's lit.")]
        [SerializeField] string message = "Checkpoint";
        [Tooltip("Optional object shown briefly the first time it's lit.")]
        [SerializeField] GameObject label;
        [SerializeField] float labelTime = 1.5f;

        bool activated;
        float hideLabelAt;

        void Start()
        {
            if (label != null) label.SetActive(false);
        }

        void OnTriggerEnter2D(Collider2D other)
        {
            var health = other.GetComponentInParent<PlayerHealth>();
            if (health == null || health.IsRespawning) return;

            health.SetCheckpoint((Vector2)transform.position + respawnOffset);
            if (activated) return;

            activated = true;
            Feedback.Glitter((Vector2)transform.position + Vector2.up * 0.5f, glitterColor, 16);
            Firstgame.UI.HUD.Message(message);
            if (label != null)
            {
                label.SetActive(true);
                hideLabelAt = Time.time + labelTime;
            }
        }

        void Update()
        {
            if (label != null && label.activeSelf && Time.time >= hideLabelAt) label.SetActive(false);
        }
    }
}
