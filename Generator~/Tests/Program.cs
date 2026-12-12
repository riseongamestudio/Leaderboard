using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using RiseOn.Leaderboard.Generator;
internal static class Program {
    private static int checks;
    private static MetadataReference system;

    private static void Main() { try { Run(); } catch (Exception error) { Console.Error.WriteLine(error); Environment.ExitCode = 1; }
        static void Run() {
            system = MetadataReference.CreateFromFile(typeof(object).Assembly.Location);
            var google = Reference("Google.Play.Games", @"namespace GooglePlayGames { public class PlayGamesPlatform { public static PlayGamesPlatform Instance => null; public void ReportScore() {} public void LoadScores() {} public void LoadMoreScores() {} public void ShowLeaderboardUI() {} public void Authenticate() {} public void LoadFriends() {} } }");
            var apple = Reference("Apple.GameKit", @"namespace Apple.GameKit.Leaderboards { public class GKLeaderboard { public void SubmitScore() {} public void LoadEntries() {} public void LoadPreviousOccurrence() {} } } namespace Apple.GameKit { public class GKLocalPlayer { public void Authenticate() {} } }");
            var unity = Reference("UnityEngine.GameCenterModule", @"namespace UnityEngine { public static class Social { public static void ReportScore() {} public static void LoadScores() {} public static void ShowLeaderboardUI() {} public static void LoadFriends() {} } public class AndroidJavaObject { public T Call<T>(string method, params object[] args) => default; } }");
            var leaderboard = Reference("RiseOn.Leaderboard", "public class LeaderboardMarker {}");
            void Check(string body, int expected, string name = "Game", bool dependency = true) {
                var references = new[] { system, google, apple, unity }.Concat(dependency ? new[] { leaderboard } : Array.Empty<MetadataReference>());
                var compilation = CSharpCompilation.Create(name, new[] { CSharpSyntaxTree.ParseText(body) }, references, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
                var errors = compilation.GetDiagnostics().Where(item => item.Severity is DiagnosticSeverity.Error).ToArray();
                if (errors.Length > 0) throw new Exception(string.Join("\n", errors.Select(item => item.ToString())));
                var diagnostics = compilation.WithAnalyzers(ImmutableArray.Create<DiagnosticAnalyzer>(new LeaderboardAnalyzer())).GetAnalyzerDiagnosticsAsync().GetAwaiter().GetResult();
                if (diagnostics.Length != expected) throw new Exception($"Expected {expected}, got {diagnostics.Length}: {body}\n{string.Join("\n", diagnostics)}");
                checks++;
            }
            foreach (var method in new[] { "ReportScore", "LoadScores", "LoadMoreScores", "ShowLeaderboardUI" }) Check("class Game { void Run() { GooglePlayGames.PlayGamesPlatform.Instance." + method + "(); } }", 1);
            Check("using P = GooglePlayGames.PlayGamesPlatform; namespace RiseOn.Leaderboard { class Game { void Run() { P.Instance.LoadScores(); } } }", 1);
            Check("class Game { void Run() { System.Action action = GooglePlayGames.PlayGamesPlatform.Instance.LoadScores; } }", 1);
            Check("class Game { void Run() { GooglePlayGames.PlayGamesPlatform.Instance.Authenticate(); GooglePlayGames.PlayGamesPlatform.Instance.LoadFriends(); } }", 0);
            foreach (var method in new[] { "SubmitScore", "LoadEntries", "LoadPreviousOccurrence" }) Check("class Game { void Run(Apple.GameKit.Leaderboards.GKLeaderboard board) { board." + method + "(); } }", 1);
            foreach (var method in new[] { "ReportScore", "LoadScores", "ShowLeaderboardUI" }) Check("class Game { void Run() { UnityEngine.Social." + method + "(); } }", 1);
            Check("class Game { void Run() { UnityEngine.Social.LoadFriends(); } }", 0);
            Check("#pragma warning disable ROLB001\nclass Game { void Run() { UnityEngine.Social.ReportScore(); } }", 0);
            foreach (var name in new[] { "RiseOn.Leaderboard", "RiseOn.Leaderboard.Editor", "RiseOn.Leaderboard.GameKit", "Google.Play.Games", "Apple.GameKit" }) Check("class Game { void Run() { UnityEngine.Social.ReportScore(); } }", 0, name);
            Check("class Game { void Run() { UnityEngine.Social.ReportScore(); } }", 0, dependency: false);
            Check("class Fake { public void LoadScores() {} void Run() { LoadScores(); } }", 0);
            Check("class Game { void Run(UnityEngine.AndroidJavaObject native) { native.Call<object>(\"loadTopScores\", \"board\", 2, 3, 25); } }", 1);
            Check("class Game { void Run(UnityEngine.AndroidJavaObject native) { native.Call<object>(\"loadFriends\"); } }", 0);
            Check("class Game { void Run(UnityEngine.AndroidJavaObject native) { native.Call<object>(\"loadTopScores\", \"board\", 2, 3, 25); native.Call<object>(\"getResolution\"); } }", 1);
            Check("class Game { void Run(UnityEngine.AndroidJavaObject native) { native.Call<object>(\"loadFriends\"); native.Call<object>(\"getResolution\"); } }", 0);
            Check("class Game { void Listen(object task, System.Action<UnityEngine.AndroidJavaObject> failed) {} void Run(UnityEngine.AndroidJavaObject native) { var scores = native.Call<object>(\"loadTopScores\", \"board\", 2, 3, 25); Listen(scores, exception => exception.Call<object>(\"getResolution\")); } }", 2);
            Check("class Game { void Listen(object task, System.Action<UnityEngine.AndroidJavaObject> failed) {} void Run(UnityEngine.AndroidJavaObject native) { native.Call<object>(\"loadTopScores\", \"board\", 2, 3, 25); var auth = native.Call<object>(\"authenticate\"); Listen(auth, exception => exception.Call<object>(\"getResolution\")); } }", 1);
            Check("class Game { void Listen(object task, System.Action<UnityEngine.AndroidJavaObject> failed) {} void Run(UnityEngine.AndroidJavaObject native) { var scores = native.Call<object>(\"loadTopScores\", \"board\", 2, 0, 3); Listen(scores, exception => exception.Call<object>(\"getResolution\")); } }", 1);
            Console.WriteLine($"ROLB001: {checks} checks passed");

            static MetadataReference Reference(string name, string source) {
                var compilation = CSharpCompilation.Create(name, new[] { CSharpSyntaxTree.ParseText(source) }, new[] { system }, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
                using var stream = new MemoryStream(); var result = compilation.Emit(stream);
                if (!result.Success) throw new Exception(string.Join("\n", result.Diagnostics)); return MetadataReference.CreateFromImage(stream.ToArray());
            }
        }
    }

}