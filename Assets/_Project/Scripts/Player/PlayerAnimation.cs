using UnityEngine;

namespace Firstgame.Player
{
    /// <summary>
    /// Picks the Animator state on the Visual child from the player's movement state.
    /// States are chosen here in code (the controller has no transitions), so new
    /// animations only need a state in the controller and a line in PickState.
    /// Facing (flipping) is still handled by PlayerController through the Visual's scale.
    /// </summary>
    [RequireComponent(typeof(PlayerController), typeof(Rigidbody2D))]
    public class PlayerAnimation : MonoBehaviour
    {
        static readonly int IdleState = Animator.StringToHash("Idle");
        static readonly int RunState = Animator.StringToHash("Run");
        static readonly int RiseState = Animator.StringToHash("Rise");
        static readonly int ApexState = Animator.StringToHash("Apex");
        static readonly int FallState = Animator.StringToHash("Fall");
        static readonly int LandState = Animator.StringToHash("Land");
        static readonly int RollState = Animator.StringToHash("Roll");
        static readonly int WallSlideState = Animator.StringToHash("WallSlide");

        [SerializeField] Animator animator;
        [Tooltip("Play the Roll animation while rolling. Off = the old look (current pose squashed by PlayerController).")]
        [SerializeField] bool useRollAnimation = true;
        [Tooltip("Horizontal speed above which the run cycle plays.")]
        [SerializeField] float runThreshold = 0.1f;
        [Tooltip("Vertical speed (either way) under which the top-of-jump pose shows.")]
        [SerializeField] float apexSpeedBand = 3f;
        [Tooltip("How long the landing crouch shows after touching down (skipped when running).")]
        [SerializeField] float landPoseTime = 0.08f;
        [Tooltip("Only show the landing crouch after being airborne at least this long.")]
        [SerializeField] float minAirTimeForLand = 0.2f;

        PlayerController controller;
        Rigidbody2D rb;

        int currentState;
        float playedRollStart = -1f;
        bool wasGrounded = true;
        float airborneSince;
        float landUntil;

        void Awake()
        {
            controller = GetComponent<PlayerController>();
            rb = GetComponent<Rigidbody2D>();
        }

        void Update()
        {
            if (animator == null) return;

            // The roll animation replaces the controller's placeholder squash.
            bool rollAnimationActive = useRollAnimation && animator.HasState(0, RollState);
            controller.RollSquashEnabled = !rollAnimationActive;

            int state = PickState(Time.time, rollAnimationActive);
            // Restart on a state change, and also when a new roll begins right after another one.
            bool newRoll = state == RollState && controller.RollStartTime != playedRollStart;
            if (state != currentState || newRoll)
            {
                animator.Play(state, 0, 0f);
                currentState = state;
                if (state == RollState) playedRollStart = controller.RollStartTime;
            }
        }

        int PickState(float now, bool rollAnimationActive)
        {
            bool grounded = controller.IsGrounded;
            Vector2 v = rb.linearVelocity;

            if (!grounded && wasGrounded) airborneSince = now;
            if (grounded && !wasGrounded && now - airborneSince >= minAirTimeForLand)
                landUntil = now + landPoseTime;
            wasGrounded = grounded;

            if (controller.IsRolling && rollAnimationActive) return RollState;

            if (!grounded)
            {
                // Only if the controller has the pose; otherwise sliding falls back to the air poses.
                if (controller.IsWallSliding && animator.HasState(0, WallSlideState)) return WallSlideState;
                if (v.y > apexSpeedBand) return RiseState;
                if (v.y < -apexSpeedBand) return FallState;
                return ApexState;
            }

            bool running = !controller.IsRolling && Mathf.Abs(v.x) > runThreshold;
            if (running) return RunState;
            if (now < landUntil) return LandState;
            return IdleState;
        }
    }
}
