using UnityEngine;

namespace FateRogue.Player
{
    [DefaultExecutionOrder(200)]
    public sealed class TravelerPose : MonoBehaviour
    {
        [SerializeField] Transform[] source;
        [SerializeField] Transform[] joints;
        [SerializeField] Transform leftFoot, rightFoot;
        [SerializeField] Vector3 hipOffset;

#if UNITY_EDITOR
        public void Configure(Transform[] drivers, Transform[] targets, Transform left, Transform right)
        {
            source = drivers;
            joints = targets;
            leftFoot = left;
            rightFoot = right;
            hipOffset = targets[0].position - drivers[0].position;
        }
#endif

        void LateUpdate() => ApplyPose();

        public void ApplyPose()
        {
            // 仅复制关节朝向。骨长由旅者自己的绑定姿势决定。
            var hips = joints[0];
            hips.position = source[0].position + transform.TransformVector(hipOffset);
            for (int i = 0; i < joints.Length; i++)
                joints[i].rotation = source[i].rotation;

            // 长腿在屈膝时需要额外下沉，避免支撑脚悬空。
            float floor = Mathf.Min(leftFoot.position.y, rightFoot.position.y);
            hips.position += Vector3.up * (transform.position.y + .09f * transform.lossyScale.y - floor);
        }
    }
}
