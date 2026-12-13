using System;
using UnityEngine;

namespace FateRogue.Core
{
    // 挂在反馈对象上。同一击命中多个目标时只延长结束时间。
    [DisallowMultipleComponent]
    public sealed class HitStop : MonoBehaviour
    {
        private IDisposable pause;
        private double deadline;

        public void Request(float seconds)
        {
            if (!isActiveAndEnabled || !float.IsFinite(seconds) || seconds <= 0f)
                return;

            pause ??= WorldPause.Shared.AcquirePause();
            deadline = Math.Max(deadline, Time.realtimeSinceStartupAsDouble + seconds);
        }

        private void Update()
        {
            if (pause != null && Time.realtimeSinceStartupAsDouble >= deadline)
                Release();
        }

        private void OnDisable() => Release();

        private void Release()
        {
            pause?.Dispose();
            pause = null;
            deadline = 0;
        }
    }
}
