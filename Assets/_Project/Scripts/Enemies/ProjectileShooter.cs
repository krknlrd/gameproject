using UnityEngine;

namespace Firstgame.Enemies
{
    /// <summary>Fires slow projectiles on a timer. Used in the test room to practise rolling through attacks.</summary>
    public class ProjectileShooter : MonoBehaviour
    {
        [SerializeField] Sprite projectileSprite;
        [SerializeField] Vector2 direction = Vector2.right;
        [SerializeField] float speed = 7f;
        [SerializeField] float interval = 1.8f;
        [SerializeField] float lifetime = 6f;
        [SerializeField] int damage = 1;
        [SerializeField] Vector2 size = new(0.6f, 0.35f);
        [SerializeField] Color color = new(1f, 0.45f, 0.2f, 1f);
        [SerializeField] LayerMask solidLayers;
        [SerializeField] string projectileLayer = "Hazard";

        float nextShotTime;

        void Start() => nextShotTime = Time.time + 1f;

        void Update()
        {
            if (Time.time < nextShotTime) return;
            nextShotTime = Time.time + interval;
            Fire();
        }

        void Fire()
        {
            var go = new GameObject("Projectile");
            go.transform.position = transform.position;
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            int layer = LayerMask.NameToLayer(projectileLayer);
            if (layer >= 0) go.layer = layer;

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = projectileSprite;
            sr.color = color;
            sr.sortingOrder = 4;

            var col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true;

            var rb = go.AddComponent<Rigidbody2D>();
            rb.gravityScale = 0f;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            go.AddComponent<Projectile>().Launch(direction.normalized * speed, damage, solidLayers, lifetime);
        }
    }
}
