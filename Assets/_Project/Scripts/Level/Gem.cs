using System;
using Firstgame.Core;
using Firstgame.Player;
using UnityEngine;

namespace Firstgame.Level
{
    /// <summary>
    /// A soul gem: bobs in place and is collected when the player touches it. Gems dropped by
    /// enemies pop up and fall to the ground first.
    /// The count lives in Gem.Collected for the HUD and the end screen.
    /// </summary>
    public class Gem : MonoBehaviour
    {
        [SerializeField] float bobHeight = 0.12f;
        [SerializeField] float bobSpeed = 3f;
        [SerializeField] Color glitterColor = new(0.8f, 0.45f, 1f);
        [Tooltip("Placed in the level (counts toward the total) rather than dropped by an enemy.")]
        [SerializeField] bool placed = true;
        [Tooltip("Dropped gems can't be picked up for this long, so they're seen popping out.")]
        [SerializeField] float pickupDelay = 0.35f;
        [Tooltip("What a dropped gem lands on.")]
        [SerializeField] LayerMask groundLayers;
        [Tooltip("Height above the ground a dropped gem settles at.")]
        [SerializeField] float hoverHeight = 0.45f;

        /// <summary>Gems collected in this level.</summary>
        public static int Collected { get; private set; }
        /// <summary>Gems placed in the level (enemy drops are extra).</summary>
        public static int PlacedTotal { get; private set; }
        public static event Action<int> CollectedChanged;

        Transform visual;
        Vector3 visualBase;
        float phase;
        float spawnTime;
        bool falling;
        Vector2 velocity;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Collected = 0; PlacedTotal = 0; CollectedChanged = null; }

        /// <summary>Called when a level starts, so counts don't carry over between scenes.</summary>
        public static void ResetCount()
        {
            Collected = 0;
            PlacedTotal = 0;
            CollectedChanged?.Invoke(0);
        }

        void Awake()
        {
            visual = transform.childCount > 0 ? transform.GetChild(0) : null;
            if (visual != null) visualBase = visual.localPosition;
            phase = UnityEngine.Random.Range(0f, 6f);
            spawnTime = Time.time;
        }

        void Start()
        {
            if (placed) PlacedTotal++;
            else
            {
                falling = true;
                velocity = new Vector2(UnityEngine.Random.Range(-1.5f, 1.5f), 6f);
            }
        }

        void Update()
        {
            if (falling) Fall(Time.deltaTime);

            if (visual != null)
                visual.localPosition = visualBase + Vector3.up * (Mathf.Sin(Time.time * bobSpeed + phase) * bobHeight);
        }

        // Simple ballistic fall that stops on the ground (no physics body needed).
        void Fall(float dt)
        {
            velocity.y -= 25f * dt;
            Vector2 pos = transform.position;
            Vector2 step = velocity * dt;
            if (velocity.y < 0f)
            {
                RaycastHit2D hit = Physics2D.Raycast(pos, Vector2.down, hoverHeight - step.y, groundLayers);
                if (hit.collider != null)
                {
                    transform.position = new Vector3(pos.x + step.x, hit.point.y + hoverHeight, transform.position.z);
                    falling = false;
                    return;
                }
            }
            if (Physics2D.Raycast(pos, new Vector2(Mathf.Sign(step.x), 0f), Mathf.Abs(step.x) + 0.2f, groundLayers))
                velocity.x = 0f;
            transform.position += (Vector3)(velocity * dt);
        }

        void OnTriggerEnter2D(Collider2D other) => TryCollect(other);
        void OnTriggerStay2D(Collider2D other) => TryCollect(other);

        void TryCollect(Collider2D other)
        {
            if (Time.time - spawnTime < (placed ? 0f : pickupDelay)) return;
            if (other.GetComponentInParent<PlayerHealth>() == null) return;
            Collected++;
            CollectedChanged?.Invoke(Collected);
            Feedback.Glitter(transform.position, glitterColor, 12);
            Destroy(gameObject);
        }
    }
}
