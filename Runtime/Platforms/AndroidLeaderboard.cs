#if UNITY_ANDROID
using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using RiseOn.Auth;
using UnityEngine;
namespace RiseOn.Leaderboard {
    internal sealed class AndroidLeaderboard : ILeaderboardPlatform {
        private AndroidJavaObject bridge;
        private bool disposed;

        public async Task<LeaderboardResult> Submit(BoardDefinition board, long score, int? metadata) {
            return (await Call("submit", board.AndroidId, score, metadata?.ToString(CultureInfo.InvariantCulture) ?? string.Empty)).Status;
        }
        public Task<LeaderboardResult<NativePage>> Load(BoardDefinition board, BoardQuery query, object continuation, string occurrence) {
            return Call("load", board.AndroidId, (int)query.timeSpan, query.scope is BoardScope.Friends ? 3 : 0, query.count, query.around, continuation is long id ? id : 0L);
        }
        public async Task<LeaderboardResult> Show(BoardDefinition board, BoardQuery query) { return (await Call("show", board.AndroidId, (int)query.timeSpan, query.scope is BoardScope.Friends ? 3 : 0)).Status; }
        public async Task<LeaderboardResult> RequestFriendsAccess() { return (await Call("requestFriends")).Status; }
        private Task<LeaderboardResult<NativePage>> Call(string method, params object[] args) {
            var completion = new TaskCompletionSource<LeaderboardResult<NativePage>>();
            try { Open(this); bridge.Call(method, args.Concat(new object[] { new Callback(completion, method) }).ToArray()); }
            catch (Exception error) { completion.TrySetResult(new(LeaderboardResult.Fail(LeaderboardCode.Unavailable, method, error.Message, error.GetType().FullName))); }
            return completion.Task;

            static void Open(AndroidLeaderboard context) {
                if (context.bridge != null) return;
                using var unity = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = unity.GetStatic<AndroidJavaObject>("currentActivity");
                context.bridge = new AndroidJavaObject("com.riseon.leaderboard.LeaderboardBridge", activity);
            }
        }
        public void Release(object continuation) { if (!disposed && bridge != null && continuation is long id) bridge.Call("release", id); }
        public void Invalidate() { if (!disposed && bridge != null) bridge.Call("invalidate"); }
        public void Dispose() { if (disposed) return; Invalidate(); disposed = true; bridge?.Dispose(); }
        [Serializable] private sealed class Reply { public string code, domain, vendorCode, message; public Row[] rows; public Row own; public long next; public bool stale; }
        [Serializable] private sealed class Row { public string id, name, photo, tag; public long rank, score; }
        private sealed class Callback : AndroidJavaProxy {
            private readonly TaskCompletionSource<LeaderboardResult<NativePage>> completion;
            private readonly string operation;
            internal Callback(TaskCompletionSource<LeaderboardResult<NativePage>> completion, string operation) : base("com.riseon.leaderboard.LeaderboardBridge$Callback") { this.completion = completion; this.operation = operation; }
            [UnityEngine.Scripting.Preserve]
            public void complete(string json) {
                LeaderboardThread.Post(() => {
                    try {
                        var reply = JsonUtility.FromJson<Reply>(json);
                        if (!Enum.TryParse<LeaderboardCode>(reply.code, out var code)) throw new InvalidOperationException("Unknown native response code.");
                        var status = new LeaderboardResult(code, operation, AuthPlatform.Android, code is LeaderboardCode.Success or LeaderboardCode.Closed or LeaderboardCode.Granted or LeaderboardCode.Presented ? null : new(code, operation, AuthPlatform.Android, reply.message, reply.domain, reply.vendorCode));
                        if (operation is "load" && status.Succeeded && reply.rows == null) throw new InvalidOperationException("The native leaderboard page is missing its rows payload.");
                        completion.TrySetResult(new(status, new NativePage { rows = reply.rows?.Select(Copy).ToArray() ?? Array.Empty<NativeRow>(), own = reply.own == null ? null : Copy(reply.own), next = reply.next is 0 ? null : reply.next, source = "PlayGames", stale = reply.stale }));
                    } catch (Exception error) { completion.TrySetResult(new(LeaderboardResult.Fail(LeaderboardCode.Unavailable, operation, error.Message, error.GetType().FullName))); }
                });

                static NativeRow Copy(Row row) {
                    var valid = int.TryParse(row.tag, NumberStyles.None, CultureInfo.InvariantCulture, out var metadata) && metadata > 0;
                    return new NativeRow { player = string.IsNullOrEmpty(row.id) ? null : AuthPlayer.FromPlatformId(AuthPlatform.Android, row.id, AuthSdk.State.Generation, row.name, string.IsNullOrEmpty(row.photo) ? null : () => PlayerPhoto.Load(row.photo)), rank = row.rank > 0 ? row.rank : null, score = row.score, metadata = valid ? metadata : null, invalidMetadata = !string.IsNullOrEmpty(row.tag) && !valid };
                }
            }

        }
    }
}
#endif