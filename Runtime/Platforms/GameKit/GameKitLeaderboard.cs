using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using AOT;
using Apple.Core;
using Apple.Core.Runtime;
using Apple.GameKit;
using Apple.GameKit.Leaderboards;
using RiseOn.Auth;
using UnityEngine;
namespace RiseOn.Leaderboard {
    internal sealed class GameKitLeaderboard : ILeaderboardPlatform {
        private static bool showing;
        private static long serial;
        private static readonly Dictionary<long, TaskCompletionSource<LeaderboardResult>> submissions = new();
        private delegate void Submitted(long id, string domain, long code, string message);
        private static readonly Submitted submitted = Complete;
        [DllImport("__Internal")] private static extern void RiseOnLeaderboard_Submit(long id, string board, long score, long context, Submitted callback);
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void Install() { LeaderboardSdk.gameKitPlatform = () => new GameKitLeaderboard(); }
        public Task<LeaderboardResult> Submit(BoardDefinition board, long score, int? metadata) {
            var completion = new TaskCompletionSource<LeaderboardResult>(); var id = ++serial; submissions.Add(id, completion);
            try { RiseOnLeaderboard_Submit(id, board.iosId, score, checked((long)(metadata ?? 0)), submitted); }
            catch (Exception error) { submissions.Remove(id); completion.SetResult(Error(error, "Submit")); }
            return completion.Task;
        }
        [MonoPInvokeCallback(typeof(Submitted))]
        private static void Complete(long id, string domain, long code, string message) {
            LeaderboardThread.Post(() => { if (!submissions.Remove(id, out var completion)) return; completion.TrySetResult(string.IsNullOrEmpty(domain) ? new(LeaderboardCode.Success, "Submit", AuthPlatform.IOS) : LeaderboardResult.Fail(Map(domain, code), "Submit", message, domain, code.ToString(CultureInfo.InvariantCulture))); });
        }
        public async Task<LeaderboardResult<NativePage>> Load(BoardDefinition definition, BoardQuery query, object continuation, string occurrence) {
            try {
                var owner = AuthSdk.State.Generation;
                using var identifier = new NSString(definition.iosId);
                using var ids = new NSMutableArray<NSString>(new[] { identifier });
                using var boards = await GKLeaderboard.LoadLeaderboards(ids);
                if (boards == null || boards.Count is 0) return new(LeaderboardResult.Fail(LeaderboardCode.Unavailable, "Load", "Game Center did not return the configured board."));
                using var board = boards[0]; RequireOwner(owner);
                if ((board.Type is GKLeaderboard.LeaderboardType.Recurring) != (definition.iosType is IOSBoardType.Recurring)) return new(LeaderboardResult.Fail(LeaderboardCode.Configuration, "Load", "The console leaderboard type differs from the catalog."));
                var identity = definition.iosType is IOSBoardType.Recurring ? board.StartDate.ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture) : null;
                if (occurrence != null && occurrence != identity) return new(LeaderboardResult.Fail(LeaderboardCode.StaleCursor, "Load", "The recurring leaderboard occurrence changed."));
                var scope = query.scope is BoardScope.Friends ? GKLeaderboard.PlayerScope.FriendsOnly : GKLeaderboard.PlayerScope.Global;
                var time = Time(query.timeSpan); long start = continuation is long next ? next : 1;
                if (query.around && continuation == null) {
                    var own = await board.LoadEntries(scope, time, 1, 1);
                    try {
                        if (own.LocalPlayerEntry == null || own.LocalPlayerEntry.Rank < 1) return new(LeaderboardResult.Fail(LeaderboardCode.Unranked, "Load"));
                        start = Math.Max(1, own.LocalPlayerEntry.Rank - query.count / 2);
                    } finally { Dispose(own); }
                }
                var end = checked(start + query.count - 1);
                RequireOwner(owner);
                var response = await board.LoadEntries(scope, time, start, end);
                try {
                    var rows = new List<NativeRow>();
                    if (response.Entries != null) foreach (var entry in response.Entries) { using (entry) rows.Add(await Copy(entry, owner)); }
                    var own = response.LocalPlayerEntry == null ? null : await Copy(response.LocalPlayerEntry, owner);
                    if (definition.iosType is IOSBoardType.Recurring && board.NextStartDate > board.StartDate && DateTimeOffset.UtcNow >= board.NextStartDate) return new(LeaderboardResult.Fail(LeaderboardCode.StaleCursor, "Load", "The occurrence changed while loading."));
                    return new(new(LeaderboardCode.Success, "Load", AuthPlatform.IOS), new NativePage { rows = rows.ToArray(), own = own, next = end < response.TotalPlayerCount ? checked(end + 1) : null, occurrence = identity, source = "GameCenter" });
                } finally { response.LocalPlayerEntry?.Dispose(); response.Entries?.Dispose(); }
            } catch (Exception error) { return new(Error(error, "Load")); }
            static void Dispose(GKLeaderboardLoadEntriesResponse response) { if (response.Entries != null) { foreach (var entry in response.Entries) entry.Dispose(); response.Entries.Dispose(); } response.LocalPlayerEntry?.Dispose(); }

            static async Task<NativeRow> Copy(GKLeaderboard.Entry entry, long owner) {
                RequireOwner(owner);
                using var player = entry.Player;
                AuthPlayer managed = null;
                if (player != null) {
                    RiseOn.Auth.AuthResult<AuthPhoto> photo; Texture2D texture = null;
                    try { texture = await player.LoadPhoto(GKPlayer.PhotoSize.Normal); photo = RiseOn.Auth.AuthResult<AuthPhoto>.Success(texture == null ? null : new AuthPhoto(texture.EncodeToPNG())); }
                    catch (GameKitException error) { photo = RiseOn.Auth.AuthResult<AuthPhoto>.Failure(new(AuthCode.PhotoFailed, "LoadPhoto", AuthPlatform.IOS, error.NSError.LocalizedDescription, error.NSError.Domain, error.NSError.Code.ToString(CultureInfo.InvariantCulture))); }
                    finally { if (texture != null) UnityEngine.Object.Destroy(texture); }
                    managed = AuthPlayer.FromPlatformId(AuthPlatform.IOS, player.GamePlayerId, AuthSdk.State.Generation, player.DisplayName, () => Task.FromResult(photo));
                }
                var context = entry.Context;
                return new NativeRow { player = managed, rank = entry.Rank > 0 ? entry.Rank : null, score = entry.Score, metadata = context is > 0 and <= int.MaxValue ? checked((int)context) : null, invalidMetadata = context is < 0 or > int.MaxValue };
            }
        }

        public async Task<LeaderboardResult> Show(BoardDefinition definition, BoardQuery query) {
            if (showing) return LeaderboardResult.Fail(LeaderboardCode.Busy, "Show"); showing = true;
            try {
                using var id = new NSString(definition.iosId);
                using var controller = GKGameCenterViewController.InitWithLeaderboardID(id, query.scope is BoardScope.Friends ? GKLeaderboard.PlayerScope.FriendsOnly : GKLeaderboard.PlayerScope.Global, Time(query.timeSpan));
                await controller.Present(); return new(LeaderboardCode.Closed, "Show", AuthPlatform.IOS);
            } catch (Exception error) { return Error(error, "Show"); }
            finally { showing = false; }
        }
        private static GKLeaderboard.TimeScope Time(BoardTimeSpan span) { return span switch { BoardTimeSpan.Daily => GKLeaderboard.TimeScope.Today, BoardTimeSpan.Weekly => GKLeaderboard.TimeScope.Week, BoardTimeSpan.AllTime => GKLeaderboard.TimeScope.AllTime, _ => throw new ArgumentOutOfRangeException(nameof(span)) }; }
        private static void RequireOwner(long owner) { if (AuthSdk.State.Status is not AuthStatus.SignedIn || AuthSdk.State.Generation != owner) throw new OperationCanceledException("The leaderboard session ended."); }
        private static LeaderboardResult Error(Exception error, string operation) {
            if (error is OperationCanceledException) return LeaderboardResult.Fail(LeaderboardCode.OwnerChanged, operation, error.Message);
            return error is GameKitException native ? LeaderboardResult.Fail(Map(native.NSError.Domain, native.NSError.Code), operation, native.NSError.LocalizedDescription, native.NSError.Domain, native.NSError.Code.ToString(CultureInfo.InvariantCulture)) : LeaderboardResult.Fail(LeaderboardCode.Unavailable, operation, error.Message, error.GetType().FullName);
        }
        private static LeaderboardCode Map(string domain, long code) { if (domain != GKErrorDomain.Name) return LeaderboardCode.Unavailable; return (GKErrorCode)code switch { GKErrorCode.Cancelled => LeaderboardCode.Canceled, GKErrorCode.NotAuthenticated or GKErrorCode.InvalidOperationNotAuthenticated => LeaderboardCode.NotAuthenticated, GKErrorCode.NotAuthorized or GKErrorCode.UserDenied => LeaderboardCode.Denied, GKErrorCode.ParentalControlsBlocked or GKErrorCode.Underage => LeaderboardCode.Restricted, GKErrorCode.NotSupported or GKErrorCode.UnsupportedOperationForOSVersion => LeaderboardCode.Unsupported, _ => LeaderboardCode.Unavailable }; }
        public Task<LeaderboardResult> RequestFriendsAccess() { return Task.FromResult(LeaderboardResult.Fail(LeaderboardCode.Unsupported, "RequestFriendsAccess")); }
        public void Release(object continuation) { }
        public void Invalidate() { }
        public void Dispose() { }
    }
}