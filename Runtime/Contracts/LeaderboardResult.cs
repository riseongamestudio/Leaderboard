using RiseOn.Auth;
namespace RiseOn.Leaderboard {
    public enum LeaderboardCode { NotInitialized, Success, Presented, Closed, Granted, NotAuthenticated, Unsupported, Canceled, Unavailable, Busy, StaleCursor, InvalidScore, InvalidMetadata, UnknownOutcome, ConsentRequired, Denied, Restricted, Unranked, OwnerChanged, InvalidArgument, Configuration }
    public sealed class LeaderboardError {
        public LeaderboardCode Code { get; }
        public string Operation { get; }
        public AuthPlatform Platform { get; }
        public string Message { get; }
        public string VendorDomain { get; }
        public string VendorCode { get; }
        internal LeaderboardError(LeaderboardCode code, string operation, AuthPlatform platform, string message = null, string vendorDomain = null, string vendorCode = null) {
            Code = code; Operation = operation; Platform = platform; Message = message; VendorDomain = vendorDomain; VendorCode = vendorCode;
        }
        public override string ToString() { return $"{Operation}: {Code} ({Platform}, {VendorDomain}/{VendorCode}) {Message}"; }
    }
    public readonly struct LeaderboardResult {
        public LeaderboardCode Code { get; }
        public string Operation { get; }
        public AuthPlatform Platform { get; }
        public LeaderboardError Error { get; }
        public bool Succeeded => Code is LeaderboardCode.Success or LeaderboardCode.Presented or LeaderboardCode.Closed or LeaderboardCode.Granted;
        internal LeaderboardResult(LeaderboardCode code, string operation, AuthPlatform platform, LeaderboardError error = null) { Code = code; Operation = operation; Platform = platform; Error = error; }
        internal static LeaderboardResult Fail(LeaderboardCode code, string operation, string message = null, string domain = null, string vendorCode = null) {
            return new(code, operation, AuthSdk.State.Platform, new(code, operation, AuthSdk.State.Platform, message, domain, vendorCode));
        }
        public override string ToString() { return Error?.ToString() ?? $"{Operation}: {Code} ({Platform})"; }
    }
    public readonly struct LeaderboardResult<T> {
        public LeaderboardResult Status { get; }
        public T Value { get; }
        public LeaderboardError Error => Status.Error;
        public LeaderboardCode Code => Status.Code;
        public bool Succeeded => Status.Succeeded;
        internal LeaderboardResult(LeaderboardResult status, T value = default) { Status = status; Value = value; }
    }
}