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

        private void LateUpdate()
        {
            if (target == null)
                return;

            Vector3 focus = target.position;
            transform.SetPositionAndRotation(focus + offset, Quaternion.LookRotation(-offset));
        }
    }
}
