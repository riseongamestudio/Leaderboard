using System;
using System.Linq;
using System.Collections.Generic;
using RiseOn.Core.Editor;
using Sirenix.OdinInspector;
using Sirenix.OdinInspector.Editor;
using UnityEditor;
using UnityEngine;
namespace RiseOn.Leaderboard.Editor {
    // Only cache page presentation. Build and CLI validation always read the current catalog.
    internal sealed class LeaderboardPageValidation {
        private LeaderboardSettings owner;
        private BuildTarget target;
        private int revision;
        private List<SettingsIssue> issues;
        internal void Invalidate() { issues = null; owner = null; }
        internal List<SettingsIssue> ForDraw(LeaderboardSettings settings, BuildTarget platform) {
            var dirty = settings == null ? 0 : EditorUtility.GetDirtyCount(settings);
            if (issues != null && ReferenceEquals(settings, owner) && target == platform && dirty == revision)
                return issues;
            var next = LeaderboardArtifacts.Issues(platform, settings, false);
            owner = settings; target = platform; revision = dirty;
            return issues = next;
        }
    }

    internal sealed class LeaderboardSettingsProvider : SettingsProvider {
        private readonly SectionRows boardRows = new();
        private readonly Dictionary<BoardDefinition, SectionRows> fieldRows = new();
        private readonly HashSet<InspectorProperty> restored = new();
        private PropertyTree tree;
        private LeaderboardSettings drawn;
        private CodeRename.Plan preview;
        private string previewSignature, message, error;
        internal string Message => message;
        internal string Error => error;
        private readonly LeaderboardPageValidation validation = new();
        internal void Changed() { message = error = null; validation.Invalidate(); }
        internal LeaderboardSettingsProvider() : base(LeaderboardActions.SettingsPath, SettingsScope.Project) { label = "Leaderboard"; }
        [SettingsProvider] private static SettingsProvider Create() { return new LeaderboardSettingsProvider(); }
        [MenuItem("RiseOn/Leaderboard", priority = 1000)] internal static void Open() { SettingsService.OpenProjectSettings(LeaderboardActions.SettingsPath); }
        internal static bool HasUnapplied(LeaderboardSettings settings) {
            return settings != null && (string.IsNullOrEmpty(settings.appliedDraft) ? settings.boards.Count > 0 : settings.appliedDraft != JsonUtility.ToJson(new LeaderboardArtifacts.CatalogInput { boards = settings.boards }));
        }
        public override void OnActivate(string searchContext, UnityEngine.UIElements.VisualElement rootElement) {
            validation.Invalidate();
            Undo.undoRedoPerformed += Changed;
            LeaderboardArtifacts.Changed += validation.Invalidate;
            EditorApplication.projectChanged += validation.Invalidate;
        }
        public override void OnDeactivate() {
            Undo.undoRedoPerformed -= Changed;
            LeaderboardArtifacts.Changed -= validation.Invalidate;
            EditorApplication.projectChanged -= validation.Invalidate;
            validation.Invalidate();
            tree?.Dispose(); tree = null; fieldRows.Clear(); restored.Clear();
            var settings = LeaderboardSettings.Load(); if (!HasUnapplied(settings)) return;
            if (EditorUtility.DisplayDialog("Unapplied Leaderboard catalog", "Choose " + LeaderboardActions.ApplyCatalog + " to write the catalog, or " + LeaderboardActions.DiscardCatalog + " to drop catalog edits and reverse the pending source rename? Boot settings and previously applied outputs are retained.", LeaderboardActions.ApplyCatalog, LeaderboardActions.DiscardCatalog)) Run(() => LeaderboardArtifacts.Apply(settings));
            else Run(() => Revert(settings));
        }
        public override void OnGUI(string searchContext) {
            using (SettingsPage.Begin()) {
                var settings = LeaderboardSettings.Load();
                foreach (var issue in validation.ForDraw(settings, EditorUserBuildSettings.activeBuildTarget)) issue.Draw();
                if (error != null) EditorGUILayout.HelpBox(error, MessageType.Error);
                if (message != null) EditorGUILayout.HelpBox(message, MessageType.Info);
                if (settings == null) return;
                if (tree == null || drawn != settings) { tree?.Dispose(); drawn = settings; tree = PropertyTree.Create(settings); fieldRows.Clear(); restored.Clear(); }
                tree.UpdateTree();
                using (var section = Section.Foldout("Leaderboard.Boards", "Boards", "Configure platform IDs and immutable integer score definitions. Native UI displays the encoded score.", buttons: 1, padded: false, onFold: (open, recursive) => {
                    if (!recursive) return;
                    foreach (var row in settings.boards) SessionState.SetBool("Leaderboard.Board." + row.guid, open);
                    foreach (var property in tree.GetPropertyAtPath(nameof(LeaderboardSettings.boards)).Children) { RestoreFields(property); Section.SetExpandedRecursively(property, open); }
                }, showArrow: settings.boards.Count > 0)) {
                    if (section.Button(0, SdfIconType.Plus, "Add board")) { tree.ApplyChanges(); Undo.RecordObject(settings, "Add board"); var n = 1; while (settings.boards.Any(row => row.symbol == "Board" + n)) n++; settings.boards.Add(new BoardDefinition { symbol = "Board" + n, scoreType = "Board" + n + "Score" }); Changed(); Save(settings); tree.UpdateTree(); }
                    if (section.Open) {
                        if (settings.boards.Count is 0) EditorGUILayout.HelpBox("No boards. An empty catalog is valid; Add does not invent console IDs.", MessageType.Info);
                        boardRows.Draw(settings.boards.Count, i => {
                            var row = settings.boards[i];
                            var property = tree.GetPropertyAtPath(nameof(LeaderboardSettings.boards)).Children[i];
                            using (var item = Section.NamedFoldout("Leaderboard.Board." + row.guid, row.symbol, out var renamed, "GUID and score definition survive a board-key rename.", onFold: (open, recursive) => { if (recursive) { RestoreFields(property); Section.SetExpandedRecursively(property, open); } }, listItem: true)) {
                                if (renamed != null) {
                                    tree.ApplyChanges();
                                    Undo.RecordObject(settings, "Rename leaderboard");
                                    row.symbol = renamed;
                                    Changed(); Save(settings); tree.UpdateTree();
                                }
                                if (item.Open) {
                                    EditorGUILayout.SelectableLabel(row.guid, EditorStyles.miniLabel, GUILayout.Height(18));
                                    EditorGUI.BeginChangeCheck();
                                    if (row.fields.Count is 2) property.Children[nameof(BoardDefinition.scoreType)].Draw(new GUIContent("Score type"));
                                    property.Children[nameof(BoardDefinition.direction)].Draw(new GUIContent("Console sort"));
                                    DrawScoreFields(settings, row, property.Children[nameof(BoardDefinition.fields)]);
                                    if (string.IsNullOrEmpty(row.androidSourceGuid)) property.Children[nameof(BoardDefinition.androidId)].Draw(new GUIContent("Android ID"));
                                    var source = string.IsNullOrEmpty(row.androidSourceGuid) ? null :
                                        AssetDatabase.LoadAssetAtPath<MonoScript>(AssetDatabase.GUIDToAssetPath(row.androidSourceGuid));
                                    var nextSource = (MonoScript)EditorGUILayout.ObjectField(new GUIContent("ID source", "Linking replaces the local Android ID. Unlinking leaves the ID empty."), source, typeof(MonoScript), false);
                                    if (nextSource != source) { Undo.RecordObject(settings, "Relink ID source"); row.androidSourceGuid = nextSource == null ? null : AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(nextSource)); row.androidId = null; }
                                    if (!string.IsNullOrEmpty(row.androidSourceGuid)) property.Children[nameof(BoardDefinition.androidSourceSymbol)].Draw(new GUIContent("Constant"));
                                    property.Children[nameof(BoardDefinition.iosId)].Draw(new GUIContent("iOS ID"));
                                    property.Children[nameof(BoardDefinition.iosType)].Draw(new GUIContent("iOS type"));
                                    if (EditorGUI.EndChangeCheck()) { tree.ApplyChanges(); Changed(); Save(settings); }
                                }
                            }
                        }, "No boards", move: (from, to) => {
                            tree.ApplyChanges(); Undo.RecordObject(settings, "Reorder boards"); Move(settings.boards, from, to); Changed(); Save(settings); tree.UpdateTree();
                        }, remove: index => Run(() => { Remove(settings, index); Changed(); tree.UpdateTree(); }), removeTooltip: "List usages before deleting", marksFirstRow: true);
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
                using (var section = Section.Foldout("Leaderboard.Boot", "Bootstrap", "Add LeaderboardSdk.Boot once. Requires AuthSdk.Boot; LocalOnly leaves the adapter ready.")) {
                    if (section.Open) { if (GUILayout.Button("Open Bootstrap")) SettingsService.OpenProjectSettings("Project/RiseOn/Bootstrap"); }
                }
                LeaderboardSimulation.DrawSettings();
            }

            static (string From, string To)[] Renames(LeaderboardSettings settings) { return settings.boards.Where(row => !string.IsNullOrEmpty(row.appliedSymbol) && row.appliedSymbol != row.symbol).Select(row => (row.appliedSymbol, row.symbol)).ToArray(); }

            static void Remove(LeaderboardSettings settings, int index) {
                var row = settings.boards[index];
                var paths = string.IsNullOrEmpty(row.appliedSymbol) ? Array.Empty<string>() : LeaderboardRename.Preview(Keys(), new[] { (row.appliedSymbol, "DeletedBoard_" + row.guid) }).Paths.ToArray();
                if (paths.Length > 0) throw new InvalidOperationException("Remove these board usages before deleting:\n" + string.Join("\n", paths));
                if (!EditorUtility.DisplayDialog("Delete board", "Remove the local catalog row? Platform scores and console resources are retained.", "Delete", "Cancel")) return;
                Undo.RecordObject(settings, "Delete board"); settings.boards.RemoveAt(index); Save(settings);
            }
        }
        // Use the shared renderer for disabled handling, row geometry, dragging and alternating backgrounds.
        private void RestoreFields(InspectorProperty board) {
            var fields = board.Children[nameof(BoardDefinition.fields)];
            if (restored.Add(fields)) Section.Restore(fields);
            foreach (var field in fields.Children) if (restored.Add(field)) Section.Restore(field);
        }
        private void DrawScoreFields(LeaderboardSettings settings, BoardDefinition board, InspectorProperty property) {
            RestoreFields(property.Parent);
            if (!fieldRows.TryGetValue(board, out var rows)) fieldRows.Add(board, rows = new SectionRows());
            using var section = Section.Foldout(property, "Score fields", "Field order defines the encoded score. Bounds, units and sort changes need a new board/resource.", buttons: 1, padded: false, showArrow: board.fields.Count > 0);
            if (section.Button(0, SdfIconType.Plus, "Add score field")) {
                EditFields(settings, () => board.fields.Add(new ScoreField()));
                Section.SetExpandedRecursively(property, true);
            }
            if (!section.Open) return;
            rows.Draw(board.fields.Count, i => {
                var field = board.fields[i]; var child = property.Children[i];
                using var item = Section.Foldout(child, field.symbol, "Score definition; field order is significant.", titleField: child.Children[nameof(ScoreField.symbol)], listItem: true);
                var current = Event.current;
                if (GUI.enabled && current.type == EventType.ContextClick && item.Bar.Contains(current.mousePosition)) {
                    var menu = new GenericMenu();
                    menu.AddItem(new GUIContent("Duplicate"), false, () => {
                        // A context menu can outlive its row, Undo or page. Never mutate a stale target.
                        if (tree == null || drawn != settings || !settings.boards.Contains(board) || !board.fields.Contains(field)) return;
                        EditFields(settings, () => board.fields.Insert(board.fields.IndexOf(field) + 1, CopyField(field)));
                        Section.SetExpandedRecursively(property, true);
                    });
                    menu.ShowAsContext(); current.Use();
                }
                if (!item.Open) return;
                child.Children[nameof(ScoreField.unit)].Draw(new GUIContent("Unit"));
                child.Children[nameof(ScoreField.min)].Draw(new GUIContent("Min"));
                child.Children[nameof(ScoreField.max)].Draw(new GUIContent("Max"));
                child.Children[nameof(ScoreField.direction)].Draw(new GUIContent("Direction"));
            }, "No score fields. A board needs one or two fields before applying.",
                move: (from, to) => EditFields(settings, () => Move(board.fields, from, to)),
                remove: index => EditFields(settings, () => board.fields.RemoveAt(index)), removeTooltip: "Remove score field", marksFirstRow: true);
        }
        private void EditFields(LeaderboardSettings settings, Action edit) {
            if (!GUI.enabled) return;
            // Flush pending Odin edits before direct list mutation, retaining Undo and save ownership.
            tree.ApplyChanges(); Undo.RecordObject(settings, "Edit score fields"); edit(); Changed(); Save(settings); tree.UpdateTree();
        }
        internal static void Move<T>(List<T> list, int from, int to) {
            var item = list[from]; list.RemoveAt(from); list.Insert(to, item);
        }
        internal static ScoreField CopyField(ScoreField field) {
            return new ScoreField { symbol = field.symbol, unit = field.unit, min = field.min, max = field.max, direction = field.direction };
        }
        internal static void Refactor(LeaderboardSettings settings, CodeRename.Plan plan) {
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

        private static void Save(LeaderboardSettings settings) { EditorUtility.SetDirty(settings); DeferredSave.Request(settings); }
    }
}