using System;
using System.Threading;
using System.Threading.Tasks;

namespace RiseOn.Leaderboard {
    internal static class LeaderboardThread {
        private static SynchronizationContext context;
        private static int thread;
        internal static void Capture() {
            context = SynchronizationContext.Current ?? throw new InvalidOperationException("Leaderboard requires Unity's main thread context.");
            thread = Environment.CurrentManagedThreadId;
        }
        internal static bool IsMain => thread == Environment.CurrentManagedThreadId;
        internal static void Post(Action action) {
            if (IsMain) { action(); return; }
            var target = context ?? throw new InvalidOperationException("Leaderboard main thread has not been captured.");
            target.Post(_ => action(), null);
        }
    }
}