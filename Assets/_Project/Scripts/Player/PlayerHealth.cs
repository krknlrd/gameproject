using UnityEngine;

namespace Firstgame.Player
{
    /// <summary>
    /// Player HP, damage, knockback and short invulnerability after being hit.
    /// Roll i-frames come from PlayerController. Respawns at the start point on death
    /// or when falling out of the level. Also draws a small debug HUD.
    /// </summary>
    [RequireComponent(typeof(PlayerController))]
    public class PlayerHealth : MonoBehaviour
    {
        [SerializeField] int maxHealth = 5;
        [Tooltip("Invulnerability after taking a hit.")]
        [SerializeField] float hurtInvulnerability = 1f;
        [SerializeField] Vector2 knockbackVelocity = new(6f, 7f);
        [SerializeField] float knockbackDuration = 0.2f;
        [SerializeField] float killHeight = -20f;

        [Header("Feedback (placeholder)")]
        [SerializeField] SpriteRenderer bodyRenderer;
        [Tooltip("Debug: tint the sprite while roll i-frames are active, to see the window.")]
        [SerializeField] bool tintRollIFrames = false;
        [SerializeField] Color iFrameColor = new(0.4f, 0.8f, 1f, 1f);
        [SerializeField] bool showDebugHud = true;

        PlayerController controller;
        int current;
        float invulnerableUntil;
        Vector2 spawnPoint;
        Color baseColor = Color.white;
        GUIStyle hudStyle;

        public int Current => current;
        public int Max => maxHealth;
        public bool IsInvulnerable => controller.IsRollInvulnerable || Time.time < invulnerableUntil;

        void Awake()
        {
            controller = GetComponent<PlayerController>();
            current = maxHealth;
            spawnPoint = transform.position;
            if (bodyRenderer != null) baseColor = bodyRenderer.color;
        }

        /// <summary>Returns true if the damage was taken (false while invulnerable).</summary>
        public bool TakeDamage(int amount, Vector2 sourcePosition)
        {
            if (IsInvulnerable || current <= 0) return false;

            current = Mathf.Max(current - amount, 0);
            if (current == 0)
            {
                Respawn();
                return true;
            }

            invulnerableUntil = Time.time + hurtInvulnerability;
            float dir = Mathf.Sign(transform.position.x - sourcePosition.x);
            controller.ApplyKnockback(new Vector2(dir * knockbackVelocity.x, knockbackVelocity.y), knockbackDuration);
            return true;
        }

        void Respawn()
        {
            current = maxHealth;
            invulnerableUntil = Time.time + hurtInvulnerability;
            controller.ResetTo(spawnPoint);
        }

        void Update()
        {
            if (transform.position.y < killHeight) Respawn();
            UpdateTint();
        }

        void UpdateTint()
        {
            if (bodyRenderer == null) return;

            if (tintRollIFrames && controller.IsRollInvulnerable)
            {
                bodyRenderer.color = iFrameColor;
            }
            else if (Time.time < invulnerableUntil)
            {
                bool dim = Mathf.FloorToInt(Time.time * 15f) % 2 == 0;
                Color c = baseColor;
                c.a = dim ? 0.3f : 1f;
                bodyRenderer.color = c;
            }
            else
            {
                bodyRenderer.color = baseColor;
            }
        }

        void OnGUI()
        {
            if (!showDebugHud || controller == null) return;
            hudStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 18 };

            string state = controller.IsRolling
                ? (controller.IsRollInvulnerable ? "Rolling (i-frames)" : "Rolling")
                : controller.IsWallSliding ? "Wall slide"
                : controller.IsGrounded ? "Grounded" : "Airborne";

            GUI.Label(new Rect(12, 8, 700, 26), $"HP {current}/{maxHealth}    {state}", hudStyle);
            GUI.Label(new Rect(12, 32, 1200, 26),
                "Move: WASD/Arrows   Jump: Space/Z   Attack: J/X/LMB (press again to combo)   Roll: K/C/Shift   Drop: Down+Jump",
                hudStyle);
        }
    }
}
