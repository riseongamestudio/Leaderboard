# Reviewer checks

Create a disposable project outside the repository with licensed Odin, ODIN_INSPECTOR_4_1_4_1, and this package in manifest.testables. Use the package.json dependency baseline, including Auth 3.1.0; install Apple native SDKs only in a macOS/iOS project. Run batchmode with a timeout and no visible Editor GUI.

EditMode tests cover packing, metadata, sessions/cursors, recurring boards, TTL, invalid rows, catalogs, and absent/incomplete setup across Final/Tester/Marketing requests. Query races dispatch a newer query during the older query's final Auth check and verify continuation release without caching discarded results. Reflection injects simulation sessions only in tests; runtime code uses none.

Create/apply Debug settings and wait for generated menus to compile before PlayMode tests. Bootstrap validates real stages/dependencies; fixtures do not bypass configuration gates. PlayMode covers UIDocument, native-UI busy/close, pending callbacks, Friend, and UnknownOutcome after canceling a dispatched submit.

The legacy artifact executeMethods LeaderboardArtifactEvidence.Create, Verify, and Reverse use separate Unity lifetimes in a disposable project. They write Assets/RiseOn/Leaderboard/Resources, Generated, and Assets/LeaderboardArtifactProbe. Verify checks deterministic bytes, constant sources, aliases/conditional branches, and stale previews. Its flow is **Apply catalog and outputs**, **Preview renames**, **Refactor usages**, then **Discard edits and pending rename**, without another apply between refactor/discard. It also checks subsequently edited callers are protected and drafts restored. Reverse checks a reverse rename after apply.

Run `dotnet run --project Generator~/Tests/AnalyzerChecks.csproj -c Release` for ROLB001. LeaderboardEvidence.Compile checks Android/iOS Player scripts. The no-Odin project must report only Requirements diagnostics.

Legacy LeaderboardEvidence.BuildAndroid/BuildIOS helpers require LeaderboardNativeProbe and alter disposable vendor/app/scene settings. Their historical AppId 1 fixture does not prove a real console configuration. The supported unconfigured acceptance path uses the vendor default and DebugBuild.BuildPlayer without a fake ID. SignedIn evidence requires the right game/signing/testers and an authorized test account; helpers never sign in accounts.

Settings captures use LeaderboardCapture.Run on a private Win32 desktop through HiddenDesk, batching cases in one run. GUIView render readback never appears on the user's desktop. Screenshots do not replace native service evidence.

See the [main README](../README.md).
