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
        protected override Color Background => Look.IsIOS ? new Color(.24f, .29f, .47f, .9f) : Color.white;
        protected override void Back() { Close(); }
        internal void Dismiss() { Canceled = true; Close(); }

        protected override VisualElement Draw() {
            var content = Column();
            var ink = Look.IsIOS ? Color.white : (Color) new Color32(0x20, 0x21, 0x24, 255);
            if (Look.IsIOS) content.Add(GameCenterHeading(board.symbol, Close));
            else {
                var back = IconButton(new StandInIcon(StandInIcon.Mark.Back, 22, ink), Close);
                var bar = Row(back);
                Pad(bar, 8, 0);
                var crown = new VisualElement();
                crown.style.width = crown.style.height = 42;
                crown.generateVisualContent += context => {
                    var p = context.painter2D;
                    p.fillColor = Color.white;
                    p.BeginPath(); p.MoveTo(new Vector2(4, 9)); p.LineTo(new Vector2(14, 18));
                    p.LineTo(new Vector2(21, 3)); p.LineTo(new Vector2(28, 18)); p.LineTo(new Vector2(38, 9));
                    p.LineTo(new Vector2(33, 32)); p.LineTo(new Vector2(9, 32)); p.ClosePath(); p.Fill();
                    p.strokeColor = Color.white; p.lineWidth = 3;
                    p.BeginPath(); p.MoveTo(new Vector2(9, 37)); p.LineTo(new Vector2(33, 37)); p.Stroke();
                };
                var emblem = Column(crown);
                emblem.style.width = emblem.style.height = 72;
                emblem.style.alignItems = Align.Center;
                emblem.style.justifyContent = Justify.Center;
                emblem.style.backgroundColor = (Color) new Color32(0x00, 0x80, 0x60, 255);
                emblem.style.alignSelf = Align.Center;
                Round(emblem, 36, 36);
                var title = Text(board.symbol, 28, ink);
                GoogleTypeface(title, true);
                title.style.unityTextAlign = TextAnchor.MiddleCenter;
                title.style.marginTop = 24;
                content.Add(bar);
                content.Add(emblem);
                content.Add(title);
            }
            var scope = Text(query.scope is BoardScope.Friends ? "Friends" : Look.IsIOS ? "Global" : "All", 16, ink, Look.IsIOS);
            var time = Text(query.timeSpan switch { BoardTimeSpan.Daily => "Today", BoardTimeSpan.Weekly => "This week", _ => "All time" }, 18, ink);
            var filters = Look.IsIOS ? Row(scope, time) : Row(time, scope);
            filters.style.justifyContent = Justify.SpaceBetween;
            Pad(filters, 24, 18);
            content.Add(filters);
            content.Add(Line(Look.IsIOS ? PlatformLook.Clear(1, .1f, .3f) : new Color(.86f, .87f, .88f)));
            var rows = new ScrollView();
            rows.style.flexGrow = 1;
            foreach (var row in page.rows) rows.Add(Score(row));
            content.Add(rows);
            content.style.flexGrow = content.style.flexShrink = 1;
            if (page.own != null) content.Add(Score(page.own));
            if (!Look.IsIOS) GoogleTypeface(content);
            return content;
        }

        private VisualElement Score(NativeRow row) {
            var ink = Look.IsIOS ? Color.white : (Color) new Color32(0x20, 0x21, 0x24, 255);
            var rank = Text(row.rank?.ToString(CultureInfo.InvariantCulture) ?? "—", Look.IsIOS ? 22 : 16, ink, Look.IsIOS);
            rank.style.width = 36;
            rank.style.flexShrink = 0;
            var name = Text(row.player?.DisplayName ?? "", 17, ink);
            name.style.flexGrow = name.style.flexShrink = 1;
            name.style.marginLeft = 12;
            var score = Text(row.score.ToString(CultureInfo.InvariantCulture), 16, ink);
            score.style.marginLeft = 12;
            var item = Row(rank, PlayerAvatar(row.player?.DisplayName ?? "", 40), name, score);
            item.style.minHeight = 64;
            Pad(item, 24, 10);
            return item;
        }
    }
}