using System;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Marble.EditorTools
{
    public static class BuildTool
    {
        public static void Windows() => Build(BuildTarget.StandaloneWindows64, BuildTargetGroup.Standalone, "../builds/Windows/TerraceMarbles.exe");

        public static void WebGL() => Build(BuildTarget.WebGL, BuildTargetGroup.WebGL, "../builds/WebGL");

        static void Build(BuildTarget target, BuildTargetGroup group, string output)
        {
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ProjectSetup.ScenePath },
                locationPathName = output,
                target = target,
                targetGroup = group,
                options = BuildOptions.CompressWithLz4HC
            });
            var summary = report.summary;
            Debug.Log("[marble] build " + target + " " + summary.result + " errors=" + summary.totalErrors);
            if (summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }
    }
}
