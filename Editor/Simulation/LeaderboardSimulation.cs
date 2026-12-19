using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using RiseOn.Auth;
using RiseOn.Auth.Editor;
using RiseOn.Core.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
namespace RiseOn.Leaderboard.Editor {
    internal enum LeaderboardScenario { Normal, Ties, UnknownRank, NullPlayer, NullName, Unranked, OversizedPage, MovingRows, InvalidEncoding, InvalidMetadata, Quota, UnknownSubmit, ConsentRequired, Denied, Restricted, Pending, OccurrenceChanged }
    [FilePath("Library/RiseOn/LeaderboardSimulation/Settings.asset", FilePathAttribute.Location.ProjectFolder)]
    internal sealed class LeaderboardFixture : ScriptableSingleton<LeaderboardFixture> {
        [SerializeField] internal LeaderboardScenario scenario;
        [SerializeField] internal int sortingOrder = 30020;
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

            static void Stop() { LeaderboardSdk.Shutdown(); Current = null; SimulationView.Close(); }
        }

        internal static void DrawSettings() {
            using var section = Section.Foldout("Leaderboard.Simulation", "Simulation", "Uses AuthSdk's Editor session. Fixtures stay in Library/RiseOn/LeaderboardSimulation.");
            if (!section.Open) return;
            var fixture = LeaderboardFixture.instance;
            ChoiceFieldUtility.Enum(new GUIContent("Scenario"), fixture.scenario, value => { Undo.RecordObject(fixture, "Change leaderboard simulation"); fixture.scenario = value; fixture.Store(); });
            EditorGUI.BeginChangeCheck(); var order = EditorGUILayout.IntField("Overlay order", fixture.sortingOrder);
            if (EditorGUI.EndChangeCheck()) { Undo.RecordObject(fixture, "Change overlay order"); fixture.sortingOrder = Mathf.Clamp(order, 30000, 32767); fixture.Store(); }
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
        private readonly List<TaskCompletionSource<LeaderboardResult<NativePage>>> waiting = new();
        private readonly List<TaskCompletionSource<LeaderboardResult>> submitting = new();
        private bool friendsGranted;
        private bool friendsRevoked;
        internal LeaderboardScenario? scenario;
        internal int PendingCount => waiting.Count;
        internal int PendingSubmitCount => submitting.Count;
        private LeaderboardScenario Scenario => scenario ?? LeaderboardFixture.instance.scenario;
        public Task<LeaderboardResult> Submit(BoardDefinition board, long score, int? metadata) {
            if (Scenario is LeaderboardScenario.Pending) { var pending = new TaskCompletionSource<LeaderboardResult>(); submitting.Add(pending); return pending.Task; }
            if (Scenario is LeaderboardScenario.UnknownSubmit) return Task.FromResult(LeaderboardResult.Fail(LeaderboardCode.UnknownOutcome, "Submit", "Simulation: missing native ACK."));
            if (Scenario is LeaderboardScenario.Quota) return Task.FromResult(LeaderboardResult.Fail(LeaderboardCode.Unavailable, "Submit", "Simulation: quota.", "Simulation", "QuotaExceeded"));
            if (!submitted.TryGetValue(board.guid, out var best) || (board.direction is ScoreDirection.Higher ? score > best.score : score < best.score)) submitted[board.guid] = (score, metadata);
            return Task.FromResult(new LeaderboardResult(LeaderboardCode.Success, "Submit", AuthSdk.State.Platform));
        }
        public Task<LeaderboardResult<NativePage>> Load(BoardDefinition board, BoardQuery query, object continuation, string occurrence) {
            if (query.scope is BoardScope.Friends && !friendsGranted) {
                var code = Scenario switch { LeaderboardScenario.Denied => LeaderboardCode.Denied, LeaderboardScenario.Restricted => LeaderboardCode.Restricted, LeaderboardScenario.ConsentRequired => LeaderboardCode.ConsentRequired, _ => friendsRevoked ? LeaderboardCode.ConsentRequired : LeaderboardCode.Success };
                if (code is not LeaderboardCode.Success) return Task.FromResult(new LeaderboardResult<NativePage>(LeaderboardResult.Fail(code, "Load")));
            }
            if (Scenario is LeaderboardScenario.Pending) { var pending = new TaskCompletionSource<LeaderboardResult<NativePage>>(); waiting.Add(pending); return pending.Task; }
            if (Scenario is LeaderboardScenario.Quota) return Task.FromResult(new LeaderboardResult<NativePage>(LeaderboardResult.Fail(LeaderboardCode.Unavailable, "Load", "Simulation: quota.", "Simulation", "QuotaExceeded")));
            var identity = Scenario is LeaderboardScenario.OccurrenceChanged ? "occurrence-2" : "occurrence-1";
            if (occurrence != null && board.iosType is IOSBoardType.Recurring && identity != occurrence) return Task.FromResult(new LeaderboardResult<NativePage>(LeaderboardResult.Fail(LeaderboardCode.StaleCursor, "Load")));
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
            return Task.FromResult(new LeaderboardResult<NativePage>(new(LeaderboardCode.Success, "Load", AuthSdk.State.Platform), new NativePage { rows = rows.ToArray(), own = own, next = end < total ? end : null, occurrence = identity, source = "Simulation", stale = false }));
        }
        public Task<LeaderboardResult> Show(BoardDefinition board, BoardQuery query) { return SimulationView.Show(board.symbol, query); }
        public Task<LeaderboardResult> RequestFriendsAccess() {
            if (AuthSdk.State.Platform is AuthPlatform.IOS) return Task.FromResult(LeaderboardResult.Fail(LeaderboardCode.Unsupported, "RequestFriendsAccess"));
            return Request();
            async Task<LeaderboardResult> Request() { var result = await SimulationView.Show("Friends access", new(1, BoardScope.Friends, BoardTimeSpan.AllTime), true); friendsGranted = result.Code is LeaderboardCode.Granted; if (friendsGranted) friendsRevoked = false; return result; }
        }
        internal void Revoke() { friendsGranted = false; friendsRevoked = true; LeaderboardSdk.Invalidate(true); }
        internal void Reset() { submitted.Clear(); friendsGranted = false; friendsRevoked = false; LeaderboardSdk.Invalidate(); }
        internal void CompletePending() {
            foreach (var completion in waiting.ToArray()) completion.TrySetResult(new(LeaderboardResult.Fail(LeaderboardCode.Canceled, "Load"))); waiting.Clear();
            foreach (var completion in submitting.ToArray()) completion.TrySetResult(new(LeaderboardCode.Success, "Submit", AuthSdk.State.Platform)); submitting.Clear();
        }
        public void Release(object continuation) { }
        public void Invalidate() { CompletePending(); }
        public void Dispose() { CompletePending(); SimulationView.Close(); }
    }
    internal static class SimulationView {
        private static SocialSimulationDock dock;
        private static TaskCompletionSource<LeaderboardResult> completion;
        private static double last;
        private static float opacity;
        private static bool closing;
        internal static Task<LeaderboardResult> Show(string title, BoardQuery query, bool consent = false) {
            if (dock != null) { dock.Activate(); return Task.FromResult(LeaderboardResult.Fail(LeaderboardCode.Busy, "Show")); }
            completion = new(); dock = SocialSimulationDock.Open("Leaderboard", LeaderboardFixture.instance.sortingOrder);
            var root = dock.Root; root.style.opacity = 0;
            root.Add(new Label("LEADERBOARD SIMULATION · Editor only")); root.Add(new Label(title + " · " + query.scope + " · " + query.timeSpan));
            if (consent) { root.Add(new Button(() => Finish(LeaderboardCode.Granted)) { text = "Grant Friends access" }); root.Add(new Button(() => Finish(LeaderboardCode.Denied)) { text = "Deny Friends access" }); }
            else root.Add(new Button(() => Finish(LeaderboardCode.Closed)) { text = "Close simulated native UI" });
            opacity = 0; closing = false; last = EditorApplication.timeSinceStartup; EditorApplication.update += Update;
            return completion.Task;
        }
        internal static void Finish(LeaderboardCode code) { completion?.TrySetResult(new(code, "Show", AuthSdk.State.Platform)); completion = null; closing = true; }
        private static void Update() {
            if (dock == null || !dock.IsAlive) { Close(); return; }
            var now = EditorApplication.timeSinceStartup; opacity = Mathf.MoveTowards(opacity, closing ? 0 : 1, (float)(now - last) * 5); last = now;
            dock.Root.style.opacity = opacity;
            if (closing && opacity <= 0) Close();
        }
        internal static void Close() {
            completion?.TrySetResult(LeaderboardResult.Fail(LeaderboardCode.Canceled, "Show")); completion = null; EditorApplication.update -= Update;
            dock?.Dispose(); dock = null;
        }
    }
}