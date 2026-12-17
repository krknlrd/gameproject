using System;
using Firstgame.Combat;
using UnityEngine;

namespace Firstgame.Enemies
{
    /// <summary>
    /// Hit points for an enemy: takes the player's hits, gets knocked back, and dies at 0.
    /// The enemy's own script listens to Hit and Died to play its animations.
    /// A short invulnerability after each hit stops one swing from counting twice.
    /// </summary>
    public class EnemyHealth : MonoBehaviour, IDamageable
    {
        [SerializeField] int maxHealth = 3;
        [Tooltip("Speed the enemy is knocked away at (x: sideways, y: up).")]
        [SerializeField] Vector2 knockback = new(4f, 3f);
        [SerializeField] float invulnerableTime = 0.15f;

        Rigidbody2D rb;
        int current;
        float invulnerableUntil;

        public bool IsDead => current <= 0;
        public int Current => current;

        /// <summary>The hit that landed (not raised for the killing blow; see Died).</summary>
        public event Action<HitInfo> Hit;
        public event Action<HitInfo> Died;

        void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            current = maxHealth;
        }

        public void TakeHit(HitInfo hit)
        {
            if (IsDead || Time.time < invulnerableUntil) return;
            invulnerableUntil = Time.time + invulnerableTime;
            current -= hit.Damage;

            if (rb != null)
            {
                float dir = Mathf.Abs(hit.Direction.x) > 0.01f ? Mathf.Sign(hit.Direction.x)
                    : Mathf.Sign(transform.position.x - hit.SourcePosition.x);
                rb.linearVelocity = new Vector2(dir * knockback.x, knockback.y);
            }

            if (current <= 0) Died?.Invoke(hit);
            else Hit?.Invoke(hit);
        }
    }
}
