using System.Collections.Generic;
using RiseOn.Core.Editor;
using UnityEditor;

namespace RiseOn.Leaderboard.Editor {
    [InitializeOnLoad]
    internal sealed class LeaderboardIssueProvider : IIssueProvider {
        static LeaderboardIssueProvider() {
            Revision.RegisterContext("leaderboard.authoring", LeaderboardSetupBackend.AuthoringState);
            var actions = new List<ICoreAction>();
            LeaderboardSimulationAction.Register(actions);
            foreach (var id in new[] { LeaderboardSetupAction.Create, LeaderboardSetupAction.Validate, LeaderboardSetupAction.PreviewCatalog, LeaderboardSetupAction.ApplyCatalog })
                ProviderRegistry.Register<EmptyActionInput>(new LeaderboardSetupAction(id), actions);
            ProviderRegistry.Register(new LeaderboardIssueProvider(), actions.ToArray());
        }
        public string Id => "leaderboard";
        public string DisplayName => "RiseOn Leaderboard";

        public IEnumerable<IssueDescriptor> Collect(IssueCollectContext context) =>
            Read(context.Target, LeaderboardSettings.Load());

        internal static List<IssueDescriptor> Read(BuildTarget platform, LeaderboardSettings settings) {
            var result = new List<IssueDescriptor>();
            var seen = new HashSet<string>();
            void Report(string rule, SettingsIssue issue) {
                var target = issue.Target == BuildTarget.NoTarget ? "all" : issue.Target.ToString();
                var id = IssueDescriptor.StableId("leaderboard", rule, target);
                if (!seen.Add(id)) return;
                // Compiler/IO exceptions may include paths or user-supplied board identifiers.
                var message = rule == "catalog" ? "The board definitions or generated catalog are invalid or stale. Review the validation details in " + LeaderboardActions.SettingsPage + "." : issue.Message;
                var severity = issue.Blocking ? IssueSeverity.Error : issue.IsInfo ? IssueSeverity.Info : IssueSeverity.Warning;
                result.Add(new IssueDescriptor(id, "leaderboard." + rule, severity, issue.Blocking, target, message));
            }
            if (platform == BuildTarget.NoTarget) {
                LeaderboardArtifacts.Issues(BuildTarget.Android, settings, true, Report);
                LeaderboardArtifacts.Issues(BuildTarget.iOS, settings, true, Report);
            } else LeaderboardArtifacts.Issues(platform, settings, true, Report);
            return result;
        }
    }
}