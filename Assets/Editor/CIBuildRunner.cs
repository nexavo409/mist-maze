using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor.Build;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class CIBuildRunner
{
    static readonly string[] RequiredSceneNames =
    {
        GameScenes.Title,
        GameScenes.Stage1,
        GameScenes.Stage2,
        GameScenes.Stage3,
        GameScenes.Clear
    };

    [MenuItem("Tools/CI/Run Smoke Validation")]
    public static void RunSmokeValidation()
    {
        ValidationSummary summary = ValidateProject();
        PrintValidationSummary(summary);

        if (summary.ErrorCount > 0)
            throw new BuildFailedException($"Smoke validation failed with {summary.ErrorCount} errors.");
    }

    [MenuItem("Tools/CI/Build Windows64 (Smoke + Build)")]
    public static void BuildWindows64WithSmoke()
    {
        ValidationSummary summary = ValidateProject();
        PrintValidationSummary(summary);

        if (summary.ErrorCount > 0)
            throw new BuildFailedException($"Smoke validation failed with {summary.ErrorCount} errors.");

        string outputPath = GetCommandLineArg("buildOutput", "Builds/Windows/MistMaze.exe");
        BuildPlayerOptions options = new BuildPlayerOptions
        {
            scenes = GetEnabledBuildScenePaths(),
            target = BuildTarget.StandaloneWindows64,
            locationPathName = outputPath,
            options = BuildOptions.StrictMode
        };

        string directory = Path.GetDirectoryName(options.locationPathName);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        BuildReport report = BuildPipeline.BuildPlayer(options);
        if (report.summary.result != BuildResult.Succeeded)
            throw new BuildFailedException($"Build failed: {report.summary.result}");

        Debug.Log($"[CI] Build succeeded: {options.locationPathName}");
    }

    static ValidationSummary ValidateProject()
    {
        ValidationSummary summary = new ValidationSummary();
        Dictionary<string, string> enabledSceneByName = new Dictionary<string, string>(StringComparer.Ordinal);
        string[] buildScenes = GetEnabledBuildScenePaths();

        for (int i = 0; i < buildScenes.Length; i++)
        {
            string path = buildScenes[i];
            string sceneName = Path.GetFileNameWithoutExtension(path);
            if (!enabledSceneByName.ContainsKey(sceneName))
                enabledSceneByName.Add(sceneName, path);
        }

        for (int i = 0; i < RequiredSceneNames.Length; i++)
        {
            string requiredName = RequiredSceneNames[i];
            if (!enabledSceneByName.ContainsKey(requiredName))
                summary.AddError($"Build Settings missing required enabled scene: {requiredName}");
        }

        if (buildScenes.Length == 0)
        {
            summary.AddError("Build Settings has no enabled scenes.");
            return summary;
        }

        string firstSceneName = Path.GetFileNameWithoutExtension(buildScenes[0]);
        if (firstSceneName != GameScenes.Title)
            summary.AddWarning($"First scene is '{firstSceneName}'. Recommended first scene is '{GameScenes.Title}'.");

        for (int i = 0; i < RequiredSceneNames.Length; i++)
        {
            string sceneName = RequiredSceneNames[i];
            if (!enabledSceneByName.TryGetValue(sceneName, out string scenePath))
                continue;

            ValidateScene(sceneName, scenePath, summary);
        }

        return summary;
    }

    static void ValidateScene(string sceneName, string scenePath, ValidationSummary summary)
    {
        if (!File.Exists(scenePath))
        {
            summary.AddError($"Scene file not found: {scenePath}");
            return;
        }

        Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        if (!scene.IsValid() || !scene.isLoaded)
        {
            summary.AddError($"Failed to open scene: {scenePath}");
            return;
        }

        int missingScripts = CountMissingScripts(scene);
        if (missingScripts > 0)
            summary.AddError($"{sceneName}: missing script references detected ({missingScripts}).");

        if (sceneName == GameScenes.Title)
        {
            if (UnityEngine.Object.FindFirstObjectByType<TitleManager>() == null)
                summary.AddError("TitleScene: TitleManager not found.");
            if (UnityEngine.Object.FindFirstObjectByType<Canvas>() == null)
                summary.AddError("TitleScene: Canvas not found.");
            return;
        }

        if (sceneName == GameScenes.Clear)
        {
            if (UnityEngine.Object.FindFirstObjectByType<ClearSceneManager>() == null)
                summary.AddError("ClearScene: ClearSceneManager not found.");
            return;
        }

        // Gameplay scenes
        if (UnityEngine.Object.FindFirstObjectByType<PlayerMove>() == null)
            summary.AddError($"{sceneName}: PlayerMove not found.");

        if (UnityEngine.Object.FindFirstObjectByType<GameManager>() == null)
            summary.AddError($"{sceneName}: GameManager not found.");

        EnemyAI[] enemies = UnityEngine.Object.FindObjectsByType<EnemyAI>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        if (enemies.Length == 0)
            summary.AddWarning($"{sceneName}: EnemyAI not found.");

        if (UnityEngine.Object.FindFirstObjectByType<KeySpawner>() == null)
            summary.AddWarning($"{sceneName}: KeySpawner not found.");

        bool hasGoalTag = false;
        GameObject[] allObjects = UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (int i = 0; i < allObjects.Length; i++)
        {
            GameObject obj = allObjects[i];
            if (obj == null) continue;
            if (obj.CompareTag("Goal") || obj.name.IndexOf("Goal", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                hasGoalTag = true;
                break;
            }
        }
        if (!hasGoalTag)
            summary.AddWarning($"{sceneName}: Goal object (tag/name) not found.");
    }

    static int CountMissingScripts(Scene scene)
    {
        int count = 0;
        GameObject[] roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
            count += CountMissingScriptsRecursive(roots[i]);
        return count;
    }

    static int CountMissingScriptsRecursive(GameObject go)
    {
        int count = 0;
        Component[] components = go.GetComponents<Component>();
        for (int i = 0; i < components.Length; i++)
        {
            if (components[i] == null)
                count++;
        }

        Transform tr = go.transform;
        for (int i = 0; i < tr.childCount; i++)
            count += CountMissingScriptsRecursive(tr.GetChild(i).gameObject);

        return count;
    }

    static string[] GetEnabledBuildScenePaths()
    {
        List<string> scenes = new List<string>();
        EditorBuildSettingsScene[] buildScenes = EditorBuildSettings.scenes;
        for (int i = 0; i < buildScenes.Length; i++)
        {
            if (buildScenes[i].enabled)
                scenes.Add(buildScenes[i].path);
        }
        return scenes.ToArray();
    }

    static string GetCommandLineArg(string name, string defaultValue)
    {
        string[] args = Environment.GetCommandLineArgs();
        string key = "-" + name;

        for (int i = 0; i < args.Length; i++)
        {
            string arg = args[i];
            if (arg == key && i + 1 < args.Length)
                return args[i + 1];

            string prefix = key + "=";
            if (arg.StartsWith(prefix, StringComparison.Ordinal))
                return arg.Substring(prefix.Length);
        }

        return defaultValue;
    }

    static void PrintValidationSummary(ValidationSummary summary)
    {
        Debug.Log($"[CI] Smoke validation completed. errors={summary.ErrorCount}, warnings={summary.WarningCount}");

        for (int i = 0; i < summary.Errors.Count; i++)
            Debug.LogError("[CI][Smoke] " + summary.Errors[i]);

        for (int i = 0; i < summary.Warnings.Count; i++)
            Debug.LogWarning("[CI][Smoke] " + summary.Warnings[i]);
    }

    class ValidationSummary
    {
        public readonly List<string> Errors = new List<string>();
        public readonly List<string> Warnings = new List<string>();
        public int ErrorCount => Errors.Count;
        public int WarningCount => Warnings.Count;

        public void AddError(string message) => Errors.Add(message);
        public void AddWarning(string message) => Warnings.Add(message);
    }
}
