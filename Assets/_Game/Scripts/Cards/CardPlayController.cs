using System;
using FateRogue.Combat;
using FateRogue.Core;
using FateRogue.Enemy;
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
        private Health confirmedTarget;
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
            if (ReferenceEquals(confirmedTarget, null) && mouse != null && mouse.leftButton.wasPressedThisFrame)
                SelectTarget(mouse.position.ReadValue());
        }

        private void SelectTarget(Vector2 pointer)
        {
            Camera camera = TargetCamera;
            if (!camera || !camera.pixelRect.Contains(pointer))
                return;

            // 时停期间没有下一次物理步。先同步移动，再让最近的实体挡住后方目标。
            Physics.SyncTransforms();
            Ray ray = camera.ScreenPointToRay(pointer);
            float distance = (camera.farClipPlane - camera.nearClipPlane)
                / Vector3.Dot(ray.direction, camera.transform.forward);
            if (!Physics.Raycast(ray, out RaycastHit hit, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return;

            Health target = GetLiveTarget(hit.collider);
            if (!target)
                return;

            confirmedTarget = target;
            hitbox = hit.collider;
            highlightStarted = Time.unscaledTimeAsDouble;
            StateChanged?.Invoke();
        }

        private Health GetLiveTarget(Collider collider)
        {
            if (!collider || !collider.enabled || !collider.gameObject.activeInHierarchy || !enemyRoot)
                return null;

            var enemy = collider.GetComponentInParent<EnemyController>();
            if (!enemy || !enemy.isActiveAndEnabled || !enemy.transform.IsChildOf(enemyRoot))
                return null;

            var health = enemy.GetComponent<Health>();
            return health && health.isActiveAndEnabled && !health.IsDead ? health : null;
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

            if (ReferenceEquals(confirmedTarget, null))
                return;

            if (!confirmedTarget || GetLiveTarget(hitbox) != confirmedTarget)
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
