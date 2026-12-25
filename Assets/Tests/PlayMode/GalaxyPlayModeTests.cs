using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using VisualPinball.Engine.Game;
using VisualPinball.Engine.Math;
using VisualPinball.Unity;

/// <summary>
/// Vérifie Galaxie en jeu : le départ, puis chaque mécanique avec de vraies billes
/// VPE tirées sur les pièces. Aucune règle n'est appelée directement.
/// </summary>
public sealed class GalaxyPlayModeTests
{
    private static readonly Type GameType = Type.GetType("GameManager, Assembly-CSharp", true);
    private static readonly Type ScoreType = Type.GetType("ScoreManager, Assembly-CSharp", true);
    private static readonly Type EngineType = Type.GetType("IndustriesVpeGame, Assembly-CSharp", true);
    private static readonly Type OdysseyType = Type.GetType("GalaxyOdyssey, Assembly-CSharp", true);

    private Player player;
    private Transform playfield;
    private object game, score, engine, odyssey;

    [UnityTest]
    public IEnumerator LaPartieDemarre()
    {
        Time.timeScale = 1f;
        Application.runInBackground = true;
        SceneManager.LoadScene("Galaxie");
        yield return null;
        yield return FindTable();

        Assert.AreEqual("ReadyToLaunch", Get(game, "State").ToString());
        Assert.AreEqual(3, Get(game, "BallsRemaining"));
        Assert.AreEqual(0, Get(score, "Score"));
        Assert.AreEqual(1, Balls().Length, "Une bille doit attendre dans le lanceur.");
        Assert.AreEqual("DÉCOLLAGE", StepName());
        var label = GameObject.Find("MissionsLabel").GetComponent("TMP_Text");
        Assert.AreEqual("PRENEZ LA RAMPE", Get(label, "text"), "Le fronton doit annoncer la première étape.");
    }

    [UnityTest]
    public IEnumerator LesBillesDeclenchentRampePlanetesEtSupernova()
    {
        yield return OpenTable();

        // Rampe : première étape, sans avoir chargé de constellation.
        var ramp = UnityEngine.Object.FindObjectsByType<RampComponent>(FindObjectsInactive.Exclude).First(r => r.name == "Ramp1");
        Vector3 Point(int i)
        {
            var c = ramp.DragPoints[i].Center;
            float k = VisualPinball.Unity.Physics.ScaleInv;
            return playfield.InverseTransformPoint(ramp.transform.TransformPoint(new Vector3(c.X * k, c.Z * k, -c.Y * k)));
        }
        var axis = Point(1) - Point(0);
        axis.y = 0f;
        axis.Normalize();
        var start = Point(0) - axis * .06f;
        start.y = 0f;
        Shoot(start, axis * 3.5f);
        yield return Until(() => StepName() == "CONSTELLATION", 5f);
        Assert.AreEqual("CONSTELLATION", StepName(), "Un passage de rampe doit réussir le décollage.");
        Assert.GreaterOrEqual((int)Get(score, "Score"), 10000);
        ClearBalls();

        // Quatre planètes, chacune frappée par une vraie bille.
        var bumpers = new[] { "Bumper1", "Bumper2", "Bumper4", "Bumper5" };
        int multiplier = (int)Get(score, "Multiplier");
        for (int i = 0; i < bumpers.Length; i++)
        {
            int before = (int)Get(score, "Score");
            var bumper = UnityEngine.Object.FindObjectsByType<BumperComponent>(FindObjectsInactive.Exclude).First(b => b.name == bumpers[i]);
            Shoot(playfield.InverseTransformPoint(bumper.transform.position) + Vector3.left * .055f, Vector3.right * 1.5f);
            yield return Until(() => (int)Get(score, "Score") > before, 1.5f);
            Assert.Greater((int)Get(score, "Score"), before, bumpers[i] + " doit réagir.");
            ClearBalls();
            yield return null;
        }
        Assert.IsTrue(IsSupernova(), "Les quatre planètes alignées doivent déclencher la supernova.");
        Assert.Greater((int)Get(score, "Multiplier"), multiplier);
    }

    [UnityTest]
    public IEnumerator LeTrouDeVerRenvoieLaBilleParLesCouloirsDuHaut()
    {
        yield return OpenTable();
        var scoop = UnityEngine.Object.FindObjectsByType<KickerComponent>(FindObjectsInactive.Exclude).First(k => k.name == "Kicker1");
        var hole = playfield.InverseTransformPoint(scoop.transform.position);
        int lanes = 0;
        foreach (string name in new[] { "sw9", "sw8", "sw7", "sw6" })
            player.TableApi.Trigger(name).Hit += (_, __) => lanes++;

        // Quatre traversées : chaque sortie doit laisser rouler la bille dans son couloir.
        for (int pass = 1; pass <= 4; pass++)
        {
            int before = (int)Get(score, "Score");
            Shoot(hole + new Vector3(.03f, 0f, -.03f), new Vector3(-.5f, 0f, .5f));
            yield return Until(() => (int)Get(score, "Score") > before, 2f);
            Assert.Greater((int)Get(score, "Score"), before, "Le scoop doit capter la bille.");
            yield return Until(() => Balls().Length == 1 && Local(Balls()[0]).z > hole.z + .2f, 2f);
            Assert.AreEqual(1, Balls().Length, "Une bille entre, une seule ressort.");
            Assert.Greater(Local(Balls()[0]).z, hole.z + .2f, "La bille doit ressortir en haut du plateau.");
            yield return Until(() => lanes >= pass, 3f);
            Assert.GreaterOrEqual(lanes, pass, "Sortie " + pass + " bloquée en " + Local(Balls()[0]).ToString("F3"));
            yield return Until(() => Balls().Length == 0 || Local(Balls()[0]).z < -.20f, 3f);
            Assert.IsTrue(Balls().Length == 0 || Local(Balls()[0]).z < -.20f,
                "La bille doit quitter les couloirs : " + (Balls().Length > 0 ? Local(Balls()[0]).ToString("F3") : ""));
            ClearBalls();
            yield return null;
        }
        Assert.AreEqual(3, Get(game, "BallsRemaining"), "Traverser le trou de ver ne coûte aucune bille.");
    }

    [UnityTest]
    public IEnumerator TroisEtoilesOuvrentLeTrouNoir()
    {
        yield return OpenTable();
        var bank = new[] { "sw1", "sw2", "sw3" };
        foreach (string name in bank)
        {
            var target = UnityEngine.Object.FindObjectsByType<TargetComponent>(FindObjectsInactive.Exclude).First(t => t.name == name);
            var normal = playfield.InverseTransformDirection(target.transform.TransformDirection(Vector3.back));
            normal.y = 0f;
            normal.Normalize();
            int before = (int)Get(score, "Score");
            Shoot(playfield.InverseTransformPoint(target.transform.position) + normal * .06f, -normal * 1.5f);
            yield return Until(() => (int)Get(score, "Score") > before, 1.5f);
            ClearBalls();
            yield return null;
        }
        Assert.IsTrue((bool)Get(engine, "AutomateActive"), "Trois étoiles doivent ouvrir le trou noir.");
        Assert.IsNotNull(GameObject.Find("DisqueExterne"), "Le trou noir doit s'afficher à la place du bumper.");

        var boss = UnityEngine.Object.FindObjectsByType<BumperComponent>(FindObjectsInactive.Exclude).First(b => b.name == "Bumper3");
        int required = (int)Get(engine, "AutomateRequiredHits");
        for (int hit = 1; hit <= required; hit++)
        {
            Shoot(playfield.InverseTransformPoint(boss.transform.position) + Vector3.right * .055f, Vector3.left * 1.5f);
            yield return Until(() => (int)Get(engine, "AutomateHits") >= hit || !(bool)Get(engine, "AutomateActive"), 1.5f);
            ClearBalls();
            yield return new WaitForSeconds(.35f);
        }
        Assert.IsFalse((bool)Get(engine, "AutomateActive"), "Le trou noir doit se refermer après " + required + " coups.");
    }

    // ------------------------------------------------------------------ outils

    private IEnumerator OpenTable()
    {
        Time.timeScale = 1f;
        Application.runInBackground = true;
        SceneManager.LoadScene("Galaxie");
        yield return null;
        yield return FindTable();
        GameType.GetMethod("NotifyBallLaunched").Invoke(game, null);
        ClearBalls();
    }

    private IEnumerator FindTable()
    {
        engine = UnityEngine.Object.FindAnyObjectByType(EngineType);
        odyssey = UnityEngine.Object.FindAnyObjectByType(OdysseyType);
        Assert.IsNotNull(engine, "Moteur VPE absent de Galaxie.");
        Assert.IsNotNull(odyssey, "Odyssée absente de Galaxie.");
        game = UnityEngine.Object.FindAnyObjectByType(GameType);
        score = UnityEngine.Object.FindAnyObjectByType(ScoreType);
        player = ((Component)engine).GetComponent<Player>();
        playfield = UnityEngine.Object.FindAnyObjectByType<PlayfieldComponent>().transform;
        yield return Until(() => (bool)Get(engine, "IsInitialized") && Balls().Length == 1, 10f);
        var decor = playfield.Find("GalaxieDecor");
        Assert.IsNotNull(decor, "Le décor doit suivre le plateau, qui se recale au lancement.");
        Assert.IsEmpty(decor.GetComponentsInChildren<UnityEngine.Collider>(true), "Le décor doit rester sans collider.");
        // 4 planètes + 4 couloirs + au moins 1 spinner.
        Assert.GreaterOrEqual((int)Get(odyssey, "BoundContactCount"), 9, "Toutes les pièces doivent être reliées.");
    }

    private static IEnumerator Until(Func<bool> done, float seconds)
    {
        float end = Time.realtimeSinceStartup + seconds;
        while (!done() && Time.realtimeSinceStartup < end) yield return null;
    }

    private static BallComponent[] Balls() => UnityEngine.Object.FindObjectsByType<BallComponent>(FindObjectsInactive.Exclude);
    private Vector3 Local(BallComponent ball) => playfield.InverseTransformPoint(ball.transform.position);
    private void ClearBalls() { foreach (var ball in Balls()) player.BallManager.DestroyBall(ball.Id); }
    private void Shoot(Vector3 position, Vector3 velocity) => player.BallManager.CreateBall(new Shot(position, velocity));
    private object Voyage => Get(odyssey, "Voyage");
    private string StepName()
    {
        object step = Get(Voyage, "Current");
        return (string)step.GetType().GetField("Name").GetValue(step);
    }
    private bool IsSupernova() => (bool)Voyage.GetType().GetMethod("IsSupernova").Invoke(Voyage, new object[] { Time.time });

    private static object Get(object target, string name)
    {
        PropertyInfo property = target.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
        Assert.IsNotNull(property, "Propriété introuvable : " + name);
        return property.GetValue(target);
    }

    private sealed class Shot : IBallCreationPosition
    {
        private readonly Vertex3D position, velocity;
        public Shot(Vector3 p, Vector3 v)
        {
            float scale = VisualPinball.Unity.Physics.ScaleInv;
            position = new Vertex3D(p.x / scale, -p.z / scale, p.y / scale);
            velocity = new Vertex3D(v.x * .01f / scale, -v.z * .01f / scale, v.y * .01f / scale);
        }
        public Vertex3D GetBallCreationPosition() => position;
        public Vertex3D GetBallCreationVelocity() => velocity;
    }
}
