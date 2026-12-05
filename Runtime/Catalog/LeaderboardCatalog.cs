using System.Collections.Generic;
using UnityEngine;
namespace RiseOn.Leaderboard {
    internal sealed class LeaderboardCatalog : ScriptableObject {
        [SerializeField] internal List<BoardDefinition> boards = new();
        [SerializeField] internal string fingerprint;
    }
}