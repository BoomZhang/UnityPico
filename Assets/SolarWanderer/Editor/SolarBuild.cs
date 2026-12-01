using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>命令行/批处理构建入口：Unity -batchmode -executeMethod SolarBuild.BuildApk</summary>
public static class SolarBuild
{
    const string RequestKey = "SolarBuildRequested";
    const string TimeKey = "SolarBuildAt";

    [InitializeOnLoad]
    public static class Trigger
    {
        static Trigger()
        {
            EditorApplication.update += Tick;
        }

        static void Tick()
        {
            if (!SessionState.GetBool(RequestKey, false)) return;
            if (EditorApplication.timeSinceStartup - SessionState.GetFloat(TimeKey, 0f) < 4f) return;
            SessionState.SetBool(RequestKey, false);
            BuildApk();
        }
    }

    public static void RequestBuild()
    {
        SessionState.SetBool(RequestKey, true);
        SessionState.SetFloat(TimeKey, (float)EditorApplication.timeSinceStartup);
    }

    [MenuItem("SolarWanderer/Build APK")]
    public static void BuildFromMenu()
    {
        RequestBuild();
    }

    public static void BuildApk()
    {
        string projectRoot = Directory.GetParent(Application.dataPath).FullName;
        string apk = Path.Combine(projectRoot, "Builds", "SolarWanderer.apk");
        string resultPath = Path.Combine(projectRoot, "Builds", "build_result.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(apk));

        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.solarwanderer.vr");
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel29;
        PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
        EditorUserBuildSettings.buildAppBundle = false;

        var opts = new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/SolarWanderer.unity" },
            locationPathName = apk,
            target = BuildTarget.Android,
            options = BuildOptions.None
        };

        var report = BuildPipeline.BuildPlayer(opts);
        var s = report.summary;
        File.WriteAllText(resultPath,
            "result=" + s.result + " errors=" + s.totalErrors + " warnings=" + s.totalWarnings +
            " size=" + s.totalSize + " time=" + s.totalTime + " output=" + s.outputPath);

        if (s.result != BuildResult.Succeeded) EditorApplication.Exit(1);
    }
}
