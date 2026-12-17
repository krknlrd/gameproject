using System;
using System.Collections;
using Firstgame.Core;
using Firstgame.UI;
using UnityEngine;

namespace Firstgame.Player
{
    /// <summary>
    /// Player HP, damage, knockback and short invulnerability after being hit.
    /// Roll i-frames come from PlayerController.
    /// On death (or falling out of the level) the screen fades out and the player comes back at
    /// the last checkpoint with full health. Hazards like spikes instead put the player back on
    /// the last safe ground they stood on, after a short fade, and cost one HP.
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

        [Header("Respawn")]
        [Tooltip("Dying: fade to black, stay black, fade back in (seconds).")]
        [SerializeField] RespawnTiming deathTiming = new(0.8f, 0.6f, 0.7f);
        [Tooltip("Spikes and other hazards: quicker than dying, but long enough to see what happened.")]
        [SerializeField] RespawnTiming hazardTiming = new(0.25f, 0.25f, 0.35f);
        [Tooltip("Safe ground must be at least this far (in tiles) from any hazard, sideways.")]
        [SerializeField] float hazardClearance = 1.5f;
        [Tooltip("Ground counts as safe after standing on it this long.")]
        [SerializeField] float safeGroundTime = 0.15f;

        [Header("Feedback")]
        [SerializeField] SpriteRenderer bodyRenderer;
        [Tooltip("Debug: tint the sprite while roll i-frames are active, to see the window.")]
        [SerializeField] bool tintRollIFrames = false;
        [SerializeField] Color iFrameColor = new(0.4f, 0.8f, 1f, 1f);
        [Tooltip("Old text HUD (HP and movement state) in the top-left corner, for debugging.")]
        [SerializeField] bool showDebugHud = false;

        PlayerController controller;
        Collider2D body;
        int hazardMask;
        int solidMask;
        int current;
        float invulnerableUntil;
        Vector2 checkpoint;
        Vector2 lastSafeGround;
        float groundedSince = -1f;
        bool respawning;
        Color baseColor = Color.white;
        GUIStyle hudStyle;

        public int Current => current;
        public int Max => maxHealth;
        public bool IsInvulnerable => respawning || controller.IsRollInvulnerable || Time.time < invulnerableUntil;
        public bool IsRespawning => respawning;

        /// <summary>(current, max) whenever either changes.</summary>
        public event Action<int, int> HealthChanged;
        /// <summary>Raised when damage is taken (after HP changes).</summary>
        public event Action Damaged;

        void Awake()
        {
            controller = GetComponent<PlayerController>();
            body = GetComponent<Collider2D>();
            hazardMask = LayerMask.GetMask("Hazard");
            solidMask = LayerMask.GetMask("Ground");
            current = maxHealth;
            checkpoint = transform.position;
            lastSafeGround = transform.position;
            if (bodyRenderer != null) baseColor = bodyRenderer.color;
        }

        void Start() => HealthChanged?.Invoke(current, maxHealth);

        /// <summary>Returns true if the damage was taken (false while invulnerable).</summary>
        public bool TakeDamage(int amount, Vector2 sourcePosition)
        {
            if (IsInvulnerable || current <= 0) return false;

            SetHealth(current - amount);
            Damaged?.Invoke();
            if (current == 0)
            {
                StartCoroutine(Respawn(checkpoint, deathTiming, refill: true));
                return true;
            }

            invulnerableUntil = Time.time + hurtInvulnerability;
            float dir = Mathf.Sign(transform.position.x - sourcePosition.x);
            if (dir == 0f) dir = -controller.Facing;
            controller.ApplyKnockback(new Vector2(dir * knockbackVelocity.x, knockbackVelocity.y), knockbackDuration);
            return true;
        }

        /// <summary>
        /// Spikes and other hazards: lose <paramref name="amount"/> HP and get put back on the
        /// last safe ground. Ignores i-frames (you can't roll through spikes).
        /// </summary>
        public void HitHazard(int amount)
        {
            if (respawning || current <= 0) return;
            SetHealth(current - amount);
            Damaged?.Invoke();
            bool dead = current == 0;
            StartCoroutine(Respawn(dead ? checkpoint : lastSafeGround, dead ? deathTiming : hazardTiming, refill: dead));
        }

        /// <summary>Called by a checkpoint: respawn here from now on, and heal up.</summary>
        public void SetCheckpoint(Vector2 position)
        {
            checkpoint = position;
            SetHealth(maxHealth);
        }

        public void Heal(int amount) => SetHealth(current + amount);

        void SetHealth(int value)
        {
            int clamped = Mathf.Clamp(value, 0, maxHealth);
            if (clamped == current) return;
            current = clamped;
            HealthChanged?.Invoke(current, maxHealth);
        }

        IEnumerator Respawn(Vector2 position, RespawnTiming timing, bool refill)
        {
            respawning = true;
            controller.Frozen = true;
            PlayerInputHandler.Blocked = true;

            yield return ScreenFader.FadeOut(timing.fadeOut);
            controller.ResetTo(position);
            if (refill) SetHealth(maxHealth);
            // Stay black a moment (the camera arrives meanwhile), so it's clear what happened.
            yield return new WaitForSecondsRealtime(Mathf.Max(timing.hold, 0.1f));
            invulnerableUntil = Time.time + hurtInvulnerability;
            controller.Frozen = false;
            PlayerInputHandler.Blocked = false;
            // A direction still held from before doesn't count until it's let go, so you don't
            // walk straight back into the spikes.
            GetComponent<PlayerInputHandler>().RequireMoveRelease();
            respawning = false;
            yield return ScreenFader.FadeIn(timing.fadeIn);
        }

        [Serializable]
        public struct RespawnTiming
        {
            public float fadeOut;
            public float hold;
            public float fadeIn;

            public RespawnTiming(float fadeOut, float hold, float fadeIn)
            {
                this.fadeOut = fadeOut;
                this.hold = hold;
                this.fadeIn = fadeIn;
            }
        }

        void Update()
        {
            if (!respawning && transform.position.y < killHeight)
            {
                SetHealth(current - 1);
                bool dead = current == 0;
                StartCoroutine(Respawn(dead ? checkpoint : lastSafeGround, dead ? deathTiming : hazardTiming, refill: dead));
            }

            TrackSafeGround();
            UpdateTint();
        }

        // Remembers where the player last stood on solid ground, for hazard respawns. Planks don't
        // count (they're often over spikes), and neither does a spot hanging over an edge.
        void TrackSafeGround()
        {
            bool safeNow = controller.IsGrounded && !controller.IsRolling && !controller.IsInKnockback && !respawning
                           && FullyOnSolidGround() && !TouchingHazard();
            if (!safeNow)
            {
                groundedSince = -1f;
                return;
            }
            if (groundedSince < 0f) groundedSince = Time.time;
            if (Time.time - groundedSince >= safeGroundTime) lastSafeGround = transform.position;
        }

        // Solid ground (not a one-way plank) under both bottom corners.
        bool FullyOnSolidGround()
        {
            if (body == null) return true;
            Bounds b = body.bounds;
            const float inset = 0.05f, reach = 0.15f;
            bool left = Physics2D.Raycast(new Vector2(b.min.x + inset, b.min.y + 0.05f), Vector2.down, reach, solidMask);
            bool right = Physics2D.Raycast(new Vector2(b.max.x - inset, b.min.y + 0.05f), Vector2.down, reach, solidMask);
            return left && right;
        }

        // Includes a margin, so a spot close to spikes doesn't count as safe either.
        bool TouchingHazard()
        {
            if (body == null || hazardMask == 0) return false;
            Bounds b = body.bounds;
            return Physics2D.OverlapBox(b.center, b.size + new Vector3(hazardClearance * 2f, 0.2f), 0f, hazardMask) != null;
        }

        void UpdateTint()
        {
            if (bodyRenderer == null) return;

            if (tintRollIFrames && controller.IsRollInvulnerable)
            {
                bodyRenderer.color = iFrameColor;
            }
            else if (!respawning && Time.time < invulnerableUntil)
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

            GUI.Label(new Rect(12, 60, 700, 26), $"HP {current}/{maxHealth}    {state}", hudStyle);
        }
    }
}
