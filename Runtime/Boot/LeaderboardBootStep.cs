using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using RiseOn.Auth;
using RiseOn.Bootstrap;
namespace RiseOn.Leaderboard {
    internal enum LeaderboardStage { Prepare }
    internal sealed class LeaderboardBootStep : BootStep {

        public override string Name => "Leaderboard";
        public override BootStepSettings CreateDefaults() { var settings = new BootStepSettings { Options = new BootFailureOptions { Title = "Can't load the leaderboard", Message = "Check your internet connection and try again, or play without it.", ContinueFromAttempt = 1 } }; settings.Stages.Add(new(nameof(LeaderboardStage.Prepare), "Preparing leaderboards")); return settings; }
        public override void Declare(BootDeclaration declaration) { declaration.Requires(AuthSdk.Boot); declaration.Stages<LeaderboardStage>(); }
        public override UniTask<BootResult> ExecuteAsync(BootContext context, CancellationToken token) {
            if (token.IsCancellationRequested) return UniTask.FromResult(BootResult.Canceled("Leaderboard boot canceled"));
            try { context?.Begin(LeaderboardStage.Prepare); context?.Indeterminate(); LeaderboardSdk.Initialize(); if (AuthSdk.State.Platform is AuthPlatform.Unsupported) return UniTask.FromResult(BootResult.NotApplicable("Leaderboard supports Android and iOS only", postcondition: true)); return UniTask.FromResult(BootResult.Succeeded("Leaderboard adapter ready")); }
            catch (Exception error) { return UniTask.FromResult(BootResult.Failed(new BootFailure("RiseOn.Leaderboard", "Configuration", "Boot", "Leaderboard setup failed", error.Message, false))); }
        }
    }
}