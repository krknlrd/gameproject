using UnityEngine;

namespace Firstgame.Player
{
    /// <summary>
    /// Feeds the player's movement state to the Animator on the Visual child.
    /// Facing (flipping) is still handled by PlayerController through the Visual's scale.
    /// </summary>
    [RequireComponent(typeof(PlayerController), typeof(Rigidbody2D))]
    public class PlayerAnimation : MonoBehaviour
    {
        static readonly int RunningId = Animator.StringToHash("Running");

        [SerializeField] Animator animator;
        [Tooltip("Horizontal speed above which the run cycle plays.")]
        [SerializeField] float runThreshold = 0.1f;

        PlayerController controller;
        Rigidbody2D rb;

        void Awake()
        {
            controller = GetComponent<PlayerController>();
            rb = GetComponent<Rigidbody2D>();
        }

        void Update()
        {
            if (animator == null) return;

            bool running = controller.IsGrounded
                           && !controller.IsRolling
                           && Mathf.Abs(rb.linearVelocity.x) > runThreshold;
            animator.SetBool(RunningId, running);
        }
    }
}
