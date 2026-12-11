using System;
using UnityEngine;

namespace FateRogue.Core
{
    public sealed class WorldPause : IWorldPause
    {
        public static WorldPause Shared { get; } = new WorldPause();

        private int activeHandles;
        private float previousTimeScale;

        private WorldPause()
        {
        }

        public IDisposable AcquirePause()
        {
            if (activeHandles++ == 0)
            {
                previousTimeScale = Time.timeScale;
                Time.timeScale = 0f;
            }

            return new Handle(this);
        }

        private void Release()
        {
            if (--activeHandles == 0)
                Time.timeScale = previousTimeScale;
        }

        private sealed class Handle : IDisposable
        {
            private WorldPause owner;

            public Handle(WorldPause owner)
            {
                this.owner = owner;
            }

            public void Dispose()
            {
                WorldPause pause = owner;
                owner = null;
                pause?.Release();
            }
        }
    }
}
