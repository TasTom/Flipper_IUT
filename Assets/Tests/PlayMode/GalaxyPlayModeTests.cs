using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/// <summary>
/// Vérifie le parcours réel du menu vers la table Galaxie : chargement, démarrage de partie,
/// bille en jeu, mission thématique et enchaînement des missions.
/// </summary>
public sealed class GalaxyPlayModeTests
{
    private static readonly Type MenuType = Type.GetType("MainMenuController, Assembly-CSharp", throwOnError: true);
    private static readonly Type GameType = Type.GetType("GameManager, Assembly-CSharp", throwOnError: true);
    private static readonly Type ScoreType = Type.GetType("ScoreManager, Assembly-CSharp", throwOnError: true);
    private static readonly Type MissionType = Type.GetType("MissionManager, Assembly-CSharp", throwOnError: true);
    private static readonly Type BallManagerType = Type.GetType("BallManager, Assembly-CSharp", throwOnError: true);

    [UnityTest]
    public IEnumerator LeMenuLanceGalaxieEtLaPartieDemarre()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene("MainMenu");
        yield return null;
        yield return null;

        UnityEngine.Object menu = UnityEngine.Object.FindAnyObjectByType(MenuType);
        Assert.IsNotNull(menu, "MainMenuController introuvable dans MainMenu.");

        GameObject galaxyButton = GameObject.Find("Canvas/MenuPrincipal/Btn_Galaxy");
        Assert.IsNotNull(galaxyButton, "Le bouton Btn_Galaxy doit exister dans le menu principal.");
        UnityEngine.UI.Button button = galaxyButton.GetComponent<UnityEngine.UI.Button>();
        Assert.IsNotNull(button, "Btn_Galaxy doit porter un composant Button.");
        button.onClick.Invoke();

        float deadline = Time.realtimeSinceStartup + 20f;
        while (SceneManager.GetActiveScene().name != "Galaxie" && Time.realtimeSinceStartup < deadline)
        {
            yield return null;
        }

        Assert.AreEqual("Galaxie", SceneManager.GetActiveScene().name,
            "Le bouton Galaxie doit charger la scène Galaxie.");

        // Laisser la transition animée se terminer et les Start() de la scène s'exécuter.
        while ((Time.timeScale == 0f || GameObject.Find("TransitionOverlay") != null) &&
               Time.realtimeSinceStartup < deadline + 10f)
        {
            yield return null;
        }

        Assert.IsTrue(Time.timeScale > 0f, "Le temps doit reprendre après la transition.");
        Assert.IsNull(GameObject.Find("TransitionOverlay"), "La transition doit être terminée.");

        for (int i = 0; i < 12; i++) yield return null;

        object game = StaticInstance(GameType);
        object score = StaticInstance(ScoreType);
        object missions = StaticInstance(MissionType);
        object balls = StaticInstance(BallManagerType);
        Assert.IsNotNull(game, "GameManager absent de Galaxie.");
        Assert.IsNotNull(score, "ScoreManager absent de Galaxie.");
        Assert.IsNotNull(missions, "MissionManager absent de Galaxie.");
        Assert.IsNotNull(balls, "BallManager absent de Galaxie.");

        string state = GetProperty(game, "State").ToString();
        Assert.IsTrue(state == "ReadyToLaunch" || state == "Playing",
            "La partie Galaxie doit démarrer automatiquement, état=" + state);
        Assert.AreEqual(3, (int)GetProperty(game, "BallsRemaining"));
        Assert.AreEqual(0, (int)GetProperty(score, "Score"));
        Assert.AreEqual(1, (int)GetProperty(score, "Multiplier"));
        Assert.GreaterOrEqual((int)GetProperty(balls, "LiveBallCount"), 1, "Une bille doit être en jeu.");
        Assert.IsNotEmpty(GameObject.FindGameObjectsWithTag("Ball"), "La bille de scène doit être active.");

        Assert.AreEqual(7, (int)GetProperty(missions, "MissionCount"));
        Assert.AreEqual("DÉCOLLAGE", (string)GetProperty(missions, "ActiveName"));

        // La rampe Nébuleuse (même hôte interne que la rampe Vosges) valide la première mission.
        MethodInfo notifyRamp = MissionType.GetMethod("NotifyRampCompleted", BindingFlags.Instance | BindingFlags.Public);
        Assert.IsNotNull(notifyRamp);
        notifyRamp.Invoke(missions, new object[] { "Ramp_Vosges_In" });
        yield return null;
        Assert.AreEqual(1, (int)GetProperty(missions, "CompletedCount"));
        Assert.AreEqual("CONSTELLATION", (string)GetProperty(missions, "ActiveName"),
            "La mission suivante doit s'enchaîner après la rampe.");
    }

    private static object StaticInstance(Type type)
    {
        PropertyInfo property = type.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);
        if (property != null) return property.GetValue(null);
        FieldInfo field = type.GetField("Instance", BindingFlags.Public | BindingFlags.Static);
        Assert.IsNotNull(field, "Instance manquante sur " + type.Name);
        return field.GetValue(null);
    }

    private static object GetProperty(object target, string name)
    {
        PropertyInfo property = target.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
        Assert.IsNotNull(property, "Propriété introuvable : " + name);
        return property.GetValue(target);
    }
}
