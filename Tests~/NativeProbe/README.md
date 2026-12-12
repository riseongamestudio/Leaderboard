# Native probe for reviewers

Copy LeaderboardNativeProbe.cs into Assets in a disposable project before running LeaderboardEvidence.BuildAndroid/BuildIOS. The probe executes Auth Boot, Leaderboard Boot, and NotAuthenticated paths. It does not sign into an account or submit while LocalOnly. The historical helper uses AppId 1 as a probe fixture, not a real game console configuration. For the supported unconfigured path, use the vendor default through DebugBuild.BuildPlayer without inventing an ID.

Retain LB_NATIVE_START/LB_NATIVE_READY and runtime state. Markers do not certify SignedIn, resource IDs, classic submission, pagination, or real consent. See Tests/README.md and Runtime/Platforms/README.md for evidence limits.
