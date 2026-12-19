using System.Linq;
using NUnit.Framework;
using RiseOn.Core.Editor;
using RiseOn.Leaderboard.Editor;
using UnityEditor;
using UnityEngine;

namespace RiseOn.Leaderboard.Tests {
    public sealed class LeaderboardValidationTests {
        [Test] public void DrawReusesValidationUntilEditImportTargetChangeOrOwnerReplacement() {
            var page = new LeaderboardPageValidation();
            var first = ScriptableObject.CreateInstance<LeaderboardSettings>();
            var other = ScriptableObject.CreateInstance<LeaderboardSettings>();
            try {
                const BuildTarget platform = BuildTarget.StandaloneWindows64;
                var initial = page.ForDraw(first, platform);
                for (int i = 0; i < 100; ++i) Assert.That(page.ForDraw(first, platform), Is.SameAs(initial));
                EditorUtility.SetDirty(first);
                var edited = page.ForDraw(first, platform);
                Assert.That(edited, Is.Not.SameAs(initial));
                page.Invalidate();
                var imported = page.ForDraw(first, platform);
                Assert.That(imported, Is.Not.SameAs(edited));
                var switched = page.ForDraw(first, BuildTarget.StandaloneOSX);
                Assert.That(switched, Is.Not.SameAs(imported));
                Assert.That(page.ForDraw(other, BuildTarget.StandaloneOSX), Is.Not.SameAs(switched));
            } finally { Object.DestroyImmediate(first); Object.DestroyImmediate(other); }
        }

        [Test] public void MissingConfigurationUsesSeparateMobileIdentitiesAndNoFabricatedFix() {
            var settings = ScriptableObject.CreateInstance<LeaderboardSettings>();
            try {
                var issues = LeaderboardIssueProvider.Read(BuildTarget.NoTarget, settings);
                var missing = issues.Where(x => x.ruleId == "leaderboard.not-configured").ToArray();
                Assert.That(missing.Select(x => x.id), Is.EquivalentTo(new[] {
                    "leaderboard/not-configured/android", "leaderboard/not-configured/ios" }));
                Assert.That(missing.All(x => x.scope == "build" && x.fixes.Count == 0), Is.True);
                Assert.That(LeaderboardIssueProvider.Read(BuildTarget.StandaloneWindows64, settings), Is.Empty);
            } finally { Object.DestroyImmediate(settings); }
        }

        [Test] public void InvalidDraftDoesNotLeakIdentifiersOrReuseDrawResult() {
            var settings = ScriptableObject.CreateInstance<LeaderboardSettings>();
            try {
                settings.boards.Add(new BoardDefinition { guid = "invalid", symbol = "private-board-name", iosId = "private-identifier" });
                var before = JsonUtility.ToJson(settings);
                var diagnostics = LeaderboardIssueProvider.Read(BuildTarget.iOS, settings);
                var invalid = diagnostics.Single(x => x.id == "leaderboard/catalog/ios");
                Assert.That(invalid.blocking, Is.True);
                Assert.That(invalid.severity, Is.EqualTo(IssueSeverity.Error));
                Assert.That(invalid.message, Does.Not.Contain("private-"));
                Assert.That(JsonUtility.ToJson(settings), Is.EqualTo(before));
                Assert.That(ProviderRegistry.TryGetProvider("leaderboard", out var provider), Is.True);
                Assert.That(provider, Is.TypeOf<LeaderboardIssueProvider>());
            } finally { Object.DestroyImmediate(settings); }
        }
    }
}