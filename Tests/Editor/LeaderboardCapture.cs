using System;
using System.IO;
using System.Reflection;
using RiseOn.Leaderboard.Editor;
using RiseOn.Utils.Editor;
using Sirenix.OdinInspector.Editor;
using UnityEditor;
using UnityEngine;
namespace RiseOn.Leaderboard.Tests {
    internal sealed class LeaderboardCapture : EditorWindow {
        private LeaderboardSettingsProvider provider;
        private static LeaderboardCapture window;
        private static int index, frames;
        private static readonly int[] widths = { 300, 360, 300, 360, 300, 360 };
        private static string Folder => "D:/Temp/impl1204/work/leaderboard/screenshots";
        public static void Run() {
            try {
                Directory.CreateDirectory(Folder); LeaderboardArtifacts.Create();
                var settings = LeaderboardSettings.Load(); settings.boards.Clear(); EditorUtility.SetDirty(settings);
                window = CreateInstance<LeaderboardCapture>(); window.provider = new LeaderboardSettingsProvider(); window.titleContent = new GUIContent("Leaderboard settings");
                window.position = new Rect(-20000, -20000, widths[0], 1500); window.ShowUtility();
                EditorApplication.update += Tick;
            } catch (Exception error) { UnityEngine.Debug.LogException(error); EditorApplication.Exit(1); }
        }
        private void OnGUI() { provider?.OnGUI(""); }
        private void OnDisable() { provider?.OnDeactivate(); }
        private static void Tick() {
            try {
                window.Repaint(); if (++frames < 45) return;
                var parent = typeof(EditorWindow).GetField("m_Parent", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(window);
                var view = typeof(EditorWindow).Assembly.GetType("UnityEditor.GUIView"); var flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
                view.GetMethod("RepaintImmediately", flags).Invoke(parent, null);
                var rect = (Rect)parent.GetType().GetProperty("position", flags).GetValue(parent); var scale = EditorGUIUtility.pixelsPerPoint;
                var width = Mathf.RoundToInt(rect.width * scale); var height = Mathf.RoundToInt(rect.height * scale);
                var target = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32); var previous = RenderTexture.active; var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
                try {
                    view.GetMethod("GrabPixels", flags).Invoke(parent, new object[] { target, new Rect(0, 0, width, height) });
                    RenderTexture.active = target; texture.ReadPixels(new Rect(0, 0, width, height), 0, 0); texture.Apply();
                    var pixels = texture.GetPixels32(); var flipped = new Color32[pixels.Length]; for (var row = 0; row < height; row++) Array.Copy(pixels, row * width, flipped, (height - row - 1) * width, width);
                    texture.SetPixels32(flipped); texture.Apply(); File.WriteAllBytes(Folder + "/" + index + "-" + widths[index] + ".png", texture.EncodeToPNG());
                } finally { RenderTexture.active = previous; RenderTexture.ReleaseTemporary(target); DestroyImmediate(texture); }
                if (++index == widths.Length) { EditorApplication.update -= Tick; window.Close(); EditorApplication.Exit(0); return; }
                if (index is 2) {
                    var settings = LeaderboardSettings.Load(); var definition = new BoardDefinition { symbol = "LevelTime", scoreType = "LevelTimeScore", fields = new() { new ScoreField { symbol = "Level", max = 1000, unit = "levels" }, new ScoreField { symbol = "TimeMs", min = 0, max = 599999, unit = "ms", direction = ScoreDirection.Lower } } };
                    settings.boards.Add(definition); EditorUtility.SetDirty(settings); AssetDatabase.SaveAssetIfDirty(settings); SessionState.SetBool("Leaderboard.Board." + definition.guid, true);
                }
                if (index >= 2) {
                    var tree = (PropertyTree)typeof(LeaderboardSettingsProvider).GetField("tree", flags).GetValue(window.provider);
                    if (tree != null) { tree.UpdateTree(); Section.SetExpandedRecursively(tree.GetPropertyAtPath("boards"), true); }
                }
                if (index >= 4) typeof(LeaderboardSettingsProvider).GetField("scroll", flags).SetValue(window.provider, new Vector2(0, 600));
                frames = 0; window.position = new Rect(-20000, -20000, widths[index], 1500);
            } catch (Exception error) { File.WriteAllText(Folder + "/error.txt", error.ToString()); UnityEngine.Debug.LogException(error); EditorApplication.update -= Tick; EditorApplication.Exit(1); }
        }
    }
}