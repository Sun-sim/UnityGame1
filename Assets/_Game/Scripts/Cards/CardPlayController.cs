using System;
using FateRogue.Combat;
using FateRogue.Core;
using FateRogue.Enemy;
using FateRogue.UI;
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
        [SerializeField] private DemoCardHud demoHud;
        private IDisposable selectionPause;
        private bool releasing;
        private Vector2 dragOrigin;
        private bool moved;

        private CardSlots slots;
        private CardSlots.PlayRequest request;
        private Health confirmedTarget;
        private Collider hitbox;
        private double highlightStarted;
        private bool cancelRequested;

        public event Action StateChanged;

        public bool IsPlaying => selectionPause != null || request != null;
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
                if (!enemyRoot || !enemyRoot.gameObject.activeInHierarchy || !slots.isActiveAndEnabled || keyboard == null)
                    return;

                if (demoHud)
                {
                    if (!keyboard.fKey.wasPressedThisFrame || !demoHud.isActiveAndEnabled
                        || !TargetCamera || !demoHud.Open())
                        return;
                    selectionPause = WorldPause.Shared.AcquirePause();
                    StateChanged?.Invoke();
                }
                else if (keyboard.digit1Key.wasPressedThisFrame && TargetCamera
                    && slots.TryBeginPlay(0, WorldPause.Shared, out request))
                    StateChanged?.Invoke();

                return;
            }

            if (!enemyRoot || !enemyRoot.gameObject.activeInHierarchy || !TargetCamera
                || !slots.isActiveAndEnabled || (keyboard != null && keyboard.escapeKey.wasPressedThisFrame))
            {
                cancelRequested = true;
                return;
            }

            var mouse = Mouse.current;
            if (releasing)
                return;

            if (demoHud)
            {
                if (mouse == null || !demoHud.isActiveAndEnabled)
                {
                    cancelRequested = true;
                    return;
                }
                Vector2 pointer = mouse.position.ReadValue();
                if (selectionPause != null)
                {
                    int slot = demoHud.Hover(pointer);
                    if (slot < 0 || !mouse.leftButton.wasPressedThisFrame)
                        return;
                    if (!slots.TryBeginPlay(slot, WorldPause.Shared, out request))
                    {
                        cancelRequested = true;
                        return;
                    }
                    selectionPause.Dispose();
                    selectionPause = null;
                    dragOrigin = pointer;
                    moved = false;
                    demoHud.Drag(slot);
                }
                // 避免按下牌面后原地松开时选中牌下方的敌人。
                moved |= (pointer - dragOrigin).sqrMagnitude >= 36f;
                if (!moved)
                {
                    cancelRequested = !mouse.leftButton.isPressed;
                    return;
                }
                if (!ReferenceEquals(confirmedTarget, null) && (!confirmedTarget || GetLiveTarget(hitbox) != confirmedTarget))
                {
                    cancelRequested = true;
                    return;
                }
                SelectTarget(pointer);
                if (mouse.leftButton.isPressed)
                    return;
                if (!confirmedTarget || !mouse.leftButton.wasReleasedThisFrame)
                {
                    cancelRequested = true;
                    return;
                }
            }
            else
            {
                if (mouse == null || !mouse.leftButton.wasPressedThisFrame)
                    return;
                SelectTarget(mouse.position.ReadValue());
                if (!confirmedTarget)
                    return;
            }
            releasing = true;
            highlightStarted = Time.unscaledTimeAsDouble;
            StateChanged?.Invoke();
        }

        private void SelectTarget(Vector2 pointer)
        {
            confirmedTarget = null;
            hitbox = null;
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
            else if (releasing && HighlightProgress >= 1f)
                Finish(confirmedTarget);
        }

        private void OnDisable()
        {
            if (IsPlaying)
                Finish(null);
        }

        internal void CancelFromHud()
        {
            if (IsPlaying)
                Finish(null);
        }

        internal bool Releasing => releasing;

        private void Finish(IDamageable target)
        {
            CardSlots.PlayRequest play = request;
            selectionPause?.Dispose();
            selectionPause = null;
            request = null;
            releasing = false;
            confirmedTarget = null;
            hitbox = null;
            cancelRequested = false;

            try
            {
                if (play == null)
                    return;
                if (target == null)
                    slots.TryCancelPlay(play);
                else if (slots.TryConfirmPlay(play, target) && demoHud)
                    demoHud.Impact(play.Card.Damage);
            }
            finally
            {
                if (demoHud)
                    demoHud.Close();
                StateChanged?.Invoke();
            }
        }
    }
}
