using System;
using System.Linq;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using RiseOn.Debug;
using RiseOn.Debug.Editor;
using RiseOn.Leaderboard.Editor;
using UnityEditor;
using UnityEngine;
namespace RiseOn.Leaderboard.Tests {
    public sealed class NotSetUpTests {
        [Test] public void StateByBuildTypeTable() {
            Assume.That(LeaderboardSettings.Load(), Is.Null, "This table needs a project without Leaderboard settings.");
            var settings = ScriptableObject.CreateInstance<LeaderboardSettings>();
            try {
                settings.boards.Add(new BoardDefinition { androidId = "started", guid = "invalid" });
                foreach (var type in new[] { DebugBuildType.Final, DebugBuildType.Tester, DebugBuildType.Marketing }) using (new RequestScope(type)) {
                    var absent = LeaderboardArtifacts.Issues(BuildTarget.Android, null, true);
                    Assert.That(absent.Any(issue => issue.Blocking), Is.EqualTo(type is DebugBuildType.Final), "absent/" + type);
                    Assert.That(absent.Count(issue => issue.Message.Contains(": Not set up.")), Is.EqualTo(1));
                    var partial = LeaderboardArtifacts.Issues(BuildTarget.Android, settings, true);
                    Assert.That(partial.Any(issue => issue.Blocking), Is.True, "incomplete/" + type);
                    Assert.That(LeaderboardArtifacts.Issues(BuildTarget.Android, null, false).Any(issue => issue.Blocking), Is.False, "settings information/" + type);
                }
                CompleteRows();
            } finally { UnityEngine.Object.DestroyImmediate(settings); }

            static void CompleteRows() {
                var settings = ScriptableObject.CreateInstance<LeaderboardSettings>();
                var catalog = AssetDatabase.LoadAssetAtPath<LeaderboardCatalog>(LeaderboardArtifacts.CatalogPath); var created = catalog == null;
                var previous = catalog == null ? null : EditorJsonUtility.ToJson(catalog);
                using var outputs = new GeneratedFiles(LeaderboardArtifacts.Output, LeaderboardArtifacts.Input);
                try {
                    settings.boards.Add(new BoardDefinition { symbol = "Points", scoreType = "PointsScore", androidId = "fixture.points", iosId = "fixture.points" });
                    var resolved = LeaderboardArtifacts.Resolve(settings); settings.fingerprint = LeaderboardArtifacts.Fingerprint(resolved);
                    if (created) { catalog = ScriptableObject.CreateInstance<LeaderboardCatalog>(); Directory.CreateDirectory(Path.GetDirectoryName(LeaderboardArtifacts.CatalogPath)); AssetDatabase.CreateAsset(catalog, LeaderboardArtifacts.CatalogPath); }
                    catalog.boards = resolved.boards; catalog.fingerprint = settings.fingerprint;
                    Directory.CreateDirectory(Path.GetDirectoryName(LeaderboardArtifacts.Output)); File.WriteAllText(LeaderboardArtifacts.Output, LeaderboardArtifacts.Code(resolved), System.Text.Encoding.UTF8); File.WriteAllText(LeaderboardArtifacts.Input, JsonUtility.ToJson(resolved, true));
                    using var google = new GoogleSetupScope();
                    foreach (var type in new[] { DebugBuildType.Final, DebugBuildType.Tester, DebugBuildType.Marketing }) using (new RequestScope(type)) {
                        Assert.That(LeaderboardArtifacts.Issues(BuildTarget.Android, settings, true).Any(issue => issue.Blocking), Is.False, "complete/" + type);
                        settings.fingerprint = "stale";
                        Assert.That(LeaderboardArtifacts.Issues(BuildTarget.Android, settings, true).Any(issue => issue.Blocking), Is.True, "stale/" + type);
                        settings.fingerprint = catalog.fingerprint;
                    }
                } finally {
                    outputs.Dispose();
                    if (created) AssetDatabase.DeleteAsset(LeaderboardArtifacts.CatalogPath); else EditorJsonUtility.FromJsonOverwrite(previous, catalog);
                    UnityEngine.Object.DestroyImmediate(settings);
                }
            }
        }

        private sealed class GoogleSetupScope : IDisposable {
            private readonly Type type = AppDomain.CurrentDomain.GetAssemblies().Select(assembly => assembly.GetType("GooglePlayGames.PlayGamesSettings")).First(value => value != null);
            private readonly FieldInfo field;
            private readonly object previous;
            private readonly ScriptableObject temporary;
            internal GoogleSetupScope() {
                field = type.GetField("sInstance", BindingFlags.Static | BindingFlags.NonPublic); previous = field.GetValue(null);
                temporary = ScriptableObject.CreateInstance(type); type.GetProperty("AppId").SetValue(temporary, "123"); field.SetValue(null, temporary);
            }
            public void Dispose() { field.SetValue(null, previous); UnityEngine.Object.DestroyImmediate(temporary); }
        }
        private sealed class GeneratedFiles : IDisposable {
            private readonly string[] paths;
            private readonly byte[][] original;
            internal GeneratedFiles(params string[] paths) { this.paths = paths; original = paths.Select(path => File.Exists(path) ? File.ReadAllBytes(path) : null).ToArray(); }
            public void Dispose() {
                for (var index = 0; index < paths.Length; index++) {
                    if (original[index] == null) { if (File.Exists(paths[index])) File.Delete(paths[index]); }
                    else File.WriteAllBytes(paths[index], original[index]);
                }
            }
        }
        private sealed class RequestScope : IDisposable {
            private readonly FieldInfo field = typeof(DebugBuild).GetField("activeRequest", BindingFlags.Static | BindingFlags.NonPublic);
            private readonly object previous;
            internal RequestScope(DebugBuildType type) {
                previous = field.GetValue(null);
                var request = Activator.CreateInstance(field.FieldType, true);
                field.FieldType.GetField("type", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(request, type);
                field.SetValue(null, request);
            }
            public void Dispose() { field.SetValue(null, previous); }
        }
    }
}