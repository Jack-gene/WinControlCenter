using System;
using System.Threading;
using Windows.Foundation;

namespace WinControlCenter
{
    static class WinRt
    {
        /// <summary>
        /// Blocks until the operation ends; call off the UI thread. Used instead of "await", which for WinRT
        /// operations needs metadata that only ships with the Windows SDK.
        /// </summary>
        public static T Wait<T>(IAsyncOperation<T> op)
        {
            DateTime limit = DateTime.UtcNow.AddSeconds(15);
            while (op.Status == AsyncStatus.Started)
            {
                if (DateTime.UtcNow > limit) { op.Cancel(); throw new TimeoutException(Lang.T("系统没有响应", "Windows did not respond")); }
                Thread.Sleep(5);
            }
            return op.GetResults(); // throws if the operation failed
        }
    }
}
