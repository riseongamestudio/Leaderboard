using System;
using System.Collections.Generic;
using NUnit.Framework;
using RiseOn.Leaderboard.Editor;
using UnityEngine;

namespace RiseOn.Leaderboard.Tests {
    public sealed class LeaderboardOwnershipTests {
        static BoardDefinition Board(string symbol = "Points") => new() { guid = "0123456789abcdef0123456789abcdef", symbol = symbol };
        [TestCase("rename")] [TestCase("remove")] [TestCase("definition")]
        public void GeneratedMembersAndScoreDefinitionCannotBeChangedHeadlessly(string edit) {
            var previous = new LeaderboardArtifacts.CatalogInput { boards = new() { Board() } };
            var current = new List<BoardDefinition> { Board() };
            if (edit == "rename") { current[0].symbol = "Renamed"; current[0].appliedSymbol = "Renamed"; }
            if (edit == "remove") current.Clear();
            if (edit == "definition") { current[0].fields[0].max = 100; current[0].appliedDefinition = current[0].DefinitionVersion; }
            Assert.Throws<InvalidOperationException>(() => LeaderboardSetupBackend.RequireStableMembers(previous, current));
        }
        [Test] public void NewBoardAndResourceMappingCanBeAddedWithoutEditingExistingMembers() {
            var old = Board(); var previous = new LeaderboardArtifacts.CatalogInput { boards = new() { old } };
            var current = Board(); current.androidId = "explicit-console-resource";
            Assert.DoesNotThrow(() => LeaderboardSetupBackend.RequireStableMembers(previous, new[] { current, new BoardDefinition { symbol = "NewBoard" } }));
        }
        [Test] public void ExactGeneratedSourceIsOwnedAndEditedCallerSourceIsNeverAccepted() {
            var previous = new LeaderboardArtifacts.CatalogInput { boards = new() { Board() } };
            var code = LeaderboardArtifacts.Code(previous);
            Assert.DoesNotThrow(() => LeaderboardSetupBackend.RequireOwnedSource(previous, code));
            Assert.Throws<InvalidOperationException>(() => LeaderboardSetupBackend.RequireOwnedSource(previous, code + "\r\n// game-owned edit"));
            Assert.Throws<InvalidOperationException>(() => LeaderboardSetupBackend.RequireOwnedSource(previous, "class GameCode {}"));
        }
        [Test, Category("UnityRequired")] public void PreviousDeclarationRejectsUnknownDuplicateMissingAndMalformedMembers() {
            var valid = JsonUtility.ToJson(new LeaderboardArtifacts.CatalogInput { boards = new() { Board() } }, true);
            Assert.That(LeaderboardSetupBackend.ParsePrevious(valid).boards.Count, Is.EqualTo(1));
            foreach (var input in new[] { "{}", "invalid", "{\"boards\":null}", "{\"unknown\":true,\"boards\":[]}", "{\"boards\":[],\"boards\":[]}" })
                Assert.Throws<InvalidOperationException>(() => LeaderboardSetupBackend.ParsePrevious(input), input);
        }
    }
}