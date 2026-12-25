#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using VisualPinball.Unity;

/// <summary>
/// Essais de « Galaxie — Horizon » en jeu : « mechs » vérifie chaque mécanisme avec une vraie bille,
/// « bot » joue seul et relève ce qui se passe.
/// </summary>
public sealed class HorizonPlayLab : MonoBehaviour
{
    public static string Report = "";
    public static bool Done;
    private readonly StringBuilder log = new StringBuilder();
    private HorizonVpeGame table;
    private GameManager game;
    private float start;

    public static void Launch(string mode)
    {
        Done = false; Report = "";
        Application.runInBackground = true;
        new GameObject("HorizonPlayLab").AddComponent<HorizonPlayLab>().StartCoroutine(mode);
    }

    private void Awake()
    {
        table = FindAnyObjectByType<HorizonVpeGame>();
        game = FindAnyObjectByType<GameManager>();
        start = Time.time;
        table.ShotMade += shot => Log("tir " + shot);
        game.MessageChanged += (m, _) => { if (!string.IsNullOrEmpty(m)) Log("« " + m + " »"); };
        Application.logMessageReceived += OnLog;
    }

    private void OnDestroy() => Application.logMessageReceived -= OnLog;
    private void OnLog(string text, string stack, LogType type) { if (type != LogType.Log || text.StartsWith("[Horizon]")) Log(type + " " + text.Split('\n')[0]); }
    private void Log(string text) => log.Append($"\n{Time.time - start:0.0} {text}");

    private IEnumerator Until(System.Func<bool> condition, float seconds)
    {
        float end = Time.time + seconds;
        while (Time.time < end && !condition()) yield return null;
    }

    private string Balls() => string.Join(" ", table.BallStates.Select(b => $"({b.plan.x:0},{b.plan.y:0},{b.plan.z:0})"));

    private IEnumerator mechs()
    {
        var checks = new List<string>();
        void Check(string name, bool ok) { checks.Add((ok ? "OK    " : "ECHEC ") + name + "  " + Balls()); Log((ok ? "OK " : "ECHEC ") + name); }
        yield return Until(() => table.IsInitialized && table.LiveBalls == 1, 6f);
        Check("bille servie dans le couloir", table.LiveBalls == 1);
        yield return new WaitForSeconds(.7f);

        Log("au repos " + Balls());
        table.Pilot = (false, false, true);
        for (int i = 0; i < 4; i++) { yield return new WaitForSeconds(.3f); Log("traction " + Balls()); }
        table.Pilot = default;
        for (int i = 0; i < 4; i++) { yield return new WaitForSeconds(.1f); Log("tir " + Balls()); }
        yield return Until(() => table.BallStates.Any(b => b.plan.x < 270f && b.plan.y < 150f), 3f);
        Check("lancement jusqu'aux couloirs du haut", table.BallStates.Any(b => b.plan.x < 275f && b.plan.y < 200f) && game.State == GameManager.GameState.Playing);
        yield return Clear();

        table.CreateBall(new Vector3(24, 780, 14), new Vector3(0, 300, 0));
        yield return Until(() => table.BallStates.Any(b => b.plan.y < 600f), 2f);
        Check("rétrofusée", table.BallStates.Any(b => b.plan.y < 620f));
        yield return Clear();

        for (int i = 0; i < 3; i++) table.CreateBall(new Vector3(250 + 22 * i, 470, 14), new Vector3(0, -1500, 0));
        yield return Until(() => table.Rules.ShieldDown, 2.5f);
        Check("boucliers abattus : " + table.Rules.Shield, table.Rules.ShieldDown);
        yield return Clear();

        table.CreateBall(new Vector3(212, 640, 14), new Vector3(0, 250, 0));
        yield return Until(() => table.FrondeTarget != null, 2.5f);
        Check("aimant : bille saisie", table.FrondeTarget != null);
        yield return Until(() => table.FrondeTarget == HorizonShot.BlackHole || table.FrondeTarget == HorizonShot.LoopLeft, 5f);
        var aimed = table.FrondeTarget; HorizonShot? made = null;
        void Note(HorizonShot s) { if (made == null) made = s; }
        table.ShotMade += Note;
        table.Pilot = (true, false, false); yield return new WaitForSeconds(.15f); table.Pilot = default;
        yield return Until(() => made != null, 2.5f);
        table.ShotMade -= Note;
        Check($"fronde : visé {aimed}, obtenu {made}", made != null);
        yield return Clear();

        int hits = 0; void Count(int points, bool _) { if (points == 500) hits++; }
        table.Rules.Scored += Count;
        foreach (float x in new[] { 125f, 155f, 200f, 240f }) table.CreateBall(new Vector3(x, 140, 14), new Vector3(0, 300, 0));
        yield return new WaitForSeconds(2.5f);
        table.Rules.Scored -= Count;
        Check($"astéroïdes : {hits} chocs", hits >= 4);
        yield return Clear();

        bool spat = false; void Spat(bool s) => spat |= s;
        table.BlackHoleChanged += Spat;
        table.CreateBall(new Vector3(272, 460, 14), new Vector3(0, -1500, 0));
        yield return Until(() => spat, 4f);
        Check("trou noir : bille avalée puis recrachée", spat);
        yield return Until(() => table.BallStates.Any(b => b.plan.x > 380f && b.plan.y > 560f && b.plan.y < 700f && b.plan.z < 45f), 4f);
        Check("jet de quasar : bille au flipper du haut", table.BallStates.Any(b => b.plan.x > 370f && b.plan.y > 550f && b.plan.y < 720f));
        table.BlackHoleChanged -= Spat;
        yield return Clear();

        table.Rules.EndMultiball();
        table.CreateBall(new Vector3(99, 600, 14), new Vector3(0, -2800, 0));
        yield return Until(() => table.Rules.LockLit, 3f);
        Check("Comète ouvre la Station", table.Rules.LockLit);
        yield return Clear();
        table.CreateBall(new Vector3(383, 560, 14), new Vector3(0, -2800, 0));
        yield return Until(() => table.Rules.Locks == 1, 3f);
        table.CreateBall(new Vector3(383, 560, 14), new Vector3(0, -2800, 0));
        bool inlane = false;
        yield return Until(() => inlane |= table.BallStates.Any(b => b.plan.x > 380f && b.plan.x < 424f && b.plan.y > 800f && b.plan.y < 860f), 3.5f);
        Check("Station fermée : la bille revient dans le couloir droit", inlane);
        Check("amarrage", table.Rules.Locks == 1);
        yield return Until(() => table.BallStates.Any(b => b.plan.x > 477f), 3f);
        Check("nouvelle bille au lanceur", table.BallStates.Any(b => b.plan.x > 477f));
        yield return Clear();

        table.CreateBall(new Vector3(158, 560, 14), new Vector3(0, -900, 0));
        yield return Until(() => table.Rules.Mission != HorizonMission.None, 2f);
        Check("trou de ver : mission lancée", table.Rules.Mission != HorizonMission.None);
        yield return Until(() => table.BallStates.Any(b => b.plan.y > 800f), 4f);
        Check("bille rendue vers le flipper droit", table.BallStates.Any(b => b.plan.y > 780f && b.plan.x > 215f));
        Report = string.Join("\n", checks) + "\n--- journal" + log;
        Done = true;
    }

    /// <summary>Personne aux flippers : chaque bille lancée doit finir au drain, sans rester coincée.</summary>
    private IEnumerator idle()
    {
        Time.timeScale = 3f;
        float end = Time.time + 150f, next = 0f;
        while (Time.time < end && game.State != GameManager.GameState.GameOver)
        {
            bool ready = game.State == GameManager.GameState.ReadyToLaunch && table.LiveBalls > 0;
            table.Pilot = (false, false, ready && Mathf.Repeat(Time.time, 2f) < 1.2f);
            if (Time.time >= next) { next = Time.time + 2f; Log($"{game.State} reste {game.BallsRemaining} {Balls()}"); }
            yield return null;
        }
        table.Pilot = default; Time.timeScale = 1f;
        Report = $"{game.State}, billes {game.BallsRemaining}\n--- journal" + log;
        Done = true;
    }

    /// <summary>Retire les billes sans les compter perdues : les règles gardent leur état.</summary>
    private IEnumerator Clear()
    {
        var player = FindAnyObjectByType<Player>();
        foreach (var ball in FindObjectsByType<BallComponent>(FindObjectsSortMode.None)) player.BallManager.DestroyBall(ball.Id);
        yield return new WaitForSeconds(.15f);
    }

    private IEnumerator bot()
    {
        var gates = new HorizonSensors(); var seen = new List<(HorizonGate, bool)>(); var trail = new StringBuilder();
        yield return Until(() => table.IsInitialized, 5f);
        float end = Time.time + 52f, leftUntil = 0, rightUntil = 0, leftRest = 0, rightRest = 0, pull = 0;
        var heat = new Dictionary<string, int>();
        while (Time.time < end)
        {
            bool inLane = false; float now = Time.time;
            int index = 0;
            foreach (var (p, v) in table.BallStates)
            {
                seen.Clear(); gates.Track(index++, p, seen);
                foreach (var (g, f) in seen) trail.Append($" {now - start:0}:{g}{(f ? "^" : "v")}");
                if (p.x > 477f) { if (p.y > 900f) inLane = true; continue; }
                bool low = p.z < 30f && p.y > 880f && p.y < 950f && v.y > -300f;
                if (low && p.x > 158f && p.x < 232f && now > leftRest && Random.value < .4f) { leftUntil = now + .18f; leftRest = now + .4f; }
                if (low && p.x > 238f && p.x < 312f && now > rightRest && Random.value < .4f) { rightUntil = now + .18f; rightRest = now + .4f; }
                if (p.z < 30f && p.x > 385f && p.x < 445f && p.y > 610f && p.y < 655f && now > rightRest) { rightUntil = now + .15f; rightRest = now + .4f; }
            }
            if (table.FrondeTarget != null && now > leftRest && Random.value < .02f) { leftUntil = now + .1f; leftRest = now + .4f; }
            pull = inLane ? pull + Time.deltaTime : 0f;
            table.Pilot = (now < leftUntil, now < rightUntil, pull > .3f && pull < 1.4f);
            if (pull > 1.45f) pull = 0f;
            yield return null;
        }
        Report = $"score {FindAnyObjectByType<ScoreManager>().Score:N0}, billes {game.BallsRemaining}, état {game.State}, planètes {table.Rules.PlanetsDone}, amarrées {table.Rules.Locks}, en jeu {Balls()}\n{trail}\n--- journal" + log;
        Done = true;
    }
}
#endif
