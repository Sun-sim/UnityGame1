using UnityEngine;

namespace FateRogue.GameplayCamera
{
    [DefaultExecutionOrder(-100)]
    public sealed class GameplayCameraFollow : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField] private Vector3 offset = new Vector3(0f, 9f, -7f);

        public Transform Target
        {
            get => target;
            set => target = value;
        }

        private Vector3 focus, velocity;
        private float limit;

        internal void FollowArena(Transform hero, float radius)
        {
            target = hero;
            limit = radius;
            focus = Vector3.ClampMagnitude(hero.position, limit);
            velocity = impulse = Vector3.zero;
            LateUpdate();
        }

        private Vector3 impulse;
        private float kickTime;

        internal void Kick(Vector3 forward, float strength)
        {
            impulse = -forward * strength;
            kickTime = Time.time;
        }

        private void LateUpdate()
        {
            if (target == null)
                return;

            if (limit <= 0) focus = target.position;
            else if (Time.deltaTime > 0)
                focus = Vector3.SmoothDamp(focus, Vector3.ClampMagnitude(target.position, limit), ref velocity, .13f);
            float t = Mathf.Clamp01((Time.time - kickTime) / .14f);
            Vector3 shake = impulse * ((1f - t) * Mathf.Cos(t * 8f));
            transform.SetPositionAndRotation(focus + offset + shake, Quaternion.LookRotation(-offset));
        }
    }
}
