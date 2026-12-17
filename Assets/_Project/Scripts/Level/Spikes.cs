using Firstgame.Core;
using Firstgame.Player;
using UnityEngine;

namespace Firstgame.Level
{
    /// <summary>
    /// Hurts the player on touch and puts them back on the last safe ground (see PlayerHealth.HitHazard).
    /// With an animator and active frames set, it's a trap that only hurts while the spikes are out;
    /// a roll's i-frames can dodge a trap (but never plain spikes).
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class Spikes : MonoBehaviour
    {
        [SerializeField] int damage = 1;
        [Tooltip("Optional: only hurt while this animator shows a frame in Active Frames (a spike trap).")]
        [SerializeField] SpriteFrameAnimator trapAnimator;
        [SerializeField] Vector2Int activeFrames = new(2, 5);
        [Tooltip("Rolling through it with i-frames is safe. Meant for traps, not floor spikes.")]
        [SerializeField] bool rollDodgeable;

        bool IsActive => trapAnimator == null ||
                         (trapAnimator.Frame >= activeFrames.x && trapAnimator.Frame <= activeFrames.y);

        void OnTriggerStay2D(Collider2D other)
        {
            if (!IsActive) return;
            var health = other.GetComponentInParent<PlayerHealth>();
            if (health == null) return;
            if (rollDodgeable && health.GetComponent<PlayerController>().IsRollInvulnerable) return;
            health.HitHazard(damage);
        }
    }
}
