using System.Collections.Generic;
using RiseOn.Bootstrapper;
using System;
using UnityEngine;
namespace RiseOn.Leaderboard {
    internal sealed class LeaderboardSettings : ScriptableObject {
        [SerializeField] internal List<BoardDefinition> boards = new();
        [SerializeField] internal BootStepSettings boot = LeaderboardBootStep.Defaults();
        [SerializeField, HideInInspector] internal string fingerprint;
        [SerializeField, HideInInspector] internal string appliedDraft;
        [SerializeField, HideInInspector] internal List<AppliedBoardDefinition> applied = new();
        internal static LeaderboardSettings Load() { return Resources.Load<LeaderboardSettings>("RiseOnLeaderboardSettings"); }
    }
    [Serializable] internal sealed class AppliedBoardDefinition {
        [SerializeField] internal string guid, version;
        [SerializeField] internal List<string> androidIds = new(), iosIds = new();
    }
}