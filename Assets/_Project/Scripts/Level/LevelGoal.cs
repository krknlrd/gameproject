using Firstgame.Core;
using Firstgame.Player;
using UnityEngine;

namespace Firstgame.Level
{
    /// <summary>The end of the demo: a big chest that opens when the player reaches it.</summary>
    [RequireComponent(typeof(Collider2D))]
    public class LevelGoal : MonoBehaviour
    {
        [SerializeField] SpriteFrameAnimator chest;
        [SerializeField] Color glitterColor = new(1f, 0.85f, 0.4f);

        bool reached;

        void OnTriggerEnter2D(Collider2D other)
        {
            if (reached || other.GetComponentInParent<PlayerHealth>() == null) return;
            reached = true;
            if (chest != null) chest.Play("open", restart: true);
            Feedback.Glitter((Vector2)transform.position + Vector2.up * 0.6f, glitterColor, 24);
            LevelController.Complete();
        }
    }
}
