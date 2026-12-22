using Cysharp.Threading.Tasks;
using System;
using System.Collections;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using RiseOn.Auth;
using RiseOn.Leaderboard.Editor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
namespace RiseOn.Leaderboard.Tests {
    internal sealed class LeaderboardPlayTests {
        private LeaderboardCatalog catalog;
        private BoardKey<long> key;
        private SimulationPlatform simulation;
        [UnitySetUp] public IEnumerator Setup() {
            LeaderboardThread.Capture();
            var auth = AuthSdk.Boot.ExecuteAsync(null, System.Threading.CancellationToken.None).AsTask(); while (!auth.IsCompleted) yield return null;
            Assert.That((AuthSdk.State.Status is AuthStatus.SignedIn) && AuthSdk.State.Status is AuthStatus.SignedIn, Is.True);
            yield return null;
            LeaderboardSdk.Shutdown();
            var board = new BoardDefinition { fields = new() { new ScoreField { max = 100 } } };
            catalog = ScriptableObject.CreateInstance<LeaderboardCatalog>(); catalog.boards.Add(board);
            key = BoardKey<long>.FromCatalog(board.guid, board.DefinitionVersion, value => new[] { value }, values => values[0]);
            simulation = new SimulationPlatform { scenario = LeaderboardScenario.Normal }; LeaderboardSdk.Initialize(catalog, simulation);
        }
        [UnityTearDown] public IEnumerator Cleanup() { LeaderboardSdk.Shutdown(); UnityEngine.Object.Destroy(catalog); yield return null; }
        [UnityTest] public IEnumerator SimulationUIUsesDocumentAndActualCloseCompletion() {
            var show = LeaderboardSdk.ShowAsync(key).AsTask(); yield return null;
            var host = GameObject.Find("Social simulation dock (Editor only)"); Assert.That(host, Is.Not.Null); Assert.That(host.GetComponent<UIDocument>(), Is.Not.Null);
            Assert.That(show.IsCompleted, Is.False);
            var busy = LeaderboardSdk.ShowAsync(key).AsTask(); while (!busy.IsCompleted) yield return null; Assert.That(busy.Result.Code, Is.EqualTo(LeaderboardCode.Busy));
            SimulationView.Finish(LeaderboardCode.Closed); for (var i = 0; i < 120 && !show.IsCompleted; i++) yield return null;
            Assert.That(show.IsCompleted, Is.True); Assert.That(show.Result.Code, Is.EqualTo(LeaderboardCode.Closed));
        }
        [UnityTest] public IEnumerator FriendsGrantAndRevokeRetainsNativeScope() {
            if (AuthSdk.State.Platform is not AuthPlatform.Android) Assert.Ignore("Android consent simulation uses Auth's Android profile.");
            simulation.scenario = LeaderboardScenario.ConsentRequired;
            var denied = LeaderboardSdk.LoadTopAsync(key, 1, BoardScope.Friends).AsTask(); while (!denied.IsCompleted) yield return null;
            Assert.That(denied.Result.Code, Is.EqualTo(LeaderboardCode.ConsentRequired));
            var consent = LeaderboardSdk.RequestFriendsAccessAsync().AsTask(); yield return null; SimulationView.Finish(LeaderboardCode.Granted);
            for (var i = 0; i < 120 && !consent.IsCompleted; i++) yield return null;
            Assert.That(consent.IsCompleted, Is.True); Assert.That(consent.Result.Code, Is.EqualTo(LeaderboardCode.Granted));
            var page = LeaderboardSdk.LoadTopAsync(key, 1, BoardScope.Friends).AsTask(); while (!page.IsCompleted) yield return null; Assert.That(page.Result.IsSuccess, Is.True);
            simulation.Revoke(); var stale = LeaderboardSdk.LoadMoreAsync(page.Result.Value.Next).AsTask(); while (!stale.IsCompleted) yield return null; Assert.That(stale.Result.Code, Is.EqualTo(LeaderboardCode.StaleCursor));
        }
        [UnityTest] public IEnumerator PendingLoadCompletesAfterNativeCallback() {
            var first = LeaderboardSdk.LoadTopAsync(key, 1).AsTask(); while (!first.IsCompleted) yield return null;
            simulation.scenario = LeaderboardScenario.Pending;
            var load = LeaderboardSdk.LoadMoreAsync(first.Result.Value.Next).AsTask();
            var busy = LeaderboardSdk.LoadMoreAsync(first.Result.Value.Next).AsTask(); while (!busy.IsCompleted) yield return null; Assert.That(busy.Result.Code, Is.EqualTo(LeaderboardCode.Busy));
            for (var i = 0; i < 120 && simulation.PendingCount is 0; i++) yield return null;
            Assert.That(simulation.PendingCount, Is.EqualTo(1));
            simulation.CompletePending();
            for (var i = 0; i < 120 && !load.IsCompleted; i++) yield return null;
            Assert.That(load.IsCompleted, Is.True, "The native callback must finish the managed operation."); Assert.That(load.Result.Code, Is.EqualTo(LeaderboardCode.Canceled));
        }
        [UnityTest] public IEnumerator CancelAfterSubmitDispatchThrowsAndLeavesTheSubmitRunning() {
            simulation.scenario = LeaderboardScenario.Pending; using var cancellation = new CancellationTokenSource();
            var submit = LeaderboardSdk.SubmitAsync(key, 5, token: cancellation.Token).AsTask();
            for (var i = 0; i < 120 && simulation.PendingSubmitCount is 0; i++) yield return null;
            Assert.That(simulation.PendingSubmitCount, Is.EqualTo(1)); cancellation.Cancel();
            for (var i = 0; i < 120 && !submit.IsCompleted; i++) yield return null;
            Assert.That(submit.Exception?.GetBaseException(), Is.InstanceOf<System.OperationCanceledException>()); Assert.That(simulation.PendingSubmitCount, Is.EqualTo(1));
            simulation.CompletePending(); yield return null; Assert.That(submit.Exception?.GetBaseException(), Is.InstanceOf<System.OperationCanceledException>());
        }
    }
}