using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using RiseOn.Utils.Editor;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEditor.PackageManager;
using UnityEngine;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;
namespace RiseOn.Leaderboard.Editor {
    // Utils covers the active Editor compilation. The supplement unions symbol-bound edits
    // across conditional branches, including scripts excluded by the current platform's asmdefs.
    internal static class LeaderboardRename {
        [Serializable] internal sealed class Change { public string Path; public string Before; public string After; }
        private const string InversePath = "Library/RiseOn/LeaderboardRename/inverse.json";
        [Serializable] private sealed class Inverse { public Rename[] Renames; public Change[] Sources; }
        [Serializable] private sealed class Response { public Change[] Changes; }
        [Serializable] private sealed class Rename { public string From; public string To; }
        [Serializable] private sealed class Input { public string Name; public string[] Sources; public string[] References; public string[] Defines; }
        [Serializable] private sealed class Request { public string TypeName; public string TypeAssembly; public Rename[] Renames; public Input[] Assemblies; public string[] Writable; }
        internal sealed class Plan {
            internal readonly CodeRename.Plan editor;
            internal readonly Change[] changes;
            internal readonly (string From, string To)[] renames;
            internal readonly Dictionary<string, byte[]> sources;
            internal IReadOnlyList<string> Paths { get; }
            internal Plan(CodeRename.Plan editor, Change[] changes, (string From, string To)[] renames, Dictionary<string, byte[]> sources) {
                this.editor = editor; this.changes = changes; this.renames = renames; this.sources = sources;
                Paths = Array.AsReadOnly(changes.Select(x => x.Path).Union(editor.Paths, StringComparer.OrdinalIgnoreCase).ToArray());
            }
        }
        internal static Plan Preview(Type type, IReadOnlyCollection<(string From, string To)> renames) {
            if (File.Exists(InversePath)) throw new InvalidOperationException("Choose " + LeaderboardActions.ApplyCatalog + " or " + LeaderboardActions.DiscardCatalog + " before previewing another rename.");
            var snapshots = Scripts().Select(Path.GetFullPath).ToDictionary(path => path, File.ReadAllBytes, StringComparer.OrdinalIgnoreCase);
            var editor = CodeRename.Preview(type, renames);
            if (renames.Count is 0) return new Plan(editor, Array.Empty<Change>(), renames.ToArray(), snapshots);
            var writable = Scripts().Select(Path.GetFullPath).ToArray();
            var assemblies = CompilationPipeline.GetAssemblies(AssembliesType.Editor).Concat(CompilationPipeline.GetAssemblies(AssembliesType.Player)).ToArray();
            var inputs = assemblies.Select(assembly => new Input {
                Name = assembly.name, Sources = assembly.sourceFiles.Select(Path.GetFullPath).ToArray(),
                References = assembly.allReferences.Select(Path.GetFullPath).Where(File.Exists).Distinct().ToArray(), Defines = assembly.defines
            }).ToList();
            var known = inputs.SelectMany(x => x.Sources).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var other = writable.Where(path => !known.Contains(path)).ToArray();
            if (other.Length > 0) inputs.Add(new Input {
                Name = "LeaderboardRenameExcludedScripts", Sources = other,
                References = inputs.SelectMany(x => x.References).Concat(assemblies.Select(x => Path.GetFullPath(x.outputPath))).Where(File.Exists).Distinct().ToArray(),
                Defines = inputs.SelectMany(x => x.Defines).Distinct().ToArray()
            });
            var folder = Path.GetFullPath("Library/RiseOn/LeaderboardRename"); Directory.CreateDirectory(folder);
            var contents = EditorApplication.applicationContentsPath;
            var roslyn = Path.Combine(contents, "DotNetSdkRoslyn"); var runtime = Path.Combine(contents, "NetCoreRuntime");
            var executableName = Application.platform switch {
                RuntimePlatform.WindowsEditor => "dotnet.exe",
                RuntimePlatform.OSXEditor => "dotnet",
                RuntimePlatform.LinuxEditor => "dotnet",
                _ => throw new ArgumentOutOfRangeException(nameof(Application.platform), Application.platform, "Unsupported Editor platform.")
            };
            var dotnet = Path.Combine(runtime, executableName);
            var source = Path.Combine(PackageInfo.FindForAssembly(typeof(LeaderboardRename).Assembly).resolvedPath, "CodeRename~/LeaderboardRename.cs");
            var executable = Path.Combine(folder, "LeaderboardRename.dll");
            var framework = Directory.GetDirectories(Path.Combine(runtime, "shared/Microsoft.NETCore.App")).Single();
            var references = Directory.GetFiles(framework, "*.dll").Where(Managed).Concat(new[] { Path.Combine(roslyn, "Microsoft.CodeAnalysis.dll"), Path.Combine(roslyn, "Microsoft.CodeAnalysis.CSharp.dll") });
            var response = Path.Combine(folder, "build.rsp");
            File.WriteAllLines(response, new[] { "-nologo", "-nostdlib", "-target:exe", "-out:" + Quote(executable), Quote(source) }.Concat(references.Select(path => "-reference:" + Quote(path))));
            Run(dotnet, "exec " + Quote(Path.Combine(roslyn, "csc.dll")) + " @" + Quote(response));
            foreach (var name in new[] { "Microsoft.CodeAnalysis.dll", "Microsoft.CodeAnalysis.CSharp.dll", "System.Collections.Immutable.dll", "System.Reflection.Metadata.dll" }) {
                var dependency = Path.Combine(roslyn, name); if (File.Exists(dependency)) File.Copy(dependency, Path.Combine(folder, name), true);
            }
            File.Copy(Path.Combine(roslyn, "csc.runtimeconfig.json"), Path.Combine(folder, "LeaderboardRename.runtimeconfig.json"), true);
            var input = Path.Combine(folder, "request.json"); var output = Path.Combine(folder, "response.json");
            File.WriteAllText(input, JsonUtility.ToJson(new Request { TypeName = type.FullName, TypeAssembly = type.Assembly.GetName().Name, Renames = renames.Select(x => new Rename { From = x.From, To = x.To }).ToArray(), Assemblies = inputs.ToArray(), Writable = writable }));
            Run(dotnet, Quote(executable) + " " + Quote(input) + " " + Quote(output));
            var result = JsonUtility.FromJson<Response>(File.ReadAllText(output));
            if (result?.Changes == null) throw new InvalidOperationException("Leaderboard rename returned no preview.");
            return new Plan(editor, result.Changes, renames.ToArray(), snapshots);
            static bool Managed(string path) {
                using var stream = File.OpenRead(path); using var reader = new BinaryReader(stream);
                stream.Position = 0x3c; var pe = reader.ReadUInt32(); stream.Position = pe;
                if (reader.ReadUInt32() is not 0x00004550) return false;
                stream.Position = pe + 24; var magic = reader.ReadUInt16();
                if (magic is not (0x10b or 0x20b)) return false;
                stream.Position = pe + 24 + (magic is 0x20b ? 112 : 96) + 14 * 8;
                return reader.ReadUInt32() is not 0;
            }
            static string Quote(string value) { return "\"" + value.Replace("\"", "\\\"") + "\""; }
            static void Run(string executable, string arguments) {
                using var process = Process.Start(new ProcessStartInfo(executable, arguments) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true });
                var output = process.StandardOutput.ReadToEndAsync(); var errors = process.StandardError.ReadToEndAsync();
                if (!process.WaitForExit(60000)) { process.Kill(); throw new TimeoutException("Leaderboard rename exceeded 60 seconds."); }
                if (process.ExitCode is not 0) throw new InvalidOperationException(output.GetAwaiter().GetResult() + errors.GetAwaiter().GetResult());
            }
        }
        internal static void Apply(Plan plan) {
            if (plan == null) throw new ArgumentNullException(nameof(plan));
            if (File.Exists(InversePath)) throw new InvalidOperationException("Choose " + LeaderboardActions.ApplyCatalog + " or " + LeaderboardActions.DiscardCatalog + " for the pending refactor first.");
            var allowed = Scripts().Select(Path.GetFullPath).ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (!allowed.SetEquals(plan.sources.Keys)) throw new InvalidOperationException("Project scripts changed. Choose " + LeaderboardActions.PreviewRenames + " again.");
            foreach (var source in plan.sources) if (!File.ReadAllBytes(source.Key).SequenceEqual(source.Value)) throw new InvalidOperationException("Leaderboard rename preview is stale: " + source.Key);
            foreach (var change in plan.changes) {
                if (!allowed.Contains(change.Path) || !File.Exists(change.Path) || Convert.ToBase64String(File.ReadAllBytes(change.Path)) != change.Before) throw new InvalidOperationException("Leaderboard rename preview is stale: " + change.Path);
            }
            // Both previews share the same original bytes. Validate all files before writing.
            try {
                CodeRename.Apply(plan.editor);
                foreach (var change in plan.changes) File.WriteAllBytes(change.Path, Convert.FromBase64String(change.After));
                // Persist the verified inverse before Unity reloads scripts with the old declaration.
                Directory.CreateDirectory(Path.GetDirectoryName(InversePath));
                var inverse = new Inverse {
                    Renames = plan.renames.Select(pair => new Rename { From = pair.To, To = pair.From }).ToArray(),
                    Sources = plan.sources.Select(source => new Change { Path = source.Key, Before = Convert.ToBase64String(source.Value), After = Convert.ToBase64String(File.ReadAllBytes(source.Key)) }).ToArray()
                };
                File.WriteAllText(InversePath, JsonUtility.ToJson(inverse));
            } catch (Exception error) {
                var failed = new List<string>();
                try { File.Delete(InversePath); } catch (Exception restore) { failed.Add(InversePath + ": " + restore.Message); }
                foreach (var path in plan.Paths) { try { File.WriteAllBytes(path, plan.sources[path]); } catch (Exception restore) { failed.Add(path + ": " + restore.Message); } }
                throw new IOException(failed.Count is 0 ? LeaderboardActions.RefactorUsages + " failed; original script bytes were restored." : LeaderboardActions.RefactorUsages + " failed and some scripts could not be restored:\n" + string.Join("\n", failed), error);
            }
        }
        internal static void Revert(IReadOnlyCollection<(string From, string To)> renames) {
            if (!File.Exists(InversePath)) throw new InvalidOperationException("The pending refactor inverse is missing. Choose " + LeaderboardActions.ApplyCatalog + " for the refactored names before previewing a reverse rename.");
            var inverse = JsonUtility.FromJson<Inverse>(File.ReadAllText(InversePath));
            if (inverse?.Sources == null || inverse.Renames == null || !inverse.Renames.Select(pair => (pair.From, pair.To)).ToHashSet().SetEquals(renames)) throw new InvalidOperationException("The pending refactor does not match these board names.");
            var allowed = Scripts().Select(Path.GetFullPath).ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (!allowed.SetEquals(inverse.Sources.Select(source => source.Path))) throw new InvalidOperationException("Project scripts changed after refactoring. Restore the script set or choose " + LeaderboardActions.ApplyCatalog + " before reverse refactoring.");
            foreach (var source in inverse.Sources) if (Convert.ToBase64String(File.ReadAllBytes(source.Path)) != source.After) throw new InvalidOperationException("The refactor inverse is stale: " + source.Path + ". Restore the script bytes or choose " + LeaderboardActions.ApplyCatalog + " before reverse refactoring.");
            var changes = inverse.Sources.Where(source => source.Before != source.After).ToArray();
            try {
                foreach (var change in changes) File.WriteAllBytes(change.Path, Convert.FromBase64String(change.Before));
                File.Delete(InversePath);
            } catch (Exception error) {
                var failed = new List<string>();
                foreach (var change in changes) { try { File.WriteAllBytes(change.Path, Convert.FromBase64String(change.After)); } catch (Exception restore) { failed.Add(change.Path + ": " + restore.Message); } }
                throw new IOException(failed.Count is 0 ? LeaderboardActions.DiscardCatalog + " failed; refactored script bytes were restored." : LeaderboardActions.DiscardCatalog + " failed and some scripts could not be restored:\n" + string.Join("\n", failed), error);
            }
            AssetDatabase.Refresh();
        }
        internal static void Accept() { if (File.Exists(InversePath)) File.Delete(InversePath); }
        private static IEnumerable<string> Scripts() {
            var roots = new[] { "Assets" }.Concat(PackageInfo.GetAllRegisteredPackages().Where(x => x.source is PackageSource.Embedded).Select(x => x.resolvedPath));
            return roots.Where(Directory.Exists).SelectMany(root => Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories));
        }

    }
}