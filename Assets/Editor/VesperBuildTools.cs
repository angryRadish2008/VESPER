using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Меню Vesper → Build: збирає гру в окрему програму (без редактора Unity).
// Результат: папка Builds/VESPER з файлом VESPER.exe — її можна заархівувати й віддати.
// Без вікна Unity: Unity.exe -batchmode -quit -projectPath <папка> -executeMethod VesperBuildTools.BuildWindows
public static class VesperBuildTools
{
    private const string OutputFolder = "Builds/VESPER";
    private const string ExeName = "VESPER.exe";

    [MenuItem("Vesper/Build/Windows game (.exe)")]
    public static void BuildWindows()
    {
        List<string> scenes = new List<string>();
        foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes)
        {
            if (scene.enabled && File.Exists(scene.path)) scenes.Add(scene.path);
        }
        if (scenes.Count == 0)
        {
            VesperDialogs.Show("Vesper Build", "У Build Settings немає сцен. Спочатку: Vesper → ★ Setup whole project.", "OK");
            return;
        }

        BuildPlayerOptions options = new BuildPlayerOptions
        {
            scenes = scenes.ToArray(),
            locationPathName = Path.Combine(OutputFolder, ExeName),
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        BuildSummary summary = report.summary;
        string fullPath = Path.GetFullPath(OutputFolder);

        if (summary.result == BuildResult.Succeeded)
        {
            string text = "Гру зібрано: " + Path.Combine(fullPath, ExeName) + "\n" +
                          "Сцен: " + scenes.Count + ", розмір: " + (summary.totalSize / (1024 * 1024)) + " МБ.\n\n" +
                          "Щоб віддати гру, заархівуйте всю папку " + OutputFolder + " (не лише .exe).";
            Debug.Log("Vesper Build: " + text);
            if (!Application.isBatchMode) EditorUtility.RevealInFinder(Path.Combine(fullPath, ExeName));
            VesperDialogs.Show("Vesper Build", text, "OK");
        }
        else
        {
            string text = "Збірка не вдалася (" + summary.result + "), помилок: " + summary.totalErrors +
                          ". Подивіться червоні рядки в Console.";
            Debug.LogError("Vesper Build: " + text);
            VesperDialogs.Show("Vesper Build", text, "OK");
            if (Application.isBatchMode) EditorApplication.Exit(1);
        }
    }
}
