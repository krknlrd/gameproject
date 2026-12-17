using Firstgame.Combat;
using Firstgame.Core;
using Firstgame.Player;
using UnityEngine;

namespace Firstgame.Enemies
{
    /// <summary>
    /// A small ground enemy. Patrols back and forth, turning at walls and ledges; when the player
    /// comes near it runs at them and stings with its tail. Hurts on touch too.
    /// It stays in the room it starts in. While patrolling it keeps away from that room's side
    /// walls (where the doorways are), so it never waits in a doorway; while chasing it may go
    /// into its own side of a doorway, so standing there isn't safe. It only notices, chases
    /// and hurts the player while the camera shows its room, so it never hits from off-screen.
    /// Takes a few hits (EnemyHealth), flinches when hit, and leaves a gem when it dies.
    /// The art faces left; the sprite is flipped to face right.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(EnemyHealth))]
    public class Scorpion : MonoBehaviour
    {
        enum State { Patrol, Chase, Attack, Hurt, Dead }

        [Header("Movement")]
        [SerializeField] float patrolSpeed = 1.2f;
        [SerializeField] float chaseSpeed = 2.8f;
        [Tooltip("Pause at each end of the patrol.")]
        [SerializeField] float turnPause = 0.6f;
        [SerializeField] LayerMask groundLayers;
        [Tooltip("While patrolling, how close (in tiles) it may get to its room's side walls, where the doorways are. When chasing it may go into its side of a doorway, so a doorway isn't a safe spot.")]
        [SerializeField] float doorwayMargin = 3f;

        [Header("Noticing the player")]
        [SerializeField] float sightRange = 6f;
        [SerializeField] float sightHeight = 2.5f;
        [Tooltip("Stops chasing when the player gets this far away.")]
        [SerializeField] float loseRange = 9f;

        [Header("Attack")]
        [SerializeField] float attackRange = 1.4f;
        [SerializeField] float attackCooldown = 0.9f;
        [Tooltip("Frames of the attack clip during which the sting hurts (from, to).")]
        [SerializeField] Vector2Int stingFrames = new(1, 2);
        [SerializeField] Vector2 stingSize = new(1.1f, 1f);
        [SerializeField] int damage = 1;
        [SerializeField] float hurtTime = 0.35f;

        [Header("Parts")]
        [SerializeField] SpriteRenderer body;
        [SerializeField] SpriteFrameAnimator anim;
        [Tooltip("Spawned when it dies (a gem).")]
        [SerializeField] GameObject dropOnDeath;
        [SerializeField] Color deathPuffColor = new(0.55f, 0.35f, 0.4f);

        Rigidbody2D rb;
        EnemyHealth health;
        Collider2D col;
        Transform player;
        PlayerHealth playerHealth;

        State state = State.Patrol;
        int facing = -1;
        float stateUntil;
        float nextAttackTime;
        bool stingDone;
        Vector3 deathCenter;
        Rect homeRoom;
        Room homeRoomRef;
        bool hasHome;
        float minX = float.NegativeInfinity, maxX = float.PositiveInfinity;           // patrol limits
        float wallMinX = float.NegativeInfinity, wallMaxX = float.PositiveInfinity;   // chase limits

        void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            health = GetComponent<EnemyHealth>();
            col = GetComponent<Collider2D>();
            health.Hit += OnHit;
            health.Died += OnDied;
        }

        void Start()
        {
            playerHealth = FindAnyObjectByType<PlayerHealth>();
            if (playerHealth != null) player = playerHealth.transform;
            facing = Random.value < 0.5f ? -1 : 1;
            UpdateFlip();
            FindHomeRoom();
        }

        // The room it starts in; its walls are 2 tiles thick.
        void FindHomeRoom()
        {
            foreach (Room room in FindObjectsByType<Room>(FindObjectsSortMode.None))
            {
                if (!room.Contains(transform.position)) continue;
                homeRoom = room.WorldRect;
                homeRoomRef = room;
                hasHome = true;
                minX = homeRoom.xMin + 2f + doorwayMargin;
                maxX = homeRoom.xMax - 2f - doorwayMargin;
                // Chasing: up to its edge of the room, i.e. through its own half of a doorway (the
                // wall itself still stops it where there's no doorway).
                wallMinX = homeRoom.xMin + 0.4f;
                wallMaxX = homeRoom.xMax - 0.4f;
                return;
            }
        }

        // "In its room" = the camera is showing its room. In a doorway the player is inside both
        // rooms' rectangles, so the camera's room decides, and only that room's scorpions react.
        bool PlayerInHomeRoom()
        {
            if (!hasHome) return true;
            if (player == null) return false;
            RoomManager rooms = RoomManager.Instance;
            if (rooms != null && rooms.Current != null) return rooms.Current == homeRoomRef;
            return homeRoom.Contains(player.position);
        }

        bool OutsidePatrolZone(out int towardZone)
        {
            float x = transform.position.x;
            towardZone = x < minX ? 1 : x > maxX ? -1 : 0;
            return towardZone != 0;
        }

        void FixedUpdate()
        {
            float now = Time.time;
            Vector2 v = rb.linearVelocity;

            switch (state)
            {
                case State.Patrol:
                    if (SeesPlayer()) { state = State.Chase; break; }
                    // After a chase into a doorway, hurry back to the patrol zone.
                    if (OutsidePatrolZone(out int back))
                    {
                        facing = back;
                        v.x = facing * chaseSpeed;
                        anim.Play("walk");
                        break;
                    }
                    if (now < stateUntil) { v.x = 0f; anim.Play("idle"); break; }
                    if (BlockedAhead())
                    {
                        facing = -facing;
                        stateUntil = now + turnPause;
                        v.x = 0f;
                        break;
                    }
                    v.x = facing * patrolSpeed;
                    anim.Play("walk");
                    break;

                case State.Chase:
                    if (player == null || DistanceToPlayer().magnitude > loseRange || playerHealth.IsRespawning || !PlayerInHomeRoom())
                    {
                        state = State.Patrol;
                        break;
                    }
                    Vector2 d = DistanceToPlayer();
                    if (Mathf.Abs(d.x) > 0.2f) facing = d.x > 0f ? 1 : -1;
                    if (Mathf.Abs(d.x) <= attackRange && Mathf.Abs(d.y) < 1.2f && now >= nextAttackTime)
                    {
                        StartAttack();
                        v.x = 0f;
                        break;
                    }
                    bool atEdge = BlockedAhead();
                    v.x = atEdge || Mathf.Abs(d.x) <= attackRange * 0.8f ? 0f : facing * chaseSpeed;
                    anim.Play(Mathf.Abs(v.x) > 0.01f ? "walk" : "idle");
                    break;

                case State.Attack:
                    v.x = 0f;
                    if (!stingDone && anim.Frame >= stingFrames.x && anim.Frame <= stingFrames.y) Sting();
                    if (anim.IsDone)
                    {
                        state = State.Chase;
                        nextAttackTime = now + attackCooldown;
                    }
                    break;

                case State.Hurt:
                    // Knockback velocity was set by EnemyHealth; let it slide, then recover.
                    v.x = Mathf.MoveTowards(v.x, 0f, 20f * Time.fixedDeltaTime);
                    if (now >= stateUntil) state = State.Chase;
                    break;

                case State.Dead:
                    v = Vector2.zero;
                    if (anim.IsDone) Die();
                    break;
            }

            rb.linearVelocity = v;
            UpdateFlip();
            if (state != State.Dead && state != State.Hurt) TouchDamage();
        }

        void StartAttack()
        {
            state = State.Attack;
            stingDone = false;
            anim.Play("attack", restart: true);
        }

        void Sting()
        {
            stingDone = true;
            if (!PlayerInHomeRoom()) return;
            Vector2 center = (Vector2)transform.position + new Vector2(facing * stingSize.x * 0.5f, stingSize.y * 0.5f);
            Collider2D hit = Physics2D.OverlapBox(center, stingSize, 0f, LayerMask.GetMask("Player"));
            if (hit != null) hit.GetComponentInParent<PlayerHealth>()?.TakeDamage(damage, transform.position);
        }

        // Walking into the scorpion hurts as well.
        void TouchDamage()
        {
            if (playerHealth == null || !PlayerInHomeRoom()) return;
            Bounds b = col.bounds;
            Collider2D hit = Physics2D.OverlapBox(b.center, b.size * 0.9f, 0f, LayerMask.GetMask("Player"));
            if (hit != null) playerHealth.TakeDamage(damage, transform.position);
        }

        void OnHit(HitInfo hit)
        {
            state = State.Hurt;
            stateUntil = Time.time + hurtTime;
            facing = hit.SourcePosition.x > transform.position.x ? 1 : -1; // turn toward the attacker
            anim.Play("hurt", restart: true);
            nextAttackTime = Time.time + hurtTime + 0.2f;
        }

        void OnDied(HitInfo hit)
        {
            state = State.Dead;
            anim.Play("death", restart: true);
            // Stop taking hits and touching the player; hold still while the death plays.
            deathCenter = col.bounds.center;
            col.enabled = false;
            rb.linearVelocity = Vector2.zero;
            rb.bodyType = RigidbodyType2D.Kinematic;
        }

        void Die()
        {
            Feedback.Puff(deathCenter, deathPuffColor);
            if (dropOnDeath != null)
            {
                Instantiate(dropOnDeath, deathCenter + Vector3.up * 0.4f, Quaternion.identity);
            }
            Destroy(gameObject);
        }

        Vector2 DistanceToPlayer() => player != null ? (Vector2)(player.position - transform.position) : Vector2.positiveInfinity;

        bool SeesPlayer()
        {
            if (player == null || playerHealth.IsRespawning || !PlayerInHomeRoom()) return false;
            Vector2 d = DistanceToPlayer();
            return Mathf.Abs(d.x) <= sightRange && d.y > -1f && d.y < sightHeight;
        }

        // A wall in front, no ground just past the front edge, or the edge of its patch of the room.
        bool BlockedAhead()
        {
            float x = transform.position.x;
            bool chasing = state == State.Chase;
            float lo = chasing ? wallMinX : minX, hi = chasing ? wallMaxX : maxX;
            if ((facing > 0 && x >= hi) || (facing < 0 && x <= lo)) return true;

            Bounds b = col.bounds;
            Vector2 front = new(facing > 0 ? b.max.x : b.min.x, b.min.y);
            bool wall = Physics2D.Raycast(new Vector2(front.x, b.center.y), Vector2.right * facing, 0.15f, groundLayers);
            bool ground = Physics2D.Raycast(front + new Vector2(facing * 0.1f, 0.1f), Vector2.down, 0.4f, groundLayers);
            return wall || !ground;
        }

        void UpdateFlip()
        {
            if (body != null) body.flipX = facing > 0;
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.3f, 0.3f, 0.8f);
            Gizmos.DrawWireCube(transform.position + new Vector3(facing * stingSize.x * 0.5f, stingSize.y * 0.5f), stingSize);
            Gizmos.color = new Color(1f, 1f, 0.3f, 0.4f);
            Gizmos.DrawWireCube(transform.position + Vector3.up * (sightHeight - 1f) * 0.5f, new Vector3(sightRange * 2f, sightHeight + 1f));
        }
    }
}
