using UnityEngine;
using UnityEngine.InputSystem;

namespace Firstgame.Player
{
    /// <summary>
    /// Owns the player's input actions and remembers when each button was last pressed,
    /// so other scripts can "buffer" presses (accept a press made slightly too early).
    /// Bindings: keyboard (WASD/arrows + Space/Z, J/X/LMB, K/C/Shift) and gamepad.
    /// </summary>
    public class PlayerInputHandler : MonoBehaviour
    {
        const float NoPress = -999f;

        InputAction moveAction;
        InputAction jumpAction;
        InputAction attackAction;
        InputAction rollAction;

        float lastJumpPress = NoPress;
        float lastAttackPress = NoPress;
        float lastRollPress = NoPress;

        /// <summary>
        /// While true (pause menu, death fade, level end) the player gets no input at all and
        /// presses aren't remembered, so a click on a menu button doesn't come out as an attack later.
        /// </summary>
        public static bool Blocked { get; set; }

        // Domain reload may be off in the editor: start every play session unblocked.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetBlocked() => Blocked = false;

        public Vector2 Move { get; private set; }

        bool waitForMoveRelease;

        /// <summary>
        /// Ignore left/right until the player lets go of them (after a respawn, so a key still held
        /// from before doesn't walk them straight back into danger).
        /// </summary>
        public void RequireMoveRelease() => waitForMoveRelease = true;
        public int MoveX => Move.x > 0.3f ? 1 : Move.x < -0.3f ? -1 : 0;
        public bool DownHeld => Move.y < -0.5f;
        public bool UpHeld => Move.y > 0.5f;
        public bool JumpHeld => jumpAction != null && jumpAction.IsPressed();

        void Awake() => CreateActions();

        void OnEnable()
        {
            moveAction.Enable();
            jumpAction.Enable();
            attackAction.Enable();
            rollAction.Enable();
        }

        void OnDisable()
        {
            moveAction.Disable();
            jumpAction.Disable();
            attackAction.Disable();
            rollAction.Disable();
        }

        void OnDestroy()
        {
            moveAction.Dispose();
            jumpAction.Dispose();
            attackAction.Dispose();
            rollAction.Dispose();
        }

        void Update()
        {
            if (Blocked)
            {
                Move = Vector2.zero;
                lastJumpPress = lastAttackPress = lastRollPress = NoPress;
                return;
            }

            Move = moveAction.ReadValue<Vector2>();
            if (waitForMoveRelease)
            {
                if (Mathf.Abs(Move.x) < 0.3f) waitForMoveRelease = false;
                else Move = new Vector2(0f, Move.y);
            }

            float now = Time.time;
            if (jumpAction.WasPressedThisFrame()) lastJumpPress = now;
            if (attackAction.WasPressedThisFrame()) lastAttackPress = now;
            if (rollAction.WasPressedThisFrame()) lastRollPress = now;
        }

        // "Buffered" = pressed within the last `window` seconds and not used yet.
        public bool JumpBuffered(float window) => Time.time - lastJumpPress <= window;
        public bool AttackBuffered(float window) => Time.time - lastAttackPress <= window;
        public bool RollBuffered(float window) => Time.time - lastRollPress <= window;

        public void ConsumeJump() => lastJumpPress = NoPress;
        public void ConsumeAttack() => lastAttackPress = NoPress;
        public void ConsumeRoll() => lastRollPress = NoPress;

        void CreateActions()
        {
            moveAction = new InputAction("Move", InputActionType.Value, expectedControlType: "Vector2");
            moveAction.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            moveAction.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");
            moveAction.AddBinding("<Gamepad>/leftStick");
            moveAction.AddBinding("<Gamepad>/dpad");

            jumpAction = new InputAction("Jump", InputActionType.Button);
            jumpAction.AddBinding("<Keyboard>/space");
            jumpAction.AddBinding("<Keyboard>/z");
            jumpAction.AddBinding("<Gamepad>/buttonSouth");

            attackAction = new InputAction("Attack", InputActionType.Button);
            attackAction.AddBinding("<Keyboard>/j");
            attackAction.AddBinding("<Keyboard>/x");
            attackAction.AddBinding("<Mouse>/leftButton");
            attackAction.AddBinding("<Gamepad>/buttonWest");

            rollAction = new InputAction("Roll", InputActionType.Button);
            rollAction.AddBinding("<Keyboard>/k");
            rollAction.AddBinding("<Keyboard>/c");
            rollAction.AddBinding("<Keyboard>/leftShift");
            rollAction.AddBinding("<Gamepad>/buttonEast");
            rollAction.AddBinding("<Gamepad>/rightShoulder");
        }
    }
}
