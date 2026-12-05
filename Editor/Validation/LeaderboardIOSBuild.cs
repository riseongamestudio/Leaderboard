#if UNITY_EDITOR_OSX && UNITY_IOS
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;
namespace RiseOn.Leaderboard.Editor {
    internal static class LeaderboardIOSBuild {
        [PostProcessBuild(100)]
        private static void Link(BuildTarget target, string output) {
            if (target is not BuildTarget.iOS) return;
            var path = PBXProject.GetPBXProjectPath(output);
            var project = new PBXProject(); project.ReadFromFile(path);
            project.AddFrameworkToProject(project.GetUnityFrameworkTargetGuid(), "GameKit.framework", false);
            project.WriteToFile(path);
        }
    }
}
#endif