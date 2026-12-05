using System;
using System.Collections.Generic;
using RiseOn.Auth;
namespace RiseOn.Leaderboard {
    public enum BoardScope { Global, Friends }
    public enum BoardTimeSpan { Daily, Weekly, AllTime }
    internal enum ScoreDirection { Higher, Lower }
    internal enum IOSBoardType { Classic, Recurring }
    [Flags] public enum BoardRowFlags { None = 0, InvalidScoreEncoding = 1, InvalidMetadata = 2 }
    public sealed class BoardEntry<TScore> {
        public AuthPlayer Player { get; }
        public long? Rank { get; }
        public long RawScore { get; }
        private readonly TScore score;
        public TScore Score => (Flags & BoardRowFlags.InvalidScoreEncoding) is not BoardRowFlags.None ? throw new InvalidOperationException("This row has no decoded score. Inspect Flags and RawScore.") : score;
        public int? Metadata { get; }
        public BoardRowFlags Flags { get; }
        internal BoardEntry(AuthPlayer player, long? rank, long rawScore, TScore score, int? metadata, BoardRowFlags flags) { Player = player; Rank = rank; RawScore = rawScore; this.score = score; Metadata = metadata; Flags = flags; }
    }
    public sealed class BoardPage<TScore> {
        public IReadOnlyList<BoardEntry<TScore>> Entries { get; }
        public BoardEntry<TScore> OwnEntry { get; }
        public BoardCursor<TScore> Next { get; }
        public string Source { get; }
        public bool? IsStale { get; }
        internal BoardPage(BoardEntry<TScore>[] entries, BoardEntry<TScore> ownEntry, BoardCursor<TScore> next, string source, bool? stale) { Entries = Array.AsReadOnly(entries); OwnEntry = ownEntry; Next = next; Source = source; IsStale = stale; }
    }
    public sealed class BoardCursor<TScore> {
        internal readonly BoardKey<TScore> key;
        internal readonly BoardQuery query;
        internal readonly object continuation;
        internal readonly string occurrence;
        internal readonly long generation, epoch, queryVersion, friendsVersion;
        internal readonly AuthPlatform platform;
        internal readonly DateTimeOffset created;
        internal bool busy;
        internal BoardCursor(BoardKey<TScore> key, BoardQuery query, NativePage page, long epoch, long queryVersion, long friendsVersion) {
            this.key = key; this.query = query; continuation = page.next; occurrence = page.occurrence; generation = AuthSdk.State.Generation;
            platform = AuthSdk.State.Platform; this.epoch = epoch; this.queryVersion = queryVersion; this.friendsVersion = friendsVersion; created = DateTimeOffset.UtcNow;
        }
    }
}