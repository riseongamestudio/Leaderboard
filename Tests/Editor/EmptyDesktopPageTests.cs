using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RiseOn.Leaderboard.Editor;
using UnityEditor;
using UnityEngine;

namespace RiseOn.Leaderboard.Tests {
    public sealed class EmptyDesktopPageTests {
        [TestCase(BuildTarget.StandaloneWindows64)]
        [TestCase(BuildTarget.StandaloneOSX)]
        [TestCase(BuildTarget.StandaloneLinux64)]
        public void MissingCatalogKeepsActionableEditorPageOnUnsupportedTargets(BuildTarget target) {
            var issues = LeaderboardArtifacts.Issues(target, null, false, fileExists: _ => false);
            Assert.That(issues, Has.Count.EqualTo(1));
            Assert.That(issues[0].Message, Does.Contain("Create a leaderboard catalog"));
            Assert.That(issues[0].FixLabel, Is.EqualTo("Create settings"));
            Assert.That(issues[0].Fix, Is.Not.Null);
            Assert.That(issues[0].Blocking, Is.False);
            Assert.That(issues[0].IsInfo, Is.True);
            Assert.That(issues[0].Concerns(target), Is.True);
        }
        [TestCase(BuildTarget.StandaloneWindows64)]
        [TestCase(BuildTarget.StandaloneOSX)]
        [TestCase(BuildTarget.StandaloneLinux64)]
        public void ExistingCatalogDoesNotOfferDuplicateCreation(BuildTarget target) {
            var settings = ScriptableObject.CreateInstance<LeaderboardSettings>();
            try { Assert.That(LeaderboardArtifacts.Issues(target, settings, false, fileExists: _ => true).Any(issue => issue.FixLabel == "Create settings"), Is.False); }
            finally { UnityEngine.Object.DestroyImmediate(settings); }
        }
        [TestCase(BuildTarget.StandaloneWindows64, false)]
        [TestCase(BuildTarget.StandaloneOSX, false)]
        [TestCase(BuildTarget.StandaloneLinux64, false)]
        [TestCase(BuildTarget.Android, true)]
        [TestCase(BuildTarget.iOS, true)]
        public void UnreadableExistingSettingsNeverOfferCreationAndStillBlockMobileBuilds(BuildTarget target, bool blocking) {
            var issues = LeaderboardArtifacts.Issues(target, null, true, fileExists: path => path == LeaderboardArtifacts.SettingsPath);
            Assert.That(issues, Has.Count.EqualTo(1));
            Assert.That(issues[0].Message, Does.Contain("Cannot load"));
            Assert.That(issues[0].FixLabel, Is.EqualTo("Select settings"));
            Assert.That(issues[0].Blocking, Is.EqualTo(blocking));
        }
        [Test] public void StaleCreationActionPreservesExistingUnreadableBytesAndMeta() {
            var directory = Path.Combine(Path.GetTempPath(), "RiseOn-Leaderboard-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            var path = Path.Combine(directory, "settings.asset");
            var meta = path + ".meta";
            var bytes = new byte[] { 0, 255, 17, 42 };
            const string guid = "fileFormatVersion: 2\nguid: 79e2eedde66b45a5954797da05890764";
            var writes = 0;
            Action staleCreate = () => LeaderboardArtifacts.Create(null, _ => File.Exists(path), () => { ++writes; File.WriteAllText(path, "replacement"); });
            try {
                File.WriteAllBytes(path, bytes); File.WriteAllText(meta, guid);
                staleCreate();
                Assert.That(writes, Is.Zero);
                Assert.That(File.ReadAllBytes(path), Is.EqualTo(bytes));
                Assert.That(File.ReadAllText(meta), Is.EqualTo(guid));
            } finally { File.Delete(path); File.Delete(meta); Directory.Delete(directory); }
        }
        [Test] public void CreationRunsOnlyForMissingSettings() {
            var writes = 0;
            LeaderboardArtifacts.Create(null, _ => false, () => ++writes);
            Assert.That(writes, Is.EqualTo(1));
            var settings = ScriptableObject.CreateInstance<LeaderboardSettings>();
            try {
                LeaderboardArtifacts.Create(settings, _ => throw new AssertionException("Loaded settings must not query the filesystem."), () => ++writes);
                Assert.That(writes, Is.EqualTo(1));
            } finally { UnityEngine.Object.DestroyImmediate(settings); }
        }
    }
}