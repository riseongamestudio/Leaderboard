using System;
using System.Threading;
using System.Threading.Tasks;
using RiseOn.Auth;
using RiseOn.Bootstrapper;
namespace RiseOn.Leaderboard {
    internal enum LeaderboardStage { Prepare }
    internal sealed class LeaderboardBootStep : BootStep {
        private readonly BootStepSettings defaults = Defaults();
        internal static BootStepSettings Defaults() { var settings = new BootStepSettings(); settings.Stages.Add(new(nameof(LeaderboardStage.Prepare), "Preparing leaderboards")); return settings; }
        public override string Name => "Leaderboard";
        public override BootStepSettings Settings => LeaderboardSettings.Load()?.boot ?? defaults;
        public override UnityEngine.Object SettingsOwner => LeaderboardSettings.Load();
        public override void Declare(BootDeclaration declaration) { declaration.Requires(AuthSdk.Boot); declaration.Stages<LeaderboardStage>(); }
        public override Task<BootResult> ExecuteAsync(BootContext context, CancellationToken token) {
            if (token.IsCancellationRequested) return Task.FromResult(BootResult.Canceled("Leaderboard boot canceled"));
            try { context?.Begin(LeaderboardStage.Prepare); context?.Indeterminate(); LeaderboardSdk.Initialize(); if (AuthSdk.State.Platform is AuthPlatform.Unsupported) return Task.FromResult(BootResult.NotApplicable("Leaderboard supports Android and iOS only", postcondition: true)); return Task.FromResult(BootResult.Succeeded("Leaderboard adapter ready")); }
            catch (Exception error) { return Task.FromResult(BootResult.Failed(new BootFailure("RiseOn.Leaderboard", "Configuration", "Boot", "Leaderboard setup failed", error.Message, Array.Empty<BootAction>()))); }
        }
    }
}