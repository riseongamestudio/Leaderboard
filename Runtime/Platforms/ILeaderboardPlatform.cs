using System;
using Cysharp.Threading.Tasks;
using RiseOn.Auth;
using RiseOn.Core;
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
        UniTask<Result<LeaderboardCode>> Submit(BoardDefinition board, long score, int? metadata);
        UniTask<Result<NativePage, LeaderboardCode>> Load(BoardDefinition board, BoardQuery query, object continuation, string occurrence);
        UniTask<Result<LeaderboardCode>> Show(BoardDefinition board, BoardQuery query);
        UniTask<Result<LeaderboardCode>> RequestFriendsAccess();
        void Release(object continuation);
        void Invalidate();
    }
    internal sealed class UnsupportedPlatform : ILeaderboardPlatform {
        public UniTask<Result<LeaderboardCode>> Submit(BoardDefinition board, long score, int? metadata) { return UniTask.FromResult(LeaderboardFailure.Of(LeaderboardCode.Unsupported, "Submit")); }
        public UniTask<Result<NativePage, LeaderboardCode>> Load(BoardDefinition board, BoardQuery query, object continuation, string occurrence) { return UniTask.FromResult(LeaderboardFailure.Of<NativePage>(LeaderboardCode.Unsupported, "Load")); }
        public UniTask<Result<LeaderboardCode>> Show(BoardDefinition board, BoardQuery query) { return UniTask.FromResult(LeaderboardFailure.Of(LeaderboardCode.Unsupported, "Show")); }
        public UniTask<Result<LeaderboardCode>> RequestFriendsAccess() { return UniTask.FromResult(LeaderboardFailure.Of(LeaderboardCode.Unsupported, "RequestFriendsAccess")); }
        public void Release(object continuation) { }
        public void Invalidate() { }
        public void Dispose() { }
    }
}