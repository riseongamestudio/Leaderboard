using System;
using System.Collections.Generic;
using System.Collections;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using RiseOn.Auth;
using RiseOn.Core;
using RiseOn.Leaderboard.Editor;
using UnityEngine;
using UnityEngine.TestTools;
namespace RiseOn.Leaderboard.Tests {
    internal sealed class LeaderboardTests {
        private BoardDefinition board;
        private LeaderboardCatalog catalog;
        private BoardKey<long> key;
        private SimulationPlatform simulation;
        [SetUp] public void Setup() {
            UnityEngine.Debug.Log(TestContext.CurrentContext.Test.FullName);
            LeaderboardSdk.Shutdown();
            account = SignedIn.GetValue(Device); SignedIn.SetValue(Device, "simulation-self");
            SetAuth(AuthPlatform.Android);
            board = new BoardDefinition { symbol = "Points", fields = new() { new ScoreField { min = -10, max = 100 } } };
            catalog = ScriptableObject.CreateInstance<LeaderboardCatalog>(); catalog.boards.Add(board);
            key = BoardKey<long>.FromCatalog(board.guid, board.DefinitionVersion, value => new[] { value }, values => values[0]);
            simulation = new SimulationPlatform { scenario = LeaderboardScenario.Normal };
            LeaderboardSdk.Initialize(catalog, simulation);
        }
        [TearDown] public void Cleanup() { SignedIn.SetValue(Device, account); LeaderboardSdk.Shutdown(); AuthMethod("Shutdown").Invoke(null, null); UnityEngine.Object.DestroyImmediate(catalog); }
        private object authPlatform;
        private object account;
        // The accounts of the simulated device belong to the developer, so only the one in use changes, unsaved, until the test ends.
        private static readonly Type deviceType = AppDomain.CurrentDomain.GetAssemblies().Single(a => a.GetName().Name is "RiseOn.Auth.Editor").GetType("RiseOn.Auth.Editor.AuthSimulationSettings");
        private static object Device => deviceType.GetProperty("instance", BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy).GetValue(null);
        private static FieldInfo SignedIn => deviceType.GetField("signedIn", BindingFlags.NonPublic | BindingFlags.Instance);
        private void ChangeAccount(string id) {
            SignedIn.SetValue(Device, id);
            authPlatform.GetType().GetMethod("Follow", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(authPlatform, null);
        }
        private static MethodInfo AuthMethod(string name) { return typeof(AuthSdk).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static); }
        private void SetAuth(AuthPlatform platform) {
            AuthMethod("Shutdown").Invoke(null, null);
            var authAssembly = typeof(AuthSdk).Assembly;
            authAssembly.GetType("RiseOn.Auth.AuthThread").GetMethod("Capture", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, null);
            var editor = AppDomain.CurrentDomain.GetAssemblies().Single(a => a.GetName().Name is "RiseOn.Auth.Editor");
            var adapterType = editor.GetType("RiseOn.Auth.Editor.SimulationPlatform"); var scenarioType = editor.GetType("RiseOn.Auth.Editor.AuthScenario");
            authPlatform = Activator.CreateInstance(adapterType, BindingFlags.NonPublic | BindingFlags.Instance, null, new[] { (object)platform, Enum.Parse(scenarioType, "Success") }, null);
            var sessionType = authAssembly.GetType("RiseOn.Auth.AuthSession");
            var session = Activator.CreateInstance(sessionType, BindingFlags.NonPublic | BindingFlags.Instance, null, new[] { authPlatform, (object)AuthSdk.State.Generation, null }, null);
            AuthMethod("Adopt").Invoke(null, new[] { session });
            var task = (Task)sessionType.GetMethod("Connect", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(session, new object[] { false });
            adapterType.GetMethod("Complete", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(authPlatform, new[] { Enum.Parse(scenarioType, "Success") });
            Assert.That(task.IsCompleted, Is.True); Assert.That(AuthSdk.State.Status, Is.EqualTo(AuthStatus.SignedIn));
        }
        [Test] public void FailedSettingsActionReportsErrorAndClearsItOnEditOrRetry() {
            var provider = new LeaderboardSettingsProvider();
            LogAssert.Expect(LogType.Exception, new System.Text.RegularExpressions.Regex("InvalidOperationException: Catalog action failed"));
            provider.Run(() => throw new InvalidOperationException("Catalog action failed"));
            Assert.That(provider.Error, Is.EqualTo("Catalog action failed")); Assert.That(provider.Message, Is.Null);
            provider.Changed(); Assert.That(provider.Error, Is.Null); Assert.That(provider.Message, Is.Null);
            LogAssert.Expect(LogType.Exception, new System.Text.RegularExpressions.Regex("InvalidOperationException: Retry needed"));
            provider.Run(() => throw new InvalidOperationException("Retry needed"));
            provider.Run(() => {}); Assert.That(provider.Error, Is.Null); Assert.That(provider.Message, Is.Null);
        }
        [Test] public async Task MissingKeyExplainsTheExactCatalogActionAndSettingsPage() {
            var missing = BoardKey<long>.FromCatalog(Guid.NewGuid().ToString("N"), board.DefinitionVersion, value => new[] { value }, values => values[0]);
            var result = await LeaderboardSdk.SubmitAsync(missing, 1);
            Assert.That(result.Code, Is.EqualTo(LeaderboardCode.Configuration));
            Assert.That(result.Error.Message, Does.Contain("Apply catalog and outputs in Project Settings > RiseOn > Leaderboard"));
        }
        [Test] public async Task EveryMissingCatalogOperationNamesTheSameRecoveryAction([Values("Submit", "LoadTop", "LoadAroundMe", "Show")] string operation, [Values("Missing", "Stale", "Null")] string kind) {
            var missing = kind is "Null" ? null : BoardKey<long>.FromCatalog(kind is "Stale" ? board.guid : Guid.NewGuid().ToString("N"), kind is "Stale" ? "stale-definition" : board.DefinitionVersion, value => new[] { value }, values => values[0]);
            var error = operation switch {
                "Submit" => (await LeaderboardSdk.SubmitAsync(missing, 1)).Error,
                "LoadTop" => (await LeaderboardSdk.LoadTopAsync(missing, 1)).Error,
                "LoadAroundMe" => (await LeaderboardSdk.LoadAroundMeAsync(missing, 1)).Error,
                _ => (await LeaderboardSdk.ShowAsync(missing)).Error
            };
            Assert.That(error.Message, Does.EndWith(LeaderboardActions.ApplyInstruction));
        }
        [TestCase(ScoreDirection.Higher, ScoreDirection.Higher)]
        [TestCase(ScoreDirection.Higher, ScoreDirection.Lower)]
        [TestCase(ScoreDirection.Lower, ScoreDirection.Higher)]
        [TestCase(ScoreDirection.Lower, ScoreDirection.Lower)]
        public void PackingExhaustive(ScoreDirection native, ScoreDirection field) {
            var definition = new BoardDefinition { direction = native, fields = new() { new ScoreField { min = -3, max = 2, direction = field }, new ScoreField { min = -2, max = 3, direction = ScoreDirection.Lower } } };
            var packed = new HashSet<long>();
            for (long first = -3; first <= 2; first++) for (long second = -2; second <= 3; second++) {
                var raw = definition.Encode(new[] { first, second }); Assert.That(packed.Add(raw), Is.True); Assert.That(definition.Decode(raw), Is.EqualTo(new[] { first, second }));
            }
            var better = definition.Encode(new long[] { field is ScoreDirection.Higher ? 2 : -3, 3 });
            var worse = definition.Encode(new long[] { field is ScoreDirection.Higher ? 1 : -2, -2 });
            Assert.That(native is ScoreDirection.Higher ? better > worse : better < worse, Is.True);
        }
        [Test] public void DesignExample() {
            var definition = new BoardDefinition { fields = new() { new ScoreField { min = 0, max = 100 }, new ScoreField { min = 0, max = 599999, direction = ScoreDirection.Lower } } };
            Assert.That(definition.Encode(new long[] { 10, 20000 }), Is.GreaterThan(definition.Encode(new long[] { 10, 25000 })));
            Assert.That(definition.Encode(new long[] { 11, 599999 }), Is.GreaterThan(definition.Encode(new long[] { 10, 0 })));
        }
        [Test] public void FullInt64DomainAndOverflow() {
            var definition = new BoardDefinition(); Assert.That(definition.Decode(long.MaxValue)[0], Is.EqualTo(long.MaxValue));
            definition.fields.Add(new ScoreField { max = 1 }); Assert.Throws<ArgumentException>(definition.Validate);
            definition.fields = new() { new ScoreField { min = long.MinValue, max = long.MaxValue } }; Assert.Throws<ArgumentException>(definition.Validate);
        }
        [Test] public void SecondFieldCanUseTheFullValidDomainAfterAConstantField() {
            var definition = new BoardDefinition { fields = new() { new ScoreField { max = 0 }, new ScoreField { max = long.MaxValue } } };
            Assert.That(definition.Encode(new long[] { 0, long.MaxValue }), Is.EqualTo(long.MaxValue)); Assert.That(definition.Decode(long.MaxValue), Is.EqualTo(new long[] { 0, long.MaxValue }));
        }
        [Test] public void DeletedDefinitionsDoNotPermitResourceReuse() {
            var settings = ScriptableObject.CreateInstance<LeaderboardSettings>();
            try {
                settings.applied.Add(new AppliedBoardDefinition { guid = Guid.NewGuid().ToString("N"), version = board.DefinitionVersion, androidIds = new() { "published.resource" } });
                settings.boards.Add(new BoardDefinition { androidId = "published.resource" });
                Assert.Throws<InvalidOperationException>(() => LeaderboardArtifacts.Resolve(settings));
            } finally { UnityEngine.Object.DestroyImmediate(settings); }
        }
        [TestCase(-11)] [TestCase(101)] public async Task InvalidScoreNeverDispatches(long value) { Assert.That((await LeaderboardSdk.SubmitAsync(key, value)).Code, Is.EqualTo(LeaderboardCode.InvalidScore)); }
        [TestCase(0)] [TestCase(-1)] public async Task InvalidMetadataNeverDispatches(int value) { Assert.That((await LeaderboardSdk.SubmitAsync(key, 1, value)).Code, Is.EqualTo(LeaderboardCode.InvalidMetadata)); }
        [TestCase(1)] [TestCase(int.MaxValue)] public async Task MetadataRoundTrip(int metadata) { Assert.That((await LeaderboardSdk.SubmitAsync(key, 20, metadata)).IsSuccess, Is.True); Assert.That((await LeaderboardSdk.LoadTopAsync(key, 2)).Value.OwnEntry.Metadata, Is.EqualTo(metadata)); }
        [Test] public async Task NullMetadataRoundTrip() { await LeaderboardSdk.SubmitAsync(key, 3); Assert.That((await LeaderboardSdk.LoadTopAsync(key, 1)).Value.OwnEntry.Metadata, Is.Null); }
        [TestCase(0)] [TestCase(26)] public async Task CountCap(int count) { Assert.That((await LeaderboardSdk.LoadTopAsync(key, count)).Code, Is.EqualTo(LeaderboardCode.InvalidArgument)); }
        [Test] public async Task PagesKeepExtraRowsAndEnd() {
            simulation.scenario = LeaderboardScenario.OversizedPage; var first = await LeaderboardSdk.LoadTopAsync(key, 2);
            Assert.That(first.Value.Entries.Count, Is.EqualTo(4)); Assert.That(first.Value.Next, Is.Not.Null);
            var next = await LeaderboardSdk.LoadMoreAsync(first.Value.Next); Assert.That(next.Value.Entries.Count, Is.EqualTo(1)); Assert.That(next.Value.Next, Is.Null);
        }
        [Test] public async Task NewQueryAndTimeSpanInvalidateCursor() {
            var first = await LeaderboardSdk.LoadTopAsync(key, 2); await LeaderboardSdk.LoadTopAsync(key, 2, BoardScope.Friends, BoardTimeSpan.Daily);
            Assert.That((await LeaderboardSdk.LoadMoreAsync(first.Value.Next)).Code, Is.EqualTo(LeaderboardCode.StaleCursor));
        }
        [Test] public async Task InvalidationDiscardsCursor() { var first = await LeaderboardSdk.LoadTopAsync(key, 2); LeaderboardSdk.Invalidate(); Assert.That((await LeaderboardSdk.LoadMoreAsync(first.Value.Next)).Code, Is.EqualTo(LeaderboardCode.StaleCursor)); }
        [UnityTest] public IEnumerator OverlappingCursorIsBusy() {
            Task operation = null;
            UnityEditor.EditorApplication.delayCall += () => operation = Check();
            while (operation == null || !operation.IsCompleted) yield return null;
            operation.GetAwaiter().GetResult();
            async Task Check() {
                LeaderboardThread.Capture();
                typeof(AuthSdk).Assembly.GetType("RiseOn.Auth.AuthThread").GetMethod("Capture", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, null);
                var first = await LeaderboardSdk.LoadTopAsync(key, 2); simulation.scenario = LeaderboardScenario.Pending;
                var pending = LeaderboardSdk.LoadMoreAsync(first.Value.Next);
                Assert.That((await LeaderboardSdk.LoadMoreAsync(first.Value.Next)).Code, Is.EqualTo(LeaderboardCode.Busy));
                while (simulation.PendingCount is 0) await Task.Yield();
                simulation.CompletePending(); await pending;
            }
        }
        [Test] public async Task AroundUnrankedNeverBecomesTop() { simulation.scenario = LeaderboardScenario.Unranked; Assert.That((await LeaderboardSdk.LoadAroundMeAsync(key, 2)).Code, Is.EqualTo(LeaderboardCode.Unranked)); }
        [TestCase(LeaderboardScenario.Ties)] [TestCase(LeaderboardScenario.UnknownRank)] [TestCase(LeaderboardScenario.NullPlayer)] [TestCase(LeaderboardScenario.NullName)]
        public async Task NativeIdentityAndRankRemainNullable(LeaderboardScenario scenario) {
            simulation.scenario = scenario; var rows = (await LeaderboardSdk.LoadTopAsync(key, 2)).Value.Entries;
            if (scenario is LeaderboardScenario.Ties) Assert.That(rows.Select(row => row.Rank), Is.EqualTo(new long?[] { 1, 1 }));
            if (scenario is LeaderboardScenario.UnknownRank) Assert.That(rows[0].Rank, Is.Null);
            if (scenario is LeaderboardScenario.NullPlayer) Assert.That(rows[0].Player, Is.Null);
            if (scenario is LeaderboardScenario.NullName) Assert.That(rows[0].Player.DisplayName, Is.Null);
        }
        [TestCase(LeaderboardScenario.InvalidEncoding, BoardRowFlags.InvalidScoreEncoding)] [TestCase(LeaderboardScenario.InvalidMetadata, BoardRowFlags.InvalidMetadata)]
        public async Task InvalidRowsRetainRank(LeaderboardScenario scenario, BoardRowFlags flag) { simulation.scenario = scenario; var row = (await LeaderboardSdk.LoadTopAsync(key, 1)).Value.Entries[0]; Assert.That(row.Flags.HasFlag(flag), Is.True); Assert.That(row.Rank, Is.EqualTo(1)); }
        [Test] public async Task ConsentNeverBecomesEmptySuccess() { simulation.scenario = LeaderboardScenario.ConsentRequired; Assert.That((await LeaderboardSdk.LoadTopAsync(key, 1, BoardScope.Friends)).Code, Is.EqualTo(LeaderboardCode.ConsentRequired)); }
        [UnityTest] public IEnumerator CanceledLoadDiscardsCallback() {
            Task operation = null;
            UnityEditor.EditorApplication.delayCall += () => operation = Check();
            while (operation == null || !operation.IsCompleted) yield return null;
            operation.GetAwaiter().GetResult();
            async Task Check() {
                LeaderboardThread.Capture();
                typeof(AuthSdk).Assembly.GetType("RiseOn.Auth.AuthThread").GetMethod("Capture", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, null);
                simulation.scenario = LeaderboardScenario.Pending; using var cancel = new CancellationTokenSource();
                var pending = LeaderboardSdk.LoadTopAsync(key, 1, token: cancel.Token); cancel.Cancel();
                try { await pending; Assert.Fail("A canceled wait must throw."); } catch (OperationCanceledException) { }
                simulation.CompletePending();
            }
        }
        [Test] public async Task CanceledBeforeDispatch() {
            using var cancel = new CancellationTokenSource(); cancel.Cancel(); simulation.scenario = LeaderboardScenario.Pending;
            try { await LeaderboardSdk.SubmitAsync(key, 1, token: cancel.Token); Assert.Fail("A canceled call must throw."); } catch (OperationCanceledException) { }
            Assert.That(simulation.PendingSubmitCount, Is.Zero);
        }
        [Test] public async Task UnknownSubmitDoesNotInventBest() { simulation.scenario = LeaderboardScenario.UnknownSubmit; Assert.That((await LeaderboardSdk.SubmitAsync(key, 1)).Code, Is.EqualTo(LeaderboardCode.UnknownOutcome)); }
        [Test] public async Task WorseScoreDoesNotReplaceBestMetadataInSimulation() {
            await LeaderboardSdk.SubmitAsync(key, 20, 1); await LeaderboardSdk.SubmitAsync(key, 10, 2);
            var page = await LeaderboardSdk.LoadTopAsync(key, 1); Assert.That(page.Value.OwnEntry.Score, Is.EqualTo(20)); Assert.That(page.Value.OwnEntry.Metadata, Is.EqualTo(1));
        }
        [Test] public async Task ExpiredFriendsRAMInvalidatesCopiesAndCursors() {
            var page = await LeaderboardSdk.LoadTopAsync(key, 1, BoardScope.Friends); var invalidations = 0;
            Action observer = () => invalidations++; LeaderboardSdk.Invalidated += observer;
            typeof(LeaderboardSdk).GetField("friendsExpires", BindingFlags.NonPublic | BindingFlags.Static).SetValue(null, DateTimeOffset.UtcNow.AddSeconds(-1));
            LeaderboardSdk.Tick(); Assert.That(invalidations, Is.EqualTo(1)); Assert.That((await LeaderboardSdk.LoadMoreAsync(page.Value.Next)).Code, Is.EqualTo(LeaderboardCode.StaleCursor));
        }
        [Test] public async Task InvalidEncodingHasNoReadableDecodedScore() {
            simulation.scenario = LeaderboardScenario.InvalidEncoding; var row = (await LeaderboardSdk.LoadTopAsync(key, 1)).Value.Entries[0];
            Assert.That(row.RawScore, Is.EqualTo(-1)); Assert.Throws<InvalidOperationException>(() => { var ignored = row.Score; });
        }
        [Test] public async Task BootBeforeAuthFailsWithoutCreatingAnAdapter() {
            LeaderboardSdk.Shutdown(); AuthMethod("Shutdown").Invoke(null, null);
            var result = await LeaderboardSdk.Boot.ExecuteAsync(null, CancellationToken.None);
            Assert.That(result.Outcome, Is.EqualTo(RiseOn.Bootstrap.BootOutcome.Failed));
            Assert.That(result.Failure.Message, Does.Contain("Run AuthSdk.Boot"));
            Assert.That(LeaderboardSdk.IsReady, Is.False);
        }
        [Test] public async Task CallBeforeBootWaitsAndDoesNotInitialize() {
            LeaderboardSdk.Shutdown(); using var cancel = new CancellationTokenSource();
            var pending = LeaderboardSdk.LoadTopAsync(key, 1, token: cancel.Token).AsTask();
            Assert.That(pending.IsCompleted, Is.False); Assert.That(LeaderboardSdk.IsReady, Is.False);
            cancel.Cancel();
            try { await pending; Assert.Fail("A canceled wait must throw."); } catch (OperationCanceledException) { }
            Assert.That(LeaderboardSdk.IsReady, Is.False);
        }
        [Test] public async Task AuthLossBlocksAllOperationsAndInvalidatesCursor() {
            var page = await LeaderboardSdk.LoadTopAsync(key, 1);
            ChangeAccount("");
            Assert.That((await LeaderboardSdk.SubmitAsync(key, 1)).Code, Is.EqualTo(LeaderboardCode.NotAuthenticated));
            Assert.That((await LeaderboardSdk.LoadTopAsync(key, 1)).Code, Is.EqualTo(LeaderboardCode.NotAuthenticated));
            Assert.That((await LeaderboardSdk.ShowAsync(key)).Code, Is.EqualTo(LeaderboardCode.NotAuthenticated));
            Assert.That((await LeaderboardSdk.RequestFriendsAccessAsync()).Code, Is.EqualTo(LeaderboardCode.NotAuthenticated));
            Assert.That((await LeaderboardSdk.LoadMoreAsync(page.Value.Next)).Code, Is.EqualTo(LeaderboardCode.StaleCursor));
        }
        [Test] public async Task AccountSwitchRejectsOldCursor() {
            var page = await LeaderboardSdk.LoadTopAsync(key, 1);
            ChangeAccount("simulation-other");
            Assert.That((await LeaderboardSdk.LoadMoreAsync(page.Value.Next)).Code, Is.EqualTo(LeaderboardCode.StaleCursor));
        }
        [Test] public async Task RecurringIOSRejectsDailyAndOccurrenceChange() {
            LeaderboardSdk.Shutdown(); SetAuth(AuthPlatform.IOS); board.iosType = IOSBoardType.Recurring; LeaderboardSdk.Initialize(catalog, simulation);
            Assert.That((await LeaderboardSdk.LoadTopAsync(key, 1, timeSpan: BoardTimeSpan.Daily)).Code, Is.EqualTo(LeaderboardCode.Unsupported));
            Assert.That((await LeaderboardSdk.ShowAsync(key, timeSpan: BoardTimeSpan.Weekly)).Code, Is.EqualTo(LeaderboardCode.Unsupported));
            Assert.That((await LeaderboardSdk.RequestFriendsAccessAsync()).Code, Is.EqualTo(LeaderboardCode.Unsupported));
            var first = await LeaderboardSdk.LoadTopAsync(key, 1); simulation.scenario = LeaderboardScenario.OccurrenceChanged;
            Assert.That((await LeaderboardSdk.LoadMoreAsync(first.Value.Next)).Code, Is.EqualTo(LeaderboardCode.StaleCursor));
        }
        [UnityTest] public IEnumerator QueryChangeDuringFinalAuthGuardRejectsOldPage() {
            Task operation = null;
            UnityEditor.EditorApplication.delayCall += () => operation = Check(this);
            while (operation == null || !operation.IsCompleted) yield return null;
            operation.GetAwaiter().GetResult();
            static async Task Check(LeaderboardTests context) {
                LeaderboardThread.Capture();
                typeof(AuthSdk).Assembly.GetType("RiseOn.Auth.AuthThread").GetMethod("Capture", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, null);
                LeaderboardSdk.Shutdown();
                var adapter = new ControlledPlatform();
                LeaderboardSdk.Initialize(context.catalog, adapter);
                var first = LeaderboardSdk.LoadTopAsync(context.key, 1, timeSpan: BoardTimeSpan.Daily);
                while (adapter.loads < 1) await Task.Yield();
                var second = LeaderboardSdk.LoadTopAsync(context.key, 1, timeSpan: BoardTimeSpan.Weekly);
                adapter.first.TrySetResult(Result<NativePage, LeaderboardCode>.Success(new NativePage { rows = new[] { new NativeRow { score = 1, rank = 1 } }, next = 10L }, LeaderboardCode.Success));
                var oldPage = await first;
                var newPage = await second;
                UnityEngine.Debug.Log($"REVIEW_QUERY_RACE old={oldPage.Code} new={newPage.Code} loads={adapter.loads}");
                Assert.That(newPage.IsSuccess, Is.True);
                Assert.That(oldPage.TryGetValue(out var stale), Is.False); Assert.That(stale, Is.Null);
                Assert.That(adapter.released, Is.EqualTo(new object[] { 10L }), "The discarded continuation must be released exactly once.");
                var tokens = (Dictionary<Guid, List<object>>)typeof(LeaderboardSdk).GetField("continuations", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
                Assert.That(tokens.ContainsKey(context.key.Id), Is.False, "The discarded continuation must not enter the cache.");
                Assert.That(oldPage.Code, Is.EqualTo(LeaderboardCode.StaleCursor), "An older query must not publish a successful page after a newer query dispatched during final Auth validation.");
            }
        }
        private sealed class ControlledPlatform : ILeaderboardPlatform {
            internal int loads;
            internal readonly List<object> released = new();
            internal readonly UniTaskCompletionSource<Result<NativePage, LeaderboardCode>> first = new();
            public UniTask<Result<NativePage, LeaderboardCode>> Load(BoardDefinition definition, BoardQuery query, object continuation, string occurrence) {
                loads++;
                return loads is 1 ? first.Task : UniTask.FromResult(Result<NativePage, LeaderboardCode>.Success(new NativePage { rows = new[] { new NativeRow { score = 2, rank = 1 } } }, LeaderboardCode.Success));
            }
            public UniTask<Result<LeaderboardCode>> Submit(BoardDefinition definition, long score, int? metadata) { return UniTask.FromResult(LeaderboardFailure.Success()); }
            public UniTask<Result<LeaderboardCode>> Show(BoardDefinition definition, BoardQuery query) { return UniTask.FromResult(LeaderboardFailure.Success(LeaderboardCode.Closed)); }
            public UniTask<Result<LeaderboardCode>> RequestFriendsAccess() { return UniTask.FromResult(LeaderboardFailure.Success(LeaderboardCode.Granted)); }
            public void Release(object value) { released.Add(value); }
            public void Invalidate() { }
            public void Dispose() { }
        }
        [Test] public void DiscardRestoresDeletedRowsAndMappingsWhileKeepingBootSettings() {
            var settings = ScriptableObject.CreateInstance<LeaderboardSettings>();
            try {
                var kept = new BoardDefinition { symbol = "Kept", androidSourceGuid = "source-guid", androidSourceSymbol = "Vendor.Points", iosId = "original" };
                var removed = new BoardDefinition { symbol = "Removed" };
                settings.boards.AddRange(new[] { kept, removed });
                settings.appliedDraft = JsonUtility.ToJson(new LeaderboardArtifacts.CatalogInput { boards = settings.boards });

                kept.iosId = "changed"; kept.androidSourceGuid = null;
                settings.boards.Remove(removed); settings.boards.Add(new BoardDefinition { symbol = "Added" });
                LeaderboardSettingsProvider.Revert(settings);
                Assert.That(settings.boards.Select(row => row.symbol), Is.EqualTo(new[] { "Kept", "Removed" }));
                Assert.That(settings.boards[0], Is.SameAs(kept));
                Assert.That(kept.iosId, Is.EqualTo("original")); Assert.That(kept.androidSourceGuid, Is.EqualTo("source-guid"));
                Assert.That(kept.androidSourceSymbol, Is.EqualTo("Vendor.Points"));
                Assert.That(LeaderboardSettingsProvider.HasUnapplied(settings), Is.False);
            } finally { UnityEngine.Object.DestroyImmediate(settings); }
        }
        [Test] public void GeneratorStableAcrossReorderAndRejectsDefinitionMutation() {
            var settings = ScriptableObject.CreateInstance<LeaderboardSettings>();
            try {
                var second = new BoardDefinition { symbol = "Second", scoreType = "SecondScore" }; settings.boards.AddRange(new[] { board, second });
                var code = LeaderboardArtifacts.Code(LeaderboardArtifacts.Resolve(settings));
                Assert.That(code, Does.StartWith(LeaderboardActions.GeneratedHeader + "\r\n")); settings.boards.Reverse(); Assert.That(LeaderboardArtifacts.Code(LeaderboardArtifacts.Resolve(settings)), Is.EqualTo(code));
                board.appliedDefinition = board.DefinitionVersion; board.symbol = "Renamed"; Assert.DoesNotThrow(() => LeaderboardArtifacts.Validate(settings)); board.fields[0].max++; Assert.Throws<InvalidOperationException>(() => LeaderboardArtifacts.Validate(settings));
            } finally { UnityEngine.Object.DestroyImmediate(settings); }
        }
    }
}