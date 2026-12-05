using System;
using System.Threading;
using RiseOn.Auth;
using RiseOn.Leaderboard;
using UnityEngine;
public sealed class LeaderboardNativeProbe : MonoBehaviour {
    private async void Start() {
        try {
            Debug.Log("LB_NATIVE_START");
            var auth = await AuthSdk.Boot.ExecuteAsync(null, CancellationToken.None);
            var boot = await LeaderboardSdk.Boot.ExecuteAsync(null, CancellationToken.None);
            var load = await LeaderboardSdk.LoadTopAsync<long>(null, 1);
            var submit = await LeaderboardSdk.SubmitAsync<long>(null, 1);
            var show = await LeaderboardSdk.ShowAsync(null);
            var consent = await LeaderboardSdk.RequestFriendsAccessAsync();
            Debug.Log($"LB_NATIVE_READY Auth={AuthSdk.State.Status} AuthBoot={auth.Outcome} Boot={boot.Outcome} Load={load.Code} Submit={submit.Code} Show={show.Code} Consent={consent.Code}");
        } catch (Exception error) { Debug.LogException(error); }
    }
}