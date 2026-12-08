using System;

namespace FateRogue.Core
{
    public interface IWorldPause
    {
        /// <summary>
        /// Acquires a pause that the caller releases by disposing the returned handle.
        /// </summary>
        /// <remarks>
        /// Dispose is idempotent. Concurrent handles keep the world paused until the last handle is released.
        /// </remarks>
        IDisposable AcquirePause();
    }
}
