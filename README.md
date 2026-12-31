# RiseOn Leaderboard

Unity developers use `com.riseon.leaderboard` to submit scores, read pages, and open native Google Play Games v2/Game Center leaderboards. Games use typed keys generated from Project Settings. The pack does not store gameplay scores, award rewards, load friends lists, or combine Android/iOS boards.

## Contents

- [Requirements](#requirements)
- [Installation](#installation)
- [Before Google Play Games is set up](#before-google-play-games-is-set-up)
- [Overview](#overview)
- [Quick start](#quick-start)
- [Components](#components)
- [Change log](#change-log)
- [Boot profiles](#boot-profiles)
- [License](#license)

## Requirements

| Dependency | Installation | Purpose |
|---|---|---|
| Unity 6000.7.0f1 or newer | Unity Hub | Editor and builds |
| [Odin Inspector](https://odininspector.com) 4.1 | By hand from the Asset Store, before this package | Editor controls; every RiseOn package requires it |
| `com.cysharp.unitask` | Automatic, OpenUPM registry | Async API |
| `com.riseon.auth` | Automatic, RiseOn registry | Session and `AuthPlayer`. Brings Google Play Games on Android |
| `com.riseon.bootstrap` | Automatic, RiseOn registry | Boot steps and startup order |
| `com.riseon.debug` | Automatic, RiseOn registry | Developer tools |
| `com.riseon.core` | Automatic, RiseOn registry | Editor controls |
| `com.unity.modules.androidjni` | Automatic, built into Unity | Android bridge |
| `com.unity.modules.uielements` | Automatic, built into Unity | UI Toolkit views |
| `com.unity.modules.unitywebrequesttexture` | Automatic, built into Unity | Photo downloads |
| `com.unity.modules.imageconversion` | Automatic, built into Unity | Photo bytes |
| `com.apple.unityplugin.gamekit` | RiseOn registry, only for iOS on macOS | Game Center |
| `com.riseon.platform` | Automatic, RiseOn registry | Player-facing Editor stand-ins |

The `ODIN_INSPECTOR_4_1` scripting symbol must be defined. Desktop players return `Unsupported`.

Android uses the Play Games setup of Auth.

iOS: install Apple's `com.apple.unityplugin.gamekit` package as described in the [Auth README](https://github.com/riseongamestudio/Auth/blob/main/README.md). Windows projects do not need it and must not add it.

## Installation

Install Odin Inspector first. Then add this to `Packages/manifest.json`. Keep the registries and packages the project already has.

<!-- riseon:self-install -->
```json
{
  "scopedRegistries": [
    { "name": "RiseOn", "url": "https://upm.riseongamestudio.com", "scopes": ["com.riseon"] },
    { "name": "OpenUPM", "url": "https://package.openupm.com", "scopes": ["com.google", "com.cysharp", "com.annulusgames"] }
  ],
  "dependencies": {
    "com.riseon.leaderboard": "6.1.0"
  }
}
```
<!-- /riseon:self-install -->

Git: in Package Manager, choose **Add package from git URL** and enter `https://github.com/riseongamestudio/Leaderboard.git`. Keep the registries above: the dependencies come from them.

Local: set the dependency to a `file:` path, `"com.riseon.leaderboard": "file:D:/path/to/Leaderboard"`. Keep the registries above: the dependencies come from them.

## Before Google Play Games is set up

Follow [Auth's setup states](https://github.com/riseongamestudio/Auth/blob/main/README.md#before-google-play-games-is-set-up). Keep the default manifest created by Google's plugin. Do not enter a fake app ID.

With no platform IDs or vendor constant links, an explicit Tester or Marketing request can build with one Leaderboard warning. Final and ordinary Unity builds remain strict. Once platform mapping starts, missing IDs, stale catalogs, broken constant links, and partial mappings block every build type. The same identifier rule applies independently to iOS; Apple SDK/entitlement checks remain mandatory through Auth.

Auth LocalOnly makes operations return NotAuthenticated. If Auth is signed in but boards have no platform setup, operations return Unavailable. Leaderboard does not create a Play Games client before an authenticated operation needs it. Settings show Not set up as information with the setup button; incomplete configuration is an error.

## Overview

Loads return `RiseOn.Core.Result<BoardPage<T>, LeaderboardCode>`; other operations return `Result<LeaderboardCode>`. Check `IsSuccess`, then read `Value`, or `Code` and `Error` (Operation, Message, VendorDomain, VendorCode, Exception) on failure; reading `Value` of a failed result throws. Success, Presented, Closed and Granted are the successful codes. Calls return `UniTask`, and canceling the token throws `OperationCanceledException`. `LeaderboardSdk.IsReady` is true after Boot.

In Play mode, platform stand-ins show only screens a player would see on the active Android or iOS target, in the Editor's light or dark theme. Developer controls are on the pack's settings page and in Debug.

AuthSdk.Boot precedes dependent boot steps. A call made before Boot finishes waits for it; if Boot fails or the platform is unsupported it returns that code. Desktop/WebGL returns Unsupported and Boot returns NotApplicable with a reason; each pack reports unsupported initialization once.

Open **Project Settings > RiseOn > Leaderboard** or **RiseOn/Leaderboard/Settings**. An empty catalog is valid authoring; Add does not invent console IDs. Configure console sort direction, each field's direction, finite bounds, integer units, Android/iOS mappings, and Classic/Recurring. Configure Best Score on the iOS console; the pack does not change it.

**Apply catalog and outputs** generates Boards.g.cs, fingerprinted input, and the runtime catalog. One field produces BoardKey<long>; two fields produce a concrete score struct key. Rename through **Preview renames**, **Refactor usages**, then **Apply catalog and outputs**, preserving GUID/definition/resource IDs. Read the [catalog workflow](Editor/README.md) before changing definitions or removing boards.

AuthSdk is the only session authority. LocalOnly permits adapter preparation but no service dispatch. Cached SDK sign-in state does not grant service access.

## Quick start

Include AuthSdk.Boot and LeaderboardSdk.Boot in the boot plan. Leaderboard declares Requires(AuthSdk.Boot), so games need no second authentication listener.

Add a Points board, choose **Apply catalog and outputs**, and wait for compilation:

```csharp
using System.Threading;
using Cysharp.Threading.Tasks;
using RiseOn.Leaderboard;
using RiseOn.Leaderboard.Generated;

public sealed class Scores  {
    // Boards.Points is a board of your Leaderboard catalog.
    public static async UniTask SubmitAndShowAsync(CancellationToken token) {
        var submitted = await LeaderboardSdk.SubmitAsync(Boards.Points, 120L, metadata: 7, token: token);
        var loaded = await LeaderboardSdk.LoadTopAsync(Boards.Points, 25, BoardScope.Global, BoardTimeSpan.AllTime, token);
        if (loaded.IsSuccess) {
            foreach (var entry in loaded.Value.Entries) {
                if ((entry.Flags & BoardRowFlags.InvalidScoreEncoding) is BoardRowFlags.None) {
                    long score = entry.Score;
                }
            }
            if (loaded.Value.Next != null) {
                var more = await LeaderboardSdk.LoadMoreAsync(loaded.Value.Next, token);
            }
        }
        var shown = await LeaderboardSdk.ShowAsync(Boards.Points, token: token);
    }
}
```

Top/AroundMe count is **1-25**. Keep the complete returned page even if the SDK returns more rows; only Next == null confirms the end. LoadAroundMeAsync returns Unranked when there is no own score. Rank is nullable native data, never inferred from row index or player name.

Check result codes and row flags before reading data. Invalid encoding preserves RawScore/rank and throws when Score is read. Metadata, when present, must be **1..int.MaxValue**; null omits it. Out-of-range tag/context becomes null with InvalidMetadata, preserving score/rank.

The game decides how to handle UnknownOutcome. Canceling after a submit is dispatched throws, and cannot confirm whether the server received it. Presented confirms presentation only; Closed requires a close callback. Native UI and ACKs do not prove a new best score or rank.

BoardScope.Friends works without the Friend package. On ConsentRequired, expose a button calling RequestFriendsAccessAsync(), then reload after Granted. Android obtains a fresh resolution for the same board/anchor/count/time span. iOS returns Unsupported for the separate permission request. Denied/Restricted never silently switches to Global.

Daily/Weekly/AllTime follow platform semantics: PGS resets at UTC-7; Game Center Classic uses today/week/allTime. Recurring Game Center boards accept AllTime only and lock cursors to the current occurrence. These filters are not a season/history API.

The `LeaderboardSdk.Invalidated` event tells games to discard retained rows, players, photos, cursors, and derived data. The pack stores only RAM state, without a persistent leaderboard cache. Account changes, a newer query on the same board, Friend access changes, or RAM expiry stale cursors. Friend invalidation currently clears all cursors to release native buffers consistently. Do not persist cursors or extend stale data after refresh fails.

Testers use Debug's **Leaderboard / Manage platform boards** for board/scope/time/count, Top/Around/Next/Show, and results. Confirm the account before each test submit. The panel has no reward/reset-score action. Editor settings supply scenarios labeled **Simulation**.

Resolve ROLB001 when directly calling wrapped leaderboard APIs. A local justified pragma may suppress it. The analyzer does not cover reflection, arbitrary Java/Swift, or all interprocedural data flow.

## Errors

| Code | Meaning | What to do |
|---|---|---|
| Success / Presented / Closed / Granted | The call worked | Use the result |
| NotInitialized | Leaderboard Boot did not start | Add Leaderboard to the boot plan and check `BootstrapSdk.Report` |
| NotAuthenticated | No signed-in player | Call `AuthSdk.SignInAsync` |
| ConsentRequired | Friends access is not granted | Call `RequestFriendsAccessAsync` from a button |
| Denied / Restricted | Friends access is refused | Keep the Global scope as a separate choice |
| Unsupported | The platform cannot do this | Hide the feature |
| Unavailable | The platform or setup could not serve the request | Retry later; check `Error.Message` |
| Configuration | The catalog or settings are wrong | Apply catalog and outputs in Project Settings |
| Busy | The same request is running | Wait for it |
| StaleCursor / OwnerChanged | The list or player changed | Load the first page again |
| InvalidScore / InvalidMetadata / InvalidArgument | An argument is wrong | Fix the call |
| UnknownOutcome | A submit was not confirmed | Load the board before submitting again |
| Unranked | The player has no score | Submit one first |
| Canceled | The player or platform canceled | Offer the action again |

## Components

| Component | Reader and purpose |
|---|---|
| [Runtime/Catalog](Runtime/Catalog/README.md) | Developers checking packing, versions, and row data |
| [Runtime/Platforms](Runtime/Platforms/README.md) | Native developers checking bridges, lifecycle, and evidence limits |
| [Editor](Editor/README.md) | Developers configuring sources and Apply catalog and outputs / Refactor usages / Discard edits and pending rename |
| [Tests](Tests/README.md) | Reviewers running Unity, analyzer, and artifact checks |
| [Generator~](https://github.com/riseongamestudio/Leaderboard/blob/main/Generator~/README.md) | Maintainers rebuilding the pinned analyzer DLL |

Tests use RiseOn.Core.TestSupport to guard files/metas and clean up their own directories.

## Change log

See [CHANGELOG](CHANGELOG.md) for package behavior and migrations.

## Boot profiles

Configure enabled/background behavior, predecessors, weights, text, error actions, and slow-step thresholds in **Project Settings > RiseOn > Bootstrap** per profile. The pack declares CreateDefaults() and mandatory dependencies; its business settings remain here.

Auto starts once from the first scene and uses Default for unassigned scenes. Disable Auto for explicit `BootstrapSdk.Start(BootProfiles.Gameplay)` after generating the key on the Bootstrap page. Repeating the same profile returns the same BootRun immediately. Await BootstrapSdk.WhenReady() for blocking steps or WhenReady() for an individual step. Waiting before activation or on a disabled step reports an error; switching profiles after activation is rejected. Snapshot/Report includes background steps.

Maintainers use shared Utility.CodeRename to merge symbol-bound edits from Editor, Player, and conditional branches into one preview. Inspect Paths before **Refactor usages**; recreate the preview when source membership or bytes change.

Template tooling is provided by the RiseOn Core package and the repository scripts. Their shared supervisor tracks CPU/output, supports Ctrl+C, and reclaims the process tree without a 180-second deadline. The template job runs only in PackageTemplate, not Leaderboard CI.

## License

Distributors retain [MIT](LICENSE.md) and the separate Google/Apple SDK licenses.

## Headless authoring

Core exposes typed local actions with empty `{}` input:

- `leaderboard.settings.create`: create official settings when absent; existing settings are retained.
- `leaderboard.catalog.validate`: validate the current authored definitions, applied history and generated ownership without writing.
- `leaderboard.catalog.preview`: review settings/catalog/generated-code changes for the current draft.
- `leaderboard.catalog.apply`: apply the reviewed draft through the official catalog writer; current outputs return `noOp`.

Mutations require an unmodified preview, current revision and Core mutation transaction outside Play mode. Unknown or edited outputs, occupied settings paths, pending source refactors, renames/removals and foreign assembly boundaries fail closed. Settings, catalog, generated inputs/code and metadata are previewed and verified by disk readback. No action signs in, contacts platform services, submits scores, opens native UI, invents console IDs or edits caller source. Console setup/build readiness remains a separate validation.


### Editor simulation

**Project Settings > RiseOn > Leaderboard > Simulation** selects simulated rows and failures. `ShowAsync` opens a Play Games or Game Center leaderboard with the board title, requested scope and time span, rows and local score. Closing it returns `Closed`. Android friends consent uses the same Platform permission stand-in and question as Friend. A player's answer is retained in the simulation scenario. Batch presentation returns immediately.

The page's **Reset leaderboard fixture**, **Complete pending operations**, **Revoke Friends access**, and **Expire Friends cache** are also available through Core's `leaderboard.simulation.set`: `{"operation":"Reset"}`, `{"operation":"Complete"}`, `{"operation":"Revoke"}`, and `{"operation":"Expire"}` in Play mode. Use `{"scenario":"ConsentRequired"}` to change the scenario; `{}` reports it. Create a preview and apply the exact plan through Core's mutation transaction.
