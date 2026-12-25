using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using VisualPinball.Unity;

/// <summary>« Galaxie — Horizon » en jeu : de vraies billes VPE, aucune règle appelée directement.</summary>
public sealed class HorizonPlayModeTests
{
    private static readonly Type GameType = Type.GetType("GameManager, Assembly-CSharp", true);
    private static readonly Type ScoreType = Type.GetType("ScoreManager, Assembly-CSharp", true);
    private static readonly Type TableType = Type.GetType("HorizonVpeGame, Assembly-CSharp", true);
    private object game, score, table;
    private Player player;

    [UnityTest]
    public IEnumerator LeBoutonGalaxieDuMenuOuvreCetteTable()
    {
        Time.timeScale = 1f;
        Application.runInBackground = true;
        SceneManager.LoadScene("MainMenu");
        yield return null;
        yield return null;
        var button = GameObject.Find("Canvas/MenuPrincipal/Btn_Galaxy")?.GetComponent<UnityEngine.UI.Button>();
        Assert.IsNotNull(button, "Le bouton Btn_Galaxy doit exister dans le menu principal.");
        button.onClick.Invoke();

        float end = Time.realtimeSinceStartup + 25f;
        while (Time.realtimeSinceStartup < end && !(SceneManager.GetActiveScene().name == "GalaxieHorizon" && Time.timeScale > 0f
            && GameObject.Find("TransitionOverlay") == null)) yield return null;
        Assert.AreEqual("GalaxieHorizon", SceneManager.GetActiveScene().name);
        yield return Bind();
        Assert.AreEqual("ReadyToLaunch", Get(game, "State").ToString());
        Assert.AreEqual(1, Balls().Length, "Une bille doit attendre dans le lanceur.");
    }

    [UnityTest]
    public IEnumerator LaTableDemarreAvecUneBilleAuLanceur()
    {
        yield return Open();
        Assert.AreEqual("ReadyToLaunch", Get(game, "State").ToString());
        Assert.AreEqual(3, Get(game, "BallsRemaining"));
        Assert.AreEqual(0, Get(score, "Score"));
        Assert.AreEqual(1, Balls().Length, "Une bille doit attendre dans le lanceur.");
    }

    [UnityTest]
    public IEnumerator LesTirsFontAvancerLesRegles()
    {
        yield return Open();
        Clear();
        Shoot(new Vector3(99, 600, 14), new Vector3(0, -2800, 0));
        yield return Until(() => Rules.LockLit, 4f);
        Assert.IsTrue(Rules.LockLit, "La rampe Comète doit ouvrir la Station.");
        Assert.Greater((int)Get(score, "Score"), 0);
        Clear();

        Shoot(new Vector3(158, 560, 14), new Vector3(0, -900, 0));
        yield return Until(() => Rules.Mission != HorizonMission.None, 3f);
        Assert.AreEqual(HorizonMission.Mercure, Rules.Mission, "Le trou de ver doit lancer la première mission.");
        Clear();

        for (int i = 0; i < 3; i++) Shoot(new Vector3(250 + 22 * i, 470, 14), new Vector3(0, -1500, 0));
        yield return Until(() => Rules.ShieldDown, 4f);
        Assert.IsTrue(Rules.ShieldDown, "Trois cibles abattues doivent ouvrir le trou noir.");
    }

    [UnityTest]
    public IEnumerator TroisBillesPerduesTerminentLaPartie()
    {
        yield return Open();
        // Bille mise en jeu puis envoyée au drain, une fois la protection de départ écoulée.
        Time.timeScale = 3f;
        for (int ball = 0; ball < 3; ball++)
        {
            yield return Until(() => Get(game, "State").ToString() == "ReadyToLaunch" && Balls().Length > 0, 6f);
            int left = (int)Get(game, "BallsRemaining");
            TableType.GetProperty("Pilot").SetValue(table, (false, false, true));
            yield return new WaitForSeconds(1.2f);
            TableType.GetProperty("Pilot").SetValue(table, (false, false, false));
            yield return Until(() => Get(game, "State").ToString() == "Playing", 4f);
            float end = Time.time + 90f;
            while (Time.time < end && Get(game, "State").ToString() != "GameOver" && (int)Get(game, "BallsRemaining") == left) yield return null;
            Assert.IsTrue(Get(game, "State").ToString() == "GameOver" || (int)Get(game, "BallsRemaining") == left - 1, "La bille perdue doit être décomptée.");
        }
        yield return Until(() => Get(game, "State").ToString() == "GameOver", 4f);
        Assert.AreEqual("GameOver", Get(game, "State").ToString());
    }

    [TearDown] public void Restore() => Time.timeScale = 1f;

    private IEnumerator Open()
    {
        Time.timeScale = 1f;
        Application.runInBackground = true;
        SceneManager.LoadScene("GalaxieHorizon");
        yield return null;
        yield return Bind();
    }

    private IEnumerator Bind()
    {
        yield return null;
        player = UnityEngine.Object.FindAnyObjectByType<Player>();
        game = UnityEngine.Object.FindAnyObjectByType(GameType);
        score = UnityEngine.Object.FindAnyObjectByType(ScoreType);
        table = UnityEngine.Object.FindAnyObjectByType(TableType);
        Assert.IsNotNull(table, "HorizonVpeGame introuvable.");
        yield return Until(() => (bool)Get(table, "IsInitialized") && Balls().Length == 1, 10f);
    }

    private static IEnumerator Until(Func<bool> condition, float seconds)
    {
        float end = Time.time + seconds;
        while (Time.time < end && !condition()) yield return null;
    }

    private HorizonRules Rules => (HorizonRules)Get(table, "Rules");
    private void Shoot(Vector3 plan, Vector3 velocity) => TableType.GetMethod("CreateBall", new[] { typeof(Vector3), typeof(Vector3) }).Invoke(table, new object[] { plan, velocity });
    private static BallComponent[] Balls() => UnityEngine.Object.FindObjectsByType<BallComponent>(FindObjectsInactive.Exclude);
    private void Clear() { foreach (var ball in Balls()) player.BallManager.DestroyBall(ball.Id); }

    private static object Get(object target, string name)
    {
        var property = target.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
        Assert.IsNotNull(property, "Propriété introuvable : " + name);
        return property.GetValue(target);
    }
}
