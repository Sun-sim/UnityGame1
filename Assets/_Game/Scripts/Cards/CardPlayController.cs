using System;
using FateRogue.Combat;
using FateRogue.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FateRogue.Cards
{
    // Release after the gameplay Update and LateUpdate have observed the paused frame.
    [DefaultExecutionOrder(100)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CardSlots))]
    public sealed class CardPlayController : MonoBehaviour
    {
        [SerializeField] private Transform enemyRoot;
        [SerializeField] private Camera targetCamera;
        [SerializeField, Min(0.05f)] private float highlightDuration = 0.25f;

        private CardSlots slots;
        private CardSlots.PlayRequest request;
        private IDamageable confirmedTarget;
        private Collider hitbox;
        private double highlightStarted;
        private bool cancelRequested;

        public event Action StateChanged;

        public bool IsPlaying => request != null;
        public Collider HighlightedCollider => hitbox;
        public Camera TargetCamera => targetCamera ? targetCamera : Camera.main;
        public float HighlightProgress => Mathf.Clamp01(
            (float)((Time.unscaledTimeAsDouble - highlightStarted) / Mathf.Max(0.05f, highlightDuration)));

        private void Awake()
        {
            slots = GetComponent<CardSlots>();
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (!IsPlaying)
            {
                if (keyboard != null && keyboard.digit1Key.wasPressedThisFrame
                    && enemyRoot && enemyRoot.gameObject.activeInHierarchy && TargetCamera
                    && slots.TryBeginPlay(0, WorldPause.Shared, out request))
                    StateChanged?.Invoke();

                return;
            }

            if (!enemyRoot || !enemyRoot.gameObject.activeInHierarchy
                || !slots.isActiveAndEnabled || (keyboard != null && keyboard.escapeKey.wasPressedThisFrame))
            {
                cancelRequested = true;
                return;
            }

            var mouse = Mouse.current;
            if (confirmedTarget == null && mouse != null && mouse.leftButton.wasPressedThisFrame)
                SelectTarget(mouse.position.ReadValue());
        }

        private void SelectTarget(Vector2 pointer)
        {
            Camera camera = TargetCamera;
            if (!camera || !camera.pixelRect.Contains(pointer))
                return;

            Collider collider = FindTargetCollider(camera.ScreenPointToRay(pointer), camera.farClipPlane);
            if (!collider)
                return;

            var target = collider.GetComponentInParent<IDamageable>();
            if (target is not MonoBehaviour behaviour || !behaviour.isActiveAndEnabled
                || !behaviour.transform.IsChildOf(enemyRoot))
                return;

            confirmedTarget = target;
            hitbox = collider;
            highlightStarted = Time.unscaledTimeAsDouble;
            StateChanged?.Invoke();
        }

        private Collider FindTargetCollider(Ray ray, float maxDistance)
        {
            bool hitSomething = Physics.Raycast(ray, out RaycastHit hit, maxDistance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (hitSomething && hit.collider.transform.IsChildOf(enemyRoot))
                return hit.collider;

            // The greybox uses the controller bounds as its selection volume when moving capsule queries miss it.
            var controller = enemyRoot.GetComponent<CharacterController>();
            float visibleDistance = hitSomething ? hit.distance : maxDistance;
            return controller && controller.enabled && controller.bounds.IntersectRay(ray, out float distance)
                && distance <= visibleDistance ? controller : null;
        }

        private void LateUpdate()
        {
            if (!IsPlaying)
                return;

            if (cancelRequested)
            {
                Finish(null);
                return;
            }

            if (confirmedTarget == null)
                return;

            if (!hitbox || !hitbox.enabled || !hitbox.gameObject.activeInHierarchy
                || confirmedTarget is not MonoBehaviour behaviour || !behaviour || !behaviour.isActiveAndEnabled)
                Finish(null);
            else if (HighlightProgress >= 1f)
                Finish(confirmedTarget);
        }

        private void OnDisable()
        {
            if (IsPlaying)
                Finish(null);
        }

        private void Finish(IDamageable target)
        {
            CardSlots.PlayRequest play = request;
            request = null;
            confirmedTarget = null;
            hitbox = null;
            cancelRequested = false;

            try
            {
                if (target == null)
                    slots.TryCancelPlay(play);
                else
                    slots.TryConfirmPlay(play, target);
            }
            finally
            {
                StateChanged?.Invoke();
            }
        }
    }
}
