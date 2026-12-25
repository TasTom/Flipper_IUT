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

    private static readonly Type VoyageType = Type.GetType("GalaxyVoyage, Assembly-CSharp", throwOnError: true);
    private static readonly Type ShotType = Type.GetType("GalaxyShot, Assembly-CSharp", throwOnError: true);

    private static readonly string ProjectRoot = Directory.GetParent(Application.dataPath).FullName;

    [Test]
    public void LOdysseeEnchaineSeptEtapesPuisRecommence()
    {
        object voyage = NewVoyage();
        var steps = (Array)VoyageType.GetField("Steps").GetValue(null);
        string[] names = steps.Cast<object>().Select(s => (string)Value(s, "Name")).ToArray();
        CollectionAssert.AreEqual(new[]
        {
            "DÉCOLLAGE", "CONSTELLATION", "PLUIE D'ÉTOILES", "COMÈTE DE FEU", "TROU DE VER", "SUPERNOVA", "TROU NOIR"
        }, names);

        Assert.IsFalse(Register(voyage, "BlackHole"), "Un coup d'une étape future ne compte pas d'avance.");
        foreach (object step in steps)
        {
            string shot = Value(step, "Shot").ToString();
            for (int hit = 1; hit < (int)Value(step, "Required"); hit++)
                Assert.IsFalse(Register(voyage, shot), shot + " validé trop tôt.");
            Assert.IsTrue(Register(voyage, shot), shot + " doit terminer son étape.");
        }

        Assert.AreEqual(1, Value(voyage, "Voyages"));
        Assert.AreEqual(0, Value(voyage, "StepIndex"), "L'odyssée recommence après le trou noir.");
    }

    [Test]
    public void QuatrePlanetesDeclenchentUneSupernovaLimiteeDansLeTemps()
    {
        object voyage = NewVoyage();
        Assert.AreEqual("Charged", HitPlanet(voyage, 0, 0f));
        Assert.AreEqual("Ignored", HitPlanet(voyage, 0, 0f), "Une planète déjà alignée ne compte qu'une fois.");
        Assert.AreEqual("Charged", HitPlanet(voyage, 1, 0f));
        Assert.AreEqual("Charged", HitPlanet(voyage, 2, 0f));
        Assert.AreEqual("Aligned", HitPlanet(voyage, 3, 1f));
        Assert.AreEqual("Supernova", HitPlanet(voyage, 0, 12.9f));
        Assert.AreEqual("Charged", HitPlanet(voyage, 0, 13f), "La supernova s'arrête au bout de douze secondes.");
    }

    [Test]
    public void LesQuatreCouloirsSontNecessairesPuisSeReinitialisent()
    {
        object voyage = NewVoyage();
        MethodInfo pass = VoyageType.GetMethod("PassLane");
        bool Pass(int lane) => (bool)pass.Invoke(voyage, new object[] { lane });
        Assert.IsFalse(Pass(0)); Assert.IsFalse(Pass(0)); Assert.IsFalse(Pass(1)); Assert.IsFalse(Pass(2));
        Assert.IsTrue(Pass(3));
        Assert.AreEqual(0, Value(voyage, "LaneMask"));
    }

    [Test]
    public void VosgesManiaConserveSonParcours()
    {
        Array missions = VosgesMissions();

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
        StringAssert.Contains("galaxyScene: GalaxieHorizon", menu);

        string buildSettings = ReadProjectFile("ProjectSettings/EditorBuildSettings.asset");
        StringAssert.Contains("Assets/Scenes/GalaxieHorizon.unity", buildSettings);
        StringAssert.Contains("Assets/Scenes/GalaxieHorizon.unity", ReadProjectFile("Assets/Editor/BuildWebGL.cs"));
    }

    [Test]
    public void SceneGalaxieReposeSurIndustries()
    {
        string scene = ReadProjectFile("Assets/Scenes/Galaxie.unity");
        foreach (string script in new[] { "IndustriesVpeGame", "GalaxyOdyssey", "GalaxyCosmetic", "BackglassDisplay" })
            StringAssert.Contains(ReadMetaGuid("Assets/Scripts/" + script + ".cs.meta"), scene, script + " absent de Galaxie.");
        foreach (string asset in new[]
                 {
                     "Generated/Galaxie/GalaxiePlayfield_Mat.mat", "Generated/Galaxie/GalaxieSky_Mat.mat",
                     "Generated/Galaxie/GalaxieTheme.asset", "Generated/Galaxie/GalaxieTrouNoir.prefab",
                     "Audio/Galaxie/AmbianceGalaxie.wav"
                 })
            StringAssert.Contains(ReadMetaGuid("Assets/" + asset + ".meta"), scene, asset + " non utilisé.");

        // Ni l'ancienne base Vosges Mania, ni les machines de l'atelier.
        foreach (string name in new[] { "PinballTable", "MissionManager", "QualityScenery", "KineticWorkshop", "MiniatureScenery" })
            StringAssert.DoesNotContain("m_Name: " + name + "\n", scene.Replace("\r", ""), name + " ne doit plus être dans Galaxie.");
    }

    [Test]
    public void IndustriesGardeSonVocabulaire()
    {
        // Le thème est propre à Galaxie : Industries n'en référence aucun.
        string scene = ReadProjectFile("Assets/Scenes/Industries.unity");
        StringAssert.DoesNotContain(ReadMetaGuid("Assets/Generated/Galaxie/GalaxieTheme.asset.meta"), scene);
        var theme = ScriptableObject.CreateInstance(Type.GetType("VpeTableTheme, Assembly-CSharp", true));
        Assert.AreEqual("DOUBLE LIVRAISON · MULTIBALL", Value(theme, "multiballStart"));
        Assert.AreEqual("AUTOMATE ARRÊTÉ", Value(theme, "bossDefeated"));
        UnityEngine.Object.DestroyImmediate(theme);
    }

    [Test]
    public void AssetsGalaxiePresents()
    {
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

    private static object NewVoyage() => Activator.CreateInstance(VoyageType, 12f);

    private static bool Register(object voyage, string shot) =>
        (bool)VoyageType.GetMethod("Register").Invoke(voyage, new[] { Enum.Parse(ShotType, shot), null });

    private static string HitPlanet(object voyage, int index, float now) =>
        VoyageType.GetMethod("HitPlanet").Invoke(voyage, new object[] { index, now }).ToString();

    private static object Value(object target, string name) =>
        target.GetType().GetProperty(name)?.GetValue(target) ?? target.GetType().GetField(name).GetValue(target);

    private static Array VosgesMissions() => (Array)MissionManagerType
        .GetMethod("ValeursParDefaut", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);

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
