# Analyzer maintenance

Maintainers use .NET SDK 9.0.321, Roslyn 4.3.1, and locked-mode restore. Run Tests/AnalyzerChecks.csproj, build RiseOn.Leaderboard.Generator.csproj in Release, and copy the DLL to Runtime/Analyzers/RiseOnLeaderboardGenerator.dll. Preserve the RoslynAnalyzer label; it is not a runtime reference.

ROLB001 requires a RiseOn.Leaderboard assembly reference and exempts exact assembly identities. It covers direct platform APIs, aliases/method groups/pragmas, constant JNI method names, and resolution callbacks sourced from a Friends Task query in the same method. It does not infer every interprocedural flow or inspect arbitrary Java/Swift. Auth, friends lists, saves, and achievements are outside this rule.

Catalog generation belongs to the explicit Editor **Apply catalog and outputs** action. The analyzer never emits or edits game source. Read the [tests](../Tests/README.md) before changing rules.
