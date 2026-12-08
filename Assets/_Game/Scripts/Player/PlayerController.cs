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

        private void Awake()
        {
            characterController = GetComponent<CharacterController>();
            if (controls == null)
            {
                Debug.LogError("PlayerController requires a PlayerControls input asset.", this);
                enabled = false;
                return;
            }

            runtimeControls = Instantiate(controls);
            gameplay = runtimeControls.FindActionMap("Gameplay", throwIfNotFound: true);
            move = gameplay.FindAction("Move", throwIfNotFound: true);
            pointerPosition = gameplay.FindAction("PointerPosition", throwIfNotFound: true);
        }

        private void OnEnable()
        {
            gameplay?.Enable();
        }

        private void OnDisable()
        {
            gameplay?.Disable();
        }

        private void OnDestroy()
        {
            if (runtimeControls != null)
                Destroy(runtimeControls);
        }

        private void Update()
        {
            // Read the current state on active frames so paused input never queues movement.
            if (Time.timeScale <= 0f)
                return;

            Vector2 input = move.ReadValue<Vector2>();
            Vector3 velocity = new Vector3(input.x, 0f, input.y) * moveSpeed;
            characterController.SimpleMove(velocity);
        }

        private void LateUpdate()
        {
            if (Time.timeScale <= 0f || Mouse.current == null)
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
