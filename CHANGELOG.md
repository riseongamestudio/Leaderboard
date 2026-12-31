# Changelog

Integrators follow [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).

## [6.1.1] - 2027-01-01

- Editor: the divider of the simulated Game Center board keeps its captured strength in a Linear project with Platform 1.8.1.

## [6.1.0] - 2026-12-31

- Render simulated scores in the captured Play Games layout and the current Game Center overlay, retaining the selected board, scope and time span.

- Editor: friends access uses the captured white Play Games sheet in both themes, shared with the Friend pack, and the captured Game Center alert on iOS.

- Native leaderboard simulation now presents Play Games or Game Center screens with simulated rows, title, scope, time span, and a close action. Android friends consent uses the same permission stand-in as Friend.
- Developer fixture controls remain on the settings page and are also available through `leaderboard.simulation.set`; the unused layer setting is removed. Batch mode completes presentation immediately.
- Depends on `com.riseon.auth` 12.0.0 and Platform stand-ins instead of the internal shared simulation panel.

## [6.0.6] - 2026-12-28

- Editor only: the simulated leaderboards moved from `Library` to `UserSettings/RiseOn`, so deleting `Library` no longer loses it. It starts over once.

## [6.0.5] - 2026-12-25

- Android: the native leaderboard screens open. The activity they need was missing from builds.

## [6.0.4] - 2026-12-25

- A checkout that changes line endings, which Git does on Windows, no longer makes the generated catalog look edited or out of date.

## [6.0.3] - 2026-12-25

- The popup for a failed start, when chosen in the step's settings, has its own words instead of a general message.
- Google Play Games now comes only through `com.riseon.auth`, so its version is set in one place.
- Requires `com.riseon.auth` 11.0.0, where `AuthSdk.ConnectAsync` is now `AuthSdk.SignInAsync`.

## [6.0.2] - 2026-12-24

- Fixed: a game with RiseOn.Core 9 could get an older Auth pack that does not compile with it. This version needs RiseOn.Auth 8.0.0.

## [6.0.1] - 2026-12-24

- Fixed: the player's way back from a leaderboard could count as a new visit and show an App Open ad. The pack now marks the screen before it opens.

## [6.0.0] - 2026-12-23

- **Breaking:** needs RiseOn.Bootstrap 9. What happens when the step fails is now chosen in the step's own settings on the Bootstrap page. The default is to continue, as before.

## [5.0.0] - 2026-12-23

- **Breaking:** needs RiseOn.Bootstrap 7, whose boot steps return `UniTask`.
- **Breaking:** `LeaderboardResult`, `LeaderboardResult<T>` and `LeaderboardError` -> `RiseOn.Core.Result<LeaderboardCode>`, `Result<T, LeaderboardCode>` and `ResultError` (`Succeeded` -> `IsSuccess`, `Status.Code` -> `Code`, `Platform` removed). Reading `Value` of a failed result throws.
- **Breaking:** calls return `UniTask`, and canceling the token throws `OperationCanceledException`, also after a submit was sent.
- **Breaking:** `IsInitialized` -> `IsReady`; `ObserveInvalidated(callback)` -> the `Invalidated` event.
- Calls made before Boot wait for it.
- Fixed: on Android the game could close when Play Games returned an empty answer.
- No App Open ad follows the leaderboard screen or the friend access prompt.
- The link to Bootstrap is the shared one, in the same place on every settings page.

## [4.0.7] - 2026-12-20

### Fixed

- Bind headless catalog descriptions to the shared action label; stale-plan errors identify the exact preview action to retry.

### Changed

- Migration for `com.riseon.leaderboard@4.0.0`: the package ID remains `com.riseon.leaderboard`. Use namespace `RiseOn.Leaderboard` and `LeaderboardSdk`. Update assembly references and singular RiseOn settings/resource paths together. No compatibility aliases are provided.


### Added

- Add typed headless local authoring create/validate/preview/apply actions, guarded Core mutations, stale-plan checks, settings ownership protection, explicit file previews and verified readback. Pin Core 8.0.21.

## [4.0.6] - 2026-12-19


- Published the Unity 6000.7 package with the `ODIN_INSPECTOR_4_1` gate.
- Removed obsolete dependency names from the package documentation and release metadata.
- Kept the current typed leaderboard, native adapter, and catalog workflows.

## [4.0.5] - 2026-12-19


- Reissued the Unity 6.7 package with corrected release tooling.

## [4.0.0] - 2026-12-19

- Migrated the package to the current Auth, Bootstrap, Debug, Core, and Odin Inspector 4.1 graph.
## [3.1.0] - 2026-12-12

- Tester/Marketing can build with no platform mappings; Final and ordinary builds remain strict. Partial or stale mappings still block every request.
- Settings distinguish informational Not set up from incomplete configuration and link to Auth's shared setup guidance.
- Android creates its Play Games client only when an authenticated operation needs it. Unconfigured operations retain the existing NotAuthenticated/Unavailable results.
- Reader-facing documentation is translated to English, preserving historical release facts.

## [3.0.1] - 2026-12-09

- Auth 3.0.1 themes all child controls in the shared simulation dock; CI checks action-name contracts on every commit and tag.

## [3.0.0] - 2026-12-08

### Changed

- Boot schedules use Bootstrapper 4.0.0 profiles. The pack declares defaults through CreateDefaults() and keeps its business settings.
- Waiting before activation or on a profile-disabled step returns a clear error. RiseOn dependencies match the verified local sandbox versions.

## [2.0.2] - 2026-12-08

### Fixed

- Utils 6.0.0 supplies shared test helpers and rename coordination; the pack no longer duplicates FileGuard or compiler runners.

## [2.0.1] - 2026-12-07

### Changed

- Preview/Refactor/Undo rename uses one symbol-analysis pass across Editor, Player, and conditional branches. The runner skips assemblies without candidate source before creating metadata, retaining inverse/rollback and prewrite snapshot checks.
- Utils 5.1.3 or later runs settings rename analysis with workstation GC, avoiding the first-run 60-second limit.
- Integrations use the matching Auth 2.0.1 release and Bootstrapper 3.0.1 as listed in the README.

## [2.0.0] - 2026-12-06

Upgrade from 1.0.0 using the public-result renames below.

### Changed

- Missing, stale, or null keys in Submit, LoadTop, LoadAroundMe, and Show share a Configuration instruction naming **Apply catalog and outputs**. Undo groups and generated headers use the same action name.
- LeaderboardActions owns action names for buttons, dialogs, Undo, and instructions. Contract checks cover source and documentation across the pack.
- Errors from **Apply catalog and outputs**, **Refactor usages**, and **Discard edits and pending rename** appear in an Error box. Editing the draft or retrying clears old messages. Stale-key errors name the exact button in Project Settings > RiseOn > Leaderboard.
- Catalog/refactor instructions and pending-rename errors use the exact action names above.
- AuthSdk.Boot must run before LeaderboardSdk.Boot. Early calls fail with a reason before creating an adapter.
- Rename Result<T> to LeaderboardResult<T> and Result to LeaderboardResult. Use Succeeded, Value, Error, VendorDomain, and VendorCode; the three social namespaces can be imported together without aliases.
- Simulation uses a shared tabbed dock, scrolling controls, Bring controls forward, and per-pack Overlay order.
- Startup runs through BootStep with explicit pre-start errors. Desktop/WebGL returns Unsupported, Boot returns NotApplicable, and native SDKs are not called.
- Dependencies are Bootstrapper 3.0.0, Debug 3.0.0, Utils 5.1.1, and Auth 2.0.0 from RiseOn.
- Move RiseOnLeaderboardSettings.asset and RiseOnLeaderboardCatalog.asset from Assets/Resources to Assets/RiseOn/Leaderboard/Resources. Move Assets/Generated/RiseOn/Leaderboard to Assets/RiseOn/Leaderboard/Generated, preserving .meta files. Tools create new paths only after a click. Choose **Apply catalog and outputs** once after moving to store the snapshot used by **Discard edits and pending rename**.
- **Apply catalog and outputs** commits catalog/code. **Discard edits and pending rename** restores every catalog draft and reverses pending refactors, preserving applied outputs and Boot settings. Leaving the page requires one of these choices.
- Generated code is gated by ODIN_INSPECTOR_4_1. Removing Odin produces only Requirements diagnostics, without Boards.g.cs errors.

## [1.0.0] - 2026-12-05

### Released

- Registry dependencies are Auth 1.0.0, Bootstrapper 2.0.0, Debug 2.0.0, and Utils 5.0.0.

### Fixed

- Fresh projects import Unity metadata while preserving GUIDs and importer configuration.
- A query replaced during final Auth validation cannot return pages/cursors; discarded continuations are released.
- Revert immediately after Refactor and before Apply restores callers and draft names. It checks bytes/script membership, survives reload, and refuses to overwrite subsequently edited scripts.
- The rebuilt analyzer uses static local helpers. Regression checks cover query races and Revert before Apply.

### API

- ScoreDirection and IOSBoardType are internal because they belong to Editor configuration, not game API. This narrowed the unreleased checkout before the 1.0.0 baseline; it was not a compatible upgrade from a served version.

### Added

- One settings page configures stable catalog GUIDs, typed keys/score structs, deterministic fingerprints, and Android source mappings.
- LeaderboardSdk uses Auth 1.0.0 for boot dependencies and native session guards; it supports submit ACK/UnknownOutcome, Top/Around/Next, native Show, and separate Friends resolution.
- Results include nullable native rank/player, raw scores, encoding/metadata flags, scope/time/occurrence-bound cursors, and invalidation events for copied data.
- CodeRename covers inactive platform branches. Stale previews and partial I/O are blocked or reported. Changed applied definitions require a new board/resource even after deleting a row.
- Library fixtures, labeled UI Toolkit simulation, a Debug submit confirmation, and ROLB001 tests cover aliases, exemptions, and pragmas.

The initial API came from the local checkout with no earlier leaderboard package to migrate. Console/account/signing and native submit/read evidence remain separate from simulation.
