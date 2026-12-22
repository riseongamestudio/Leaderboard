using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using RiseOn.Auth;
using RiseOn.Bootstrap;
using RiseOn.Core;
using UnityEngine;
namespace RiseOn.Leaderboard {
    public static partial class LeaderboardSdk {
        private static readonly LeaderboardBootStep boot = new();
        private static ILeaderboardPlatform provider;
        private static bool stopping;
        private static bool notSetUpReported;
        private static IDisposable subscription;
        private static LeaderboardCatalog catalog;
        private static long generation, epoch, friendsVersion;
        private static LeaderboardHost host;
        private static DateTimeOffset? friendsExpires;
        private static readonly Dictionary<Guid, List<object>> continuations = new();
        private static readonly Dictionary<Guid, long> queries = new();
        private static readonly List<Action> invalidated = new();
        private static readonly HashSet<Task> pending = new();
        internal static Func<ILeaderboardPlatform> editorPlatform, gameKitPlatform;
        public static BootStep Boot => boot;
        public static bool IsInitialized => provider != null && !stopping;
        public static LeaderboardResult? LastResult { get; private set; }
        /// <summary>Discard copied rows and cursors when this callback runs. The subscription does not replay old invalidations.</summary>
        public static IDisposable ObserveInvalidated(Action callback) {
            return LeaderboardThread.Call<IDisposable>(() => { if (callback == null) throw new ArgumentNullException(nameof(callback)); invalidated.Add(callback); return new Subscription(callback); });
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void Capture() { LeaderboardThread.Capture(); }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() { stopping = false; notSetUpReported = false; provider = null; catalog = null; subscription = null; host = null; friendsExpires = null; continuations.Clear(); queries.Clear(); invalidated.Clear(); pending.Clear(); epoch++; LastResult = null; }
        internal static LeaderboardResult Initialize(LeaderboardCatalog input = null, ILeaderboardPlatform adapter = null) {
            if (provider != null) return new(LeaderboardCode.Success, "Boot", AuthSdk.State.Platform);
            if (AuthSdk.State.Status is AuthStatus.NotStarted) throw new InvalidOperationException("Run AuthSdk.Boot before LeaderboardSdk.Boot.");
            LeaderboardThread.Capture();
            catalog = input ?? Resources.Load<LeaderboardCatalog>("RiseOnLeaderboardCatalog");
            if (catalog != null) {
                var seen = new HashSet<string>();
                foreach (var board in catalog.boards) { board.Validate(); if (!seen.Add(board.guid)) throw new InvalidOperationException("Duplicate board GUID."); }
            }
            if (!Application.isEditor && AuthSdk.State.Platform is AuthPlatform.Android or AuthPlatform.IOS && !HasPlatformMapping(AuthSdk.State.Platform) && !notSetUpReported) {
                notSetUpReported = true;
                if (AuthSdk.State.Status is not AuthStatus.LocalOnly || AuthSdk.State.Error?.Code is not AuthCode.Configuration) UnityEngine.Debug.LogWarning("RiseOn Leaderboard: Leaderboards are not set up in this build; score submission and native leaderboard UI are unavailable.");
            }
            provider = adapter ?? Create(); generation = AuthSdk.State.Generation;
            if (Application.isPlaying) { var owner = new GameObject("RiseOn Leaderboard"); UnityEngine.Object.DontDestroyOnLoad(owner); host = owner.AddComponent<LeaderboardHost>(); }
            subscription = AuthSdk.ObserveState(state => { if (generation != state.Generation || state.Status is not AuthStatus.SignedIn) { generation = state.Generation; Invalidate(); } });
            return new(LeaderboardCode.Success, "Boot", AuthSdk.State.Platform);
            static ILeaderboardPlatform Create() {
                switch (Application.platform) {
                    case RuntimePlatform.WindowsEditor: case RuntimePlatform.OSXEditor: case RuntimePlatform.LinuxEditor:
                        return editorPlatform?.Invoke() ?? throw new InvalidOperationException("Leaderboard Editor simulation is not installed.");
                    case RuntimePlatform.Android:
#if UNITY_ANDROID
                        return new AndroidLeaderboard();
#else
                        throw new InvalidOperationException("The Android adapter is not compiled.");
#endif
                    case RuntimePlatform.IPhonePlayer:
                        return gameKitPlatform?.Invoke() ?? throw new InvalidOperationException("Install Apple GameKit 4.1.0 and Core 3.3.0 on macOS before building iOS.");
                    default: UnityEngine.Debug.LogError("RiseOn Leaderboard: this platform is unsupported; only Android and iOS have native leaderboards."); return new UnsupportedPlatform();
                }
            }
        }
        internal static void Invalidate(bool friendsOnly = false) {
            if (friendsOnly) friendsVersion++;
            epoch++; queries.Clear(); continuations.Clear(); friendsExpires = null;
            provider?.Invalidate();
            foreach (var action in invalidated.ToArray()) { try { action(); } catch (Exception error) { UnityEngine.Debug.LogException(error); } }
        }
        internal static void Shutdown() {
            stopping = true;
            subscription?.Dispose(); subscription = null; Invalidate();
            var previous = provider; provider = null; catalog = null; stopping = false;
            var owner = host; host = null;
            if (owner != null) { if (Application.isPlaying) UnityEngine.Object.Destroy(owner.gameObject); else UnityEngine.Object.DestroyImmediate(owner.gameObject); }
            // Native operations retain their adapter until their callbacks and handle cleanup finish.
            var operations = pending.ToArray();
            if (operations.Length is 0) previous?.Dispose(); else _ = Release(previous, operations);
            static async Task Release(ILeaderboardPlatform value, Task[] operations) { try { await Task.WhenAll(operations); } finally { value?.Dispose(); } }
        }
        internal static void Tick() { if (friendsExpires.HasValue && DateTimeOffset.UtcNow >= friendsExpires.Value) Invalidate(true); }
        internal static void Destroyed(LeaderboardHost value) { if (host == value) Shutdown(); }
        public static Task<LeaderboardResult> SubmitAsync<TScore>(BoardKey<TScore> key, TScore score, int? metadata = null, CancellationToken token = default) {
            return LeaderboardThread.Run(async () => {
                const string operation = "Submit";
                var ready = await Guard(operation, token); if (!ready.Succeeded) return Record(ready);
                var board = Resolve(key); if (board == null) return Record(MissingBoard(operation));
                if (metadata.HasValue && metadata.Value < 1) return Record(LeaderboardResult.Fail(LeaderboardCode.InvalidMetadata, operation));
                long raw;
                try { raw = board.Encode(key.encode(score)); }
                catch (Exception error) when (error is ArgumentException or OverflowException) { return Record(LeaderboardResult.Fail(LeaderboardCode.InvalidScore, operation, error.Message)); }
                var owner = AuthSdk.State.Generation; var version = epoch; var adapter = provider;
                return Record(await Await(adapter.Submit(board, raw, metadata), owner, version, operation, token, true));
            });
        }
        public static Task<LeaderboardResult<BoardPage<TScore>>> LoadTopAsync<TScore>(BoardKey<TScore> key, int count, BoardScope scope = BoardScope.Global, BoardTimeSpan timeSpan = BoardTimeSpan.AllTime, CancellationToken token = default) {
            return Load(key, new(count, scope, timeSpan), null, token);
        }
        public static Task<LeaderboardResult<BoardPage<TScore>>> LoadAroundMeAsync<TScore>(BoardKey<TScore> key, int count, BoardScope scope = BoardScope.Global, BoardTimeSpan timeSpan = BoardTimeSpan.AllTime, CancellationToken token = default) {
            return Load(key, new(count, scope, timeSpan, true), null, token);
        }
        public static Task<LeaderboardResult<BoardPage<TScore>>> LoadMoreAsync<TScore>(BoardCursor<TScore> cursor, CancellationToken token = default) {
            return cursor == null ? LeaderboardThread.Run(() => Task.FromResult(new LeaderboardResult<BoardPage<TScore>>(Record(LeaderboardResult.Fail(LeaderboardCode.InvalidArgument, "LoadMore"))))) : Load(cursor.key, cursor.query, cursor, token);
        }
        private static Task<LeaderboardResult<BoardPage<TScore>>> Load<TScore>(BoardKey<TScore> key, BoardQuery query, BoardCursor<TScore> cursor, CancellationToken token) {
            return LeaderboardThread.Run(async () => {
                var operation = cursor == null ? query.around ? "LoadAroundMe" : "LoadTop" : "LoadMore";
                if (cursor?.busy is true) return Failure<BoardPage<TScore>>(LeaderboardResult.Fail(LeaderboardCode.Busy, operation));
                if (cursor != null && !Current(cursor)) return Failure<BoardPage<TScore>>(LeaderboardResult.Fail(LeaderboardCode.StaleCursor, operation));
                if (cursor != null) cursor.busy = true;
                Task<LeaderboardResult<NativePage>> loading = null;
                try {
                    var ready = await Guard(operation, token); if (!ready.Succeeded) return Failure<BoardPage<TScore>>(ready);
                    if (cursor != null && !Current(cursor)) return Failure<BoardPage<TScore>>(LeaderboardResult.Fail(LeaderboardCode.StaleCursor, operation));
                    var board = Resolve(key); if (board == null) return Failure<BoardPage<TScore>>(MissingBoard(operation));
                    var valid = Validate(board, query, operation); if (!valid.Succeeded) return Failure<BoardPage<TScore>>(valid);
                    if (cursor == null) {
                        if (continuations.Remove(key.Id, out var previousTokens)) foreach (var previousToken in previousTokens) provider.Release(previousToken);
                        queries[key.Id] = queries.TryGetValue(key.Id, out var previous) ? previous + 1 : 1;
                    } else if (continuations.TryGetValue(key.Id, out var tokens)) tokens.Remove(cursor.continuation);
                    var queryVersion = queries[key.Id]; var owner = AuthSdk.State.Generation; var version = epoch; var friends = friendsVersion;
                    var adapter = provider;
                    var task = loading = SafeLoad(adapter.Load(board, query, cursor?.continuation, cursor?.occurrence));
                    pending.Add(task);
                    LeaderboardResult<NativePage> result = default;
                    try { result = await Wait(task, token, operation); }
                    finally {
                        if (task.IsCompleted) { pending.Remove(task); if (result.Code is LeaderboardCode.Canceled && result.Value == null && task.Result.Value?.next != null) adapter.Release(task.Result.Value.next); }
                        else _ = DiscardWhenComplete(task, adapter, cursor);
                    }
                    if (owner != AuthSdk.State.Generation || version != epoch || queries.GetValueOrDefault(key.Id) != queryVersion || (query.scope is BoardScope.Friends && friends != friendsVersion)) { if (result.Value?.next != null) adapter.Release(result.Value.next); return Failure<BoardPage<TScore>>(LeaderboardResult.Fail(LeaderboardCode.StaleCursor, operation)); }
                    if (result.Succeeded) { var after = await Guard(operation, token); if (!after.Succeeded) { if (result.Value?.next != null) adapter.Release(result.Value.next); return Failure<BoardPage<TScore>>(after); } if (owner != AuthSdk.State.Generation || version != epoch || queries.GetValueOrDefault(key.Id) != queryVersion || (query.scope is BoardScope.Friends && friends != friendsVersion)) { if (result.Value?.next != null) adapter.Release(result.Value.next); return Failure<BoardPage<TScore>>(LeaderboardResult.Fail(LeaderboardCode.StaleCursor, operation)); } }
                    if (!result.Succeeded) { if (query.scope is BoardScope.Friends && result.Code is LeaderboardCode.ConsentRequired or LeaderboardCode.Denied or LeaderboardCode.Restricted) Invalidate(true); return Failure<BoardPage<TScore>>(WithOperation(result.Status, operation)); }
                    var page = result.Value;
                    if (query.around && cursor == null && page.own == null) { if (page.next != null) adapter.Release(page.next); return Failure<BoardPage<TScore>>(LeaderboardResult.Fail(LeaderboardCode.Unranked, operation)); }
                    var next = page.next == null ? null : new BoardCursor<TScore>(key, query, page, epoch, queryVersion, friendsVersion);
                    if (page.next != null) { if (!continuations.TryGetValue(key.Id, out var tokens)) continuations.Add(key.Id, tokens = new()); tokens.Add(page.next); }
                    if (query.scope is BoardScope.Friends) { var expiry = DateTimeOffset.UtcNow.AddDays(30); if (!friendsExpires.HasValue || expiry < friendsExpires.Value) friendsExpires = expiry; }
                    var value = new BoardPage<TScore>(page.rows.Select(row => Decode(key, board, row)).ToArray(), page.own == null ? null : Decode(key, board, page.own), next, page.source, page.stale);
                    return new LeaderboardResult<BoardPage<TScore>>(Record(new(LeaderboardCode.Success, operation, AuthSdk.State.Platform)), value);
                } finally { if (cursor != null && (loading == null || loading.IsCompleted)) cursor.busy = false; }
            });

            static bool Current<T>(BoardCursor<T> cursor) {
                if (cursor.query.scope is BoardScope.Friends && DateTimeOffset.UtcNow - cursor.created >= TimeSpan.FromDays(30)) { Invalidate(true); return false; }
                return provider != null && cursor.epoch == epoch && cursor.generation == AuthSdk.State.Generation && cursor.platform == AuthSdk.State.Platform && Resolve(cursor.key) != null && queries.GetValueOrDefault(cursor.key.Id) == cursor.queryVersion && (cursor.query.scope is not BoardScope.Friends || cursor.friendsVersion == friendsVersion);
            }

            static async Task<LeaderboardResult<NativePage>> SafeLoad(Task<LeaderboardResult<NativePage>> task) { try { return await task; } catch (Exception error) { return new(LeaderboardResult.Fail(LeaderboardCode.Unavailable, "Load", error.Message, error.GetType().FullName)); } }

            static async Task DiscardWhenComplete<T>(Task<LeaderboardResult<NativePage>> task, ILeaderboardPlatform adapter, BoardCursor<T> cursor) {
                try { var result = await task; if (result.Value?.next != null) adapter.Release(result.Value.next); }
                finally { pending.Remove(task); if (cursor != null) cursor.busy = false; }
            }

            static LeaderboardResult<T> Failure<T>(LeaderboardResult status) { return new(Record(status)); }
        }
        public static Task<LeaderboardResult> ShowAsync(BoardKey key, BoardScope scope = BoardScope.Global, BoardTimeSpan timeSpan = BoardTimeSpan.AllTime, CancellationToken token = default) {
            return LeaderboardThread.Run(async () => {
                const string operation = "Show"; var ready = await Guard(operation, token); if (!ready.Succeeded) return Record(ready);
                var board = Resolve(key); if (board == null) return Record(MissingBoard(operation));
                var query = new BoardQuery(1, scope, timeSpan); var valid = Validate(board, query, operation); if (!valid.Succeeded) return Record(valid);
                return Record(await Await(PlannedLeave.During(provider.Show(board, query)), AuthSdk.State.Generation, epoch, operation, token));
            });
        }
        public static Task<LeaderboardResult> RequestFriendsAccessAsync(CancellationToken token = default) {
            return LeaderboardThread.Run(async () => {
                const string operation = "RequestFriendsAccess"; var ready = await Guard(operation, token); if (!ready.Succeeded) return Record(ready);
                var result = await Await(PlannedLeave.During(provider.RequestFriendsAccess()), AuthSdk.State.Generation, epoch, operation, token);
                if (result.Code is LeaderboardCode.Granted or LeaderboardCode.Denied or LeaderboardCode.Restricted) Invalidate(true);
                return Record(result);
            });
        }
        private static LeaderboardResult Validate(BoardDefinition board, BoardQuery query, string operation) {
            if (query.count is < 1 or > 25 || !Enum.IsDefined(typeof(BoardScope), query.scope) || !Enum.IsDefined(typeof(BoardTimeSpan), query.timeSpan)) return LeaderboardResult.Fail(LeaderboardCode.InvalidArgument, operation, "Count must be 1..25 and scope/time span must be valid.");
            if (AuthSdk.State.Platform is AuthPlatform.IOS && board.iosType is IOSBoardType.Recurring && query.timeSpan is not BoardTimeSpan.AllTime) return LeaderboardResult.Fail(LeaderboardCode.Unsupported, operation, "Recurring Game Center boards support AllTime only.");
            return new(LeaderboardCode.Success, operation, AuthSdk.State.Platform);
        }
        private static LeaderboardResult MissingBoard(string operation) { return LeaderboardResult.Fail(LeaderboardCode.Configuration, operation, "The generated board key is missing or stale. " + LeaderboardActions.ApplyInstruction); }
        private static BoardDefinition Resolve(BoardKey key) { return key == null ? null : catalog?.boards.SingleOrDefault(board => board.guid == key.Id.ToString("N") && board.DefinitionVersion == key.DefinitionVersion); }

        private static BoardEntry<T> Decode<T>(BoardKey<T> key, BoardDefinition board, NativeRow row) {
            var flags = row.invalidMetadata ? BoardRowFlags.InvalidMetadata : BoardRowFlags.None; T score = default;
            try { score = key.decode(board.Decode(row.score)); }
            catch (Exception error) when (error is ArgumentException or OverflowException) { flags |= BoardRowFlags.InvalidScoreEncoding; }
            return new(row.player, row.rank is > 0 ? row.rank : null, row.score, score, row.metadata, flags);
        }
        private static async Task<LeaderboardResult> Guard(string operation, CancellationToken token) {
            if (token.IsCancellationRequested) return LeaderboardResult.Fail(LeaderboardCode.Canceled, operation);
            if (provider == null || stopping) return LeaderboardResult.Fail(LeaderboardCode.NotInitialized, operation);
            var state = AuthSdk.State;
            if (state.Platform is AuthPlatform.Unsupported) return LeaderboardResult.Fail(LeaderboardCode.Unsupported, operation);
            if (state.Status is not AuthStatus.SignedIn) return LeaderboardResult.Fail(LeaderboardCode.NotAuthenticated, operation);
            if (!Application.isEditor && !HasPlatformMapping(state.Platform)) return LeaderboardResult.Fail(LeaderboardCode.Unavailable, operation, "Leaderboards are not set up in this build.");
            var result = await AuthSdk.ValidateSessionAsync(state.Generation, token);
            if (!result.Succeeded || AuthSdk.State.Status is not AuthStatus.SignedIn || state.Generation != AuthSdk.State.Generation) {
                return LeaderboardResult.Fail(result.Error?.Code is AuthCode.Canceled ? LeaderboardCode.Canceled : LeaderboardCode.NotAuthenticated, operation, result.Error?.Message, result.Error?.VendorDomain, result.Error?.VendorCode);
            }
            return new(LeaderboardCode.Success, operation, state.Platform);
        }
        private static bool HasPlatformMapping(AuthPlatform platform) {
            return catalog != null && catalog.boards.Any(board => platform switch {
                AuthPlatform.Android => !string.IsNullOrWhiteSpace(board.AndroidId),
                AuthPlatform.IOS => !string.IsNullOrWhiteSpace(board.iosId),
                _ => false
            });
        }
        private static async Task<LeaderboardResult> Await(Task<LeaderboardResult> task, long owner, long version, string operation, CancellationToken token, bool submit = false) {
            var safe = Safe(task, operation); pending.Add(safe);
            try {
                var converted = Convert(safe); var result = (await Wait(converted, token, operation, submit)).Status;
                if (result.Code is LeaderboardCode.Canceled or LeaderboardCode.UnknownOutcome) return result;
                if (owner != AuthSdk.State.Generation || version != epoch) return LeaderboardResult.Fail(submit ? LeaderboardCode.UnknownOutcome : LeaderboardCode.OwnerChanged, operation);
                var after = await Guard(operation, token);
                if (!after.Succeeded || owner != AuthSdk.State.Generation || version != epoch) return LeaderboardResult.Fail(submit ? LeaderboardCode.UnknownOutcome : LeaderboardCode.OwnerChanged, operation);
                return WithOperation(result, operation);
            } finally { if (safe.IsCompleted) pending.Remove(safe); else _ = RemoveWhenComplete(safe); }
            static async Task<LeaderboardResult<bool>> Convert(Task<LeaderboardResult> task) { return new(await task, true); }

            static async Task<LeaderboardResult> Safe(Task<LeaderboardResult> task, string operation) { try { return await task; } catch (Exception error) { return LeaderboardResult.Fail(LeaderboardCode.Unavailable, operation, error.Message, error.GetType().FullName); } }

            static async Task RemoveWhenComplete(Task task) { try { await task; } finally { pending.Remove(task); } }
        }
        private static async Task<LeaderboardResult<T>> Wait<T>(Task<LeaderboardResult<T>> task, CancellationToken token, string operation, bool submit = false) {
            if (!token.CanBeCanceled) return await task;
            var canceled = new TaskCompletionSource<bool>();
            using (token.Register(() => LeaderboardThread.Post(() => canceled.TrySetResult(true)))) {
                if (await Task.WhenAny(task, canceled.Task) != task) return new(LeaderboardResult.Fail(submit ? LeaderboardCode.UnknownOutcome : LeaderboardCode.Canceled, operation, submit ? "The native submit was dispatched; canceling the waiter cannot confirm its outcome." : "Only the waiter was canceled."));
                return await task;
            }
        }

        private static LeaderboardResult WithOperation(LeaderboardResult status, string operation) { return status.Succeeded ? new(status.Code, operation, status.Platform) : LeaderboardResult.Fail(status.Code, operation, status.Error?.Message, status.Error?.VendorDomain, status.Error?.VendorCode); }
        private static LeaderboardResult Record(LeaderboardResult result) { LastResult = result; return result; }

        private sealed class Subscription : IDisposable {
            private Action callback;
            internal Subscription(Action callback) { this.callback = callback; }
            public void Dispose() { LeaderboardThread.Post(() => { if (callback != null) invalidated.Remove(callback); callback = null; }); }
        }
    }
}