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
        private readonly Core.AttackInputGate gate = new();
        private Cards.CardPlayController cards;
        private PlayerCombat combat;
        private PlayerDamageReceiver damageReceiver;

        private void Awake()
        {
            characterController = GetComponent<CharacterController>();
            combat = GetComponent<PlayerCombat>();
            if (combat && combat.UsesCombo) cards = FindFirstObjectByType<Cards.CardPlayController>();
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
                combat.ReadDash(dash.WasPressedThisFrame());
                if (combat.TryGetDashDisplacement(out Vector3 displacement))
                {
                    if (displacement != Vector3.zero)
                        characterController.Move(displacement);
                    return;
                }
            }

            float factor = combat && combat.isActiveAndEnabled ? combat.MoveFactor : 1f;
            characterController.SimpleMove(ReadMoveDirection() * (moveSpeed * factor));
        }

        private void LateUpdate()
        {
            if (combat && combat.UsesCombo)
            {
                bool owns = cards && cards.IsPlaying;
                bool held = gate.Sample(attack.IsPressed(), owns);
                if (!CanControl || owns) return;
                if (!combat.LocksFacing) transform.rotation = Quaternion.LookRotation(ReadAimDirection());
                combat.TickCombo(attack.WasPressedThisFrame() && (held || !attack.IsPressed()), held);
                return;
            }
            if (!CanControl) return;
            transform.rotation = Quaternion.LookRotation(ReadAimDirection());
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

        internal Vector3 ReadAimDirection()
        {
            if (Mouse.current == null)
                return transform.forward;

            Camera camera = AimCamera != null ? AimCamera : Camera.main;
            if (camera == null)
                return transform.forward;

            Ray ray = camera.ScreenPointToRay(pointerPosition.ReadValue<Vector2>());
            Plane ground = new Plane(Vector3.up, transform.position);
            if (!ground.Raycast(ray, out float distance))
                return transform.forward;

            Vector3 direction = ray.GetPoint(distance) - transform.position;
            direction.y = 0f;
            return direction.sqrMagnitude > 0.0001f ? direction.normalized : transform.forward;
        }
    }
}
