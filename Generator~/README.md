# Analyzer cho người bảo trì

Người bảo trì dùng .NET SDK 9.0.321, Roslyn 4.3.1 và restore locked-mode. Người bảo trì chạy Tests/AnalyzerChecks.csproj, build Release RiseOn.Leaderboard.Generator.csproj rồi chép DLL sang Runtime/Analyzers/RiseOnLeaderboardGenerator.dll; giữ meta label RoslynAnalyzer. DLL không phải runtime reference.

Người bảo trì giữ scope assembly reference RiseOn.Leaderboard và exemptions bằng assembly identity. ROLB001 kiểm direct platform API, aliases/method groups/pragma, JNI method constants và resolution callback có nguồn Task query Friends trong cùng method. Analyzer không suy toàn bộ data flow liên hàm hoặc code Java/Swift. Auth/list friends/save/achievement không thuộc rule này.

Người bảo trì giữ codegen catalog ở Editor explicit **Apply catalog and outputs**; pack không emit hoặc sửa code game từ analyzer. Người bảo trì đọc [tests](../Tests/README.md) trước khi đổi rule.