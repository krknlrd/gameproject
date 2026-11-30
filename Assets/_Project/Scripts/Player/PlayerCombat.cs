using System.Collections;
using System.Collections.Generic;
using Firstgame.Combat;
using UnityEngine;

namespace Firstgame.Player
{
    /// <summary>
    /// Basic melee: side slash, up slash, and down slash (air only).
    /// Each attack has startup -> active (hitbox on) -> recovery.
    /// While attacking the player can't roll or turn around.
    /// </summary>
    [RequireComponent(typeof(PlayerController), typeof(PlayerInputHandler))]
    public class PlayerCombat : MonoBehaviour
    {
        enum AttackDirection { Side, Up, Down }

        [Header("Timing (seconds)")]
        [Tooltip("Wind-up before the hitbox appears.")]
        [SerializeField] float startup = 0.08f;
        [Tooltip("How long the hitbox is active.")]
        [SerializeField] float activeTime = 0.1f;
        [Tooltip("Cool-down after the hitbox; you can't attack or roll yet.")]
        [SerializeField] float recovery = 0.27f;
        [Tooltip("An attack pressed this long before the previous one ends still comes out.")]
        [SerializeField] float attackBufferTime = 0.15f;

        [Header("Hitboxes (width x height, in units)")]
        [SerializeField] Vector2 sideHitbox = new(1.8f, 1.7f);
        [SerializeField] Vector2 upHitbox = new(1.9f, 1.6f);
        [SerializeField] Vector2 downHitbox = new(1.9f, 1.6f);
        [Tooltip("How far the hitbox overlaps into the player's own body.")]
        [SerializeField] float hitboxInset = 0.1f;

        [Header("Damage")]
        [SerializeField] int damage = 1;
        [SerializeField] LayerMask hittableLayers;
        [Tooltip("Brief freeze when a hit lands. 0 to disable.")]
        [SerializeField] float hitStopDuration = 0.04f;

        [Header("Visuals (placeholder)")]
        [SerializeField] SpriteRenderer sideSlash;
        [SerializeField] SpriteRenderer upSlash;
        [SerializeField] SpriteRenderer downSlash;

        PlayerController controller;
        PlayerInputHandler input;
        Collider2D body;

        bool attacking;
        float attackStartTime;
        AttackDirection direction;
        int attackFacing;

        readonly HashSet<IDamageable> hitThisSwing = new();
        readonly List<Collider2D> results = new();
        ContactFilter2D filter;
        Coroutine hitStopRoutine;

        public bool IsAttacking => attacking;

        void Awake()
        {
            controller = GetComponent<PlayerController>();
            input = GetComponent<PlayerInputHandler>();
            body = GetComponent<Collider2D>();

            filter = new ContactFilter2D { useTriggers = true };
            filter.SetLayerMask(hittableLayers);

            ShowSlash(null);
        }

        void OnDisable()
        {
            if (hitStopRoutine != null) StopCoroutine(hitStopRoutine);
            hitStopRoutine = null;
            Time.timeScale = 1f;
        }

        void Update()
        {
            if (attacking && controller.IsInKnockback) EndAttack();

            if (!attacking && input.AttackBuffered(attackBufferTime)
                && !controller.IsRolling && !controller.IsInKnockback)
            {
                StartAttack();
            }

            if (attacking)
            {
                float t = Time.time - attackStartTime;
                bool active = t >= startup && t < startup + activeTime;

                if (active)
                {
                    Vector2 center = HitboxCenter(direction, attackFacing, body.bounds, out Vector2 size);
                    ShowSlash(SlashFor(direction), center, size);
                    CheckHits(center, size);
                }
                else
                {
                    ShowSlash(null);
                }

                if (t >= startup + activeTime + recovery) EndAttack();
            }

            controller.RollBlocked = attacking;
            controller.FacingLocked = attacking;
        }

        void StartAttack()
        {
            input.ConsumeAttack();
            attacking = true;
            attackStartTime = Time.time;
            hitThisSwing.Clear();
            attackFacing = controller.Facing;

            if (input.UpHeld) direction = AttackDirection.Up;
            else if (input.DownHeld && !controller.IsGrounded) direction = AttackDirection.Down;
            else direction = AttackDirection.Side;
        }

        void EndAttack()
        {
            attacking = false;
            ShowSlash(null);
        }

        void CheckHits(Vector2 center, Vector2 size)
        {
            int count = Physics2D.OverlapBox(center, size, 0f, filter, results);
            bool landedHit = false;

            Vector2 hitDirection = direction switch
            {
                AttackDirection.Up => Vector2.up,
                AttackDirection.Down => Vector2.down,
                _ => new Vector2(attackFacing, 0f),
            };

            for (int i = 0; i < count; i++)
            {
                var target = results[i].GetComponentInParent<IDamageable>();
                if (target == null || !hitThisSwing.Add(target)) continue; // one hit per target per swing

                target.TakeHit(new HitInfo(damage, hitDirection, transform.position));
                landedHit = true;
            }

            if (landedHit && hitStopDuration > 0f)
            {
                if (hitStopRoutine != null) StopCoroutine(hitStopRoutine);
                hitStopRoutine = StartCoroutine(HitStop());
            }
        }

        IEnumerator HitStop()
        {
            Time.timeScale = 0f;
            yield return new WaitForSecondsRealtime(hitStopDuration);
            Time.timeScale = 1f;
            hitStopRoutine = null;
        }

        Vector2 HitboxCenter(AttackDirection dir, int facing, Bounds b, out Vector2 size)
        {
            switch (dir)
            {
                case AttackDirection.Up:
                    size = upHitbox;
                    return new Vector2(b.center.x, b.max.y + size.y * 0.5f - hitboxInset);
                case AttackDirection.Down:
                    size = downHitbox;
                    return new Vector2(b.center.x, b.min.y - size.y * 0.5f + hitboxInset);
                default:
                    size = sideHitbox;
                    return new Vector2(b.center.x + facing * (b.extents.x + size.x * 0.5f - hitboxInset), b.center.y);
            }
        }

        SpriteRenderer SlashFor(AttackDirection dir) => dir switch
        {
            AttackDirection.Up => upSlash,
            AttackDirection.Down => downSlash,
            _ => sideSlash,
        };

        void ShowSlash(SpriteRenderer slash, Vector2 center = default, Vector2 size = default)
        {
            SetSlash(sideSlash, slash == sideSlash && slash != null, center, size);
            SetSlash(upSlash, slash == upSlash && slash != null, center, size);
            SetSlash(downSlash, slash == downSlash && slash != null, center, size);
        }

        static void SetSlash(SpriteRenderer slash, bool visible, Vector2 center, Vector2 size)
        {
            if (slash == null) return;
            slash.enabled = visible;
            if (!visible) return;
            slash.transform.position = new Vector3(center.x, center.y, slash.transform.position.z);
            slash.transform.localScale = new Vector3(size.x, size.y, 1f);
        }

        void OnDrawGizmosSelected()
        {
            var col = GetComponent<Collider2D>();
            if (col == null) return;

            int facing = controller != null ? controller.Facing : 1;
            Bounds b = col.bounds;

            Gizmos.color = new Color(1f, 0.6f, 0.2f, 0.9f);
            Vector2 c = HitboxCenter(AttackDirection.Side, facing, b, out Vector2 s);
            Gizmos.DrawWireCube(c, s);
            c = HitboxCenter(AttackDirection.Up, facing, b, out s);
            Gizmos.DrawWireCube(c, s);
            c = HitboxCenter(AttackDirection.Down, facing, b, out s);
            Gizmos.DrawWireCube(c, s);
        }
    }
}
