using System;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public sealed class GalaxyTableTests
{
    private static readonly Type MissionManagerType =
        Type.GetType("MissionManager, Assembly-CSharp", throwOnError: true);

    private static readonly Type MainMenuControllerType =
        Type.GetType("MainMenuController, Assembly-CSharp", throwOnError: true);

    private static readonly MethodInfo DefaultMissionsForMethod =
        MissionManagerType.GetMethod("DefaultMissionsFor", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);

    private static readonly string ProjectRoot = Directory.GetParent(Application.dataPath).FullName;

    [Test]
    public void GalaxieProposeSeptMissionsThematiques()
    {
        Array missions = MissionsFor("Galaxie");

        Assert.AreEqual(7, missions.Length);
        Assert.AreEqual("DÉCOLLAGE", Field(missions, 0, "nom"));
        Assert.AreEqual("CONSTELLATION", Field(missions, 1, "nom"));
        Assert.AreEqual("PLUIE D'ÉTOILES", Field(missions, 2, "nom"));
        Assert.AreEqual("COMÈTE DE FEU", Field(missions, 3, "nom"));
        Assert.AreEqual("TROU DE VER", Field(missions, 4, "nom"));
        Assert.AreEqual("SUPERNOVA", Field(missions, 5, "nom"));
        Assert.AreEqual("TROU NOIR", Field(missions, 6, "nom"));

        Assert.AreEqual(2, Field(missions, 1, "multiplicateur"));
        Assert.AreEqual("Serie", Field(missions, 2, "but").ToString());
        Assert.AreEqual("TopLanes", Field(missions, 2, "cible"));
        Assert.AreEqual("Spinner", Field(missions, 3, "but").ToString());
        Assert.AreEqual(3, Field(missions, 3, "quantite"));
        Assert.AreEqual("Portail", Field(missions, 4, "but").ToString());
        Assert.AreEqual(2, Field(missions, 4, "quantite"));
        Assert.AreEqual("Supernova", Field(missions, 5, "but").ToString());
        Assert.AreEqual(1, Field(missions, 5, "quantite"));
        Assert.AreEqual(true, Field(missions, 5, "debloqueLeBoss"));
        Assert.AreEqual("Ramp_Vosges_In", Field(missions, 0, "cible"));
        Assert.AreEqual("Boss_ProjetFinal", Field(missions, 6, "cible"));
    }

    [Test]
    public void VosgesManiaConserveSonParcours()
    {
        Array missions = MissionsFor("VosgesMania");

        Assert.AreEqual(7, missions.Length);
        Assert.AreEqual("DÉCOUVERTE DU CAMPUS", Field(missions, 0, "nom"));
        Assert.AreEqual("NUIT DE L'INFO", Field(missions, 6, "nom"));
    }

    [Test]
    public void MainMenuExposeEtLanceGalaxie()
    {
        MethodInfo playGalaxy = MainMenuControllerType.GetMethod("PlayGalaxy", BindingFlags.Instance | BindingFlags.Public);
        FieldInfo galaxyScene = MainMenuControllerType.GetField("galaxyScene", BindingFlags.Instance | BindingFlags.NonPublic);

        Assert.IsNotNull(playGalaxy, "MainMenuController.PlayGalaxy doit exister.");
        Assert.AreEqual(typeof(void), playGalaxy.ReturnType);
        Assert.AreEqual(0, playGalaxy.GetParameters().Length);
        Assert.IsNotNull(galaxyScene, "Le champ galaxyScene doit exister.");

        string menu = ReadProjectFile("Assets/Scenes/MainMenu.unity");
        StringAssert.Contains("m_Name: Btn_Galaxy", menu);
        StringAssert.Contains("m_MethodName: PlayGalaxy", menu);
        StringAssert.Contains("galaxyScene: Galaxie", menu);

        string buildSettings = ReadProjectFile("ProjectSettings/EditorBuildSettings.asset");
        StringAssert.Contains("Assets/Scenes/Galaxie.unity", buildSettings);
        StringAssert.Contains("Assets/Scenes/Galaxie.unity", ReadProjectFile("Assets/Editor/BuildWebGL.cs"));
    }

    [Test]
    public void SceneGalaxieEstCompleteEtThematisee()
    {
        string scene = ReadProjectFile("Assets/Scenes/Galaxie.unity");
        StringAssert.Contains("GalaxieCenterpiece", scene);
        StringAssert.Contains("m_Name: PinballTable", scene);
        StringAssert.Contains("m_Name: MissionManager", scene);
        StringAssert.Contains("m_Name: GameManager", scene);

        string cosmeticGuid = ReadMetaGuid("Assets/Scripts/GalaxyCosmetic.cs.meta");
        StringAssert.Contains(cosmeticGuid, scene, "La scène Galaxie doit porter l'animation décorative.");
        StringAssert.Contains("GalaxieMechanics", scene, "La scène Galaxie doit porter ses mécaniques originales.");
        StringAssert.Contains(ReadMetaGuid("Assets/Scripts/GalaxySupernova.cs.meta"), scene,
            "La scène Galaxie doit porter l'alignement des soleils et la supernova.");
        StringAssert.Contains(ReadMetaGuid("Assets/Scripts/GalaxyWormhole.cs.meta"), scene,
            "La scène Galaxie doit porter le trou de ver.");
        StringAssert.Contains(ReadMetaGuid("Assets/Scripts/GalaxyCometTracker.cs.meta"), scene,
            "La scène Galaxie doit relier le spinner à la comète de feu.");
        StringAssert.Contains(ReadMetaGuid("Assets/Generated/Galaxie/GalaxiePlayfield_Mat.mat.meta"), scene,
            "La scène Galaxie doit utiliser le matériau d'art spatial.");
        StringAssert.Contains(ReadMetaGuid("Assets/Generated/Galaxie/GalaxieSky_Mat.mat.meta"), scene,
            "La scène Galaxie doit utiliser le ciel spatial.");
        StringAssert.Contains(ReadMetaGuid("Assets/Audio/Galaxie/AmbianceGalaxie.wav.meta"), scene,
            "La scène Galaxie doit jouer sa propre ambiance musicale.");
        Assert.AreNotEqual(ReadProjectFile("Assets/Scenes/VosgesMania.unity"), scene,
            "Galaxie ne doit pas être une simple copie inchangée de VosgesMania.");

        foreach (string asset in new[]
                 {
                     "Assets/Art/Galaxie/GalaxiePlayfield.png",
                     "Assets/Art/Galaxie/GalaxieSky.png",
                     "Assets/Art/Galaxie/GalaxieBackglass.png",
                     "Assets/Art/Galaxie/GalaxieControlsCard.png",
                     "Assets/Art/Galaxie/GalaxieRulesCard.png",
                     "Assets/Generated/Galaxie/GalaxiePlayfield_Mat.mat",
                     "Assets/Generated/Galaxie/GalaxieSky_Mat.mat",
                     "Assets/Generated/Galaxie/GalaxieAnneau.asset",
                     "Assets/Audio/Galaxie/AmbianceGalaxie.wav",
                 })
        {
            string fullPath = Path.Combine(ProjectRoot, asset);
            Assert.IsTrue(File.Exists(fullPath), "Asset manquant : " + asset);
            Assert.Greater(new FileInfo(fullPath).Length, 1000, "Asset vide : " + asset);
        }
    }

    private static Array MissionsFor(string sceneName)
    {
        Assert.IsNotNull(DefaultMissionsForMethod, "MissionManager.DefaultMissionsFor doit exister.");
        return (Array)DefaultMissionsForMethod.Invoke(null, new object[] { sceneName });
    }

    private static object Field(Array missions, int index, string fieldName)
    {
        object mission = missions.GetValue(index);
        FieldInfo field = mission.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.Public);
        Assert.IsNotNull(field, "Champ de mission introuvable : " + fieldName);
        return field.GetValue(mission);
    }

    private static string ReadProjectFile(string relativePath)
    {
        string fullPath = Path.Combine(ProjectRoot, relativePath);
        Assert.IsTrue(File.Exists(fullPath), "Fichier projet introuvable : " + relativePath);
        return File.ReadAllText(fullPath);
    }

    private static string ReadMetaGuid(string relativePath)
    {
        string text = ReadProjectFile(relativePath);
        string line = text.Split('\n').FirstOrDefault(l => l.TrimStart().StartsWith("guid:", StringComparison.Ordinal));
        Assert.IsNotNull(line, "GUID introuvable dans " + relativePath);
        return line.Trim().Substring("guid:".Length).Trim();
    }
}
