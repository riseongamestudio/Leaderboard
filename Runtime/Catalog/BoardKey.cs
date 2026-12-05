using System;
namespace RiseOn.Leaderboard {
    public abstract class BoardKey {
        public Guid Id { get; }
        public string DefinitionVersion { get; }
        private protected BoardKey(string guid, string definitionVersion) { Id = Guid.ParseExact(guid, "N"); DefinitionVersion = definitionVersion ?? throw new ArgumentNullException(nameof(definitionVersion)); }
    }
    public sealed class BoardKey<TScore> : BoardKey {
        internal readonly Func<TScore, long[]> encode;
        internal readonly Func<long[], TScore> decode;
        private BoardKey(string guid, string version, Func<TScore, long[]> encode, Func<long[], TScore> decode) : base(guid, version) { this.encode = encode; this.decode = decode; }
        /// <summary>Called by generated catalogs. Game code uses the generated Boards members.</summary>
        public static BoardKey<TScore> FromCatalog(string guid, string version, Func<TScore, long[]> encode, Func<long[], TScore> decode) {
            return new(guid, version, encode ?? throw new ArgumentNullException(nameof(encode)), decode ?? throw new ArgumentNullException(nameof(decode)));
        }
    }
}