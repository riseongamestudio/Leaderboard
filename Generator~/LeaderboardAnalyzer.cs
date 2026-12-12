using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
namespace RiseOn.Leaderboard.Generator {
    [DiagnosticAnalyzer(LanguageNames.CSharp)] public sealed class LeaderboardAnalyzer : DiagnosticAnalyzer {
        private static readonly DiagnosticDescriptor rule = new("ROLB001", "Use RiseOn Leaderboard", "Use LeaderboardSdk.{0} instead of {1}", "RiseOn.Leaderboard", DiagnosticSeverity.Warning, true);
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(rule);
        public override void Initialize(AnalysisContext context) {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None); context.EnableConcurrentExecution();
            context.RegisterCompilationStartAction(start => {
                if (start.Compilation.AssemblyName is "RiseOn.Leaderboard" or "RiseOn.Leaderboard.Editor" or "RiseOn.Leaderboard.Debug" or "RiseOn.Leaderboard.GameKit" or "Google.Play.Games" or "Apple.GameKit") return;
                if (!start.Compilation.ReferencedAssemblyNames.Any(reference => reference.Name is "RiseOn.Leaderboard")) return;
                start.RegisterOperationAction(Check, OperationKind.Invocation, OperationKind.MethodReference);
            });

            static void Check(OperationAnalysisContext context) {
                var member = context.Operation switch { IInvocationOperation invocation => invocation.TargetMethod, IMethodReferenceOperation method => method.Method, _ => null };
                if (member == null) return; var assembly = member.ContainingAssembly?.Name; var type = member.ContainingType?.ToDisplayString(); string operation = null;
                if (assembly is "Google.Play.Games" && type is "GooglePlayGames.PlayGamesPlatform" or "GooglePlayGames.BasicApi.IPlayGamesClient" or "GooglePlayGames.Android.AndroidClient") {
                    operation = member.Name switch { "ReportScore" or "SubmitScore" => "SubmitAsync", "LoadScores" => "LoadTopAsync / LoadAroundMeAsync", "LoadMoreScores" => "LoadMoreAsync", "ShowLeaderboardUI" => "ShowAsync", _ => null };
                }
                if (assembly is "Apple.GameKit" && (type is "Apple.GameKit.Leaderboards.GKLeaderboard" or "Apple.GameKit.Leaderboards.GKLeaderboardScore" || type is "Apple.GameKit.GKGameCenterViewController" && member.Name.StartsWith("InitWithLeaderboard", System.StringComparison.Ordinal))) {
                    operation = member.Name switch { "SubmitScore" or "ReportScores" => "SubmitAsync", "LoadEntries" or "LoadEntriesForPlayers" or "LoadLeaderboards" => "LoadTopAsync / LoadAroundMeAsync / LoadMoreAsync", "LoadPreviousOccurrence" => "LoadTopAsync (current occurrence)", "InitWithLeaderboard" or "InitWithLeaderboardID" => "ShowAsync", _ => null };
                }
                if (assembly != null && assembly.StartsWith("UnityEngine", System.StringComparison.Ordinal) && type is "UnityEngine.Social" or "UnityEngine.SocialPlatforms.ISocialPlatform" or "UnityEngine.SocialPlatforms.ILeaderboard") {
                    operation = member.Name switch { "ReportScore" or "SetScore" => "SubmitAsync", "LoadScores" => "LoadTopAsync / LoadAroundMeAsync", "ShowLeaderboardUI" => "ShowAsync", "CreateLeaderboard" => "LoadTopAsync", _ => null };
                }
                // Consent resolutions are diagnosed only when the data flow originates in a Friends leaderboard query.
                if (context.Operation is IInvocationOperation call && assembly != null && assembly.StartsWith("UnityEngine", System.StringComparison.Ordinal) && type is "UnityEngine.AndroidJavaObject" && member.Name.StartsWith("Call", System.StringComparison.Ordinal)) {
                    var method = call.Arguments.FirstOrDefault()?.Value.ConstantValue;
                    if (method.HasValue && method.Value.HasValue && method.Value.Value is string native) {
                        operation = native switch { "loadTopScores" or "loadPlayerCenteredScores" => "LoadTopAsync / LoadAroundMeAsync", "loadMoreScores" => "LoadMoreAsync", "submitScore" or "submitScoreImmediate" => "SubmitAsync", "getLeaderboardIntent" => "ShowAsync", _ => null };
                        if (native is "getResolution" or "startIntentSenderForResult" or "startResolutionForResult") {
                            if (FriendsResolution(call)) operation = "RequestFriendsAccessAsync";
                        }
                    }
                }
                if (operation != null) context.ReportDiagnostic(Diagnostic.Create(rule, context.Operation.Syntax.GetLocation(), operation, member.ToDisplayString()));
                static bool FriendsResolution(IInvocationOperation call) {
                    IOperation root = call; while (root.Parent != null) root = root.Parent;
                    IOperation owner = call;
                    while (owner != null && owner is not IAnonymousFunctionOperation) owner = owner.Parent;
                    if (owner == null) return false;
                    while (owner != null && owner is not IArgumentOperation) owner = owner.Parent;
                    if (owner?.Parent is not IInvocationOperation listen) return false;
                    return listen.Arguments.Any(argument => IsQuery(argument.Value, root));

                    static bool IsQuery(IOperation source, IOperation root) {
                        while (source is IConversionOperation conversion) source = conversion.Operand;
                        if (source is ILocalReferenceOperation local) {
                            var pending = new System.Collections.Generic.Stack<IOperation>(); pending.Push(root);
                            while (pending.Count > 0) {
                                var current = pending.Pop();
                                if (current is IVariableDeclaratorOperation variable && SymbolEqualityComparer.Default.Equals(variable.Symbol, local.Local)) return variable.Initializer != null && IsQuery(variable.Initializer.Value, root);
                                foreach (var child in current.ChildOperations) pending.Push(child);
                            }
                            return false;
                        }
                        if (source is not IInvocationOperation query || query.TargetMethod.ContainingType.ToDisplayString() is not "UnityEngine.AndroidJavaObject") return false;
                        var name = query.Arguments.FirstOrDefault()?.Value.ConstantValue;
                        if (!name.HasValue || !name.Value.HasValue || name.Value.Value is not string text || text is not ("loadTopScores" or "loadPlayerCenteredScores")) return false;
                        if (query.Arguments.Length < 2 || query.Arguments[1].Value is not IArrayCreationOperation array || array.Initializer == null || array.Initializer.ElementValues.Length < 3) return false;
                        var collection = array.Initializer.ElementValues[2];
                        while (collection is IConversionOperation conversion) collection = conversion.Operand;
                        return collection.ConstantValue.HasValue && collection.ConstantValue.Value is int value && value is 3;
                    }
                }
            }
        }

    }
}