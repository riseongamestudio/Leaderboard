# Native adapters

Android uses Play Games 2.3.0 / Games v2 22.1.0. The bridge directly calls LeaderboardsClient for submitScoreImmediate, Top/PlayerCentered/loadMore, native intents with collection/time span, and Friends resolution on a dedicated Activity. Auth alone authenticates. Client creation is deferred until an authenticated operation. JNI callbacks and consumer rules preserve bridge/Activity types. A wrapper ReportScore boolean is not proof that the server accepted a score.

PGS loadMore requires a LeaderboardScoreBuffer. The adapter retains buffers needed for continuation and releases them on consumption, a newer query, invalidation, canceled results, or shutdown. Managed cursors hold opaque continuation tokens. Game Center wrappers live through awaits and are then disposed; photos are copied to managed bytes before returning players.

iOS uses Apple 27.0 source (GameKit 4.1.0, Core 3.3.0) with built native libraries. LeaderboardSubmit.mm binds GKLeaderboard submitScore:context:player:leaderboardIDs:completionHandler: for classic/current recurring boards. The postprocessor links GameKit.framework to UnityFramework. The adapter does not use Unity Social or add a native authentication listener.

Reviewers distinguish compile/link, emulator LocalOnly runtime, and SignedIn submit/read. Compilation or successful process startup does not prove console IDs, Best Score, tester/signing, classic submission, or recurring occurrences. Certifying those paths requires the game's test account and native evidence.

Maintainer sources: [LeaderboardsClient](https://developers.google.com/android/reference/com/google/android/gms/games/LeaderboardsClient), [Unity PGS pagination](https://developer.android.com/games/pgs/unity/leaderboards), [Apple wrapper 27.0](https://github.com/apple/unityplugins/blob/27.0/plug-ins/Apple.GameKit/Apple.GameKit_Unity/Assets/Apple.GameKit/Source/Leaderboards/GKLeaderboard.cs).

See the [main README](../../README.md).
