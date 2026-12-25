#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using VisualPinball.Engine.Game;
using VisualPinball.Engine.Math;
using VisualPinball.Unity;

/// <summary>
/// Banc d'essai de la table Horizon : tire de vraies billes et note les portes franchies.
/// « direct » vise chaque entrée depuis les flippers ; « flips » laisse rouler la bille sur le
/// flipper et frappe à différents instants.
/// </summary>
public sealed class HorizonShotLab : MonoBehaviour
{
    public static string Report = "";
    public static bool Done;

    private readonly HorizonSensors sensors = new HorizonSensors();
    private readonly Dictionary<int, Run> runs = new Dictionary<int, Run>();
    private readonly List<(HorizonGate, bool)> crossed = new List<(HorizonGate, bool)>();
    private Player player;
    private TableApi api;
    private Transform playfield;
    private HorizonLayout layout;

    private sealed class Run
    {
        public string Name; public float Born, Still; public Vector3 Last, Top = new Vector3(0, 9999, 0); public Transform Ball;
        public readonly List<string> Events = new List<string>(); public readonly List<string> Path = new List<string>(); public bool Over; public float NextLog;
    }

    public static void Launch(string mode)
    {
        Done = false; Report = "";
        Application.runInBackground = true;
        new GameObject("HorizonShotLab").AddComponent<HorizonShotLab>().StartCoroutine(mode);
    }

    private void Awake()
    {
        player = FindAnyObjectByType<Player>();
        api = player.TableApi;
        playfield = FindAnyObjectByType<PlayfieldComponent>().transform;
        layout = HorizonLayout.Parse(UnityEditor.AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Data/HorizonLayout.json"));
        player.OnBallCreated += (_, e) => { if (pending != null) { pending.Ball = e.Ball.transform; runs[e.BallId] = pending; pending = null; } };
        foreach (var name in new[] { "Trou_Noir", "Trou_De_Ver" })
        {
            var kicker = api.Kicker(name); string label = name;
            kicker.Hit += (_, e) => { if (runs.TryGetValue(e.BallId, out var run)) { run.Events.Add(label); run.Over = true; } kicker.DestroyBall(); };
        }
    }

    private Run pending;

    public sealed class Spawn : IBallCreationPosition
    {
        private readonly Vertex3D position, velocity;
        public Spawn(Vector3 plan, Vector3 planVelocity)
        {
            float k = HorizonLayout.Vpx;
            position = new Vertex3D(plan.x * k, plan.y * k, plan.z * k);
            velocity = new Vertex3D(planVelocity.x * k * .01f, planVelocity.y * k * .01f, planVelocity.z * k * .01f); // mm/s vers unités par 10 ms
        }
        public Vertex3D GetBallCreationPosition() => position;
        public Vertex3D GetBallCreationVelocity() => velocity;
    }

    private Run Fire(string name, Vector3 plan, Vector3 velocity)
    {
        var run = pending = new Run { Name = name, Born = Time.time, Still = Time.time };
        player.BallManager.CreateBall(new Spawn(plan, velocity));
        return run;
    }

    private void Update()
    {
        foreach (var pair in runs.ToArray())
        {
            var run = pair.Value;
            if (run.Ball == null) { run.Over = true; runs.Remove(pair.Key); continue; }
            var p = HorizonLayout.ToPlan(playfield.InverseTransformPoint(run.Ball.position));
            crossed.Clear();
            sensors.Track(pair.Key, p, crossed);
            foreach (var (gate, up) in crossed) run.Events.Add(gate + (up ? "^" : "v"));
            if (p.y < run.Top.y) run.Top = p;
            if ((p - run.Last).sqrMagnitude > 4f) { run.Last = p; run.Still = Time.time; }
            if (Time.time > run.NextLog && run.Path.Count < 60) { run.Path.Add($"{p.x:0},{p.y:0},{p.z:0}"); run.NextLog = Time.time + .1f; }
            bool stuck = Time.time - run.Still > 1.5f;
            if (stuck) run.Events.Add($"BLOQUEE({p.x:0},{p.y:0},{p.z:0})");
            if (run.Over || stuck || p.y > 1035f || Time.time - run.Born > 9f) { run.Over = true; player.BallManager.DestroyBall(pair.Key); runs.Remove(pair.Key); sensors.Forget(pair.Key); }
        }
    }

    private IEnumerator direct()
    {
        yield return new WaitForSeconds(.5f);
        var from = new Dictionary<string, Vector2> {
            ["Orbite gauche"] = new Vector2(262, 880), ["Rampe Comète"] = new Vector2(262, 880), ["Trou de ver"] = new Vector2(270, 880),
            ["Horizon gauche"] = new Vector2(215, 880), ["Singularité"] = new Vector2(255, 880), ["Horizon droit"] = new Vector2(262, 880),
            ["Rampe Station"] = new Vector2(215, 880), ["Orbite droite"] = new Vector2(215, 880) };
        var all = new List<Run>();
        for (int i = 0; i < 3; i++) api.DropTarget("Bouclier_" + (i + 1)).IsDropped = true;
        foreach (float speed in new[] { 2400f, 3600f })
            foreach (var shot in layout.shots)
            {
                var a = from[shot.name]; var d = (new Vector2(shot.x, shot.y) - a).normalized;
                all.Add(Fire($"{shot.name} {speed / 1000:0.0}", new Vector3(a.x, a.y, 14f), new Vector3(d.x, d.y, 0f) * speed));
                // Une bille à la fois : elles se gêneraient entre elles.
                var run = all[all.Count - 1]; float limit = Time.time + 2.3f;
                while (Time.time < limit && !run.Over) yield return null;
                run.Name += $" [{Time.time - run.Born:0.0}s]"; Drop(run);
            }
        yield return Finish(all);
    }

    private void Drop(Run run)
    {
        foreach (var pair in runs.Where(r => r.Value == run).ToArray())
        { player.BallManager.DestroyBall(pair.Key); runs.Remove(pair.Key); sensors.Forget(pair.Key); }
        run.Over = true;
    }

    /// <summary>Note où se trouve la bille au moment de la frappe, puis sa direction 0,15 s plus tard.</summary>
    private void Mark(Run run)
    {
        if (run.Ball == null) return;
        run.Name += $" bille({run.Last.x:0},{run.Last.y:0})";
        StartCoroutine(Heading(run));
    }

    private IEnumerator Heading(Run run)
    {
        yield return new WaitForSeconds(.08f);
        var a = run.Last; float t = Time.time;
        yield return new WaitForSeconds(.05f);
        var d = run.Last - a;
        run.Name += $" angle={Mathf.Atan2(d.x, -d.y) * Mathf.Rad2Deg:0} v={d.magnitude / (Time.time - t) / 1000f:0.0}";
    }

    /// <summary>Éventail du flipper gauche : la bille roule à 0,4 m/s, frappée à une distance donnée du pivot.</summary>
    private IEnumerator fan()
    {
        yield return new WaitForSeconds(.4f);
        var left = api.Flipper("Flipper_Gauche");
        var u = new Vector2(.8665f, .4992f); var n = new Vector2(.4992f, -.8665f);
        var all = new List<Run>();
        for (float d = 10; d <= 82; d += 8)
        {
            var at = new Vector2(140, 915) + u * d + n * (24.8f - 4.5f * d / 80f);
            var run = Fire($"{d:00}", new Vector3(at.x, at.y, 13.6f), new Vector3(u.x, u.y, 0) * 400f);
            all.Add(run);
            yield return new WaitForSeconds(.05f);
            left.RotateToEnd(); Mark(run);
            yield return new WaitForSeconds(.16f);
            left.RotateToStart(); Drop(run);
            yield return new WaitForSeconds(.2f);
        }
        yield return Finish(all);
    }

    private IEnumerator flips()
    {
        yield return new WaitForSeconds(.5f);
        var left = api.Flipper("Flipper_Gauche"); var right = api.Flipper("Flipper_Droit"); var upper = api.Flipper("Flipper_Haut");
        var all = new List<Run>();
        // Les bas de couloir de gauche et de droite, puis le jet pour le flipper du haut, en parallèle.
        // Gauche et droite en alternance : leurs billes se cogneraient entre les deux pointes.
        for (int i = 0; i < 24; i++)
        {
            bool isLeft = i % 2 == 0;
            float delay = .80f + i / 2 * .012f, upperDelay = .30f + i * .012f;
            var main = isLeft ? left : right;
            var l = Fire($"{(isLeft ? "G" : "D")} {delay:0.000}", new Vector3(isLeft ? 68 : 402, 830, 14), new Vector3(0, 200, 0));
            var h = Fire($"H {upperDelay:0.000}", new Vector3(436, 590, 14), new Vector3(0, 50, 0));
            all.Add(l); all.Add(h);
            float t0 = Time.time; bool lr = false, up = false;
            while (Time.time < t0 + delay + .15f)
            {
                if (!up && Time.time >= t0 + upperDelay) { upper.RotateToEnd(); up = true; }
                if (!lr && Time.time >= t0 + delay) { main.RotateToEnd(); lr = true; Mark(l); }
                yield return null;
            }
            main.RotateToStart(); upper.RotateToStart();
            float limit = Time.time + 1.1f;
            while (Time.time < limit && !(l.Over && h.Over)) yield return null;
            Drop(l); Drop(h);
        }
        yield return Finish(all);
    }

    private IEnumerator Finish(List<Run> all)
    {
        float limit = Time.time + 10f;
        while (Time.time < limit && all.Any(r => !r.Over)) yield return null;
        Report = string.Join("\n", all.Select(r => $"{r.Name,-20} haut=({r.Top.x:0},{r.Top.y:0},{r.Top.z:0}) {string.Join(" ", r.Events)}"));
        File.WriteAllText("Logs/horizon_lab.txt", string.Join("\n", all.Select(r => r.Name + " :: " + string.Join(" ", r.Path))));
        Done = true;
        Destroy(gameObject);
    }
}
#endif
