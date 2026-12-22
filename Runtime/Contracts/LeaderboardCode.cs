using System;
using RiseOn.Core;

namespace RiseOn.Leaderboard {
    public enum LeaderboardCode { NotInitialized, Success, Presented, Closed, Granted, NotAuthenticated, Unsupported, Canceled, Unavailable, Busy, StaleCursor, InvalidScore, InvalidMetadata, UnknownOutcome, ConsentRequired, Denied, Restricted, Unranked, OwnerChanged, InvalidArgument, Configuration }

    internal static class LeaderboardFailure {
        internal static Result<LeaderboardCode> Success(LeaderboardCode code = LeaderboardCode.Success) => Result<LeaderboardCode>.Success(code);

        internal static Result<LeaderboardCode> Of(LeaderboardCode code, string operation, string message = null, string vendorDomain = null, string vendorCode = null, Exception exception = null) =>
            Result<LeaderboardCode>.Failure(code, Error(code, operation, message, vendorDomain, vendorCode, exception));

        internal static Result<T, LeaderboardCode> Of<T>(LeaderboardCode code, string operation, string message = null, string vendorDomain = null, string vendorCode = null, Exception exception = null) =>
            Result<T, LeaderboardCode>.Failure(code, Error(code, operation, message, vendorDomain, vendorCode, exception));

        private static ResultError Error(LeaderboardCode code, string operation, string message, string vendorDomain, string vendorCode, Exception exception) {
            return new(operation, string.IsNullOrWhiteSpace(message) ? Describe(code) : message,
                string.IsNullOrEmpty(vendorDomain) ? null : vendorDomain, string.IsNullOrEmpty(vendorCode) ? null : vendorCode, exception);

            static string Describe(LeaderboardCode code) => code switch {
                LeaderboardCode.NotInitialized => "Leaderboard has not started. Check the Leaderboard step in the boot profile and BootstrapSdk.Report.",
                LeaderboardCode.NotAuthenticated => "No player is signed in. Call AuthSdk.ConnectAsync first.",
                LeaderboardCode.Unsupported => "This platform does not support this leaderboard operation.",
                LeaderboardCode.Canceled => "The player or the platform canceled the request.",
                LeaderboardCode.Busy => "Another request for this board or screen is running. Wait for it to finish.",
                LeaderboardCode.StaleCursor => "This cursor belongs to an older query. Load the first page again.",
                LeaderboardCode.InvalidScore => "The score is outside the board's field range.",
                LeaderboardCode.InvalidMetadata => "Metadata must be a positive number.",
                LeaderboardCode.InvalidArgument => "An argument is missing or out of range.",
                LeaderboardCode.UnknownOutcome => "The platform did not confirm the submit. Load the board to see whether it arrived.",
                LeaderboardCode.ConsentRequired => "The player has not granted friends access. Call LeaderboardSdk.RequestFriendsAccessAsync.",
                LeaderboardCode.Denied => "The player denied friends access.",
                LeaderboardCode.Restricted => "Friends access is restricted for this account.",
                LeaderboardCode.Unranked => "The player has no score on this board yet. Submit one first.",
                LeaderboardCode.OwnerChanged => "The signed-in player changed during the call. Retry for the current player.",
                LeaderboardCode.Configuration => "Leaderboard is not configured. Check Project Settings > RiseOn > Leaderboard.",
                _ => "The platform could not complete the request. Retry later."
            };
        }
    }
}