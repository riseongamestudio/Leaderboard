using System;
using System.Linq;
using RiseOn.Utils.Editor;
using Sirenix.OdinInspector;
using Sirenix.OdinInspector.Editor;
using UnityEditor;
using UnityEngine;
namespace RiseOn.Leaderboard.Editor {
    internal sealed class LeaderboardSettingsProvider : SettingsProvider {
        private PropertyTree tree;
        private LeaderboardSettings drawn;
        private LeaderboardRename.Plan preview;
        private string previewSignature, message, error;
        internal string Message => message;
        internal string Error => error;
        internal void Changed() { message = error = null; }
        private Vector2 scroll;
        internal LeaderboardSettingsProvider() : base(LeaderboardActions.SettingsPath, SettingsScope.Project) { label = "Leaderboard"; }
        [SettingsProvider] private static SettingsProvider Create() { return new LeaderboardSettingsProvider(); }
        [MenuItem("RiseOn/Leaderboard/Settings")] internal static void Open() { SettingsService.OpenProjectSettings(LeaderboardActions.SettingsPath); }
        internal static bool HasUnapplied(LeaderboardSettings settings) {
            return settings != null && (string.IsNullOrEmpty(settings.appliedDraft) ? settings.boards.Count > 0 : settings.appliedDraft != JsonUtility.ToJson(new LeaderboardArtifacts.CatalogInput { boards = settings.boards }));
        }
        public override void OnActivate(string searchContext, UnityEngine.UIElements.VisualElement rootElement) { Undo.undoRedoPerformed += Changed; }
        public override void OnDeactivate() {
            Undo.undoRedoPerformed -= Changed;
            tree?.Dispose(); tree = null;
            var settings = LeaderboardSettings.Load(); if (!HasUnapplied(settings)) return;
            if (EditorUtility.DisplayDialog("Unapplied Leaderboard catalog", "Choose " + LeaderboardActions.ApplyCatalog + " to write the catalog, or " + LeaderboardActions.DiscardCatalog + " to drop catalog edits and reverse the pending source rename? Boot settings and previously applied outputs are retained.", LeaderboardActions.ApplyCatalog, LeaderboardActions.DiscardCatalog)) Run(() => LeaderboardArtifacts.Apply(settings));
            else Run(() => Revert(settings));
        }
        public override void OnGUI(string searchContext) {
            var labelWidth = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = Mathf.Clamp(EditorGUIUtility.currentViewWidth * .38f, 96, 130);
            scroll = EditorGUILayout.BeginScrollView(scroll);
            try {
                foreach (var issue in LeaderboardArtifacts.Issues(EditorUserBuildSettings.activeBuildTarget)) issue.Draw();
                if (error != null) EditorGUILayout.HelpBox(error, MessageType.Error);
                if (message != null) EditorGUILayout.HelpBox(message, MessageType.Info);
                var settings = LeaderboardSettings.Load(); if (settings == null) return;
                if (tree == null || drawn != settings) { tree?.Dispose(); drawn = settings; tree = PropertyTree.Create(settings); }
                tree.UpdateTree();
                using (var section = Section.Foldout("Leaderboard.Boards", "Boards", "Configure platform IDs and immutable integer score definitions. Native UI displays the encoded score.", buttons: 1, onFold: (open, recursive) => { if (recursive) foreach (var row in settings.boards) SessionState.SetBool("Leaderboard.Board." + row.guid, open); })) {
                    if (section.Button(0, SdfIconType.Plus, "Add board")) { Undo.RecordObject(settings, "Add board"); var n = 1; while (settings.boards.Any(row => row.symbol == "Board" + n)) n++; settings.boards.Add(new BoardDefinition { symbol = "Board" + n, scoreType = "Board" + n + "Score" }); Changed(); Save(settings); }
                    if (section.Open) {
                        if (settings.boards.Count is 0) EditorGUILayout.HelpBox("No boards. An empty catalog is valid; Add does not invent console IDs.", MessageType.Info);
                        for (var i = 0; i < settings.boards.Count; i++) {
                            var row = settings.boards[i]; var index = i;
                            var property = tree.GetPropertyAtPath(nameof(LeaderboardSettings.boards)).Children[i];
                            using (var item = Section.Foldout("Leaderboard.Board." + row.guid, row.symbol, "GUID and score definition survive a board-key rename.", buttons: 1, onFold: (open, recursive) => { if (recursive) Section.SetExpandedRecursively(property, open); })) {
                                if (item.Button(0, SdfIconType.X, "List usages before deleting")) Run(() => Remove(settings, index));
                                if (item.Open) {
                                    EditorGUILayout.SelectableLabel(row.guid, EditorStyles.miniLabel, GUILayout.Height(18));
                                    EditorGUI.BeginChangeCheck();
                                    property.Children[nameof(BoardDefinition.symbol)].Draw(new GUIContent("Key"));
                                    if (row.fields.Count is 2) property.Children[nameof(BoardDefinition.scoreType)].Draw(new GUIContent("Score type"));
                                    property.Children[nameof(BoardDefinition.direction)].Draw(new GUIContent("Console sort"));
                                    property.Children[nameof(BoardDefinition.fields)].Draw(new GUIContent("Score fields"));
                                    if (string.IsNullOrEmpty(row.androidSourceGuid)) property.Children[nameof(BoardDefinition.androidId)].Draw(new GUIContent("Android ID"));
                                    var source = AssetDatabase.LoadAssetAtPath<MonoScript>(AssetDatabase.GUIDToAssetPath(row.androidSourceGuid));
                                    var nextSource = (MonoScript)EditorGUILayout.ObjectField(new GUIContent("ID source", "Linking replaces the local Android ID. Unlinking leaves the ID empty."), source, typeof(MonoScript), false);
                                    if (nextSource != source) { Undo.RecordObject(settings, "Relink ID source"); row.androidSourceGuid = nextSource == null ? null : AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(nextSource)); row.androidId = null; }
                                    if (!string.IsNullOrEmpty(row.androidSourceGuid)) property.Children[nameof(BoardDefinition.androidSourceSymbol)].Draw(new GUIContent("Constant"));
                                    property.Children[nameof(BoardDefinition.iosId)].Draw(new GUIContent("iOS ID"));
                                    property.Children[nameof(BoardDefinition.iosType)].Draw(new GUIContent("iOS type"));
                                    if (EditorGUI.EndChangeCheck()) { tree.ApplyChanges(); Changed(); Save(settings); }
                                }
                            }
                        }
                        EditorGUILayout.HelpBox("Console boards use Best Score. " + LeaderboardActions.ApplyCatalog + " writes typed keys, score structs and a runtime catalog. Score bounds/units/sort changes need a new board/resource.", MessageType.Info);
                        if (Renames(settings).Length > 0 && GUILayout.Button(LeaderboardActions.PreviewRenames)) Run(() => { preview = LeaderboardRename.Preview(Keys(), Renames(settings)); previewSignature = JsonUtility.ToJson(settings); message = preview.Paths.Count is 0 ? "No caller usages need renaming." : string.Join("\n", preview.Paths); });
                        if (preview != null && GUILayout.Button(LeaderboardActions.RefactorUsages)) Run(() => {
                            if (previewSignature != JsonUtility.ToJson(settings)) throw new InvalidOperationException("The rename preview is stale. Choose " + LeaderboardActions.PreviewRenames + " again.");
                            Refactor(settings, preview); preview = null; message = "Usages refactored. " + LeaderboardActions.ApplyCatalog + " regenerates the catalog. " + LeaderboardActions.DiscardCatalog + " reverses the refactoring.";
                        });
                        if (GUILayout.Button(LeaderboardActions.ApplyCatalog)) Run(() => { LeaderboardArtifacts.Apply(settings); preview = null; message = "Catalog applied."; });
                        if (settings.boards.Any(row => string.IsNullOrEmpty(row.androidSourceGuid) && !string.IsNullOrEmpty(row.androidId))) {
                            EditorGUILayout.HelpBox("Export writes Android constants to Assets/RiseOn/Leaderboard/Generated/RiseOnLeaderboardIds.cs from the local mappings. It does not publish console resources.", MessageType.Info);
                            if (GUILayout.Button("Export Android constants")) Run(() => LeaderboardArtifacts.ExportAndroid(settings));
                        }
                        if (GUILayout.Button(LeaderboardActions.DiscardCatalog)) Run(() => {
                            if (EditorUtility.DisplayDialog(LeaderboardActions.DiscardCatalog, "Choose " + LeaderboardActions.DiscardCatalog + " to drop catalog edits and reverse only the pending source rename? Previously applied assets, generated code and Boot settings are retained.", LeaderboardActions.DiscardCatalog, "Keep editing")) { Revert(settings); preview = null; }
                        });
                    }
                }
                using (var section = Section.Foldout("Leaderboard.Boot", "Boot", "Add LeaderboardSdk.Boot once. Requires AuthSdk.Boot; LocalOnly leaves the adapter ready.")) {
                    if (section.Open) { EditorGUI.BeginChangeCheck(); tree.GetPropertyAtPath(nameof(LeaderboardSettings.boot)).Draw(new GUIContent("Boot settings")); if (EditorGUI.EndChangeCheck()) { tree.ApplyChanges(); Changed(); Save(settings); } if (GUILayout.Button("Open boot plan")) SettingsService.OpenProjectSettings("Project/RiseOn/Bootstrapper"); }
                }
                LeaderboardSimulation.DrawSettings();
            } finally { EditorGUILayout.EndScrollView(); EditorGUIUtility.labelWidth = labelWidth; }
        }
        internal static void Refactor(LeaderboardSettings settings, LeaderboardRename.Plan plan) {
            LeaderboardRename.Apply(plan); Undo.RecordObject(settings, LeaderboardActions.RefactorUsages);
            foreach (var board in settings.boards) board.appliedSymbol = board.symbol;
            Save(settings);
        }
        internal static void Revert(LeaderboardSettings settings) {
            if (string.IsNullOrEmpty(settings.appliedDraft)) {
                if (AssetDatabase.LoadAssetAtPath<LeaderboardCatalog>(LeaderboardArtifacts.CatalogPath) != null)
                    throw new InvalidOperationException("Choose " + LeaderboardActions.ApplyCatalog + " once to save its editable snapshot before discarding edits.");
                Undo.RecordObject(settings, LeaderboardActions.DiscardCatalog); settings.boards.Clear(); Save(settings); return;
            }
            var restored = JsonUtility.FromJson<LeaderboardArtifacts.CatalogInput>(settings.appliedDraft).boards;
            var reverse = settings.boards.Select(row => (row, old: restored.SingleOrDefault(other => other.guid == row.guid))).Where(pair => pair.old != null).ToArray();
            var applied = reverse.Where(pair => !string.IsNullOrEmpty(pair.row.appliedSymbol) && pair.row.appliedSymbol != pair.old.symbol).Select(pair => (From: pair.row.appliedSymbol, To: pair.old.symbol)).ToArray();
            if (applied.Length > 0) LeaderboardRename.Revert(applied);
            Undo.RecordObject(settings, LeaderboardActions.DiscardCatalog);
            settings.boards = restored.Select(row => {
                var existing = settings.boards.SingleOrDefault(other => other.guid == row.guid);
                if (existing == null) return row;
                JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(row), existing); return existing;
            }).ToList();
            Save(settings);
        }
        internal void Run(Action action) { Changed(); try { action(); } catch (Exception failure) { message = null; error = failure.Message; UnityEngine.Debug.LogException(failure); } }
        private static Type Keys() { return AppDomain.CurrentDomain.GetAssemblies().Select(assembly => assembly.GetType("RiseOn.Leaderboard.Generated.Boards")).FirstOrDefault(type => type != null) ?? throw new InvalidOperationException("Choose " + LeaderboardActions.ApplyCatalog + " and wait for the generated keys to compile first."); }
        private static (string From, string To)[] Renames(LeaderboardSettings settings) { return settings.boards.Where(row => !string.IsNullOrEmpty(row.appliedSymbol) && row.appliedSymbol != row.symbol).Select(row => (row.appliedSymbol, row.symbol)).ToArray(); }
        private static void Remove(LeaderboardSettings settings, int index) {
            var row = settings.boards[index];
            var paths = string.IsNullOrEmpty(row.appliedSymbol) ? Array.Empty<string>() : LeaderboardRename.Preview(Keys(), new[] { (row.appliedSymbol, "DeletedBoard_" + row.guid) }).Paths.ToArray();
            if (paths.Length > 0) throw new InvalidOperationException("Remove these board usages before deleting:\n" + string.Join("\n", paths));
            if (!EditorUtility.DisplayDialog("Delete board", "Remove the local catalog row? Platform scores and console resources are retained.", "Delete", "Cancel")) return;
            Undo.RecordObject(settings, "Delete board"); settings.boards.RemoveAt(index); Save(settings);
        }
        private static void Save(LeaderboardSettings settings) { EditorUtility.SetDirty(settings); DeferredSave.Request(settings); }
    }
}