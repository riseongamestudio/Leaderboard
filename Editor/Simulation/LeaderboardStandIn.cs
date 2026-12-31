using System.Globalization;
using RiseOn.Platform.Platforms.Editor;
using UnityEngine;
using UnityEngine.UIElements;

namespace RiseOn.Leaderboard.Editor {
    internal sealed class LeaderboardStandIn : PlatformStandIn {
        private readonly BoardDefinition board;
        private readonly BoardQuery query;
        private readonly NativePage page;
        internal bool Canceled { get; private set; }
        internal LeaderboardStandIn(BoardDefinition board, BoardQuery query, NativePage page) {
            this.board = board;
            this.query = query;
            this.page = page;
        }
        protected override Place Position => Look.IsIOS ? Place.Sheet : Place.Full;
        protected override void Back() { Close(); }
        internal void Dismiss() { Canceled = true; Close(); }

        protected override VisualElement Draw() {
            var brand = Text(Look.IsIOS ? "Game Center" : "Play Games", 17, Look.Muted);
            brand.style.flexGrow = 1;
            var done = Button(Look.IsIOS ? "Done" : "Close", 17, Look.Accent, Color.clear, 44, 0, Close);
            Pad(done, 12, 0);
            var bar = Row(brand, done);
            Pad(bar, 20, 8);
            var title = Text(board.symbol, 26, Look.Ink, true);
            Pad(title, 24, 12);
            var scope = Text(query.scope is BoardScope.Friends ? "Friends" : "Everyone", 16, Look.Accent, true);
            var time = Text(query.timeSpan switch { BoardTimeSpan.Daily => "Today", BoardTimeSpan.Weekly => "This week", _ => "All time" }, 16, Look.Muted);
            var filters = Row(scope, time);
            filters.style.justifyContent = Justify.SpaceBetween;
            Pad(filters, 24, 12);
            var rows = new ScrollView();
            rows.style.flexGrow = 1;
            foreach (var row in page.rows) rows.Add(Score(row));
            var content = Column(bar, Line(Look.Rule), title, filters, Line(Look.Rule), rows);
            content.style.flexGrow = 1;
            content.style.flexShrink = 1;
            if (page.own != null) { content.Add(Line(Look.Rule)); content.Add(Score(page.own)); }
            return content;
        }

        private VisualElement Score(NativeRow row) {
            var rank = Text(row.rank?.ToString(CultureInfo.InvariantCulture) ?? "\u2014", 16, Look.Muted);
            rank.style.width = 36;
            rank.style.flexShrink = 0;
            var name = Text(row.player?.DisplayName ?? "", 17, Look.Ink);
            name.style.flexGrow = 1;
            name.style.flexShrink = 1;
            var score = Text(row.score.ToString(CultureInfo.InvariantCulture), 16, Look.Ink);
            score.style.marginLeft = 12;
            var item = Row(rank, name, score);
            item.style.minHeight = 60;
            Pad(item, 24, 10);
            return item;
        }
    }
}