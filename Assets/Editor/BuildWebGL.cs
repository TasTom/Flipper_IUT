using System;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Build WebGL de Vosges Mania, pour la vitrine du portfolio.
///
/// Lançable par le menu <c>Pinball/WebGL/Build</c> ou en batchmode avec
/// <c>-executeMethod BuildWebGL.BuildFromCommandLine</c>. La sortie va dans
/// <c>Tools/build/WebGL/VosgesMania</c>, copiée ensuite dans le portfolio.
///
/// Les réglages sont posés ici plutôt que dans ProjectSettings : le projet
/// garde ses réglages Windows, et un build WebGL ne doit pas les modifier
/// durablement. Les propriétés sont atteintes par réflexion quand elles ont
/// changé de nom d'une version de Unity à l'autre.
/// </summary>
public static class BuildWebGL
{
    private const string OutputFolder = "Tools/build/WebGL/VosgesMania";
    private const string LogFolder = "Tools/unity/out";
    private const string LogFile = LogFolder + "/webgl-build.txt";

    private static readonly string[] Scenes =
    {
        "Assets/Scenes/MainMenu.unity",
        "Assets/Scenes/Main.unity",
        "Assets/Scenes/VosgesMania.unity",
        "Assets/Scenes/Industries.unity",
        "Assets/Scenes/GalaxieHorizon.unity",
    };

    [MenuItem("Pinball/WebGL/Build Vosges Mania")]
    public static void BuildFromMenu()
    {
        Build();
    }

    public static void BuildFromCommandLine()
    {
        int code = 0;
        try
        {
            Build();
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            File.AppendAllText(LogFile, exception + Environment.NewLine);
            code = 1;
        }
        EditorApplication.Exit(code);
    }

    private static void Build()
    {
        string project = Directory.GetParent(Application.dataPath).FullName;
        string output = Path.Combine(project, OutputFolder);
        Directory.CreateDirectory(output);
        Directory.CreateDirectory(Path.Combine(project, LogFolder));

        ConfigurePlayer();

        var options = new BuildPlayerOptions
        {
            scenes = Scenes,
            locationPathName = output,
            target = BuildTarget.WebGL,
            options = BuildOptions.None,
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        BuildSummary summary = report.summary;

        var builder = new StringBuilder();
        builder.AppendLine($"Result={summary.result} platform={summary.platform} size={summary.totalSize} duration={summary.totalTime} errors={summary.totalErrors} warnings={summary.totalWarnings}");
        foreach (BuildStep step in report.steps)
            foreach (BuildStepMessage message in step.messages)
                if (message.type == LogType.Error || message.type == LogType.Warning || message.type == LogType.Exception)
                    builder.AppendLine(message.type + ": " + message.content);
        File.WriteAllText(Path.Combine(project, LogFile), builder.ToString());

        if (summary.result != BuildResult.Succeeded)
            throw new InvalidOperationException($"WebGL build failed; see {LogFile}");
    }

    private static void ConfigurePlayer()
    {
        PlayerSettings.productName = "Vosges Mania";
        PlayerSettings.companyName = "IUT Vosges";
        PlayerSettings.WebGL.template = "PROJECT:VosgesMania";
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
        PlayerSettings.WebGL.decompressionFallback = true;
        PlayerSettings.WebGL.dataCaching = true;
        PlayerSettings.WebGL.nameFilesAsHashes = true;
        PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
        PlayerSettings.SetManagedStrippingLevel(BuildTargetGroup.WebGL, ManagedStrippingLevel.Low);

        // Noms stables à travers les versions de Unity : on n'échoue pas si une
        // propriété n'existe plus, on la laisse à sa valeur par défaut.
        SetBool("threadsSupport", false);
        SetBool("powerPreference", true);
        SetInt("memorySize", 1024);
        SetInt("initialMemorySize", 1024);
        SetInt("maximumMemorySize", 2048);
    }

    private static void SetBool(string name, bool value)
    {
        PropertyInfo property = typeof(PlayerSettings.WebGL).GetProperty(name, BindingFlags.Public | BindingFlags.Static);
        if (property != null && property.CanWrite && property.PropertyType == typeof(bool))
            property.SetValue(null, value);
    }

    private static void SetInt(string name, int value)
    {
        PropertyInfo property = typeof(PlayerSettings.WebGL).GetProperty(name, BindingFlags.Public | BindingFlags.Static);
        if (property != null && property.CanWrite && property.PropertyType == typeof(int))
            property.SetValue(null, value);
    }
}
