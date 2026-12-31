using System;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using RiseOn.Auth;
using RiseOn.Core;
using RiseOn.Core.Editor;
using UnityEditor;
using UnityEngine;
using RiseOn.Platform.Platforms.Editor;
using System.Threading;
namespace RiseOn.Leaderboard.Editor {
    internal enum LeaderboardScenario { Normal, Ties, UnknownRank, NullPlayer, NullName, Unranked, OversizedPage, MovingRows, InvalidEncoding, InvalidMetadata, Quota, UnknownSubmit, ConsentRequired, Denied, Restricted, Pending, OccurrenceChanged }
    [FilePath("UserSettings/RiseOn/LeaderboardSimulation/Settings.asset", FilePathAttribute.Location.ProjectFolder)]
    internal sealed class LeaderboardFixture : ScriptableSingleton<LeaderboardFixture> {
        [SerializeField] internal LeaderboardScenario scenario;
        internal void Store() { Save(true); }
    }
    [InitializeOnLoad] internal static class LeaderboardSimulation {
        internal static SimulationPlatform Current { get; private set; }
        static LeaderboardSimulation() {
            LeaderboardSdk.editorPlatform = () => Current = new SimulationPlatform();
            EditorApplication.playModeStateChanged += state => { if (state is PlayModeStateChange.ExitingPlayMode) Stop(); };
            AssemblyReloadEvents.beforeAssemblyReload += Stop;
            EditorApplication.quitting += Stop;
            Undo.undoRedoPerformed += () => { if (EditorUtility.IsDirty(LeaderboardFixture.instance)) LeaderboardFixture.instance.Store(); };

            static void Stop() { LeaderboardSdk.Shutdown(); Current = null; }
        }

        internal static void DrawSettings() {
            using var section = Section.Foldout("Leaderboard.Simulation", "Simulation", "Uses AuthSdk's Editor session. Fixtures stay in UserSettings/RiseOn/LeaderboardSimulation.");
            if (!section.Open) return;
            var fixture = LeaderboardFixture.instance;
            ChoiceFieldUtility.Enum(new GUIContent("Scenario"), fixture.scenario, value => { Undo.RecordObject(fixture, "Change leaderboard simulation"); fixture.scenario = value; fixture.Store(); });
            EditorGUILayout.HelpBox("Auth owns the account and platform. Leaderboard simulation never authenticates and never falls back from a native error.", MessageType.Info);
            if (GUILayout.Button("Open Auth simulation")) SettingsService.OpenProjectSettings("Project/RiseOn/Auth");
            if (Application.isPlaying && GUILayout.Button("Reset leaderboard fixture")) { Current?.Reset(); }
            if (Application.isPlaying && GUILayout.Button("Complete pending operations")) { Current?.CompletePending(); }
            if (Application.isPlaying && GUILayout.Button("Revoke Friends access")) { Current?.Revoke(); }
            if (Application.isPlaying && GUILayout.Button("Expire Friends cache")) { LeaderboardSdk.Invalidate(true); }
        }
    }
    internal sealed class SimulationPlatform : ILeaderboardPlatform {
        private readonly Dictionary<string, (long score, int? metadata)> submitted = new();
        private readonly List<UniTaskCompletionSource<Result<NativePage, LeaderboardCode>>> waiting = new();
        private readonly List<UniTaskCompletionSource<Result<LeaderboardCode>>> submitting = new();
        private CancellationTokenSource question;
        private bool disposed;
        private LeaderboardStandIn screen;
        private bool friendsGranted;
        private bool friendsRevoked;
        internal LeaderboardScenario? scenario;
        internal int PendingCount => waiting.Count;
        internal int PendingSubmitCount => submitting.Count;
        private LeaderboardScenario Scenario => scenario ?? LeaderboardFixture.instance.scenario;
        public UniTask<Result<LeaderboardCode>> Submit(BoardDefinition board, long score, int? metadata) {
            if (Scenario is LeaderboardScenario.Pending) { var pending = new UniTaskCompletionSource<Result<LeaderboardCode>>(); submitting.Add(pending); return pending.Task; }
            if (Scenario is LeaderboardScenario.UnknownSubmit) return UniTask.FromResult(LeaderboardFailure.Of(LeaderboardCode.UnknownOutcome, "Submit", "Simulation: missing native ACK."));
            if (Scenario is LeaderboardScenario.Quota) return UniTask.FromResult(LeaderboardFailure.Of(LeaderboardCode.Unavailable, "Submit", "Simulation: quota.", "Simulation", "QuotaExceeded"));
            if (!submitted.TryGetValue(board.guid, out var best) || (board.direction is ScoreDirection.Higher ? score > best.score : score < best.score)) submitted[board.guid] = (score, metadata);
            return UniTask.FromResult(LeaderboardFailure.Success());
        }
        public UniTask<Result<NativePage, LeaderboardCode>> Load(BoardDefinition board, BoardQuery query, object continuation, string occurrence) {
            if (query.scope is BoardScope.Friends && !friendsGranted) {
                var code = Scenario switch { LeaderboardScenario.Denied => LeaderboardCode.Denied, LeaderboardScenario.Restricted => LeaderboardCode.Restricted, LeaderboardScenario.ConsentRequired => LeaderboardCode.ConsentRequired, _ => friendsRevoked ? LeaderboardCode.ConsentRequired : LeaderboardCode.Success };
                if (code is not LeaderboardCode.Success) return UniTask.FromResult(LeaderboardFailure.Of<NativePage>(code, "Load"));
            }
            if (Scenario is LeaderboardScenario.Pending) { var pending = new UniTaskCompletionSource<Result<NativePage, LeaderboardCode>>(); waiting.Add(pending); return pending.Task; }
            if (Scenario is LeaderboardScenario.Quota) return UniTask.FromResult(LeaderboardFailure.Of<NativePage>(LeaderboardCode.Unavailable, "Load", "Simulation: quota.", "Simulation", "QuotaExceeded"));
            var identity = Scenario is LeaderboardScenario.OccurrenceChanged ? "occurrence-2" : "occurrence-1";
            if (occurrence != null && board.iosType is IOSBoardType.Recurring && identity != occurrence) return UniTask.FromResult(LeaderboardFailure.Of<NativePage>(LeaderboardCode.StaleCursor, "Load"));
            var offset = continuation is int next ? next : 0;
            if (Scenario is LeaderboardScenario.MovingRows && offset > 0) offset--;
            var count = query.count + (Scenario is LeaderboardScenario.OversizedPage ? 2 : 0);
            var rows = new List<NativeRow>(); var total = query.count * 2 + 1;
            for (var i = offset; i < Math.Min(total, offset + count); i++) {
                var fields = board.fields.Select(field => field.min).ToArray(); var raw = board.Encode(fields);
                rows.Add(new NativeRow {
                    player = Scenario is LeaderboardScenario.NullPlayer ? null : AuthPlayer.FromPlatformId(AuthSdk.State.Platform, "sim-player-" + i, AuthSdk.State.Generation, Scenario is LeaderboardScenario.NullName ? null : "Simulated player " + i),
                    rank = Scenario is LeaderboardScenario.UnknownRank ? null : Scenario is LeaderboardScenario.Ties ? 1 : i + 1,
                    score = Scenario is LeaderboardScenario.InvalidEncoding ? -1 : raw,
                    metadata = Scenario is LeaderboardScenario.InvalidMetadata ? null : i + 1,
                    invalidMetadata = Scenario is LeaderboardScenario.InvalidMetadata
                });
            }
            NativeRow own = null;
            if (Scenario is not LeaderboardScenario.Unranked) {
                var value = submitted.TryGetValue(board.guid, out var saved) ? saved : (board.Encode(board.fields.Select(field => field.min).ToArray()), (int?)null);
                own = new NativeRow { player = AuthSdk.State.Self, rank = 2, score = value.Item1, metadata = value.Item2 };
            }
            var end = Math.Min(total, offset + count);
            return UniTask.FromResult(Result<NativePage, LeaderboardCode>.Success(new NativePage { rows = rows.ToArray(), own = own, next = end < total ? end : null, occurrence = identity, source = "Simulation", stale = false }, LeaderboardCode.Success));
        }
        public async UniTask<Result<LeaderboardCode>> Show(BoardDefinition board, BoardQuery query) {
            if (Application.isBatchMode) return LeaderboardFailure.Success(LeaderboardCode.Closed);
            var page = await Load(board, query, null, null);
            if (!page.IsSuccess) return Result<LeaderboardCode>.Failure(page.Code, page.Error);
            var opened = screen = new LeaderboardStandIn(board, query, page.Value);
            await opened.ShowAsync();
            if (screen == opened) screen = null;
            return opened.Canceled ? LeaderboardFailure.Of(LeaderboardCode.Canceled, "Show") : LeaderboardFailure.Success(LeaderboardCode.Closed);
        }
        public UniTask<Result<LeaderboardCode>> RequestFriendsAccess() {
            if (AuthSdk.State.Platform is AuthPlatform.IOS) return UniTask.FromResult(LeaderboardFailure.Of(LeaderboardCode.Unsupported, "RequestFriendsAccess"));
            return Request();
            async UniTask<Result<LeaderboardCode>> Request() {
                if (Scenario is LeaderboardScenario.Restricted) return LeaderboardFailure.Of(LeaderboardCode.Restricted, "RequestFriendsAccess");
                if (Scenario is LeaderboardScenario.Denied) return LeaderboardFailure.Of(LeaderboardCode.Denied, "RequestFriendsAccess");
                if (friendsGranted) return LeaderboardFailure.Success(LeaderboardCode.Granted);
                using var cancellation = question = new CancellationTokenSource();
                bool allowed;
                try {
                    allowed = Application.isBatchMode || await PermissionStandIn.AskAsync(new PermissionQuestion {
                        Screen = PermissionQuestion.Form.Friends,
                        PlayerName = AuthSdk.State.Self.DisplayName,
                        AndroidTitle = Application.productName + " wants access to your gaming community list",
                        AndroidIcon = StandInIcon.Mark.GooglePlay
                    }, cancellation.Token) is true;
                } catch (OperationCanceledException) when (cancellation.IsCancellationRequested) {
                    return LeaderboardFailure.Of(LeaderboardCode.Canceled, "RequestFriendsAccess");
                } finally {
                    if (question == cancellation) question = null;
                }
                friendsGranted = allowed;
                if (allowed) friendsRevoked = false;
                if (scenario.HasValue) scenario = allowed ? LeaderboardScenario.Normal : LeaderboardScenario.Denied;
                else {
                    Undo.RecordObject(LeaderboardFixture.instance, "Answer friends access request");
                    LeaderboardFixture.instance.scenario = allowed ? LeaderboardScenario.Normal : LeaderboardScenario.Denied;
                    LeaderboardFixture.instance.Store();
                }
                return allowed ? LeaderboardFailure.Success(LeaderboardCode.Granted) : LeaderboardFailure.Of(LeaderboardCode.Denied, "RequestFriendsAccess");
            }
        }
        internal void Revoke() { friendsGranted = false; friendsRevoked = true; LeaderboardSdk.Invalidate(true); }
        internal void Reset() { submitted.Clear(); friendsGranted = false; friendsRevoked = false; LeaderboardSdk.Invalidate(); }
        internal void CompletePending() {
            foreach (var completion in waiting.ToArray()) completion.TrySetResult(LeaderboardFailure.Of<NativePage>(LeaderboardCode.Canceled, "Load")); waiting.Clear();
            foreach (var completion in submitting.ToArray()) completion.TrySetResult(LeaderboardFailure.Success()); submitting.Clear();
        }
        public void Release(object continuation) { }
        public void Invalidate() { question?.Cancel(); screen?.Dismiss(); CompletePending(); }
        public void Dispose() { if (disposed) return; disposed = true; Invalidate(); }
    }
}