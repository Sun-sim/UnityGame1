using UnityEngine;
using UnityEngine.InputSystem;

namespace FateRogue.Player
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerController : MonoBehaviour
    {
        [SerializeField] private InputActionAsset controls;
        [SerializeField] private float moveSpeed = 5f;

        public Camera AimCamera { get; set; }

        private CharacterController characterController;
        private InputActionAsset runtimeControls;
        private InputActionMap gameplay;
        private InputAction move;
        private InputAction pointerPosition;
        private InputAction attack;
        private InputAction dash;
        private PlayerCombat combat;
        private PlayerDamageReceiver damageReceiver;

        private void Awake()
        {
            characterController = GetComponent<CharacterController>();
            combat = GetComponent<PlayerCombat>();
            damageReceiver = GetComponent<PlayerDamageReceiver>();
            if (controls == null)
            {
                Debug.LogError("玩家控制器缺少 PlayerControls 输入资源。", this);
                enabled = false;
                return;
            }

            runtimeControls = Instantiate(controls);
            gameplay = runtimeControls.FindActionMap("Gameplay", throwIfNotFound: true);
            move = gameplay.FindAction("Move", throwIfNotFound: true);
            pointerPosition = gameplay.FindAction("PointerPosition", throwIfNotFound: true);
            attack = gameplay.FindAction("Attack", throwIfNotFound: true);
            dash = gameplay.FindAction("Dash", throwIfNotFound: true);
        }

        private void OnEnable()
        {
            gameplay?.Enable();
        }

        private void OnDisable()
        {
            gameplay?.Disable();
            if (combat)
                combat.CancelDash();
        }

        private void OnDestroy()
        {
            if (runtimeControls != null)
                Destroy(runtimeControls);
        }

        private void Update()
        {
            // Read the current state on active frames so paused input never queues movement.
            if (!CanControl)
                return;

            if (combat && combat.isActiveAndEnabled)
            {
                if (dash.WasPressedThisFrame())
                    combat.TryDash();
                if (combat.TryGetDashDisplacement(Time.deltaTime, out Vector3 displacement))
                {
                    characterController.Move(displacement);
                    return;
                }
            }

            characterController.SimpleMove(ReadMoveDirection() * moveSpeed);
        }

        private void LateUpdate()
        {
            if (!CanControl)
                return;

            UpdateFacing();
            if (combat && attack.WasPressedThisFrame())
                combat.TryAttack();
        }

        internal Vector3 ReadMoveDirection()
        {
            Vector2 input = move.ReadValue<Vector2>();
            return new Vector3(input.x, 0f, input.y);
        }

        private bool CanControl => Time.timeScale > 0f &&
            !(damageReceiver && damageReceiver.Health && damageReceiver.Health.IsDead);

        private void UpdateFacing()
        {
            if (Mouse.current == null)
                return;

            Camera camera = AimCamera != null ? AimCamera : Camera.main;
            if (camera == null)
                return;

            Ray ray = camera.ScreenPointToRay(pointerPosition.ReadValue<Vector2>());
            Plane ground = new Plane(Vector3.up, transform.position);
            if (!ground.Raycast(ray, out float distance))
                return;

            Vector3 direction = ray.GetPoint(distance) - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude > 0.0001f)
                transform.rotation = Quaternion.LookRotation(direction);
        }
    }
}
