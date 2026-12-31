# Developer workflow

Open Project Settings > RiseOn > Leaderboard. Issues appear first; Boards/Boot/Simulation use Core controls, Undo, and DeferredSave. Boards use real console IDs, one or two Int64 fields, and integer units. One field generates a long key; two generate a score struct. Do not edit an applied definition in place. Untouched platform mappings show Not set up; see [Auth setup states](https://github.com/riseongamestudio/Auth/blob/main/README.md#before-google-play-games-is-set-up).

Enter a local Android ID when there is no vendor source. To use constants, link a MonoScript/public const string or enter Namespace.Type.Member. Linking replaces the local ID; unlinking leaves the ID empty. **Apply catalog and outputs** resolves the compiled constant through GUID/path without a second editable ID copy. Export Android constants writes under Assets/RiseOn/Leaderboard/Generated and never publishes console changes.

**Apply catalog and outputs** writes Assets/RiseOn/Leaderboard/Generated/Boards.g.cs, Catalog.leaderboard, and Assets/RiseOn/Leaderboard/Resources/RiseOnLeaderboardCatalog.asset. Wait for compilation. Input/code have no timestamps; reordering keeps bytes deterministic. External source changes produce a stale issue; apply them explicitly. Builds never repair outputs.

Rename with **Preview renames**, inspect Paths, **Refactor usages**, then **Apply catalog and outputs**. **Refactor usages** uses Utility CodeRename plus Roslyn analysis of conditional/platform assemblies, preserving ordinary strings/comments. **Preview renames** records script bytes/membership; changed scripts/drafts require a fresh preview. I/O failure attempts restoration and names paths it could not restore.

**Discard edits and pending rename** discards every catalog draft and reverses only refactors not yet recorded by **Apply catalog and outputs**. Applied outputs and Boot settings remain. Leaving the page with drafts requires apply/discard. Reversal needs the captured bytes/script list. If stale, restore the scripts or apply the refactored name before previewing a separate reverse rename. Asset Undo does not reverse source/generated output.

Use Auth simulation for platform/account selection. Leaderboard fixtures choose data/results only in UserSettings/RiseOn/LeaderboardSimulation and have no second auth flag. Complete pending operations, Revoke Friend access, and Expire Friend cache exercise callbacks/invalidations. Simulation is not native evidence.

See the [main README](../README.md).

Player screens use Platform stand-ins; settings keep all fixture controls. `leaderboard.simulation.set` accepts optional `scenario` with the default `Set` operation. In Play mode, use `Reset`, `Complete`, `Revoke`, or `Expire` without a scenario field for the corresponding settings button. An empty input reports the scenario. Create a preview and apply the exact plan through Core's mutation transaction; stale revisions fail before changing the fixture.

The player view displays the current fixture rows, board title, scope and time span. Android follows the captured white Play Games page. iOS follows [Apple's Game Center overlay](https://developer.apple.com/design/human-interface-guidelines/game-center); actions for unsupported Game Center activities are omitted.
