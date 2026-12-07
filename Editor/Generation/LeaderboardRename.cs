using System;
using System.Collections.Generic;
using System.IO;
using RiseOn.Utils.Editor;

namespace RiseOn.Leaderboard.Editor {
    internal static class LeaderboardRename {
        private const string InversePath = "Library/RiseOn/LeaderboardRename/inverse.json";

        internal static CodeRename.Plan Preview(Type type, IReadOnlyCollection<(string From, string To)> renames) {
            RequireResolved();
            return CodeRename.Preview(type, renames);
        }
        internal static void Apply(CodeRename.Plan plan) {
            RequireResolved();
            CodeRename.Apply(plan, InversePath);
        }
        internal static void Revert(IReadOnlyCollection<(string From, string To)> renames) {
            if (!File.Exists(InversePath)) throw new InvalidOperationException("The pending refactor inverse is missing. Choose " + LeaderboardActions.ApplyCatalog + " for the refactored names before previewing a reverse rename.");
            CodeRename.Revert(InversePath, renames);
        }
        internal static void Accept() {
            CodeRename.Accept(InversePath);
        }
        private static void RequireResolved() {
            if (File.Exists(InversePath)) throw new InvalidOperationException("Choose " + LeaderboardActions.ApplyCatalog + " or " + LeaderboardActions.DiscardCatalog + " before previewing another rename.");
        }
    }
}