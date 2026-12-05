#if UNITY_EDITOR || DEBUG_TOOLS
using System;
using System.Linq;
using static RiseOn.Leaderboard.LeaderboardSdk;
using RiseOn.Auth;
using RiseOn.Debug;
using UnityEngine;
using UnityEngine.UIElements;
namespace RiseOn.Leaderboard {
    internal static partial class LeaderboardCommands {
        [DebugElement("Leaderboard / Platform boards")]
        private static VisualElement DebugBoards() {
            var root = new VisualElement(); var state = new Label(); root.Add(state);
            var definitions = Resources.Load<LeaderboardCatalog>("RiseOnLeaderboardCatalog");
            if (definitions == null || definitions.boards.Count is 0) { state.text = "No applied boards. Open Project Settings > RiseOn > Leaderboard."; return root; }
            var boards = new DropdownField("Board", definitions.boards.Select(board => board.symbol).ToList(), 0); root.Add(boards);
            var scope = new EnumField("Scope", BoardScope.Global); root.Add(scope);
            var time = new EnumField("Time span", BoardTimeSpan.AllTime); root.Add(time);
            var count = new IntegerField("Count (1–25)"); root.Add(count);
            var first = new LongField("First score field"); var second = new LongField("Second score field"); root.Add(first); root.Add(second);
            var hasMetadata = new Toggle("Include metadata"); var metadata = new IntegerField("Metadata (positive)"); root.Add(hasMetadata); root.Add(metadata);
            var confirm = new Toggle("I confirm submitting to this signed-in account"); root.Add(confirm);
            var output = new Label(); output.style.whiteSpace = WhiteSpace.Normal; root.Add(output);
            BoardCursor<long[]> next = null;
            void Refresh() {
                var definition = definitions.boards[boards.index]; first.label = definition.fields[0].symbol + " (" + definition.fields[0].unit + ")";
                second.style.display = definition.fields.Count is 2 ? DisplayStyle.Flex : DisplayStyle.None;
                if (definition.fields.Count is 2) second.label = definition.fields[1].symbol + " (" + definition.fields[1].unit + ")";
                metadata.style.display = hasMetadata.value ? DisplayStyle.Flex : DisplayStyle.None;
                confirm.value = false; next = null; state.text = $"{AuthSdk.State.Platform} · {AuthSdk.State.Status} · generation {AuthSdk.State.Generation} · initialized {IsInitialized}";
            }
            BoardKey<long[]> Key() { var definition = definitions.boards[boards.index]; return BoardKey<long[]>.FromCatalog(definition.guid, definition.DefinitionVersion, values => values, values => values); }
            void Page(Result<BoardPage<long[]>> result) {
                output.text = result.Status.ToString(); next = result.Value?.Next;
                if (result.Value != null) foreach (var row in result.Value.Entries) output.text += $"\nRank {row.Rank?.ToString() ?? "unknown"} · raw {row.RawScore} · metadata {row.Metadata?.ToString() ?? "none"} · {row.Flags}";
            }
            root.Add(new Button(async () => Page(await LoadTopAsync(Key(), count.value, (BoardScope)scope.value, (BoardTimeSpan)time.value))) { text = "Load top" });
            root.Add(new Button(async () => Page(await LoadAroundMeAsync(Key(), count.value, (BoardScope)scope.value, (BoardTimeSpan)time.value))) { text = "Load around me" });
            root.Add(new Button(async () => { if (next != null) Page(await LoadMoreAsync(next)); else output.text = "No next page."; }) { text = "Load next" });
            root.Add(new Button(async () => output.text = (await ShowAsync(Key(), (BoardScope)scope.value, (BoardTimeSpan)time.value)).ToString()) { text = "Show platform UI" });
            root.Add(new Button(async () => output.text = (await RequestFriendsAccessAsync()).ToString()) { text = "Request Friends access" });
            root.Add(new Button(async () => {
                if (!confirm.value) { output.text = "Confirm the current account before submitting a test score."; return; }
                confirm.value = false; var definition = definitions.boards[boards.index];
                output.text = (await SubmitAsync(Key(), definition.fields.Count is 1 ? new[] { first.value } : new[] { first.value, second.value }, hasMetadata.value ? metadata.value : null)).ToString();
            }) { text = "Submit test score" });
            boards.RegisterValueChangedCallback(_ => Refresh()); scope.RegisterValueChangedCallback(_ => Refresh()); time.RegisterValueChangedCallback(_ => Refresh()); hasMetadata.RegisterValueChangedCallback(_ => { metadata.style.display = hasMetadata.value ? DisplayStyle.Flex : DisplayStyle.None; });
            IDisposable auth = null, invalidation = null;
            root.RegisterCallback<AttachToPanelEvent>(_ => { auth = AuthSdk.ObserveState(_ => Refresh()); invalidation = ObserveInvalidated(Refresh); });
            root.RegisterCallback<DetachFromPanelEvent>(_ => { auth?.Dispose(); invalidation?.Dispose(); }); Refresh(); return root;
        }
    }
}
#endif