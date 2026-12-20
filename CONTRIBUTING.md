# Contributing to Leaderboard

Read the README and Tests/README before changing APIs. Preserve the Leaderboard-to-Auth dependency: this pack does not authenticate, grant rewards, write Data, or load friends lists.

C# uses BOM, CRLF, no final newline, and American English comments. Gate every asmdef with ODIN_INSPECTOR_4_1 except the independent Editor-only Requirements assembly, which has no engine/reference dependencies and autoReferenced=false.

Read [BootStep](Runtime/Boot/LeaderboardBootStep.cs) and [settings](Runtime/Settings/LeaderboardSettings.cs) before changing startup. The Prepare stage requires AuthSdk.Boot. LocalOnly prepares an adapter without dispatching services. Never initialize from getters or add another authentication listener.

Keep checked integer encoding, applied definition/resource ownership, nullable native rank, and account/query/time/occurrence-bound cursors. Use shared Core CodeRename and Roslyn analysis, without aliases or textual game-source replacement.

Preserve vendor baselines and provenance. Android Task callbacks do not bind completion to Activity lifetime, so pause/UI cannot lose cleanup. This pack owns the Game Center class bridge and framework link. Vendor source/GUIDs/licenses remain unchanged. Tools do not read credentials/keychains or alter consoles.

Use disposable projects in batchmode. Native build helpers modify probe configuration and must never run on games. Distinguish compile/link, LocalOnly runtime, and SignedIn service evidence. Run settings captures on a hidden desktop.

Use the tooling pinned in riseon-tooling.json for analyzer, EditMode/PlayMode, Android/iOS Player compilation, and the negative Odin gate. Keep reports/logs outside the repository and document changes in CHANGELOG. Publishing requires separate push/tag/registry authorization and appropriate console/account/signing evidence.

Follow the [pinned tooling contract](https://github.com/riseongamestudio/upm/blob/f1e29294282e631523e2fdf76ae2eb377dcba9ce/CONTRIBUTING.md) when updating launchers/workflows.

With .NET SDK 9.0.321, run action contracts from Auth: `dotnet run --project Tests~/ActionContracts/ActionContractChecks.csproj -c Release -- <Auth> <Friends> <Leaderboard>`. Roslyn checks action-name sources across C# and documentation; mutation checks insert defects into new files. Update LeaderboardActions and documentation together.

Use Unity 6000.7.0f1 or newer in the RiseOn 6.7 line.
