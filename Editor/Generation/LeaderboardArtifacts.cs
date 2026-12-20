using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Microsoft.CSharp;
using RiseOn.Auth.Editor;
using RiseOn.Core.Editor;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
namespace RiseOn.Leaderboard.Editor {
    internal sealed class LeaderboardArtifacts : AssetPostprocessor, IPreprocessBuildWithReport {
        internal const string SettingsPath = "Assets/RiseOn/Leaderboard/Resources/RiseOnLeaderboardSettings.asset";
        internal const string CatalogPath = "Assets/RiseOn/Leaderboard/Resources/RiseOnLeaderboardCatalog.asset";
        internal const string Output = "Assets/RiseOn/Leaderboard/Generated/Boards.g.cs";
        internal const string Input = "Assets/RiseOn/Leaderboard/Generated/Catalog.leaderboard";
        internal static event Action Changed;
        public int callbackOrder => 10;
        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom) { Changed?.Invoke(); }
        public void OnPreprocessBuild(BuildReport report) {
            var issues = Issues(report.summary.platform, true);
            var errors = issues.Where(issue => issue.Blocking).Select(issue => issue.Message).ToArray();
            if (errors.Length > 0) throw new BuildFailedException("RiseOn Leaderboard: " + string.Join("\n", errors));
            foreach (var warning in issues.Where(value => value.Message.Contains(": Not set up."))) UnityEngine.Debug.LogWarning(warning.Message);
        }
        internal static void Create() => Create(LeaderboardSettings.Load(), File.Exists, () => {
            Directory.CreateDirectory("Assets/RiseOn/Leaderboard/Resources"); AssetDatabase.Refresh();
            // Refresh can import an existing file. A stale Create action must never replace it.
            if (File.Exists(SettingsPath)) return;
            var settings = ScriptableObject.CreateInstance<LeaderboardSettings>();
            AssetDatabase.CreateAsset(settings, SettingsPath); Undo.RegisterCreatedObjectUndo(settings, "Create Leaderboard settings"); AssetDatabase.SaveAssetIfDirty(settings);
        });
        internal static void Create(LeaderboardSettings settings, Func<string, bool> fileExists, Action create) {
            if (settings != null || fileExists(SettingsPath)) return;
            create();
        }
        internal static bool NotSetUp(LeaderboardSettings settings, BuildTarget target) {
            return settings == null || !settings.boards.Any(board => target is BuildTarget.Android
                ? !string.IsNullOrWhiteSpace(board.androidId) || !string.IsNullOrWhiteSpace(board.androidSourceGuid) || !string.IsNullOrWhiteSpace(board.androidSourceSymbol) || !string.IsNullOrWhiteSpace(board.resolvedAndroidId)
                : !string.IsNullOrWhiteSpace(board.iosId));
        }
        internal static List<SettingsIssue> Issues(BuildTarget target, bool building = false) { return Issues(target, LeaderboardSettings.Load(), building); }
        internal static List<SettingsIssue> Issues(BuildTarget target, LeaderboardSettings settings, bool building,
            Action<string, SettingsIssue> report = null, Func<string, bool> fileExists = null) {
            fileExists ??= File.Exists;
            var issues = new List<SettingsIssue>();
            void Add(string rule, SettingsIssue issue) {
                issues.Add(issue);
                report?.Invoke(rule, issue);
            }
            var loadedSettings = settings;
            if (loadedSettings != null && AssetDatabase.Contains(loadedSettings) && AssetDatabase.GetAssetPath(loadedSettings) is not SettingsPath)
                Add("location", SettingsIssue.Info("Move the settings asset in the Project window to Assets/RiseOn/Leaderboard/Resources, keeping its .meta. Opening settings never moves assets.", "Select settings asset", () => EditorGUIUtility.PingObject(loadedSettings)));
            var mobile = target is BuildTarget.Android or BuildTarget.iOS;
            if (settings == null && fileExists(SettingsPath)) { Add("unreadable", new(target, mobile, "Cannot load the Leaderboard settings asset. Repair or restore it before building.", "Select settings", () => UnityEditor.Selection.activeObject = AssetDatabase.LoadMainAssetAtPath(SettingsPath))); return issues; }
            if (!mobile) {
                if (settings == null)
                    Add("missing-editor-catalog", SettingsIssue.Info("Create a leaderboard catalog to configure Android and iOS boards. Native leaderboard services are unavailable on this build target.", "Create settings", Create));
                return issues;
            }
            var notSetUp = NotSetUp(settings, target);
            if (notSetUp) {
                var message = $"Leaderboard ({target}): Not set up. This build has no platform leaderboards, score submission, or native leaderboard UI. Create boards and enter platform IDs to set it up.";
                Add("not-configured", building ? new(target, !AuthBuild.AllowsNotSetUp, message, "Set up boards", settings == null ? Create : LeaderboardSettingsProvider.Open) : SettingsIssue.Info(message, "Set up boards", settings == null ? Create : LeaderboardSettingsProvider.Open));
                if ((settings == null || settings.boards.Count is 0 && string.IsNullOrEmpty(settings.fingerprint) && string.IsNullOrEmpty(settings.appliedDraft)) && !File.Exists(Output) && !File.Exists(Input) && !File.Exists(CatalogPath)) return issues;
            } else if (target is BuildTarget.Android && AuthBuild.IsGooglePlayGamesNotSetUp) Add("auth", new(target, true, "Leaderboard mappings exist but Google Play Games is not set up. Complete Google setup before building.", "Open Auth setup", () => SettingsService.OpenProjectSettings("Project/RiseOn/Auth")));
            try {
                if (settings == null) throw new InvalidOperationException("The leaderboard settings are missing but catalog artifacts remain. Restore the settings and choose " + LeaderboardActions.ApplyCatalog + ".");
                Validate(settings); var resolved = Resolve(settings);
                if (settings.fingerprint != Fingerprint(resolved) || !File.Exists(Output) || File.ReadAllText(Output, Encoding.UTF8) != Code(resolved) || !File.Exists(Input) || File.ReadAllText(Input) != JsonUtility.ToJson(resolved, true)) throw new InvalidOperationException("Catalog output is missing or stale. Review the draft and choose " + LeaderboardActions.ApplyCatalog + ".");
                var catalog = AssetDatabase.LoadAssetAtPath<LeaderboardCatalog>(CatalogPath);
                if (catalog == null || catalog.fingerprint != settings.fingerprint || JsonUtility.ToJson(new CatalogInput { boards = catalog.boards }) != JsonUtility.ToJson(resolved)) throw new InvalidOperationException("The runtime catalog is missing or stale. Choose " + LeaderboardActions.ApplyCatalog + " for the reviewed settings.");
                foreach (var board in resolved.boards) {
                    if (!notSetUp && target is BuildTarget.Android && string.IsNullOrWhiteSpace(board.AndroidId)) throw new InvalidOperationException(board.symbol + ": Android ID is missing.");
                    if (!notSetUp && target is BuildTarget.iOS && string.IsNullOrWhiteSpace(board.iosId)) throw new InvalidOperationException(board.symbol + ": iOS ID is missing.");
                }
            } catch (Exception error) { Add("catalog", new(target, true, error.Message, "Open boards", LeaderboardSettingsProvider.Open)); }
            return issues;
        }
        internal static void Validate(LeaderboardSettings settings) => ValidateBoards(settings.boards);
        internal static void ValidateBoards(IEnumerable<BoardDefinition> boards) {
            var guids = new HashSet<string>(); var symbols = new HashSet<string>(); var types = new HashSet<string>();
            var android = new HashSet<string>(); var ios = new HashSet<string>();
            using var language = new CSharpCodeProvider();
            foreach (var board in boards) {
                board.Validate();
                if (!guids.Add(board.guid) || !Identifier(board.symbol, language) || !symbols.Add(board.symbol)) throw new InvalidOperationException("Board GUIDs and valid symbols must be unique.");
                if (!Identifier(board.scoreType, language) || !types.Add(board.scoreType)) throw new InvalidOperationException("Score type names must be valid and unique.");
                var names = new HashSet<string>();
                foreach (var field in board.fields) if (!Identifier(field.symbol, language) || !names.Add(field.symbol) || board.fields.Count is 2 && field.symbol == board.scoreType) throw new InvalidOperationException("Score field names must be valid, unique, and different from the score type.");
                if (!string.IsNullOrEmpty(board.appliedDefinition) && board.appliedDefinition != board.DefinitionVersion) throw new InvalidOperationException(board.symbol + ": score definitions are immutable after " + LeaderboardActions.ApplyCatalog + ". Create a new board/resource for changed bounds, units, fields, type, or sort direction.");
                if (!string.IsNullOrEmpty(board.AndroidId) && !android.Add(board.AndroidId)) throw new InvalidOperationException("Android resource IDs must be unique.");
                if (!string.IsNullOrEmpty(board.iosId) && !ios.Add(board.iosId)) throw new InvalidOperationException("iOS resource IDs must be unique.");
            }
            static bool Identifier(string value, CSharpCodeProvider language) { return !string.IsNullOrEmpty(value) && language.IsValidIdentifier(value) && value is not "Boards" && !value.StartsWith("@", StringComparison.Ordinal); }
        }
        [Serializable] internal sealed class CatalogInput { public List<BoardDefinition> boards = new(); }
        internal static CatalogInput Resolve(LeaderboardSettings settings) {
            var resolved = JsonUtility.FromJson<CatalogInput>(JsonUtility.ToJson(new CatalogInput { boards = settings.boards }));
            resolved.boards = resolved.boards.OrderBy(board => board.guid, StringComparer.Ordinal).ToList();
            foreach (var board in resolved.boards) { board.appliedSymbol = board.symbol; board.appliedDefinition = board.DefinitionVersion; }
            foreach (var board in resolved.boards) {
                if (!string.IsNullOrEmpty(board.androidSourceGuid)) {
                    if (!string.IsNullOrEmpty(board.androidId)) throw new InvalidOperationException(board.symbol + ": use a source constant or a local ID, never both.");
                    var path = AssetDatabase.GUIDToAssetPath(board.androidSourceGuid);
                    var source = AssetDatabase.LoadAssetAtPath<MonoScript>(path);
                    if (source == null) throw new InvalidOperationException(board.symbol + ": relink the Android constants source.");
                    var symbol = board.androidSourceSymbol ?? "";
                    var separator = symbol.LastIndexOf('.');
                    var typeName = separator < 0 ? null : symbol.Substring(0, separator);
                    var memberName = separator < 0 ? symbol : symbol.Substring(separator + 1);
                    var type = source.GetClass();
                    if (type == null || typeName != null && type.FullName != typeName) {
                        var assemblyNames = UnityEditor.Compilation.CompilationPipeline.GetAssemblies().Where(assembly => assembly.sourceFiles.Any(file => Path.GetFullPath(file) == Path.GetFullPath(path))).Select(assembly => assembly.name).ToHashSet();
                        var candidates = AppDomain.CurrentDomain.GetAssemblies().Where(assembly => assemblyNames.Contains(assembly.GetName().Name)).SelectMany(assembly => assembly.GetTypes()).Where(candidate => typeName != null ? candidate.FullName == typeName : candidate.Name == Path.GetFileNameWithoutExtension(path)).ToArray();
                        if (candidates.Length is not 1) throw new InvalidOperationException(board.symbol + ": the source class must compile and match the file name. Use Namespace.Type.Member to disambiguate constants.");
                        type = candidates[0];
                    }
                    var constant = type.GetField(memberName, BindingFlags.Public | BindingFlags.Static);
                    if (constant == null || !constant.IsLiteral || constant.FieldType != typeof(string)) throw new InvalidOperationException(board.symbol + ": select a public const string in the linked source.");
                    board.resolvedAndroidId = (string)constant.GetRawConstantValue();
                    if (string.IsNullOrWhiteSpace(board.resolvedAndroidId)) throw new InvalidOperationException(board.symbol + ": Android source constant has no resource ID.");
                }
            }
            var duplicates = resolved.boards.Where(board => !string.IsNullOrEmpty(board.AndroidId)).GroupBy(board => board.AndroidId).Any(group => group.Count() > 1);
            if (duplicates) throw new InvalidOperationException("Resolved Android IDs must be unique.");
            foreach (var board in resolved.boards) {
                var previous = settings.applied.SingleOrDefault(row => row.guid == board.guid);
                if (previous != null && previous.version != board.DefinitionVersion) throw new InvalidOperationException(board.symbol + ": this GUID already has a different applied score definition. Create a new board/resource.");
                if (settings.applied.Any(row => row.guid != board.guid && (!string.IsNullOrEmpty(board.AndroidId) && row.androidIds.Contains(board.AndroidId) || !string.IsNullOrEmpty(board.iosId) && row.iosIds.Contains(board.iosId))))
                    throw new InvalidOperationException(board.symbol + ": this resource ID belongs to another applied board GUID, including deleted rows. Use a new console resource.");
            }
            return resolved;
        }
        internal static string Fingerprint(CatalogInput input) {
            var clone = JsonUtility.FromJson<CatalogInput>(JsonUtility.ToJson(input));
            foreach (var board in clone.boards) { board.appliedDefinition = null; board.appliedSymbol = null; }
            return BoardDefinition.Hash(JsonUtility.ToJson(clone));
        }
        internal static void Apply(LeaderboardSettings settings) {
            Validate(settings);
            if (settings.boards.Any(board => !string.IsNullOrEmpty(board.appliedSymbol) && board.symbol != board.appliedSymbol)) throw new InvalidOperationException("Choose " + LeaderboardActions.PreviewRenames + ", then " + LeaderboardActions.RefactorUsages + " before " + LeaderboardActions.ApplyCatalog + ".");
            var resolved = Resolve(settings); var code = Code(resolved); var fingerprint = Fingerprint(resolved);
            // Build every output before any write. AssetDatabase batching prevents partial imports.
            var bytes = new UTF8Encoding(true).GetPreamble().Concat(Encoding.UTF8.GetBytes(code)).ToArray();
            Directory.CreateDirectory(Path.GetDirectoryName(Output)); Directory.CreateDirectory("Assets/RiseOn/Leaderboard/Resources");
            var snapshots = new[] { Output, Input }.ToDictionary(path => path, path => File.Exists(path) ? File.ReadAllBytes(path) : null);
            var beforeSettings = JsonUtility.ToJson(settings);
            var catalog = AssetDatabase.LoadAssetAtPath<LeaderboardCatalog>(CatalogPath);
            var beforeCatalog = catalog == null ? null : JsonUtility.ToJson(catalog);
            AssetDatabase.StartAssetEditing();
            try {
                File.WriteAllBytes(Output, bytes); File.WriteAllText(Input, JsonUtility.ToJson(resolved, true), new UTF8Encoding(false));
                if (catalog == null) { catalog = ScriptableObject.CreateInstance<LeaderboardCatalog>(); AssetDatabase.CreateAsset(catalog, CatalogPath); }
                catalog.boards = resolved.boards; catalog.fingerprint = fingerprint; EditorUtility.SetDirty(catalog);
                Undo.RecordObject(settings, LeaderboardActions.ApplyCatalog);
                foreach (var board in settings.boards) {
                    board.appliedSymbol = board.symbol; board.appliedDefinition = board.DefinitionVersion; board.resolvedAndroidId = resolved.boards.Single(row => row.guid == board.guid).resolvedAndroidId;
                    var binding = settings.applied.SingleOrDefault(row => row.guid == board.guid);
                    if (binding == null) { binding = new AppliedBoardDefinition { guid = board.guid, version = board.DefinitionVersion }; settings.applied.Add(binding); }
                    if (!string.IsNullOrEmpty(board.AndroidId) && !binding.androidIds.Contains(board.AndroidId)) binding.androidIds.Add(board.AndroidId);
                    if (!string.IsNullOrEmpty(board.iosId) && !binding.iosIds.Contains(board.iosId)) binding.iosIds.Add(board.iosId);
                }
                settings.fingerprint = fingerprint; settings.appliedDraft = JsonUtility.ToJson(new CatalogInput { boards = settings.boards }); EditorUtility.SetDirty(settings);
                AssetDatabase.SaveAssetIfDirty(catalog); AssetDatabase.SaveAssetIfDirty(settings);
                LeaderboardRename.Accept(); Undo.SetCurrentGroupName(LeaderboardActions.ApplyCatalog);
            } catch (Exception error) {
                var failures = new List<string>();
                foreach (var snapshot in snapshots) {
                    try { if (snapshot.Value == null) File.Delete(snapshot.Key); else File.WriteAllBytes(snapshot.Key, snapshot.Value); }
                    catch (Exception restore) { failures.Add(snapshot.Key + ": " + restore.Message); }
                }
                try {
                    JsonUtility.FromJsonOverwrite(beforeSettings, settings); EditorUtility.SetDirty(settings); AssetDatabase.SaveAssetIfDirty(settings);
                    if (beforeCatalog == null) { if (catalog != null) AssetDatabase.DeleteAsset(CatalogPath); }
                    else { JsonUtility.FromJsonOverwrite(beforeCatalog, catalog); EditorUtility.SetDirty(catalog); AssetDatabase.SaveAssetIfDirty(catalog); }
                } catch (Exception restore) { failures.Add("Catalog/settings: " + restore.Message); }
                throw new IOException(failures.Count is 0 ? LeaderboardActions.ApplyCatalog + " failed; original outputs were restored." : LeaderboardActions.ApplyCatalog + " failed. These outputs could not be restored:\n" + string.Join("\n", failures), error);
            } finally { AssetDatabase.StopAssetEditing(); AssetDatabase.Refresh(); }
        }
        internal static string Code(CatalogInput input) {
            var text = new StringBuilder(LeaderboardActions.GeneratedHeader + "\n#if ODIN_INSPECTOR_4_1\nnamespace RiseOn.Leaderboard.Generated {\n");
            foreach (var board in input.boards.Where(board => board.fields.Count is 2)) {
                text.Append("    public readonly struct ").Append(board.scoreType).Append(" {\n");
                foreach (var field in board.fields) text.Append("        public long ").Append(field.symbol).Append(" { get; }\n");
                text.Append("        public ").Append(board.scoreType).Append("(long first, long second) { this.").Append(board.fields[0].symbol).Append(" = first; this.").Append(board.fields[1].symbol).Append(" = second; }\n    }\n");
            }
            text.Append("    public static class Boards {\n");
            foreach (var board in input.boards) {
                var type = board.fields.Count is 1 ? "long" : board.scoreType;
                var encode = board.fields.Count is 1 ? "value" : "value." + board.fields[0].symbol + ", value." + board.fields[1].symbol;
                var decode = board.fields.Count is 1 ? "values[0]" : "new " + type + "(values[0], values[1])";
                text.Append("        public static readonly global::RiseOn.Leaderboard.BoardKey<").Append(type).Append("> ").Append(board.symbol).Append(" = global::RiseOn.Leaderboard.BoardKey<").Append(type).Append(">.FromCatalog(\"").Append(board.guid).Append("\", \"").Append(board.DefinitionVersion).Append("\", value => new long[] { ").Append(encode).Append(" }, values => ").Append(decode).Append(");\n");
            }
            return text.Append("    }\n}\n#endif").ToString().Replace("\n", "\r\n");
        }
        internal static void ExportAndroid(LeaderboardSettings settings) {
            Validate(settings);
            Resolve(settings);
            var text = new StringBuilder("// Generated explicitly from RiseOn Leaderboard local mappings.\npublic static class RiseOnLeaderboardIds {\n");
            foreach (var board in settings.boards.Where(row => string.IsNullOrEmpty(row.androidSourceGuid) && !string.IsNullOrEmpty(row.androidId)).OrderBy(row => row.guid, StringComparer.Ordinal))
                text.Append("    public const string ").Append(board.symbol).Append(" = \"").Append(board.androidId.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "\\r").Replace("\n", "\\n").Replace("\t", "\\t").Replace("\0", "\\0").Replace("\u2028", "\\u2028").Replace("\u2029", "\\u2029")).Append("\";\n");
            var bytes = new UTF8Encoding(true).GetPreamble().Concat(Encoding.UTF8.GetBytes(text.Append('}').ToString().Replace("\n", "\r\n"))).ToArray();
            const string path = "Assets/RiseOn/Leaderboard/Generated/RiseOnLeaderboardIds.cs";
            Directory.CreateDirectory(Path.GetDirectoryName(path)); File.WriteAllBytes(path + ".tmp", bytes);
            try { if (File.Exists(path)) File.Replace(path + ".tmp", path, null); else File.Move(path + ".tmp", path); }
            finally { if (File.Exists(path + ".tmp")) File.Delete(path + ".tmp"); }
            AssetDatabase.Refresh();
        }
    }
}