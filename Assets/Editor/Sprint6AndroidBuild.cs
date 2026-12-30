using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class Sprint6AndroidBuild
{
    public static void Run()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Run in batch mode only.");
        Sprint3RegressionTests.RunBatch();
        MaterialsPersistenceTests.Run();

        var island = (TextureImporter)AssetImporter.GetAtPath("Assets/Art/Island/IslandBase.png");
        var android = island.GetPlatformTextureSettings("Android");
        if (!android.overridden || android.maxTextureSize != 4096 ||
            android.format != TextureImporterFormat.ASTC_6x6)
            throw new InvalidOperationException("Island Android import settings are incorrect.");

        const string apk = "Builds/Android/ParadiseTycoon-Sprint6.apk";
        Directory.CreateDirectory(Path.GetDirectoryName(apk));
        bool previous = EditorUserBuildSettings.buildAppBundle;
        try
        {
            EditorUserBuildSettings.buildAppBundle = false;
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                target = BuildTarget.Android,
                locationPathName = apk,
                options = BuildOptions.None
            });
            if (report.summary.result != BuildResult.Succeeded || !File.Exists(apk))
                throw new InvalidOperationException("APK build failed. Errors: " + report.summary.totalErrors);
            Debug.Log("SPRINT6 APK READY " + Path.GetFullPath(apk));
        }
        finally { EditorUserBuildSettings.buildAppBundle = previous; }
    }
}