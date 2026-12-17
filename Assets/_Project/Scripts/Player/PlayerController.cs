using System;
using System.Collections.Generic;
using UnityEngine;

namespace Firstgame.Player
{
    /// <summary>
    /// Player movement: run, variable-height jump with coyote time and jump buffering,
    /// double jump, wall slide + wall jump, ground roll with i-frames, and dropping
    /// through one-way platforms (Down + Jump).
    ///
    /// Gravity is handled here (Rigidbody2D.gravityScale is set to 0) so the jump can be
    /// tuned by height and time instead of raw forces.
    /// 1 unit = 1 tile.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D), typeof(PlayerInputHandler))]
    public class PlayerController : MonoBehaviour
    {
        [Header("Run")]
        [SerializeField] float runSpeed = 7f;
        [SerializeField] float groundAcceleration = 90f;
        [SerializeField] float groundDeceleration = 110f;
        [SerializeField] float airAcceleration = 70f;
        [SerializeField] float airDeceleration = 50f;

        [Header("Jump")]
        [Tooltip("Height of a full jump (button held), in units.")]
        [SerializeField] float jumpHeight = 4f;
        [Tooltip("Seconds to reach the top of a full jump.")]
        [SerializeField] float timeToApex = 0.4f;
        [Tooltip("Shortest jump (quick tap) as a fraction of the full jump. Closer to 1 = less variance.")]
        [Range(0.3f, 1f)] [SerializeField] float minJumpHeightRatio = 0.7f;
        [Tooltip("When jump is released, upward speed is multiplied by this (never below the minimum height).")]
        [Range(0f, 1f)] [SerializeField] float jumpCutMultiplier = 0.5f;
        [Tooltip("Gravity multiplier while falling. Higher = snappier, less floaty.")]
        [SerializeField] float fallGravityMultiplier = 1.6f;
        [SerializeField] float maxFallSpeed = 20f;
        [Tooltip("Grace period to still jump after walking off a ledge.")]
        [SerializeField] float coyoteTime = 0.07f;
        [Tooltip("A jump pressed this long before landing still counts.")]
        [SerializeField] float jumpBufferTime = 0.1f;

        [Header("Double jump")]
        [SerializeField] bool doubleJumpEnabled = true;
        [SerializeField] float doubleJumpHeight = 3f;

        [Header("Wall slide / wall jump")]
        [SerializeField] bool wallClingEnabled = true;
        [Tooltip("Max downward speed while holding toward a wall.")]
        [SerializeField] float wallSlideSpeed = 2.5f;
        [SerializeField] float wallJumpHeight = 3.5f;
        [SerializeField] float wallJumpHorizontalSpeed = 8f;
        [Tooltip("After a wall jump, horizontal input is ignored this long so you push off the wall.")]
        [SerializeField] float wallJumpInputLock = 0.15f;

        [Header("Roll")]
        [SerializeField] float rollDistance = 4.5f;
        [SerializeField] float rollDuration = 0.4f;
        [Tooltip("I-frames start this many seconds into the roll...")]
        [SerializeField] float rollIFrameStart = 0.03f;
        [Tooltip("...and end this many seconds into the roll.")]
        [SerializeField] float rollIFrameEnd = 0.3f;
        [SerializeField] float rollCooldown = 0.25f;
        [SerializeField] float rollBufferTime = 0.1f;

        [Header("One-way platforms")]
        [Tooltip("How long platforms are ignored after Down + Jump.")]
        [SerializeField] float dropThroughTime = 0.25f;
        [SerializeField] float dropThroughSpeed = 3f;

        [Header("Collision checks")]
        [SerializeField] LayerMask solidLayers;
        [SerializeField] LayerMask oneWayLayers;
        [SerializeField] float groundCheckDistance = 0.06f;
        [SerializeField] float wallCheckDistance = 0.06f;

        [Header("Visual (placeholder)")]
        [SerializeField] Transform visual;
        [Range(0.3f, 1f)] [SerializeField] float rollSquash = 0.55f;

        Rigidbody2D rb;
        // A box, not a capsule: a capsule's round bottom slides off ledges when only its curve touches.
        BoxCollider2D body;
        PlayerInputHandler input;

        float gravity;
        float jumpVelocity;
        float doubleJumpVelocity;
        float wallJumpVelocity;

        bool grounded;
        bool wallLeft;
        bool wallRight;
        bool wallSliding;
        float lastGroundedTime = -999f;

        bool jumpCutAvailable;
        float jumpStartY;
        float jumpMinHeight;
        bool doubleJumpUsed;

        float wallJumpLockUntil;
        float knockbackUntil;
        bool wasGroundedLastStep = true;
        float lastAirVelocityY;

        bool rolling;
        float rollStartTime;
        int rollDirection;
        float nextRollTime;

        readonly List<Collider2D> ignoredPlatforms = new();
        readonly List<Collider2D> overlapResults = new();
        readonly List<Collider2D> aboveFeetResults = new();
        float dropThroughUntil;
        Vector2 feetCenter;
        Vector2 feetSize;
        bool standingOnPlatformOnly;

        Vector3 visualBaseScale = Vector3.one;
        Vector3 visualBasePosition;

        public int Facing { get; private set; } = 1;
        public bool IsGrounded => grounded;
        public bool IsWallSliding => wallSliding;
        public bool IsRolling => rolling;
        public bool IsInKnockback => Time.time < knockbackUntil;
        public bool IsRollInvulnerable
        {
            get
            {
                if (!rolling) return false;
                float t = Time.time - rollStartTime;
                return t >= rollIFrameStart && t <= rollIFrameEnd;
            }
        }

        /// <summary>Bottom centre of the collider.</summary>
        public Vector2 FeetPosition => new(body.bounds.center.x, body.bounds.min.y);

        /// <summary>Any jump (ground, wall, double). The bool is true for the double jump.</summary>
        public event Action<bool> Jumped;
        /// <summary>Touched down after being airborne; the value is the falling speed at impact.</summary>
        public event Action<float> Landed;
        public event Action RollStarted;

        /// <summary>
        /// Set by PlayerHealth during the death fade and by the level end: the player stops and
        /// ignores input, but still falls.
        /// </summary>
        public bool Frozen { get; set; }

        /// <summary>Time.time when the current (or last) roll started.</summary>
        public float RollStartTime => rollStartTime;

        /// <summary>Set by PlayerAnimation: off while a real roll animation replaces the placeholder squash.</summary>
        public bool RollSquashEnabled { get; set; } = true;

        /// <summary>Set by PlayerCombat: no rolling while attacking.</summary>
        public bool RollBlocked { get; set; }
        /// <summary>Set by PlayerCombat: don't turn around mid-swing.</summary>
        public bool FacingLocked { get; set; }
        /// <summary>Set by PlayerCombat: no running or jumping while a swing plays. On the ground
        /// the player stops at once; in the air they keep falling and their drift slows down.</summary>
        public bool MovementLocked { get; set; }

        void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            body = GetComponent<BoxCollider2D>();
            input = GetComponent<PlayerInputHandler>();
            rb.gravityScale = 0f;
            RecalculateJumpPhysics();

            if (visual != null)
            {
                visualBaseScale = visual.localScale;
                visualBaseScale.x = Mathf.Abs(visualBaseScale.x);
                visualBasePosition = visual.localPosition;
            }
        }

        void OnValidate() => RecalculateJumpPhysics();

        void RecalculateJumpPhysics()
        {
            timeToApex = Mathf.Max(timeToApex, 0.05f);
            gravity = 2f * jumpHeight / (timeToApex * timeToApex);
            jumpVelocity = gravity * timeToApex;
            doubleJumpVelocity = Mathf.Sqrt(2f * gravity * doubleJumpHeight);
            wallJumpVelocity = Mathf.Sqrt(2f * gravity * wallJumpHeight);
        }

        void FixedUpdate()
        {
            float now = Time.time;
            float dt = Time.fixedDeltaTime;

            RestoreIgnoredPlatforms(now);
            CheckSurroundings();

            if (grounded)
            {
                lastGroundedTime = now;
                doubleJumpUsed = false;
            }
            if (grounded && !wasGroundedLastStep) Landed?.Invoke(-lastAirVelocityY);
            wasGroundedLastStep = grounded;

            Vector2 v = rb.linearVelocity;
            if (!grounded) lastAirVelocityY = v.y;
            int moveX = input.MoveX;
            bool inKnockback = now < knockbackUntil;

            if (!rolling && !inKnockback && !Frozen) TryStartRoll(now);

            if (Frozen && !rolling)
            {
                wallSliding = false;
                v.x = grounded ? 0f : Mathf.MoveTowards(v.x, 0f, airDeceleration * dt);
            }
            else if (rolling)
            {
                wallSliding = false;
                UpdateRoll(ref v, now);
            }
            else if (!inKnockback && MovementLocked)
            {
                wallSliding = false;
                if (grounded) v.x = 0f;
                else UpdateRun(ref v, 0, now, dt);
            }
            else if (!inKnockback)
            {
                UpdateRun(ref v, moveX, now, dt);
                UpdateWallSlide(ref v, moveX);
                UpdateJump(ref v, now);
            }
            else
            {
                wallSliding = false;
            }

            ApplyGravity(ref v, dt);
            rb.linearVelocity = v;

            UpdateFacing(moveX);
            UpdateVisual();
        }

        // ---------- Run ----------

        void UpdateRun(ref Vector2 v, int moveX, float now, float dt)
        {
            if (now < wallJumpLockUntil) return;

            float target = moveX * runSpeed;
            float rate = grounded
                ? (moveX != 0 ? groundAcceleration : groundDeceleration)
                : (moveX != 0 ? airAcceleration : airDeceleration);
            v.x = Mathf.MoveTowards(v.x, target, rate * dt);
        }

        // ---------- Wall ----------

        void UpdateWallSlide(ref Vector2 v, int moveX)
        {
            wallSliding = false;
            if (!wallClingEnabled || grounded || v.y > 0f) return;

            bool pushingIntoWall = (moveX > 0 && wallRight) || (moveX < 0 && wallLeft);
            if (!pushingIntoWall) return;

            wallSliding = true;
            doubleJumpUsed = false;   // clinging to a wall gives the double jump back
            Facing = -moveX;          // face away from the wall, so attacks go outward
        }

        // ---------- Jump ----------

        void UpdateJump(ref Vector2 v, float now)
        {
            // Variable jump height: releasing the button early cuts the jump,
            // but never below minJumpHeightRatio of the full height.
            if (jumpCutAvailable)
            {
                if (v.y <= 0f)
                {
                    jumpCutAvailable = false;
                }
                else if (!input.JumpHeld)
                {
                    float risen = rb.position.y - jumpStartY;
                    float remaining = Mathf.Max(jumpMinHeight - risen, 0f);
                    float minVelocity = Mathf.Sqrt(2f * gravity * remaining);
                    float cutVelocity = Mathf.Max(minVelocity, v.y * jumpCutMultiplier);
                    if (cutVelocity < v.y) v.y = cutVelocity;
                    jumpCutAvailable = false;
                }
            }

            if (!input.JumpBuffered(jumpBufferTime)) return;

            // Down + Jump on a one-way platform: drop through it.
            if (grounded && input.DownHeld && standingOnPlatformOnly)
            {
                input.ConsumeJump();
                StartDropThrough(ref v, now);
                return;
            }

            bool canGroundJump = grounded || now - lastGroundedTime <= coyoteTime;
            if (canGroundJump)
            {
                StartJump(ref v, jumpVelocity, jumpHeight);
                lastGroundedTime = -999f; // no second coyote jump
                return;
            }

            if (wallClingEnabled && (wallLeft || wallRight))
            {
                int away = wallLeft ? 1 : -1;
                v.x = away * wallJumpHorizontalSpeed;
                StartJump(ref v, wallJumpVelocity, wallJumpHeight);
                wallJumpLockUntil = now + wallJumpInputLock;
                wallSliding = false;
                Facing = away;
                return;
            }

            if (doubleJumpEnabled && !doubleJumpUsed)
            {
                doubleJumpUsed = true;
                StartJump(ref v, doubleJumpVelocity, doubleJumpHeight);
            }
        }

        void StartJump(ref Vector2 v, float velocity, float fullHeight)
        {
            input.ConsumeJump();
            Jumped?.Invoke(!grounded && doubleJumpUsed && velocity == doubleJumpVelocity);
            v.y = velocity;
            grounded = false;
            jumpCutAvailable = true;
            jumpStartY = rb.position.y;
            jumpMinHeight = fullHeight * minJumpHeightRatio;
        }

        void ApplyGravity(ref Vector2 v, float dt)
        {
            float g = v.y < 0f ? gravity * fallGravityMultiplier : gravity;
            v.y -= g * dt;

            float maxFall = wallSliding ? wallSlideSpeed : maxFallSpeed;
            if (v.y < -maxFall) v.y = -maxFall;
        }

        // ---------- Roll ----------

        void TryStartRoll(float now)
        {
            if (!grounded || RollBlocked || now < nextRollTime) return;
            if (!input.RollBuffered(rollBufferTime)) return;

            input.ConsumeRoll();
            rolling = true;
            RollStarted?.Invoke();
            rollStartTime = now;
            rollDirection = input.MoveX != 0 ? input.MoveX : Facing;
            Facing = rollDirection;
            jumpCutAvailable = false;
        }

        void UpdateRoll(ref Vector2 v, float now)
        {
            float t = (now - rollStartTime) / rollDuration;
            if (t >= 1f)
            {
                rolling = false;
                nextRollTime = now + rollCooldown;
                v.x = rollDirection * Mathf.Min(Mathf.Abs(v.x), runSpeed);
                return;
            }

            // Starts a bit faster and slows down; averages out to rollDistance.
            float averageSpeed = rollDistance / rollDuration;
            v.x = rollDirection * averageSpeed * Mathf.Lerp(1.25f, 0.75f, t);
        }

        // ---------- One-way platforms ----------

        void StartDropThrough(ref Vector2 v, float now)
        {
            var filter = new ContactFilter2D { useTriggers = false };
            filter.SetLayerMask(oneWayLayers);
            int count = Physics2D.OverlapBox(feetCenter, feetSize, 0f, filter, overlapResults);
            for (int i = 0; i < count; i++)
            {
                Physics2D.IgnoreCollision(body, overlapResults[i], true);
                ignoredPlatforms.Add(overlapResults[i]);
            }

            dropThroughUntil = now + dropThroughTime;
            v.y = -dropThroughSpeed;
            grounded = false;
            jumpCutAvailable = false;
        }

        void RestoreIgnoredPlatforms(float now)
        {
            if (ignoredPlatforms.Count == 0 || now < dropThroughUntil) return;

            for (int i = ignoredPlatforms.Count - 1; i >= 0; i--)
            {
                Collider2D platform = ignoredPlatforms[i];
                if (platform == null)
                {
                    ignoredPlatforms.RemoveAt(i);
                    continue;
                }

                // Only re-enable once we're fully out of the platform.
                if (!body.Distance(platform).isOverlapped)
                {
                    Physics2D.IgnoreCollision(body, platform, false);
                    ignoredPlatforms.RemoveAt(i);
                }
            }
        }

        // ---------- Checks ----------

        void CheckSurroundings()
        {
            Bounds b = body.bounds;

            feetCenter = new Vector2(b.center.x, b.min.y - groundCheckDistance * 0.5f);
            // Nearly full width, so standing with just the edge of the box on a ledge still counts as grounded.
            feetSize = new Vector2(b.size.x * 0.98f, groundCheckDistance);

            bool onSolid = Physics2D.OverlapBox(feetCenter, feetSize, 0f, solidLayers) != null;
            bool onPlatform = ignoredPlatforms.Count == 0 && IsOnTopOfOneWay(b.min.y);

            // Only grounded when not moving up (so rising through a platform doesn't count).
            grounded = rb.linearVelocity.y <= 0.01f && (onSolid || onPlatform);
            standingOnPlatformOnly = grounded && !onSolid && onPlatform;

            Vector2 wallSize = new Vector2(wallCheckDistance, b.size.y * 0.6f);
            wallLeft = Physics2D.OverlapBox(new Vector2(b.min.x - wallCheckDistance * 0.5f, b.center.y), wallSize, 0f, solidLayers) != null;
            wallRight = Physics2D.OverlapBox(new Vector2(b.max.x + wallCheckDistance * 0.5f, b.center.y), wallSize, 0f, solidLayers) != null;
        }

        bool IsOnTopOfOneWay(float feetY)
        {
            var filter = new ContactFilter2D { useTriggers = false };
            filter.SetLayerMask(oneWayLayers);
            int count = Physics2D.OverlapBox(feetCenter, feetSize, 0f, filter, overlapResults);
            if (count == 0) return false;

            // Must be standing on the top surface, not inside the platform (e.g. while jumping up
            // through it): the platform must not also fill the space just above the feet.
            // Checked locally rather than with collider bounds, because one tilemap collider
            // holds every platform in the level.
            var aboveCenter = new Vector2(feetCenter.x, feetY + 0.1f);
            int above = Physics2D.OverlapBox(aboveCenter, feetSize, 0f, filter, aboveFeetResults);
            for (int i = 0; i < count; i++)
            {
                bool inside = false;
                for (int j = 0; j < above; j++)
                    if (aboveFeetResults[j] == overlapResults[i]) { inside = true; break; }
                if (!inside) return true;
            }
            return false;
        }

        // ---------- Facing & visuals ----------

        /// <summary>
        /// Turns the player to face dir (1 right, -1 left) right away, even while FacingLocked;
        /// PlayerCombat uses it to aim each new swing. Ignored while rolling, wall sliding or in knockback.
        /// </summary>
        public void TurnTo(int dir)
        {
            if (dir == 0 || rolling || wallSliding || IsInKnockback) return;
            Facing = dir > 0 ? 1 : -1;
            UpdateVisual();
        }

        void UpdateFacing(int moveX)
        {
            if (rolling || wallSliding || FacingLocked || IsInKnockback) return;
            if (moveX != 0) Facing = moveX;
        }

        void UpdateVisual()
        {
            if (visual == null) return;

            float squash = rolling && RollSquashEnabled ? rollSquash : 1f;
            visual.localScale = new Vector3(visualBaseScale.x * Facing, visualBaseScale.y * squash, visualBaseScale.z);
            visual.localPosition = visualBasePosition + Vector3.down * (visualBaseScale.y * (1f - squash) * 0.5f);
        }

        // ---------- Used by other scripts ----------

        public void ApplyKnockback(Vector2 velocity, float duration)
        {
            rolling = false;
            wallSliding = false;
            jumpCutAvailable = false;
            rb.linearVelocity = velocity;
            knockbackUntil = Time.time + duration;
        }

        public void ResetTo(Vector2 position)
        {
            rb.position = position;
            transform.position = position;
            rb.linearVelocity = Vector2.zero;
            rolling = false;
            wallSliding = false;
            jumpCutAvailable = false;
            knockbackUntil = 0f;
            wallJumpLockUntil = 0f;
        }
    }
}
