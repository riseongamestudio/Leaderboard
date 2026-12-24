using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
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
        private static Action<AuthState> authChanged;
        private static LeaderboardCatalog catalog;
        private static long generation, epoch, friendsVersion;
        private static LeaderboardHost host;
        private static DateTimeOffset? friendsExpires;
        private static readonly Dictionary<Guid, List<object>> continuations = new();
        private static readonly Dictionary<Guid, long> queries = new();
        private static readonly HashSet<Task> pending = new();
        internal static Func<ILeaderboardPlatform> editorPlatform, gameKitPlatform;
        public static BootStep Boot => boot;
        public static bool IsReady => provider != null && !stopping;
        public static Result<LeaderboardCode> LastResult { get; private set; }
        /// <summary>Discard copied rows and cursors when this is raised. It is raised on the main thread and nothing is replayed.</summary>
        public static event Action Invalidated;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void Capture() { LeaderboardThread.Capture(); }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() { stopping = false; notSetUpReported = false; provider = null; catalog = null; authChanged = null; host = null; friendsExpires = null; continuations.Clear(); queries.Clear(); Invalidated = null; pending.Clear(); epoch++; LastResult = null; }
        internal static Result<LeaderboardCode> Initialize(LeaderboardCatalog input = null, ILeaderboardPlatform adapter = null) {
            if (provider != null) return LeaderboardFailure.Success();
            if (AuthSdk.State.Status is AuthStatus.NotStarted) throw new InvalidOperationException("Run AuthSdk.Boot before LeaderboardSdk.Boot.");
            LeaderboardThread.Capture();
            catalog = input ?? Resources.Load<LeaderboardCatalog>("RiseOnLeaderboardCatalog");
            if (catalog != null) {
                var seen = new HashSet<string>();
                foreach (var board in catalog.boards) { board.Validate(); if (!seen.Add(board.guid)) throw new InvalidOperationException("Duplicate board GUID."); }
            }
            if (!Application.isEditor && AuthSdk.State.Platform is AuthPlatform.Android or AuthPlatform.IOS && !HasPlatformMapping(AuthSdk.State.Platform) && !notSetUpReported) {
                notSetUpReported = true;
                if (AuthSdk.State.Status is not AuthStatus.LocalOnly || AuthSdk.State.Code is not AuthCode.Configuration) UnityEngine.Debug.LogWarning("RiseOn Leaderboard: Leaderboards are not set up in this build; score submission and native leaderboard UI are unavailable.");
            }
            provider = adapter ?? Create(); generation = AuthSdk.State.Generation;
            if (Application.isPlaying) { var owner = new GameObject("RiseOn Leaderboard"); UnityEngine.Object.DontDestroyOnLoad(owner); host = owner.AddComponent<LeaderboardHost>(); }
            authChanged = state => { if (generation != state.Generation || state.Status is not AuthStatus.SignedIn) { generation = state.Generation; Invalidate(); } };
            AuthSdk.StateChanged += authChanged; authChanged(AuthSdk.State);
            return LeaderboardFailure.Success();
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
            if (Invalidated is not { } handlers) return;
            foreach (Action handler in handlers.GetInvocationList()) { try { handler(); } catch (Exception error) { UnityEngine.Debug.LogException(error); } }
        }
        internal static void Shutdown() {
            stopping = true;
            if (authChanged != null) AuthSdk.StateChanged -= authChanged;
            authChanged = null; Invalidate();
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
        /// <summary>Canceling after the submit was dispatched throws, and cannot tell whether the score reached the server.</summary>
        public static async UniTask<Result<LeaderboardCode>> SubmitAsync<TScore>(BoardKey<TScore> key, TScore score, int? metadata = null, CancellationToken token = default) {
            const string operation = "Submit";
            if (await WaitForBoot(operation, token) is { } blocked) return Record(blocked);
            var ready = await Guard(operation, token); if (!ready.IsSuccess) return Record(ready);
            var board = Resolve(key); if (board == null) return Record(MissingBoard(operation));
            if (metadata.HasValue && metadata.Value < 1) return Record(LeaderboardFailure.Of(LeaderboardCode.InvalidMetadata, operation));
            long raw;
            try { raw = board.Encode(key.encode(score)); }
            catch (Exception error) when (error is ArgumentException or OverflowException) { return Record(LeaderboardFailure.Of(LeaderboardCode.InvalidScore, operation, error.Message)); }
            var owner = AuthSdk.State.Generation; var version = epoch; var adapter = provider;
            return Record(await Await(adapter.Submit(board, raw, metadata).AsTask(), owner, version, operation, token, true));
        }
        public static UniTask<Result<BoardPage<TScore>, LeaderboardCode>> LoadTopAsync<TScore>(BoardKey<TScore> key, int count, BoardScope scope = BoardScope.Global, BoardTimeSpan timeSpan = BoardTimeSpan.AllTime, CancellationToken token = default) {
            return Load(key, new(count, scope, timeSpan), null, token);
        }
        public static UniTask<Result<BoardPage<TScore>, LeaderboardCode>> LoadAroundMeAsync<TScore>(BoardKey<TScore> key, int count, BoardScope scope = BoardScope.Global, BoardTimeSpan timeSpan = BoardTimeSpan.AllTime, CancellationToken token = default) {
            return Load(key, new(count, scope, timeSpan, true), null, token);
        }
        public static UniTask<Result<BoardPage<TScore>, LeaderboardCode>> LoadMoreAsync<TScore>(BoardCursor<TScore> cursor, CancellationToken token = default) {
            if (cursor != null) return Load(cursor.key, cursor.query, cursor, token);
            var missing = LeaderboardFailure.Of<BoardPage<TScore>>(LeaderboardCode.InvalidArgument, "LoadMore", "Pass the Next cursor of a loaded page.");
            Record(missing);
            return UniTask.FromResult(missing);
        }
        private static async UniTask<Result<BoardPage<TScore>, LeaderboardCode>> Load<TScore>(BoardKey<TScore> key, BoardQuery query, BoardCursor<TScore> cursor, CancellationToken token) {
            var operation = cursor == null ? query.around ? "LoadAroundMe" : "LoadTop" : "LoadMore";
            await UniTask.SwitchToMainThread(token);
            // A cursor exists only after Boot, so it never waits.
            if (cursor == null && await WaitForBoot(operation, token) is { } blocked) return Failure<BoardPage<TScore>>(blocked);
            if (cursor?.busy is true) return Stop(LeaderboardCode.Busy);
            if (cursor != null && !Current(cursor)) return Stop(LeaderboardCode.StaleCursor);
            if (cursor != null) cursor.busy = true;
            Task<Result<NativePage, LeaderboardCode>> loading = null;
            try {
                var ready = await Guard(operation, token); if (!ready.IsSuccess) return Failure<BoardPage<TScore>>(ready);
                if (cursor != null && !Current(cursor)) return Stop(LeaderboardCode.StaleCursor);
                var board = Resolve(key); if (board == null) return Failure<BoardPage<TScore>>(MissingBoard(operation));
                var valid = Validate(board, query, operation); if (!valid.IsSuccess) return Failure<BoardPage<TScore>>(valid);
                if (cursor == null) {
                    if (continuations.Remove(key.Id, out var previousTokens)) foreach (var previousToken in previousTokens) provider.Release(previousToken);
                    queries[key.Id] = queries.TryGetValue(key.Id, out var previous) ? previous + 1 : 1;
                } else if (continuations.TryGetValue(key.Id, out var tokens)) tokens.Remove(cursor.continuation);
                var queryVersion = queries[key.Id]; var owner = AuthSdk.State.Generation; var version = epoch; var friends = friendsVersion;
                var adapter = provider;
                var task = loading = SafeLoad(adapter.Load(board, query, cursor?.continuation, cursor?.occurrence));
                pending.Add(task);
                Result<NativePage, LeaderboardCode> result = null;
                try { result = await Wait(task, token); }
                finally {
                    if (task.IsCompleted) { pending.Remove(task); if (result == null && Continuation(task.Result) is { } orphan) adapter.Release(orphan); }
                    else _ = DiscardWhenComplete(task, adapter, cursor);
                }
                var native = Continuation(result);
                if (Outdated()) return Discard(LeaderboardFailure.Of(LeaderboardCode.StaleCursor, operation));
                if (!result.IsSuccess) { if (query.scope is BoardScope.Friends && result.Code is LeaderboardCode.ConsentRequired or LeaderboardCode.Denied or LeaderboardCode.Restricted) Invalidate(true); return Failure<BoardPage<TScore>>(WithOperation(result, operation)); }
                Result<LeaderboardCode> after;
                try { after = await Guard(operation, token); }
                catch { if (native != null) adapter.Release(native); throw; }
                if (!after.IsSuccess) return Discard(after);
                if (Outdated()) return Discard(LeaderboardFailure.Of(LeaderboardCode.StaleCursor, operation));
                var page = result.Value;
                if (query.around && cursor == null && page.own == null) return Discard(LeaderboardFailure.Of(LeaderboardCode.Unranked, operation));
                var next = page.next == null ? null : new BoardCursor<TScore>(key, query, page, epoch, queryVersion, friendsVersion);
                if (page.next != null) { if (!continuations.TryGetValue(key.Id, out var tokens)) continuations.Add(key.Id, tokens = new()); tokens.Add(page.next); }
                if (query.scope is BoardScope.Friends) { var expiry = DateTimeOffset.UtcNow.AddDays(30); if (!friendsExpires.HasValue || expiry < friendsExpires.Value) friendsExpires = expiry; }
                var value = new BoardPage<TScore>(page.rows.Select(row => Decode(key, board, row)).ToArray(), page.own == null ? null : Decode(key, board, page.own), next, page.source, page.stale);
                Record(LeaderboardFailure.Success());
                return Result<BoardPage<TScore>, LeaderboardCode>.Success(value, LeaderboardCode.Success);

                bool Outdated() => owner != AuthSdk.State.Generation || version != epoch || queries.GetValueOrDefault(key.Id) != queryVersion || (query.scope is BoardScope.Friends && friends != friendsVersion);
                Result<BoardPage<TScore>, LeaderboardCode> Discard(Result<LeaderboardCode> status) {
                    if (Continuation(result) is { } unused) adapter.Release(unused);
                    return Failure<BoardPage<TScore>>(status);
                }
            } finally { if (cursor != null && (loading == null || loading.IsCompleted)) cursor.busy = false; }

            Result<BoardPage<TScore>, LeaderboardCode> Stop(LeaderboardCode code) => Failure<BoardPage<TScore>>(LeaderboardFailure.Of(code, operation));

            static bool Current<T>(BoardCursor<T> cursor) {
                if (cursor.query.scope is BoardScope.Friends && DateTimeOffset.UtcNow - cursor.created >= TimeSpan.FromDays(30)) { Invalidate(true); return false; }
                return provider != null && cursor.epoch == epoch && cursor.generation == AuthSdk.State.Generation && cursor.platform == AuthSdk.State.Platform && Resolve(cursor.key) != null && queries.GetValueOrDefault(cursor.key.Id) == cursor.queryVersion && (cursor.query.scope is not BoardScope.Friends || cursor.friendsVersion == friendsVersion);
            }

            static object Continuation(Result<NativePage, LeaderboardCode> result) => result.IsSuccess ? result.Value?.next : null;

            static async Task<Result<NativePage, LeaderboardCode>> SafeLoad(UniTask<Result<NativePage, LeaderboardCode>> task) { try { return await task; } catch (Exception error) { return LeaderboardFailure.Of<NativePage>(LeaderboardCode.Unavailable, "Load", error.Message, vendorCode: error.GetType().FullName, exception: error); } }

            static async Task DiscardWhenComplete<T>(Task<Result<NativePage, LeaderboardCode>> task, ILeaderboardPlatform adapter, BoardCursor<T> cursor) {
                try { var result = await task; if (Continuation(result) is { } orphan) adapter.Release(orphan); }
                finally { pending.Remove(task); if (cursor != null) cursor.busy = false; }
            }

            static Result<T, LeaderboardCode> Failure<T>(Result<LeaderboardCode> status) { Record(status); return Result<T, LeaderboardCode>.Failure(status.Code, status.Error); }
        }
        public static async UniTask<Result<LeaderboardCode>> ShowAsync(BoardKey key, BoardScope scope = BoardScope.Global, BoardTimeSpan timeSpan = BoardTimeSpan.AllTime, CancellationToken token = default) {
            const string operation = "Show";
            if (await WaitForBoot(operation, token) is { } blocked) return Record(blocked);
            var ready = await Guard(operation, token); if (!ready.IsSuccess) return Record(ready);
            var board = Resolve(key); if (board == null) return Record(MissingBoard(operation));
            var query = new BoardQuery(1, scope, timeSpan); var valid = Validate(board, query, operation); if (!valid.IsSuccess) return Record(valid);
            return Record(await Await(OverGame(() => provider.Show(board, query).AsTask()), AuthSdk.State.Generation, epoch, operation, token));
        }
        public static async UniTask<Result<LeaderboardCode>> RequestFriendsAccessAsync(CancellationToken token = default) {
            const string operation = "RequestFriendsAccess";
            if (await WaitForBoot(operation, token) is { } blocked) return Record(blocked);
            var ready = await Guard(operation, token); if (!ready.IsSuccess) return Record(ready);
            var result = await Await(OverGame(() => provider.RequestFriendsAccess().AsTask()), AuthSdk.State.Generation, epoch, operation, token);
            if (result.Code is LeaderboardCode.Granted or LeaderboardCode.Denied or LeaderboardCode.Restricted) Invalidate(true);
            return Record(result);
        }
        // The mark stays until the screen closed, also when the caller stops waiting.
        private static async Task<T> OverGame<T>(Func<Task<T>> open) { using var leave = PlannedLeave.Begin(); return await open(); }
        // Null once Guard may decide. Otherwise Boot finished without an adapter, and this says why.
        private static async UniTask<Result<LeaderboardCode>> WaitForBoot(string operation, CancellationToken token) {
            await UniTask.SwitchToMainThread(token);
            if (provider != null || stopping) return null;
            BootResult outcome;
            try { outcome = await boot.WhenReady(token); }
            catch (InvalidOperationException error) { return LeaderboardFailure.Of(LeaderboardCode.NotInitialized, operation, error.Message, exception: error); }
            if (provider != null) return null;
            var code = outcome.Outcome switch { BootOutcome.NotApplicable => LeaderboardCode.Unsupported, BootOutcome.Failed => LeaderboardCode.Configuration, _ => LeaderboardCode.NotInitialized };
            var reason = outcome.Failure?.Message ?? outcome.Reason ?? outcome.Outcome.ToString();
            return LeaderboardFailure.Of(code, operation, "Leaderboard did not start (" + reason + "). Check the Leaderboard step in the boot profile and BootstrapSdk.Report.");
        }
        private static Result<LeaderboardCode> Validate(BoardDefinition board, BoardQuery query, string operation) {
            if (query.count is < 1 or > 25 || !Enum.IsDefined(typeof(BoardScope), query.scope) || !Enum.IsDefined(typeof(BoardTimeSpan), query.timeSpan)) return LeaderboardFailure.Of(LeaderboardCode.InvalidArgument, operation, "Count must be 1..25 and scope/time span must be valid.");
            if (AuthSdk.State.Platform is AuthPlatform.IOS && board.iosType is IOSBoardType.Recurring && query.timeSpan is not BoardTimeSpan.AllTime) return LeaderboardFailure.Of(LeaderboardCode.Unsupported, operation, "Recurring Game Center boards support AllTime only.");
            return LeaderboardFailure.Success();
        }
        private static Result<LeaderboardCode> MissingBoard(string operation) { return LeaderboardFailure.Of(LeaderboardCode.Configuration, operation, "The generated board key is missing or stale. " + LeaderboardActions.ApplyInstruction); }
        private static BoardDefinition Resolve(BoardKey key) { return key == null ? null : catalog?.boards.SingleOrDefault(board => board.guid == key.Id.ToString("N") && board.DefinitionVersion == key.DefinitionVersion); }

        private static BoardEntry<T> Decode<T>(BoardKey<T> key, BoardDefinition board, NativeRow row) {
            var flags = row.invalidMetadata ? BoardRowFlags.InvalidMetadata : BoardRowFlags.None; T score = default;
            try { score = key.decode(board.Decode(row.score)); }
            catch (Exception error) when (error is ArgumentException or OverflowException) { flags |= BoardRowFlags.InvalidScoreEncoding; }
            return new(row.player, row.rank is > 0 ? row.rank : null, row.score, score, row.metadata, flags);
        }
        private static async UniTask<Result<LeaderboardCode>> Guard(string operation, CancellationToken token) {
            token.ThrowIfCancellationRequested();
            if (provider == null || stopping) return LeaderboardFailure.Of(LeaderboardCode.NotInitialized, operation);
            var state = AuthSdk.State;
            if (state.Platform is AuthPlatform.Unsupported) return LeaderboardFailure.Of(LeaderboardCode.Unsupported, operation);
            if (state.Status is not AuthStatus.SignedIn) return LeaderboardFailure.Of(LeaderboardCode.NotAuthenticated, operation);
            if (!Application.isEditor && !HasPlatformMapping(state.Platform)) return LeaderboardFailure.Of(LeaderboardCode.Unavailable, operation, "Leaderboards are not set up in this build.");
            var result = await AuthSdk.ValidateSessionAsync(state.Generation, token);
            if (!result.IsSuccess) return LeaderboardFailure.Of(LeaderboardCode.NotAuthenticated, operation, result.Error.Message, result.Error.VendorDomain, result.Error.VendorCode);
            if (AuthSdk.State.Status is not AuthStatus.SignedIn || state.Generation != AuthSdk.State.Generation) return LeaderboardFailure.Of(LeaderboardCode.NotAuthenticated, operation, "The signed-in player changed. Retry for the current player.");
            return LeaderboardFailure.Success();
        }
        private static bool HasPlatformMapping(AuthPlatform platform) {
            return catalog != null && catalog.boards.Any(board => platform switch {
                AuthPlatform.Android => !string.IsNullOrWhiteSpace(board.AndroidId),
                AuthPlatform.IOS => !string.IsNullOrWhiteSpace(board.iosId),
                _ => false
            });
        }
        private static async UniTask<Result<LeaderboardCode>> Await(Task<Result<LeaderboardCode>> task, long owner, long version, string operation, CancellationToken token, bool submit = false) {
            var safe = Safe(task, operation); pending.Add(safe);
            try {
                var result = await Wait(safe, token);
                if (result.Code is LeaderboardCode.Canceled or LeaderboardCode.UnknownOutcome) return result;
                if (owner != AuthSdk.State.Generation || version != epoch) return LeaderboardFailure.Of(submit ? LeaderboardCode.UnknownOutcome : LeaderboardCode.OwnerChanged, operation);
                var after = await Guard(operation, token);
                if (!after.IsSuccess || owner != AuthSdk.State.Generation || version != epoch) return LeaderboardFailure.Of(submit ? LeaderboardCode.UnknownOutcome : LeaderboardCode.OwnerChanged, operation);
                return WithOperation(result, operation);
            } finally { if (safe.IsCompleted) pending.Remove(safe); else _ = RemoveWhenComplete(safe); }

            static async Task<Result<LeaderboardCode>> Safe(Task<Result<LeaderboardCode>> task, string operation) { try { return await task; } catch (Exception error) { return LeaderboardFailure.Of(LeaderboardCode.Unavailable, operation, error.Message, vendorCode: error.GetType().FullName, exception: error); } }

            static async Task RemoveWhenComplete(Task task) { try { await task; } finally { pending.Remove(task); } }
        }
        // Canceling the token ends only this wait; the native operation goes on.
        private static async UniTask<T> Wait<T>(Task<T> task, CancellationToken token) {
            if (!token.CanBeCanceled) return await task;
            var canceled = new TaskCompletionSource<bool>();
            using (token.Register(() => LeaderboardThread.Post(() => canceled.TrySetResult(true)))) {
                if (await Task.WhenAny(task, canceled.Task) != task) throw new OperationCanceledException(token);
                return await task;
            }
        }

        private static Result<LeaderboardCode> WithOperation(Result<LeaderboardCode> status, string operation) { return status.IsSuccess ? status : LeaderboardFailure.Of(status.Code, operation, status.Error.Message, status.Error.VendorDomain, status.Error.VendorCode, status.Error.Exception); }
        private static Result<LeaderboardCode> Record(Result<LeaderboardCode> result) { LastResult = result; return result; }
    }
}