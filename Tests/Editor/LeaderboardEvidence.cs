using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build.Player;
using UnityEditor.Compilation;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace RiseOn.Leaderboard.Tests {
    internal static class LeaderboardEvidence {
        private static string Output => Environment.GetCommandLineArgs().SkipWhile(value => value is not "-lbOutput").Skip(1).FirstOrDefault() ?? "Library/LeaderboardEvidence";
        public static void Compile() {
            try {
                foreach (var target in new[] { BuildTarget.Android, BuildTarget.iOS }) {
                    var folder = Path.Combine(Output, target.ToString()); Directory.CreateDirectory(folder);
                    var result = PlayerBuildInterface.CompilePlayerScripts(new ScriptCompilationSettings { target = target, group = BuildPipeline.GetBuildTargetGroup(target), extraScriptingDefines = new[] { "ODIN_INSPECTOR_4_1_4_1" } }, folder);
                    File.WriteAllLines(Path.Combine(folder, "assemblies.txt"), result.assemblies);
                    if (!result.assemblies.Any(name => Path.GetFileName(name) is "RiseOn.Leaderboard.dll")) throw new InvalidOperationException("Leaderboard missing for " + target);
                    if (target is BuildTarget.iOS && !result.assemblies.Any(name => Path.GetFileName(name) is "RiseOn.Leaderboard.GameKit.dll")) throw new InvalidOperationException("GameKit adapter missing.");
                    UnityEngine.Debug.Log("LB_COMPILE_OK " + target + " " + result.assemblies.Count());
                }
            } catch (Exception error) { UnityEngine.Debug.LogException(error); EditorApplication.Exit(1); }
        }
        public static void BuildAndroid() { Build(BuildTarget.Android); }
        public static void BuildIOS() { Build(BuildTarget.iOS); }
        public static void Setup() {
            try {
                var debug = AppDomain.CurrentDomain.GetAssemblies().Single(assembly => assembly.GetName().Name is "RiseOn.Debug.Editor");
                var settings = debug.GetType("RiseOn.Debug.Editor.DebugProjectSettings").GetMethod("Create", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, null);
                debug.GetType("RiseOn.Debug.Editor.DebugCompiler").GetMethod("Apply", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new[] { settings });
            } catch (Exception error) { UnityEngine.Debug.LogException(error); EditorApplication.Exit(1); }
        }
        private static void Build(BuildTarget target) {
            try {
                var debug = AppDomain.CurrentDomain.GetAssemblies().Single(assembly => assembly.GetName().Name is "RiseOn.Debug.Editor");
                var settings = debug.GetType("RiseOn.Debug.Editor.DebugProjectSettings").GetMethod("Create", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, null);
                debug.GetType("RiseOn.Debug.Editor.DebugCompiler").GetMethod("Apply", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new[] { settings });
                if (target is BuildTarget.Android) {
                    var vendor = AppDomain.CurrentDomain.GetAssemblies().Single(assembly => assembly.GetName().Name is "Google.Play.Games").GetType("GooglePlayGames.PlayGamesSettings");
                    var instance = vendor.GetMethod("LoadInstance").Invoke(null, null);
                    if (instance == null) { Directory.CreateDirectory("Assets/RiseOn/Leaderboard/Resources"); instance = ScriptableObject.CreateInstance(vendor); AssetDatabase.CreateAsset((UnityEngine.Object)instance, "Assets/RiseOn/Leaderboard/Resources/PlayGamesSettings.asset"); }
                    vendor.GetProperty("AppId").SetValue(instance, "1"); EditorUtility.SetDirty((UnityEngine.Object)instance); AssetDatabase.SaveAssetIfDirty((UnityEngine.Object)instance);
                    var folder = "Assets/Plugins/Android/GooglePlayGamesManifest.androidlib"; Directory.CreateDirectory(folder);
                    File.WriteAllText(folder + "/AndroidManifest.xml", "<manifest xmlns:android=\"http://schemas.android.com/apk/res/android\" package=\"com.google.example.games.mainlibproj\"><application><meta-data android:name=\"com.google.android.gms.games.APP_ID\" android:value=\"1\"/><meta-data android:name=\"com.google.android.gms.games.SUPPRESS_GAME_PROFILE_CREATION\" android:value=\"true\"/></application></manifest>");
                    File.WriteAllText(folder + "/project.properties", "android.library=true");
                    PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel25; PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
                    PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64; PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
                    PlayerSettings.Android.useCustomKeystore = false;
                }
                if (target is BuildTarget.iOS) {
                    PlayerSettings.iOS.sdkVersion = iOSSdkVersion.SimulatorSDK;
                    PlayerSettings.iOS.simulatorSdkArchitecture = AppleMobileArchitectureSimulator.ARM64;
                    PlayerSettings.iOS.appleEnableAutomaticSigning = false;
                    var apple = AppDomain.CurrentDomain.GetAssemblies().Single(assembly => assembly.GetName().Name is "Apple.Core.Editor");
                    var type = apple.GetType("Apple.Core.AppleBuildProfile");
                    var profile = type.GetMethod("DefaultProfile").Invoke(null, null);
                    type.GetField("AutomateEntitlements").SetValue(profile, true); EditorUtility.SetDirty((UnityEngine.Object)profile); AssetDatabase.SaveAssets();
                }
                PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.FromBuildTargetGroup(BuildPipeline.GetBuildTargetGroup(target)), "com.riseon.leaderboard.probe");
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var probe = AppDomain.CurrentDomain.GetAssemblies().Select(assembly => assembly.GetType("LeaderboardNativeProbe")).First(type => type != null);
                new GameObject("Leaderboard native probe").AddComponent(probe); Directory.CreateDirectory("Assets/Probe"); EditorSceneManager.SaveScene(scene, "Assets/Probe/Native.unity"); AssetDatabase.Refresh();
                var path = target is BuildTarget.Android ? Path.Combine(Output, "leaderboard.apk") : Path.Combine(Output, "IOS"); Directory.CreateDirectory(Output);
                var result = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { "Assets/Probe/Native.unity" }, locationPathName = path, target = target, options = BuildOptions.None });
                if (result.summary.result is not UnityEditor.Build.Reporting.BuildResult.Succeeded) throw new InvalidOperationException(result.summary.result.ToString());
                UnityEngine.Debug.Log("LB_NATIVE_BUILD_OK " + target);
            } catch (Exception error) { UnityEngine.Debug.LogException(error); EditorApplication.Exit(1); }
        }
    }
}