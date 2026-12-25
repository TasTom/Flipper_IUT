using System;
using System.Collections.Generic;
using UnityEngine;
using VisualPinball.Unity;

/// <summary>
/// Spectacle de « Galaxie — Horizon » : inserts, planétaire, disque, Station et astéroïdes suivent les
/// règles. Purement visuel : aucune collision, aucun effet sur la bille ni sur le score.
/// </summary>
public sealed class HorizonShow : MonoBehaviour
{
    [Serializable] public struct Insert { public string id; public Renderer renderer; }

    [SerializeField] private HorizonVpeGame table;
    [SerializeField] private Insert[] inserts = Array.Empty<Insert>();
    [SerializeField] private Renderer[] planets = Array.Empty<Renderer>();
    [SerializeField] private Transform[] rocks = Array.Empty<Transform>();
    [Tooltip("Plateau VPE : sa verticale est l'axe de toutes les rotations.")]
    [SerializeField] private Transform surface;
    [SerializeField] private Transform disc, hole, stationWheel;
    [SerializeField] private Light holeLight, discLight, asteroidLight;
    [SerializeField] private Material ballMaterial, trailMaterial;
    [SerializeField] private Renderer holeRenderer, discRenderer, archRenderer;

    private static readonly int Emission = Shader.PropertyToID("_EmissionColor"), Base = Shader.PropertyToID("_BaseColor");
    private static readonly Color Ember = new Color(1f, .42f, .13f), Cream = new Color(1f, .86f, .62f),
        Teal = new Color(.12f, .78f, .74f), Red = new Color(1f, .16f, .1f);

    private readonly Dictionary<string, Renderer> byId = new Dictionary<string, Renderer>();
    private readonly Vector3[] rockScale = new Vector3[3];
    private readonly float[] rockHit = new float[3];
    private readonly List<Action> unbind = new List<Action>();
    private MaterialPropertyBlock block;
    private float flash, holePower = .4f, discSpin;
    private Color flashColor = Cream;
    private float discDirection = 1f;

    private void Awake()
    {
        block = new MaterialPropertyBlock();
        if (table == null) table = FindAnyObjectByType<HorizonVpeGame>();
        foreach (var insert in inserts) if (insert.renderer != null) byId[insert.id] = insert.renderer;
        for (int i = 0; i < rocks.Length && i < 3; i++) if (rocks[i] != null) rockScale[i] = rocks[i].localScale;
    }

    private void OnEnable()
    {
        if (table == null) return;
        table.ShotMade += OnShot; table.BlackHoleChanged += OnHole; table.AsteroidHit += OnRock;
        var player = table.GetComponentInParent<Player>();
        if (player == null) player = FindAnyObjectByType<Player>();
        if (player != null)
        {
            player.OnBallCreated += OnBall;
            unbind.Add(() => { if (player != null) player.OnBallCreated -= OnBall; });
        }
        unbind.Add(() => { table.ShotMade -= OnShot; table.BlackHoleChanged -= OnHole; table.AsteroidHit -= OnRock; });
    }

    private void OnDisable() { foreach (var action in unbind) action(); unbind.Clear(); }

    /// <summary>Bille claire et courte traînée : on la suit des yeux sur une affiche sombre et chargée.</summary>
    private void OnBall(object sender, BallEvent created)
    {
        if (created.Ball == null) return;
        if (ballMaterial != null)
            foreach (var part in created.Ball.GetComponentsInChildren<MeshRenderer>()) part.sharedMaterial = ballMaterial;
        if (trailMaterial == null || created.Ball.GetComponent<TrailRenderer>() != null) return;
        var trail = created.Ball.AddComponent<TrailRenderer>();
        trail.sharedMaterial = trailMaterial;
        trail.time = .11f; trail.minVertexDistance = .05f;
        trail.widthMultiplier = .3f; trail.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
        trail.startColor = new Color(1f, .9f, .72f, .5f); trail.endColor = new Color(1f, .5f, .2f, 0f);
        trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    private void OnShot(HorizonShot shot)
    {
        flash = 1f;
        flashColor = shot == HorizonShot.BlackHole ? Ember : shot == HorizonShot.Comet || shot == HorizonShot.OrbitLeft ? Teal : Cream;
        if (shot == HorizonShot.LoopLeft) discDirection = 1f; else if (shot == HorizonShot.LoopRight) discDirection = -1f;
    }
    private void OnHole(bool spat) => holePower = spat ? 2.4f : 3.2f;
    private void OnRock(int index) { if (index < rockHit.Length) rockHit[index] = 1f; }

    private void Update()
    {
        if (table == null || surface == null) return;
        float dt = Time.deltaTime, now = Time.time;
        var rules = table.Rules;
        flash = Mathf.MoveTowards(flash, 0f, dt * 2.2f);
        bool party = rules.Multiball != HorizonMultiball.None;

        float target = party ? 210f : rules.Mission != HorizonMission.None ? 95f : 16f;
        discSpin = Mathf.Lerp(discSpin, (table.FrondeTarget != null ? 420f : target) * discDirection, dt * 1.6f);
        if (disc != null) Turn(disc, discSpin * dt);
        holePower = Mathf.Lerp(holePower, rules.ShieldDown || party ? 1.25f : .4f, dt * 1.4f);
        if (hole != null) Turn(hole, -(40f + 260f * holePower) * dt);
        if (stationWheel != null) Turn(stationWheel, (rules.LockLit || party ? 46f : 10f) * dt);
        Glow(holeRenderer, Color.white, .5f + holePower);
        Glow(discRenderer, Color.white, .28f + .4f * flash + (table.FrondeTarget != null ? .5f : 0f));
        if (holeLight != null) holeLight.intensity = .5f + 1.7f * holePower;
        if (discLight != null) { discLight.color = Color.Lerp(Teal, flashColor, flash); discLight.intensity = .7f + 2.2f * flash; }

        float rockGlow = 0f;
        for (int i = 0; i < rocks.Length && i < 3; i++)
        {
            rockHit[i] = Mathf.MoveTowards(rockHit[i], 0f, dt * 5f);
            rockGlow = Mathf.Max(rockGlow, rockHit[i]);
            if (rocks[i] == null) continue;
            rocks[i].localScale = rockScale[i] * (1f + .09f * rockHit[i]);
            Turn(rocks[i], (6f + 3f * i) * dt);
        }
        if (asteroidLight != null) asteroidLight.intensity = .5f + 3f * rockGlow;

        for (int i = 0; i < planets.Length; i++)
        {
            if (planets[i] == null) continue;
            bool current = rules.Mission == (HorizonMission)i;
            Turn(planets[i].transform, (current ? 60f : 12f) * dt);
            float light = rules.PlanetDone(i) ? 1.05f : current ? .55f + .4f * Mathf.Sin(now * 6f) : .1f;
            Glow(planets[i], Color.white, light);
        }
        Inserts(rules, now, party);
    }

    private void Inserts(HorizonRules rules, float now, bool party)
    {
        float slow = .5f + .5f * Mathf.Sin(now * 5f), fast = Mathf.Repeat(now * 5f, 1f) < .5f ? 1f : .12f;
        for (int i = 0; i < HorizonRules.ShotCount; i++)
        {
            var shot = (HorizonShot)i;
            var (color, power) = table.FrondeTarget == shot ? (Cream, 3f) : rules.Lamp(shot) switch
            {
                HorizonLamp.Ready => (Teal, .55f + .75f * slow),
                HorizonLamp.Mission => (Cream, .4f + 1.9f * slow),
                HorizonLamp.Jackpot => (Ember, 2.6f * fast),
                HorizonLamp.Super => (Red, 3.4f * fast),
                _ => (Teal, .05f)
            };
            Lamp("Tir_" + shot, color, power);
            Lamp("Fronde_" + i, table.FrondeTarget == shot ? Cream : Ember, table.FrondeTarget == shot ? 3.4f : rules.FrondeLit ? .5f + .5f * Mathf.Sin(now * 4f - i * .8f) : .04f);
        }
        for (int i = 0; i < HorizonRules.MissionCount; i++)
        {
            bool now_ = rules.Mission == (HorizonMission)i, next = rules.Mission == HorizonMission.None && rules.NextMission == (HorizonMission)i;
            Lamp("Planete_" + PlanetIds[i], rules.PlanetDone(i) ? Cream : Ember, rules.PlanetDone(i) ? 1.7f : now_ ? 2.4f * fast : next ? .3f + .9f * slow : .04f);
        }
        for (int i = 0; i < 3; i++)
        {
            bool skill = rules.SkillLane == i && (rules.SkillActive || table.WaitingLaunch);
            Lamp("Couloir_" + (i + 1), skill ? Ember : Cream, skill ? 2.6f * fast : (rules.LanesLit & (1 << i)) != 0 ? 1.5f : .05f);
            Lamp("Amarre_" + (i + 1), Teal, i < rules.Locks ? 1.6f : i == rules.Locks && rules.LockLit ? 1.6f * fast : .05f);
        }
        Lamp("Retrofusee", Ember, rules.KickbackLit ? .7f + 1.1f * slow : .04f);
        Lamp("BilleBonus", Red, rules.ExtraBallLit ? 2.6f * fast : .04f);
        Lamp("Sauvetage", Cream, table.BallSaverOn ? 1.8f * fast : .03f);
        Glow(archRenderer, Ember, party ? .5f + .6f * slow : .25f);
    }

    /// <summary>Tourne autour de la verticale de la table : les axes propres des modèles importés sont couchés.</summary>
    private void Turn(Transform part, float degrees) => part.Rotate(surface.up, degrees, Space.World);

    private static readonly string[] PlanetIds = { "Mercure", "Venus", "Mars", "Jupiter", "Saturne" };

    private void Lamp(string id, Color color, float power)
    {
        if (!byId.TryGetValue(id, out var lamp)) return;
        block.Clear();
        block.SetColor(Base, color * .22f);
        // La teinte plafonne avant de saturer : un insert orange reste orange, seul son cœur blanchit.
        var glow = color * Mathf.Min(power, 1.1f);
        if (power > 1.1f) glow = Color.Lerp(glow, Color.white * 1.2f, Mathf.Min(.45f, (power - 1.1f) * .18f));
        block.SetColor(Emission, glow);
        lamp.SetPropertyBlock(block);
    }

    private void Glow(Renderer target, Color tint, float power)
    {
        if (target == null) return;
        block.Clear();
        block.SetColor(Emission, tint * power);
        target.SetPropertyBlock(block);
    }
}
