using Firstgame.Core;
using UnityEngine;

namespace Firstgame.Player
{
    /// <summary>
    /// Dust puffs for the player's movement: jumping, double jumping, landing (bigger for a hard
    /// landing) and rolling. Listens to PlayerController's events.
    /// </summary>
    [RequireComponent(typeof(PlayerController))]
    public class PlayerEffects : MonoBehaviour
    {
        [Tooltip("Falling faster than this on landing makes a dust puff.")]
        [SerializeField] float softLandingSpeed = 6f;
        [Tooltip("Falling faster than this on landing makes a bigger puff.")]
        [SerializeField] float hardLandingSpeed = 17f;
        [Tooltip("While rolling, a little dust every this many seconds.")]
        [SerializeField] float rollDustInterval = 0.08f;

        PlayerController controller;
        float nextRollDust;

        void Awake() => controller = GetComponent<PlayerController>();

        void OnEnable()
        {
            controller.Jumped += OnJumped;
            controller.Landed += OnLanded;
            controller.RollStarted += OnRollStarted;
        }

        void OnDisable()
        {
            controller.Jumped -= OnJumped;
            controller.Landed -= OnLanded;
            controller.RollStarted -= OnRollStarted;
        }

        void OnJumped(bool doubleJump)
        {
            if (doubleJump) Feedback.Glitter(controller.FeetPosition, new Color(0.75f, 0.75f, 0.85f), 6);
            else if (controller.IsGrounded) Feedback.Dust(controller.FeetPosition, 5, 0.8f);
        }

        void OnLanded(float speed)
        {
            if (speed >= hardLandingSpeed)
            {
                Feedback.Dust(controller.FeetPosition, 10, 1.3f);
            }
            else if (speed >= softLandingSpeed)
            {
                Feedback.Dust(controller.FeetPosition, 6, 1f);
            }
        }

        void OnRollStarted()
        {
            Feedback.Dust(controller.FeetPosition, 4, 0.7f);
            nextRollDust = Time.time + rollDustInterval;
        }

        void Update()
        {
            if (controller.IsRolling && controller.IsGrounded && Time.time >= nextRollDust)
            {
                Feedback.DustTrail(controller.FeetPosition, controller.Facing);
                nextRollDust = Time.time + rollDustInterval;
            }
        }
    }
}
