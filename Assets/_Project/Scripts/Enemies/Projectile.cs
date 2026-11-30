using Firstgame.Player;
using UnityEngine;

namespace Firstgame.Enemies
{
    /// <summary>Flies straight, damages the player, breaks on solid walls. Passes through a rolling (invulnerable) player.</summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class Projectile : MonoBehaviour
    {
        int damage;
        LayerMask solidLayers;

        public void Launch(Vector2 velocity, int damageAmount, LayerMask solid, float lifetime)
        {
            damage = damageAmount;
            solidLayers = solid;
            GetComponent<Rigidbody2D>().linearVelocity = velocity;
            Destroy(gameObject, lifetime);
        }

        void OnTriggerEnter2D(Collider2D other)
        {
            if (((1 << other.gameObject.layer) & solidLayers.value) != 0)
            {
                Destroy(gameObject);
                return;
            }

            var health = other.GetComponentInParent<PlayerHealth>();
            if (health != null && health.TakeDamage(damage, transform.position))
            {
                Destroy(gameObject);
            }
        }
    }
}
