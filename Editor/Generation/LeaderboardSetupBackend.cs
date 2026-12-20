using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using RiseOn.Core.Editor;
using UnityEditor;
using UnityEngine;

namespace RiseOn.Leaderboard.Editor {
    internal sealed class LeaderboardSetupBackend : ILeaderboardSetupBackend {
        public string Revision => RiseOn.Core.Editor.Revision.Current();
        public string State => AuthoringState();
        public bool Playing => EditorApplication.isPlayingOrWillChangePlaymode;
        internal static string AuthoringState() {
            var settings = Find(); var path = settings ? AssetDatabase.GetAssetPath(settings) : LeaderboardArtifacts.SettingsPath;
            var sources = settings ? settings.boards.Where(board => board != null && !string.IsNullOrEmpty(board.androidSourceGuid)).Select(board => AssetDatabase.GUIDToAssetPath(board.androidSourceGuid)) : Enumerable.Empty<string>();
            var catalog = AssetDatabase.LoadAssetAtPath<LeaderboardCatalog>(LeaderboardArtifacts.CatalogPath);
            return LocalAuthoringFiles.State(new[] { path, LeaderboardArtifacts.SettingsPath, LeaderboardArtifacts.CatalogPath, LeaderboardArtifacts.Input, LeaderboardArtifacts.Output, LeaderboardRename.InversePath }.Concat(sources).Concat(Boundaries()),
                EditorApplication.isPlayingOrWillChangePlaymode + "\n" + (settings ? EditorJsonUtility.ToJson(settings) + ":" + EditorUtility.IsDirty(settings) : "absent")
                + "\n" + (catalog ? EditorJsonUtility.ToJson(catalog) + ":" + EditorUtility.IsDirty(catalog) : "absent"));
        }
        internal static LeaderboardSettings Find() {
            var paths = AssetFindUtility.Paths("t:LeaderboardSettings").Distinct().ToArray();
            if (paths.Length > 1) throw new InvalidOperationException("Keep one project-owned Leaderboard settings asset.");
            var settings = LeaderboardSettings.Load();
            if (paths.Length == 0 && !settings) return null;
            if (paths.Length != 1 || !settings || AssetDatabase.GetAssetPath(settings) != paths[0] || !paths[0].StartsWith("Assets/", StringComparison.Ordinal)
                || !paths[0].Contains("/Resources/") || Path.GetFileName(paths[0]) != "RiseOnLeaderboardSettings.asset" || !File.Exists(paths[0]) || !File.Exists(paths[0] + ".meta"))
                throw new InvalidOperationException("Restore one persistent project-owned Resources Leaderboard settings asset before using headless authoring.");
            return settings;
        }
        public List<FileChange> Preview(string id) {
            if (id is not (LeaderboardSetupAction.Create or LeaderboardSetupAction.Validate or LeaderboardSetupAction.PreviewCatalog or LeaderboardSetupAction.ApplyCatalog)) throw new InvalidOperationException("Unknown Leaderboard action.");
            var settings = Find();
            if (id == LeaderboardSetupAction.Create) {
                if (settings) return new List<FileChange>();
                LocalAuthoringFiles.RequirePath(LeaderboardArtifacts.SettingsPath, true);
                return LocalAuthoringFiles.WithMetadata(new List<FileChange> { LocalAuthoringFiles.Change(LeaderboardArtifacts.SettingsPath) });
            }
            if (!settings) throw new InvalidOperationException("Create Leaderboard settings before validating or applying the catalog.");
            var resolved = Prepare(settings);
            if (id == LeaderboardSetupAction.Validate || Current(settings, resolved)) return new List<FileChange>();
            var code = new UTF8Encoding(true).GetPreamble().Concat(Encoding.UTF8.GetBytes(LeaderboardArtifacts.Code(resolved))).ToArray();
            return LocalAuthoringFiles.WithMetadata(new List<FileChange> {
                LocalAuthoringFiles.Change(AssetDatabase.GetAssetPath(settings)), LocalAuthoringFiles.Change(LeaderboardArtifacts.CatalogPath),
                LocalAuthoringFiles.Change(LeaderboardArtifacts.Output, LocalAuthoringFiles.Digest(code)),
                LocalAuthoringFiles.Change(LeaderboardArtifacts.Input, LocalAuthoringFiles.Digest(Encoding.UTF8.GetBytes(JsonUtility.ToJson(resolved, true))))
            });
        }
        public void Apply(string id) {
            IssueService.RequireMutation();
            if (Playing || id is not (LeaderboardSetupAction.Create or LeaderboardSetupAction.ApplyCatalog)) throw new InvalidOperationException("Only explicit Leaderboard mutation actions outside Play mode can write.");
            var settings = Find();
            if (id == LeaderboardSetupAction.Create) {
                if (settings) return;
                LocalAuthoringFiles.RequirePath(LeaderboardArtifacts.SettingsPath, true); LeaderboardArtifacts.Create();
                var created = Find() ?? throw new IOException("Leaderboard settings were not created."); EditorUtility.SetDirty(created); AssetDatabase.SaveAssetIfDirty(created); return;
            }
            if (!settings) throw new InvalidOperationException("Create Leaderboard settings first.");
            var resolved = Prepare(settings); if (!Current(settings, resolved)) LeaderboardArtifacts.Apply(settings);
        }
        public List<FileChange> Readback(List<FileChange> changes) => LocalAuthoringFiles.Readback(changes);
        internal static LeaderboardArtifacts.CatalogInput Prepare(LeaderboardSettings settings) {
            LeaderboardArtifacts.CatalogInput resolved;
            try { LeaderboardArtifacts.Validate(settings); resolved = LeaderboardArtifacts.Resolve(settings); }
            catch (Exception error) when (error is ArgumentException or InvalidOperationException or NullReferenceException) { throw new InvalidOperationException("Leaderboard authoring or applied history is invalid. Review the settings in the editor."); }
            foreach (var path in new[] { LeaderboardArtifacts.Output, LeaderboardArtifacts.Input, LeaderboardArtifacts.CatalogPath, AssetDatabase.GetAssetPath(settings) }) LocalAuthoringFiles.RequirePath(path);
            if (File.Exists(LeaderboardRename.InversePath)) throw new InvalidOperationException("Finish the pending source refactor in the editor before applying headlessly.");
            if (Boundaries().Any()) throw new InvalidOperationException("The generated Leaderboard output has an unowned assembly boundary. Resolve it in the editor.");
            var previous = Previous(settings);
            if (previous != null) RequireStableMembers(previous, settings.boards);
            return resolved;
        }
        internal static LeaderboardArtifacts.CatalogInput Previous(LeaderboardSettings settings) {
            if (!File.Exists(LeaderboardArtifacts.Input)) {
                if (!string.IsNullOrEmpty(settings.fingerprint) || !string.IsNullOrEmpty(settings.appliedDraft) || settings.applied.Count > 0
                    || new[] { LeaderboardArtifacts.Input, LeaderboardArtifacts.Output, LeaderboardArtifacts.CatalogPath }.Any(path => File.Exists(path) || File.Exists(path + ".meta") || AssetDatabase.LoadMainAssetAtPath(path) != null))
                    throw new InvalidOperationException("Leaderboard artifacts lack a valid applied declaration. Restore ownership through the editor.");
                return null;
            }
            var previous = ParsePrevious(File.ReadAllText(LeaderboardArtifacts.Input));
            var fingerprint = LeaderboardArtifacts.Fingerprint(previous);
            if (settings.fingerprint != fingerprint || previous.boards.Any(board => board.appliedSymbol != board.symbol || board.appliedDefinition != board.DefinitionVersion)) throw new InvalidOperationException("The Leaderboard declaration does not match the applied settings history.");
            if (File.Exists(LeaderboardArtifacts.Output)) RequireOwnedSource(previous, File.ReadAllText(LeaderboardArtifacts.Output, Encoding.UTF8));
            var catalog = AssetDatabase.LoadAssetAtPath<LeaderboardCatalog>(LeaderboardArtifacts.CatalogPath);
            if ((File.Exists(LeaderboardArtifacts.CatalogPath) || File.Exists(LeaderboardArtifacts.CatalogPath + ".meta")) && (!catalog || catalog.fingerprint != fingerprint || JsonUtility.ToJson(new LeaderboardArtifacts.CatalogInput { boards = catalog.boards }) != JsonUtility.ToJson(previous)))
                throw new InvalidOperationException("The runtime Leaderboard catalog is not owned by the applied declaration.");
            return previous;
        }
        internal static void RequireStableMembers(LeaderboardArtifacts.CatalogInput previous, IEnumerable<BoardDefinition> authored) {
            var current = authored.ToDictionary(board => board.guid, StringComparer.Ordinal);
            if (previous.boards.Any(board => !current.TryGetValue(board.guid, out var next) || board.symbol != next.symbol)) throw new InvalidOperationException("Leaderboard member renames/removals require the editor refactor workflow.");
            if (previous.boards.Any(board => current[board.guid].DefinitionVersion != board.DefinitionVersion)) throw new InvalidOperationException("Previously applied Leaderboard score definitions are immutable. Use a new board/resource.");
        }
        internal static void RequireOwnedSource(LeaderboardArtifacts.CatalogInput previous, string source) {
            if (source != LeaderboardArtifacts.Code(previous)) throw new InvalidOperationException("Generated Leaderboard source contains unowned edits. Restore it through the editor.");
        }
        internal static LeaderboardArtifacts.CatalogInput ParsePrevious(string text) {
            try {
                var previous = JsonUtility.FromJson<LeaderboardArtifacts.CatalogInput>(text);
                if (previous?.boards == null || previous.boards.Any(board => board == null) || text.Replace("\r\n", "\n") != JsonUtility.ToJson(previous, true).Replace("\r\n", "\n")) throw new InvalidOperationException();
                LeaderboardArtifacts.ValidateBoards(previous.boards); return previous;
            } catch (Exception error) when (error is ArgumentException or InvalidOperationException or NullReferenceException) { throw new InvalidOperationException("The previous Leaderboard declaration is malformed. Repair it in the editor."); }
        }
        static bool Current(LeaderboardSettings settings, LeaderboardArtifacts.CatalogInput resolved) {
            var catalog = AssetDatabase.LoadAssetAtPath<LeaderboardCatalog>(LeaderboardArtifacts.CatalogPath);
            return !EditorUtility.IsDirty(settings) && catalog && !EditorUtility.IsDirty(catalog) && settings.fingerprint == LeaderboardArtifacts.Fingerprint(resolved)
                && settings.appliedDraft == JsonUtility.ToJson(new LeaderboardArtifacts.CatalogInput { boards = settings.boards })
                && File.Exists(LeaderboardArtifacts.Output) && File.ReadAllText(LeaderboardArtifacts.Output, Encoding.UTF8) == LeaderboardArtifacts.Code(resolved)
                && File.Exists(LeaderboardArtifacts.Input) && File.ReadAllText(LeaderboardArtifacts.Input) == JsonUtility.ToJson(resolved, true)
                && catalog.fingerprint == settings.fingerprint && JsonUtility.ToJson(new LeaderboardArtifacts.CatalogInput { boards = catalog.boards }) == JsonUtility.ToJson(resolved);
        }
        static IEnumerable<string> Boundaries() {
            var folder = Path.GetDirectoryName(LeaderboardArtifacts.Output)?.Replace('\\', '/');
            while (!string.IsNullOrEmpty(folder) && (folder == "Assets" || folder.StartsWith("Assets/", StringComparison.Ordinal))) {
                if (Directory.Exists(folder)) foreach (var path in Directory.EnumerateFiles(folder).Where(path => Path.GetExtension(path) is ".asmdef" or ".asmref")) yield return path.Replace('\\', '/');
                folder = Path.GetDirectoryName(folder)?.Replace('\\', '/');
            }
        }
    }
}