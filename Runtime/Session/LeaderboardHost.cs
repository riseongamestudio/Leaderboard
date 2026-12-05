using UnityEngine;
namespace RiseOn.Leaderboard {
    internal sealed class LeaderboardHost : MonoBehaviour {
        private void Update() { LeaderboardSdk.Tick(); }
        private void OnDestroy() { LeaderboardSdk.Destroyed(this); }
        private void OnApplicationQuit() { LeaderboardSdk.Shutdown(); }
    }
}