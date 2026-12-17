using System;
using System.Collections;
using System.Collections.Generic;
using Firstgame.Combat;
using Firstgame.Core;
using UnityEngine;

namespace Firstgame.Player
{
    /// <summary>
    /// Melee combo: two horizontal scythe swings. Attack again during the first swing (or just
    /// after it) to chain into the second, which starts once the first has fully played out;
    /// after the second the combo starts over.
    /// Each swing has startup -> active (hitbox on) -> recovery.
    /// While a swing plays the player can't move, jump, roll or turn around;
    /// each new swing turns to face the direction being held.
    /// </summary>
    [RequireComponent(typeof(PlayerController), typeof(PlayerInputHandler))]
    public class PlayerCombat : MonoBehaviour
    {
        [Serializable]
        public class AttackStep
        {
            [Tooltip("Wind-up before the hitbox appears.")]
            public float startup;
            [Tooltip("How long the hitbox is active.")]
            public float activeTime;
            [Tooltip("Follow-through after the hitbox. The next swing of the combo waits for it to finish.")]
            public float recovery;
            [Tooltip("Hitbox size in units.")]
            public Vector2 hitboxSize;
            [Tooltip("Hitbox centre from the body's centre, in units; x points the way the player faces.")]
            public Vector2 hitboxOffset;

            public float Duration => startup + activeTime + recovery;
        }

        // Defaults follow the art at 12 fps (one frame = 0.083 s) and the trail's reach in the
        // active frames. Timings are placeholders until the combat timing pass.
        [Tooltip("The swings of the combo, in order.")]
        [SerializeField] AttackStep[] attacks =
        {
            // Attack 1: frames 1-4 wind-up, 5-6 the swipe, 7-8 follow-through.
            new() { startup = 4f / 12f, activeTime = 2f / 12f, recovery = 2f / 12f,
                    hitboxSize = new Vector2(3.7f, 3.2f), hitboxOffset = new Vector2(0.85f, 0.6f) },
            // Attack 2: frames 1-3 wind-up, 4-5 the overhead sweep, 6-8 follow-through.
            new() { startup = 3f / 12f, activeTime = 2f / 12f, recovery = 3f / 12f,
                    hitboxSize = new Vector2(3.6f, 4.3f), hitboxOffset = new Vector2(0.8f, 1.15f) },
        };

        [Header("Input")]
        [Tooltip("An attack pressed this long before the player is free still comes out.")]
        [SerializeField] float attackBufferTime = 0.15f;
        [Tooltip("After a swing ends, attacking within this time still continues the combo.")]
        [SerializeField] float comboWindow = 0.2f;

        [Header("Damage")]
        [SerializeField] int damage = 1;
        [SerializeField] LayerMask hittableLayers;
        [Tooltip("Brief freeze when a hit lands. 0 to disable.")]
        [SerializeField] float hitStopDuration = 0.04f;
        [SerializeField] Color hitSparkColor = new(0.78f, 0.45f, 1f);

        PlayerController controller;
        PlayerInputHandler input;
        Collider2D body;

        bool attacking;
        float attackStartTime;
        int step;                    // index into attacks of the current (or last) swing
        bool chainQueued;            // attack pressed mid-swing: go on to the next swing
        float lastAttackEnd = float.NegativeInfinity;
        int attackFacing;

        readonly HashSet<IDamageable> hitThisSwing = new();
        readonly List<Collider2D> results = new();
        ContactFilter2D filter;
        Coroutine hitStopRoutine;

        public bool IsAttacking => attacking;
        /// <summary>Which swing of the combo is playing: 0 for the first.</summary>
        public int ComboStep => step;
        /// <summary>Goes up by one every time a swing starts, so animation can restart it.</summary>
        public int AttackSerial { get; private set; }

        void Awake()
        {
            controller = GetComponent<PlayerController>();
            input = GetComponent<PlayerInputHandler>();
            body = GetComponent<Collider2D>();

            filter = new ContactFilter2D { useTriggers = true };
            filter.SetLayerMask(hittableLayers);
        }

        void OnDisable()
        {
            if (hitStopRoutine != null) StopCoroutine(hitStopRoutine);
            hitStopRoutine = null;
            if (!GamePause.TimeStopped) Time.timeScale = 1f;
        }

        void Update()
        {
            if (attacking && controller.IsInKnockback) EndAttack();

            bool blocked = controller.IsRolling || controller.IsInKnockback || controller.Frozen;
            bool hasNext = step + 1 < attacks.Length;

            if (attacking)
            {
                // A press any time during a swing queues the next one.
                if (hasNext && input.AttackBuffered(attackBufferTime))
                {
                    input.ConsumeAttack();
                    chainQueued = true;
                }

                // The queued swing starts only once this one has fully played out.
                if (chainQueued && Time.time - attackStartTime >= attacks[step].Duration)
                    StartAttack(step + 1);
            }
            else if (!blocked && input.AttackBuffered(attackBufferTime))
            {
                input.ConsumeAttack();
                bool continueCombo = hasNext && Time.time - lastAttackEnd <= comboWindow;
                StartAttack(continueCombo ? step + 1 : 0);
            }

            if (attacking)
            {
                AttackStep s = attacks[step];
                float t = Time.time - attackStartTime;
                if (t >= s.startup && t < s.startup + s.activeTime)
                    CheckHits(HitboxCenter(s, attackFacing, body.bounds), s.hitboxSize);

                if (t >= s.Duration) EndAttack();
            }

            controller.RollBlocked = attacking;
            controller.FacingLocked = attacking;
            controller.MovementLocked = attacking;
        }

        void StartAttack(int index)
        {
            attacking = true;
            step = index;
            chainQueued = false;
            attackStartTime = Time.time;
            hitThisSwing.Clear();
            // Each swing (including the next one in the combo) faces the way you're holding.
            controller.TurnTo(input.MoveX);
            attackFacing = controller.Facing;
            AttackSerial++;
        }

        void EndAttack()
        {
            attacking = false;
            chainQueued = false;
            lastAttackEnd = Time.time;
        }

        void CheckHits(Vector2 center, Vector2 size)
        {
            int count = Physics2D.OverlapBox(center, size, 0f, filter, results);
            bool landedHit = false;
            var hitDirection = new Vector2(attackFacing, 0f);

            for (int i = 0; i < count; i++)
            {
                var target = results[i].GetComponentInParent<IDamageable>();
                if (target == null || !hitThisSwing.Add(target)) continue; // one hit per target per swing

                target.TakeHit(new HitInfo(damage, hitDirection, transform.position));
                landedHit = true;
                Vector2 contact = results[i].bounds.ClosestPoint(transform.position);
                contact = Vector2.Lerp(contact, results[i].bounds.center, 0.5f);
                Feedback.HitSparks(contact, hitDirection, hitSparkColor);
            }

            if (landedHit && hitStopDuration > 0f)
            {
                if (hitStopRoutine != null) StopCoroutine(hitStopRoutine);
                hitStopRoutine = StartCoroutine(HitStop());
            }
        }

        IEnumerator HitStop()
        {
            if (GamePause.TimeStopped) yield break;
            Time.timeScale = 0f;
            yield return new WaitForSecondsRealtime(hitStopDuration);
            if (!GamePause.TimeStopped) Time.timeScale = 1f;
            hitStopRoutine = null;
        }

        static Vector2 HitboxCenter(AttackStep s, int facing, Bounds b)
        {
            return new Vector2(b.center.x + facing * s.hitboxOffset.x, b.center.y + s.hitboxOffset.y);
        }

        void OnDrawGizmosSelected()
        {
            var col = GetComponent<Collider2D>();
            if (col == null || attacks == null) return;

            int facing = controller != null ? controller.Facing : 1;
            Color[] colors = { new(1f, 0.6f, 0.2f, 0.9f), new(0.8f, 0.4f, 1f, 0.9f) };
            for (int i = 0; i < attacks.Length; i++)
            {
                Gizmos.color = colors[i % colors.Length];
                Gizmos.DrawWireCube(HitboxCenter(attacks[i], facing, col.bounds), attacks[i].hitboxSize);
            }
        }
    }
}
