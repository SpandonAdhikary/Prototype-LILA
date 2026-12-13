using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Hearthwitch.EditorTools
{
    /// <summary>Development Windows build for the art capture (Builds/ArtCapture). Batch: -executeMethod Hearthwitch.EditorTools.ArtCaptureBuild.Build</summary>
    public static class ArtCaptureBuild
    {
        [MenuItem("Hearthwitch/Art/Build Art Capture (Win64 dev)")]
        public static void Build()
        {
            PixelFontBuilder.Build();
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = "Builds/ArtCapture/Hearthwitch.exe",
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.Development,
            });
            Debug.Log($"Hearthwitch: art capture build {report.summary.result}, {report.summary.totalErrors} errors, {report.summary.totalSize / (1024 * 1024)} MB.");
            if (Application.isBatchMode) EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
        }
    }
}
