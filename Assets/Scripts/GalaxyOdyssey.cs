using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using VisualPinball.Unity;

/// <summary>
/// Relie l'odyssée de Galaxie aux contacts VPE de la table : planètes (bumpers), couloirs du haut,
/// comète (spinner), rampe, trou de ver (scoop) et trou noir (boss). Aucun collider ajouté :
/// la physique reste celle de la table.
/// </summary>
[DisallowMultipleComponent]
public sealed class GalaxyOdyssey : MonoBehaviour
{
    [SerializeField] private IndustriesVpeGame engine;
    [SerializeField] private GameManager game;
    [SerializeField] private ScoreManager score;
    [Header("Pièces VPE")]
    [SerializeField] private string[] planetBumpers = { "Bumper1", "Bumper2", "Bumper4", "Bumper5" };
    [SerializeField] private string[] topLanes = { "sw9", "sw8", "sw7", "sw6" };
    [Header("Affichage")]
    [SerializeField] private TMP_Text stepText;
    [SerializeField] private TMP_Text progressText;
    [Tooltip("Anneau de chaque planète, dans l'ordre des bumpers.")]
    [SerializeField] private Renderer[] planetRings = Array.Empty<Renderer>();
    [Tooltip("Couleur de chaque anneau quand sa planète est alignée.")]
    [SerializeField] private Color[] planetColors = Array.Empty<Color>();
    [Header("Récompenses")]
    [SerializeField, Min(1f)] private float supernovaSeconds = 12f;
    [SerializeField, Min(0)] private int supernovaHitBonus = 2500;
    [SerializeField, Min(0)] private int wormholeBonus = 2500;
    [SerializeField, Min(0)] private int voyageBonus = 100000;

    private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
    private readonly List<Action> unbind = new List<Action>();
    private GalaxyVoyage voyage;
    private MaterialPropertyBlock block;
    private bool wasSupernova;
    private string shownStep, shownProgress;

    public GalaxyVoyage Voyage => voyage;
    public int BoundContactCount => unbind.Count;

    private void Awake()
    {
        voyage = new GalaxyVoyage(supernovaSeconds);
        block = new MaterialPropertyBlock();
        if (engine == null) engine = FindAnyObjectByType<IndustriesVpeGame>();
        if (game == null) game = FindAnyObjectByType<GameManager>();
        if (score == null) score = FindAnyObjectByType<ScoreManager>();
    }

    private void OnEnable()
    {
        if (engine == null || game == null || score == null)
        {
            Debug.LogWarning("[Galaxie] Table VPE ou gestionnaires manquants : odyssée inactive.", this);
            enabled = false;
            return;
        }
        engine.OnStarted += OnTableStarted;
        engine.ShotMade += OnShot;
        game.NewGameStarted += ResetVoyage;
        if (engine.IsInitialized) Bind();
    }

    private void OnDisable()
    {
        if (engine != null) { engine.OnStarted -= OnTableStarted; engine.ShotMade -= OnShot; }
        if (game != null) game.NewGameStarted -= ResetVoyage;
        foreach (var action in unbind) action();
        unbind.Clear();
    }

    private void OnTableStarted(object sender, EventArgs e) => Bind();

    private void Bind()
    {
        if (unbind.Count > 0) return;
        var api = engine.GetComponent<Player>()?.TableApi;
        if (api == null) return;
        for (int i = 0; i < planetBumpers.Length; i++)
        {
            int index = i;
            var bumper = api.Bumper(planetBumpers[i]);
            if (bumper == null) { Missing(planetBumpers[i]); continue; }
            EventHandler<HitEventArgs> hit = (_, __) => HitPlanet(index);
            bumper.Hit += hit; unbind.Add(() => bumper.Hit -= hit);
        }
        for (int i = 0; i < topLanes.Length; i++)
        {
            int index = i;
            var lane = api.Trigger(topLanes[i]);
            if (lane == null) { Missing(topLanes[i]); continue; }
            EventHandler<HitEventArgs> hit = (_, __) => PassLane(index);
            lane.Hit += hit; unbind.Add(() => lane.Hit -= hit);
        }
        foreach (var component in engine.GetComponentsInChildren<SpinnerComponent>())
        {
            var spinner = api.Spinner(component);
            if (spinner == null) continue;
            EventHandler spin = (_, __) => { if (engine.AcceptsHits) Register(GalaxyShot.Comet); };
            spinner.Spin += spin; unbind.Add(() => spinner.Spin -= spin);
        }
    }

    private void Missing(string piece) =>
        Debug.LogWarning($"[Galaxie] Pièce VPE '{piece}' introuvable : son coup ne comptera pas.", this);

    private void HitPlanet(int index)
    {
        if (!engine.AcceptsHits) return;
        switch (voyage.HitPlanet(index, Time.time))
        {
            case GalaxyVoyage.PlanetHit.Supernova:
                score.AddBonus(supernovaHitBonus);
                game.ShowMessage($"SUPERNOVA +{supernovaHitBonus:N0}", .8f);
                break;
            case GalaxyVoyage.PlanetHit.Charged when !engine.AutomateActive && !engine.MultiballActive:
                game.ShowMessage($"PLANÈTES ALIGNÉES {CountBits(voyage.PlanetMask)}/{GalaxyVoyage.PlanetCount}", 1.1f);
                break;
            case GalaxyVoyage.PlanetHit.Aligned:
                score.RaiseMultiplierTo(score.Multiplier + 1);
                game.ShowMessage("SUPERNOVA · FRAPPEZ LES PLANÈTES", 2.5f);
                Register(GalaxyShot.Supernova);
                break;
        }
    }

    private void PassLane(int index)
    {
        if (!engine.AcceptsHits) return;
        if (voyage.PassLane(index)) Register(GalaxyShot.TopLanes);
    }

    private void OnShot(VpeShot shot)
    {
        switch (shot)
        {
            case VpeShot.Ramp: Register(GalaxyShot.Ramp); break;
            case VpeShot.BankLoaded: Register(GalaxyShot.Constellation); break;
            case VpeShot.BossDefeated: Register(GalaxyShot.BlackHole); break;
            case VpeShot.Scoop:
                score.AddBonus(wormholeBonus);
                Register(GalaxyShot.Wormhole);
                break;
        }
    }

    private void Register(GalaxyShot shot)
    {
        int before = voyage.Voyages;
        if (!voyage.Register(shot, out var done)) return;
        score.AddBonus(done.Reward);
        if (voyage.Voyages > before)
        {
            score.AddBonus(voyageBonus);
            game.ShowMessage($"ODYSSÉE ACCOMPLIE +{done.Reward + voyageBonus:N0}", 4f);
        }
        else game.ShowMessage($"{done.Name} RÉUSSI +{done.Reward:N0}", 2.4f);
    }

    private void ResetVoyage()
    {
        voyage.Reset();
        wasSupernova = false;
    }

    private void Update()
    {
        bool supernova = voyage.IsSupernova(Time.time);
        if (wasSupernova && !supernova && engine.AcceptsHits) game.ShowMessage("FIN DE LA SUPERNOVA", 1.2f);
        wasSupernova = supernova;
        RefreshText();
        for (int i = 0; i < planetRings.Length; i++)
        {
            if (planetRings[i] == null) continue;
            var color = i < planetColors.Length ? planetColors[i] : Color.white;
            float gain = supernova ? 1.2f + .8f * Mathf.Sin(Time.time * 9f - i * 1.4f)
                : (voyage.PlanetMask & (1 << i)) != 0 ? 1.1f : .05f;
            block.Clear();
            block.SetColor(EmissionColor, color * gain);
            planetRings[i].SetPropertyBlock(block);
        }
    }

    /// <summary>Le fronton montre toujours le prochain coup utile : boss, multiball, puis étape.</summary>
    private void RefreshText()
    {
        string step, progress;
        if (engine.AutomateActive)
        { step = "FRAPPEZ LE TROU NOIR"; progress = engine.AutomateHits + " / " + engine.AutomateRequiredHits; }
        else if (engine.MultiballActive)
        { step = "JACKPOT AU TROU DE VER"; progress = "2 BILLES"; }
        else
        {
            var current = voyage.Current;
            // Le trou noir ne s'ouvre qu'une fois trois étoiles touchées : le dire évite un tir pour rien.
            step = current.Shot == GalaxyShot.BlackHole ? "3 ÉTOILES OUVRENT LE TROU NOIR" : current.Goal;
            progress = current.Shot == GalaxyShot.TopLanes ? CountBits(voyage.LaneMask) + " / " + GalaxyVoyage.LaneCount
                : current.Shot == GalaxyShot.Supernova ? CountBits(voyage.PlanetMask) + " / " + GalaxyVoyage.PlanetCount
                : voyage.Progress + " / " + current.Required;
        }
        if (stepText != null && step != shownStep) stepText.text = shownStep = step;
        if (progressText != null && progress != shownProgress) progressText.text = shownProgress = progress;
    }

    private static int CountBits(int mask)
    {
        int count = 0;
        for (; mask != 0; mask &= mask - 1) count++;
        return count;
    }
}
