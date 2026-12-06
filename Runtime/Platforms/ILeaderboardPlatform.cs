using System;
using System.Threading.Tasks;
using RiseOn.Auth;
namespace RiseOn.Leaderboard {
    internal readonly struct BoardQuery {
        internal readonly int count;
        internal readonly BoardScope scope;
        internal readonly BoardTimeSpan timeSpan;
        internal readonly bool around;
        internal BoardQuery(int count, BoardScope scope, BoardTimeSpan timeSpan, bool around = false) { this.count = count; this.scope = scope; this.timeSpan = timeSpan; this.around = around; }
    }
    internal sealed class NativeRow {
        internal AuthPlayer player;
        internal long? rank;
        internal long score;
        internal int? metadata;
        internal bool invalidMetadata;
    }
    internal sealed class NativePage {
        internal NativeRow[] rows = Array.Empty<NativeRow>();
        internal NativeRow own;
        internal object next;
        internal string occurrence, source;
        internal bool? stale;
    }
    internal interface ILeaderboardPlatform : IDisposable {
        Task<LeaderboardResult> Submit(BoardDefinition board, long score, int? metadata);
        Task<LeaderboardResult<NativePage>> Load(BoardDefinition board, BoardQuery query, object continuation, string occurrence);
        Task<LeaderboardResult> Show(BoardDefinition board, BoardQuery query);
        Task<LeaderboardResult> RequestFriendsAccess();
        void Release(object continuation);
        void Invalidate();
    }
    internal sealed class UnsupportedPlatform : ILeaderboardPlatform {
        public Task<LeaderboardResult> Submit(BoardDefinition board, long score, int? metadata) { return Task.FromResult(LeaderboardResult.Fail(LeaderboardCode.Unsupported, "Submit")); }
        public Task<LeaderboardResult<NativePage>> Load(BoardDefinition board, BoardQuery query, object continuation, string occurrence) { return Task.FromResult(new LeaderboardResult<NativePage>(LeaderboardResult.Fail(LeaderboardCode.Unsupported, "Load"))); }
        public Task<LeaderboardResult> Show(BoardDefinition board, BoardQuery query) { return Task.FromResult(LeaderboardResult.Fail(LeaderboardCode.Unsupported, "Show")); }
        public Task<LeaderboardResult> RequestFriendsAccess() { return Task.FromResult(LeaderboardResult.Fail(LeaderboardCode.Unsupported, "RequestFriendsAccess")); }
        public void Release(object continuation) { }
        public void Invalidate() { }
        public void Dispose() { }
    }
}