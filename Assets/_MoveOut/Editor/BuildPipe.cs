using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace MoveOut.EditorTools
{
    /// <summary>
    /// 命令列建置：
    ///   -executeMethod MoveOut.EditorTools.BuildPipe.Cli -moTarget webgl|mac|win|ios -moOut 目錄
    /// 成功時印出 MO_BUILD target=… result=Succeeded size=…
    /// </summary>
    public static class BuildPipe
    {
        static string Arg(string key)
        {
            var a = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(a, key);
            return i >= 0 && i + 1 < a.Length ? a[i + 1] : null;
        }

        public static void Cli()
        {
            var target = Arg("-moTarget") ?? "webgl";
            var outDir = Arg("-moOut") ?? Path.GetFullPath("Builds/" + target);
            var r = Build(target, outDir);
            EditorApplication.Exit(r == BuildResult.Succeeded ? 0 : 1);
        }

        public static BuildResult Build(string target, string outDir)
        {
            var opts = new BuildPlayerOptions
            {
                extraScriptingDefines = Arg("-moQA") == "1" ? new[] { "MOVEOUT_QA" } : Array.Empty<string>(),
                scenes = new[] { "Assets/_MoveOut/Scenes/Main.unity" },
                options = Arg("-moClean") == "1" ? BuildOptions.CleanBuildCache : BuildOptions.None,
            };
            switch (target)
            {
                case "webgl":
                    opts.target = BuildTarget.WebGL;
                    opts.locationPathName = outDir;
                    break;
                case "mac":
                    opts.target = BuildTarget.StandaloneOSX;
                    opts.locationPathName = Path.Combine(outDir, "TakeTheRoom.app");
                    break;
                case "win":
                    opts.target = BuildTarget.StandaloneWindows64;
                    opts.locationPathName = Path.Combine(outDir, "TakeTheRoom.exe");
                    break;
                case "ios":
                    opts.target = BuildTarget.iOS;
                    opts.locationPathName = outDir;
                    break;
                default:
                    Debug.LogError("MO_BUILD unknown target " + target);
                    return BuildResult.Failed;
            }
            if (target == "ios")
            {
                var sim = Arg("-moSim") == "1";
                PlayerSettings.iOS.sdkVersion = sim ? iOSSdkVersion.SimulatorSDK : iOSSdkVersion.DeviceSDK;
                if (sim) PlayerSettings.iOS.simulatorSdkArchitecture = AppleMobileArchitectureSimulator.ARM64;
            }
            Directory.CreateDirectory(outDir);
            if (EditorUserBuildSettings.activeBuildTarget != opts.target)
            {
                Debug.Log("MO_BUILD switching active target " + EditorUserBuildSettings.activeBuildTarget + " -> " + opts.target);
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildPipeline.GetBuildTargetGroup(opts.target), opts.target);
            }
            var report = BuildPipeline.BuildPlayer(opts);
            var s = report.summary;
            Debug.Log("MO_BUILD target=" + target + " result=" + s.result + " size=" + s.totalSize + " errors=" + s.totalErrors + " time=" + s.totalTime);
            return s.result;
        }
    }
}
