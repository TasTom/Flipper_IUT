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
    private static readonly Type SupernovaType = Type.GetType("GalaxySupernova, Assembly-CSharp", throwOnError: true);
    private static readonly Type WormholeType = Type.GetType("GalaxyWormhole, Assembly-CSharp", throwOnError: true);
    private static readonly Type CometType = Type.GetType("GalaxyCometTracker, Assembly-CSharp", throwOnError: true);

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

    [UnityTest]
    public IEnumerator LesMecaniquesOriginalesDeGalaxieRepondent()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene("Galaxie");
        yield return null;
        yield return null;
        for (int i = 0; i < 8; i++) yield return null;

        GameObject mechanics = GameObject.Find("GalaxieMechanics");
        Assert.IsNotNull(mechanics, "Le nœud GalaxieMechanics doit exister dans la scène Galaxie.");

        Component supernova = mechanics.GetComponent(SupernovaType);
        Component wormhole = mechanics.GetComponent(WormholeType);
        Component comet = mechanics.GetComponent(CometType);
        Assert.IsNotNull(supernova, "GalaxySupernova doit être attaché aux mécaniques Galaxie.");
        Assert.IsNotNull(wormhole, "GalaxyWormhole doit être attaché aux mécaniques Galaxie.");
        Assert.IsNotNull(comet, "GalaxyCometTracker doit être attaché aux mécaniques Galaxie.");

        Assert.AreEqual(3, (int)GetProperty(supernova, "SunCount"));
        Assert.AreEqual(0, (int)GetProperty(supernova, "AlignmentCount"));
        Assert.IsFalse((bool)GetProperty(supernova, "IsSupernova"));
        Assert.IsNotNull(GetProperty(wormhole, "ExitGate"), "La sortie du trou de ver doit être câblée.");

        object game = StaticInstance(GameType);
        object score = StaticInstance(ScoreType);
        Assert.IsNotNull(game);
        Assert.IsNotNull(score);
        if (GetProperty(game, "State").ToString() == "ReadyToLaunch")
        {
            GameType.GetMethod("NotifyBallLaunched", BindingFlags.Instance | BindingFlags.Public).Invoke(game, null);
        }

        MethodInfo registerSun = SupernovaType.GetMethod("RegisterSunHit", BindingFlags.Instance | BindingFlags.Public);
        Assert.IsNotNull(registerSun);
        registerSun.Invoke(supernova, new object[] { 0 });
        registerSun.Invoke(supernova, new object[] { 1 });
        Assert.AreEqual(2, (int)GetProperty(supernova, "AlignmentCount"));
        Assert.IsFalse((bool)GetProperty(supernova, "IsSupernova"));
        registerSun.Invoke(supernova, new object[] { 2 });

        Assert.IsTrue((bool)GetProperty(supernova, "IsSupernova"),
            "Les trois soleils alignés doivent déclencher la supernova.");
        Assert.AreEqual(3, (int)GetProperty(supernova, "AlignmentCount"));
        Assert.Greater((int)GetProperty(score, "Score"), 0, "La supernova doit verser son bonus.");
        Assert.GreaterOrEqual((int)GetProperty(score, "Multiplier"), 2, "La supernova doit élever le multiplicateur.");

        int beforeHit = (int)GetProperty(score, "Score");
        registerSun.Invoke(supernova, new object[] { 0 });
        Assert.AreEqual(1, (int)GetProperty(supernova, "SupernovaHits"),
            "Un coup de bumper pendant la supernova doit être compté.");
        Assert.Greater((int)GetProperty(score, "Score"), beforeHit,
            "Un coup de bumper pendant la supernova doit rapporter un bonus.");

        Rigidbody ball = null;
        foreach (GameObject candidate in GameObject.FindGameObjectsWithTag("Ball"))
        {
            Rigidbody body = candidate.GetComponent<Rigidbody>();
            if (body != null && body.gameObject.activeInHierarchy && !body.isKinematic) { ball = body; break; }
        }

        Assert.IsNotNull(ball, "Une bille active doit être disponible pour tester le trou de ver.");
        MethodInfo tryWarp = WormholeType.GetMethod("TryWarp", BindingFlags.Instance | BindingFlags.Public);
        Assert.IsNotNull(tryWarp);
        int beforeWarp = (int)GetProperty(score, "Score");
        bool warped = (bool)tryWarp.Invoke(wormhole, new object[] { ball });
        Assert.IsTrue(warped, "Le trou de ver doit accepter une bille en jeu.");
        Transform exitGate = (Transform)GetProperty(wormhole, "ExitGate");
        Assert.Less(Vector3.Distance(ball.position, exitGate.position), 0.5f,
            "La bille doit réapparaître à la sortie du trou de ver.");
        Assert.Greater(ball.linearVelocity.magnitude, 1f, "La bille doit être projetée hors du portail.");
        Assert.Greater((int)GetProperty(score, "Score"), beforeWarp, "Le trou de ver doit verser son bonus.");

        MethodInfo onSpinner = CometType.GetMethod("OnSpinnerHit", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(onSpinner);
        onSpinner.Invoke(comet, new object[] { null, null });
        Assert.AreEqual(1, (int)GetProperty(comet, "Hits"), "Chaque impact du spinner doit alimenter la comète de feu.");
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
