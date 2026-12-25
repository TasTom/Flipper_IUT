using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using VisualPinball.Engine.Game;
using VisualPinball.Engine.Game.Engines;
using VisualPinball.Engine.Math;
using VisualPinball.Unity;
using VisualPinball.Unity.Simulation;
using VpeBallManager = VisualPinball.Unity.BallManager;

/// <summary>
/// Relie <see cref="HorizonRules"/> aux mécanismes de la table : trois flippers, aimant et disque de la
/// Galaxie, trou noir et son jet, amarrage de la Station, rétrofusée. Le cycle de partie, le score et
/// l'interface restent ceux du projet (<see cref="GameManager"/>, <see cref="ScoreManager"/>).
/// </summary>
[DisallowMultipleComponent]
public sealed class HorizonVpeGame : MonoBehaviour, IGamelogicEngine
{
    [SerializeField] private TextAsset layoutJson;
    [SerializeField] private GameManager game;
    [SerializeField] private ScoreManager score;
    [SerializeField] private InputRouter input;
    [SerializeField] private TMPro.TMP_Text missionTitle;
    [SerializeField] private TMPro.TMP_Text missionGoal;
    [Tooltip("Billes visibles sur le quai de la Station, dans l'ordre d'amarrage.")]
    [SerializeField] private GameObject[] dockedBalls = Array.Empty<GameObject>();
    [Header("Réglages")]
    [SerializeField, Min(1)] private int startingBalls = 3;
    [SerializeField, Min(0f)] private float ballSaverSeconds = 12f;
    [SerializeField, Min(0f)] private float multiballSaverSeconds = 10f;
    [Tooltip("Vitesse du tir de la fronde, en mètres par seconde.")]
    [SerializeField] private float frondeSpeed = 3.3f;
    [SerializeField, Min(.1f)] private float frondeSweepSeconds = .42f;
    [SerializeField] private float nudgeForce = 6f;

    /// <summary>Un tir vient d'être validé.</summary>
    public event Action<HorizonShot> ShotMade;
    /// <summary>La bille avalée par le trou noir, puis recrachée (vrai).</summary>
    public event Action<bool> BlackHoleChanged;
    /// <summary>Astéroïde touché, de 0 à 2.</summary>
    public event Action<int> AsteroidHit;

    public HorizonRules Rules { get; } = new HorizonRules();
    public bool IsInitialized { get; private set; }
    /// <summary>Tir visé par la fronde, ou null quand l'aimant ne tient rien.</summary>
    public HorizonShot? FrondeTarget => heldBall != 0 ? layout.fronde[sweep].Shot : (HorizonShot?)null;
    public bool WaitingLaunch => IsInitialized && game.State == GameManager.GameState.ReadyToLaunch;
    public int LiveBalls => balls.Count;
    /// <summary>Commandes d'un joueur automatique (essais, démonstration), ajoutées à celles du joueur.</summary>
    public (bool left, bool right, bool launch) Pilot { get; set; }
    /// <summary>Position (mm sur le plan) et vitesse (mm/s) des billes en jeu.</summary>
    public IEnumerable<(Vector3 plan, Vector3 velocity)> BallStates => balls.Values.Select(b => (b.Plan, b.Velocity));
    public bool BallSaverOn => Time.time < saverEnds;

    private readonly HorizonSensors sensors = new HorizonSensors();
    private readonly List<(HorizonGate gate, bool forward)> crossed = new List<(HorizonGate, bool)>();
    private readonly Dictionary<int, Tracked> balls = new Dictionary<int, Tracked>();
    private readonly List<int> ids = new List<int>();
    private readonly List<Action> unbind = new List<Action>();
    private HorizonLayout layout;
    private Player player;
    private Transform playfield;
    private FlipperApi left, right, upper;
    private PlungerApi plunger;
    private KickerApi hole, wormhole;
    private MagnetApi magnet;
    private TurntableApi disc;
    private DropTargetApi[] shield;
    private PinballControls cabinet;
    private List<NativeInputApi.InputBinding> previousBindings, tableBindings;
    private IndustriesAudio audio;
    private bool lastLeft, lastRight, lastLaunch, tilted;
    private int heldBall, sweep, pending, warnings;
    private bool playerLaunch;
    private float sweepNext, heldUntil, frondeRest, saverEnds, lastNudge, shieldRaiseAt;

    private sealed class Tracked
    {
        public Transform Ball; public Vector3 Plan, Velocity, Rest; public float Moved, Seen, Immune; public bool Parked, InLane, Searched;
        public readonly float[] ShotAt = new float[HorizonRules.ShotCount]; public HorizonGate? Loop; public float LoopAt;
    }

    // ------------------------------------------------------------------ interface VPE

    public string Name => "Galaxie — Horizon";
    public GamelogicEngineSwitch[] RequestedSwitches => Array.Empty<GamelogicEngineSwitch>();
    public GamelogicEngineCoil[] RequestedCoils => Array.Empty<GamelogicEngineCoil>();
    public GamelogicEngineLamp[] RequestedLamps => Array.Empty<GamelogicEngineLamp>();
    public GamelogicEngineWire[] AvailableWires => Array.Empty<GamelogicEngineWire>();
#pragma warning disable CS0067 // Sorties demandées par l'interface, inutiles ici : les mécanismes sont pilotés directement.
    public event EventHandler<CoilEventArgs> OnCoilChanged;
    public event EventHandler<LampEventArgs> OnLampChanged;
    public event EventHandler<LampsEventArgs> OnLampsChanged;
    public event EventHandler<RequestedDisplays> OnDisplaysRequested;
    public event EventHandler<string> OnDisplayClear;
    public event EventHandler<DisplayFrameData> OnDisplayUpdateFrame;
#pragma warning restore CS0067
    public event EventHandler<SwitchEventArgs2> OnSwitchChanged;
    public event EventHandler<EventArgs> OnStarted;
    public void Switch(string id, bool closed) => OnSwitchChanged?.Invoke(this, new SwitchEventArgs2(id, closed));
    public void SetCoil(string id, bool enabled) { }
    public void SetLamp(string id, float value, bool isCoil = false, LampSource source = LampSource.Lamp) { }
    public bool GetSwitch(string id) => false;
    public bool GetCoil(string id) => false;
    public LampState GetLamp(string id) => LampState.Default;
    public void DisplayChanged(DisplayFrameData data) { }

    private void Awake()
    {
        WebGLSimulationFallback.ApplyNow();
        if (game == null) game = FindAnyObjectByType<GameManager>();
        if (score == null) score = FindAnyObjectByType<ScoreManager>();
        if (input == null) input = FindAnyObjectByType<InputRouter>();
        audio = GetComponent<IndustriesAudio>();
        cabinet = new PinballControls();
        cabinet.GamePlayPF.Enable();
        // Le clavier passe par InputRouter : VPE ne doit pas secouer la table en plus.
        previousBindings = NativeInputManager.ConfiguredBindings;
        tableBindings = new List<NativeInputApi.InputBinding>(previousBindings is { Count: > 0 }
            ? previousBindings : NativeInputManager.BuildDefaultBindings());
        tableBindings.RemoveAll(b => b.BindingType == (int)NativeInputApi.BindingType.Keyboard &&
            (NativeInputApi.InputAction)b.Action is NativeInputApi.InputAction.LeftNudge
                or NativeInputApi.InputAction.RightNudge or NativeInputApi.InputAction.CenterNudge);
        NativeInputManager.ConfiguredBindings = tableBindings;
    }

    public Task OnInit(Player p, TableApi api, VpeBallManager ballManager, CancellationToken ct)
    {
        if (ct.IsCancellationRequested || IsInitialized) return Task.CompletedTask;
        if (layoutJson == null || game == null || score == null || input == null)
        {
            Debug.LogWarning("[Horizon] Cotes ou gestionnaires manquants : partie inactive.", this);
            return Task.CompletedTask;
        }
        player = p;
        layout = HorizonLayout.Parse(layoutJson);
        playfield = GetComponentInChildren<PlayfieldComponent>().transform;
        left = api.Flipper("Flipper_Gauche"); right = api.Flipper("Flipper_Droit"); upper = api.Flipper("Flipper_Haut");
        plunger = api.Plunger("Plunger"); hole = api.Kicker("Trou_Noir"); wormhole = api.Kicker("Trou_De_Ver");
        magnet = GetComponentInChildren<MagnetComponent>()?.MagnetApi;
        disc = GetComponentInChildren<TurntableComponent>()?.TurntableApi;
        shield = Enumerable.Range(1, 3).Select(i => api.DropTarget("Bouclier_" + i)).ToArray();
        if (left == null || right == null || upper == null || plunger == null || hole == null || wormhole == null || shield.Any(t => t == null))
        {
            Debug.LogWarning("[Horizon] Éléments VPE manquants : reconstruire la table (Flipper > Galaxie).", this);
            return Task.CompletedTask;
        }

        foreach (var c in GetComponentsInChildren<BumperComponent>())
        {
            var bumper = api.Bumper(c); int rock = c.name[c.name.Length - 1] - '1';
            Bind(h => bumper.Hit += h, h => bumper.Hit -= h, _ => { Rules.Asteroid(); AsteroidHit?.Invoke(rock); audio?.Play(IndustriesSound.Bumper); });
        }
        for (int i = 0; i < shield.Length; i++)
        {
            int index = i; var target = shield[i];
            Bind(h => target.Hit += h, h => target.Hit -= h, _ => { Rules.ShieldHit(index); audio?.Play(IndustriesSound.Target); });
        }
        Bind(h => hole.Hit += h, h => hole.Hit -= h, e => StartCoroutine(Swallow(e.BallId)), always: true);
        Bind(h => wormhole.Hit += h, h => wormhole.Hit -= h, e => StartCoroutine(CrossWormhole(e.BallId)), always: true);
        if (magnet != null)
        {
            magnet.IsEnabled = false;
            Bind(h => magnet.BallGrabbed += h, h => magnet.BallGrabbed -= h, e => Catch(e.BallId), always: true);
        }
        foreach (var c in GetComponentsInChildren<SurfaceComponent>().Where(c => c.name.StartsWith("Sling")))
        {
            var sling = api.Surface(c);
            EventHandler handler = (_, __) => { if (CanScore) { Rules.Sling(); audio?.Play(IndustriesSound.Bumper); } };
            sling.Slingshot += handler; unbind.Add(() => sling.Slingshot -= handler);
        }
        var spinner = api.Spinner("Spinner");
        if (spinner != null)
        {
            EventHandler handler = (_, __) => { if (CanScore) Rules.Spin(); };
            spinner.Spin += handler; unbind.Add(() => spinner.Spin -= handler);
        }

        p.OnBallCreated += BallCreated; p.OnBallDestroyed += BallDestroyed;
        unbind.Add(() => { p.OnBallCreated -= BallCreated; p.OnBallDestroyed -= BallDestroyed; });
        Rules.Scored += (points, multiplied) => { if (multiplied) score.Add(points); else score.AddBonus(points); };
        Rules.Said += (text, seconds) => game.ShowMessage(text, seconds);
        Rules.ExtraBall += () => game.AwardExtraBall();
        Rules.MultiplierRaised += value => score.RaiseMultiplierTo(value);
        Rules.MultiballStarted += StartMultiball;
        Rules.MultiballEnded += SyncDisc;
        Rules.MissionEnded += (_, __) => SyncDisc();

        IsInitialized = true;
        game.ExternalBallRequested += ServeBall;
        game.NewGameStarted += ResetTable;
        game.StateChanged += OnState;
        if (TableSessionTransfer.TryConsume(gameObject.scene.name, out var session))
        {
            Rules.NewGame();
            game.ResumeExternalSession(session.Score, session.Balls, session.Multiplier);
        }
        else game.StartExternalGame(startingBalls);
        OnStarted?.Invoke(this, EventArgs.Empty);
        return Task.CompletedTask;
    }

    private void Bind(Action<EventHandler<HitEventArgs>> add, Action<EventHandler<HitEventArgs>> remove, Action<HitEventArgs> act, bool always = false)
    {
        EventHandler<HitEventArgs> handler = (_, e) => { if (always || CanScore) act(e); };
        add(handler); unbind.Add(() => remove(handler));
    }

    private bool CanPlay => IsInitialized && Time.timeScale > 0f && !SceneTransition.IsPlaying &&
        (game.State == GameManager.GameState.Playing || game.State == GameManager.GameState.ReadyToLaunch);
    private bool CanScore => CanPlay && !tilted;

    // ------------------------------------------------------------------ billes

    private sealed class Spawn : IBallCreationPosition
    {
        private readonly Vertex3D position, velocity;
        public Spawn(Vector3 plan, Vector3 speed)
        {
            const float k = HorizonLayout.Vpx, v = k * .01f; // mm/s vers unités VPX par pas de 10 ms
            position = new Vertex3D(plan.x * k, plan.y * k, plan.z * k);
            velocity = new Vertex3D(speed.x * v, speed.y * v, speed.z * v);
        }
        public Vertex3D GetBallCreationPosition() => position;
        public Vertex3D GetBallCreationVelocity() => velocity;
    }

    /// <summary>Crée une bille. Position en mm sur le plan, vitesse en mm/s.</summary>
    public int CreateBall(Vector3 plan, Vector3 velocity) => player.BallManager.CreateBall(new Spawn(plan, velocity));

    private void BallCreated(object _, BallEvent e) =>
        balls[e.BallId] = new Tracked { Ball = e.Ball.transform, Moved = Time.time, Seen = Time.time, Plan = PlanOf(e.Ball.transform), Rest = PlanOf(e.Ball.transform) };
    private void BallDestroyed(object _, BallEvent e) { balls.Remove(e.BallId); sensors.Forget(e.BallId); if (heldBall == e.BallId) heldBall = 0; }

    private Vector3 PlanOf(Transform ball) => HorizonLayout.ToPlan(playfield.InverseTransformPoint(ball.position));

    private void Remove(int id) { player.BallManager.DestroyBall(id); balls.Remove(id); sensors.Forget(id); }

    private int Relocate(int id, Vector3 plan, Vector3 velocity)
    {
        pending++;
        Remove(id);
        int created = CreateBall(plan, velocity);
        pending--;
        return created;
    }

    private static readonly Vector3 Lane = new Vector3(492.5f, 950f, 14f);

    private void ServeBall()
    {
        tilted = false; warnings = 0; saverEnds = 0f;
        Rules.NewBall();
        SyncShield(true); SyncDisc();
        StartCoroutine(PlaceInLane(.6f));
    }

    private IEnumerator PlaceInLane(float delay)
    {
        pending++;
        yield return new WaitForSeconds(delay);
        pending--;
        playerLaunch = true;
        CreateBall(Lane, Vector3.zero);
    }

    /// <summary>Envoie des billes sans attendre le joueur : multiball et bille sauvée.</summary>
    private IEnumerator AutoLaunch(int count, float delay)
    {
        pending += count;
        for (int i = 0; i < count; i++)
        {
            yield return new WaitForSeconds(i == 0 ? delay : 1.3f);
            pending--;
            CreateBall(Lane + Vector3.down * 20f, new Vector3(0f, -3900f, 0f));
            audio?.Play(IndustriesSound.Launch);
        }
    }

    private void StartMultiball(HorizonMultiball kind, int total)
    {
        saverEnds = Time.time + multiballSaverSeconds + total * 1.3f;
        SyncShield(false); SyncDisc();
        int missing = Mathf.Max(0, total - balls.Count - pending);
        if (kind == HorizonMultiball.Amarrage) StartCoroutine(Undock(total));
        else if (missing > 0) StartCoroutine(AutoLaunch(missing, 1.2f));
    }

    /// <summary>Les billes amarrées quittent la Station une à une.</summary>
    private IEnumerator Undock(int count)
    {
        pending += count;
        yield return new WaitForSeconds(1.4f);
        for (int i = 0; i < count; i++)
        {
            if (count - 1 - i < dockedBalls.Length && dockedBalls[count - 1 - i] != null) dockedBalls[count - 1 - i].SetActive(false);
            pending--;
            CreateBall(new Vector3(462f, 345f, 90f), new Vector3(0f, 350f, 0f));
            yield return new WaitForSeconds(1f);
        }
    }

    private void Drained(int id)
    {
        Remove(id);
        audio?.Play(IndustriesSound.Drain);
        if (game.State != GameManager.GameState.Playing && game.State != GameManager.GameState.ReadyToLaunch) return;
        if (!tilted && Time.time < saverEnds)
        {
            if (Rules.Multiball == HorizonMultiball.None) { saverEnds = 0f; game.ShowMessage("BILLE SAUVÉE", 1.8f); }
            StartCoroutine(AutoLaunch(1, .8f));
            return;
        }
        int left = balls.Count + pending;
        if (left == 1) Rules.EndMultiball();
        if (left > 0) return;
        Rules.EndMultiball();
        if (!tilted)
        {
            int bonus = Rules.EndOfBallBonus();
            if (bonus > 0) { score.AddBonus(bonus); game.ShowMessage("BONUS DE BILLE +" + bonus.ToString("N0"), 1.5f); }
        }
        // Le compteur descend ; GameManager redemande une bille ou clôt la partie.
        game.LoseBall();
    }

    // ------------------------------------------------------------------ mécanismes

    private IEnumerator Swallow(int id)
    {
        if (balls.TryGetValue(id, out var ball)) ball.Parked = true;
        pending++;
        if (CanScore) Shoot(HorizonShot.BlackHole);
        BlackHoleChanged?.Invoke(false);
        audio?.Play(IndustriesSound.Scoop);
        yield return new WaitForSeconds(1.3f);
        Remove(id);
        CreateBall(new Vector3(272f, 306f, 138f), new Vector3(0f, -750f, 0f));
        pending--;
        BlackHoleChanged?.Invoke(true);
        audio?.Play(IndustriesSound.Launch);
        shieldRaiseAt = Time.time + .6f;
    }

    private IEnumerator CrossWormhole(int id)
    {
        if (balls.TryGetValue(id, out var ball)) ball.Parked = true;
        if (CanScore) Shoot(HorizonShot.Wormhole);
        audio?.Play(IndustriesSound.Scoop);
        SyncDisc();
        yield return new WaitForSeconds(Rules.Multiball != HorizonMultiball.None ? .5f : 1.1f);
        // Vers la pointe du flipper droit : le joueur reprend la main.
        wormhole.Kick(161f, 13f);
        if (ball != null) { ball.Parked = false; ball.Moved = Time.time; }
    }

    private void Catch(int id)
    {
        if (heldBall != 0 || Time.time < frondeRest) return;
        heldBall = id; sweep = 0;
        sweepNext = Time.time + frondeSweepSeconds; heldUntil = Time.time + 7f;
        if (balls.TryGetValue(id, out var ball)) ball.Parked = true;
        Rules.FrondeCaught();
        audio?.Play(IndustriesSound.Target);
    }

    private void ReleaseFronde()
    {
        if (heldBall == 0) return;
        var aim = layout.fronde[sweep];
        int id = heldBall;
        heldBall = 0;
        frondeRest = Time.time + .6f;
        magnet.IsEnabled = false;
        // La bille repart exactement du centre : le tir est toujours celui que montre le curseur.
        float angle = aim.angle * Mathf.Deg2Rad, speed = frondeSpeed * 1000f;
        Relocate(id, new Vector3(layout.magnet[0], layout.magnet[1], 14f), new Vector3(Mathf.Sin(angle) * speed, -Mathf.Cos(angle) * speed, 0f));
        Rules.FrondeFired(aim.Shot, Time.time);
        audio?.Play(IndustriesSound.Launch);
    }

    private void SyncDisc()
    {
        if (disc != null) disc.MotorOn = Rules.Multiball != HorizonMultiball.None || Rules.Mission != HorizonMission.None;
    }

    /// <summary>Boucliers levés ou baissés selon les règles ; jamais relevés sous une bille.</summary>
    private void SyncShield(bool force)
    {
        bool open = Rules.Multiball != HorizonMultiball.None;
        for (int i = 0; i < shield.Length; i++)
        {
            bool down = open || (Rules.Shield & (1 << i)) != 0;
            if (shield[i].IsDropped == down) continue;
            if (!down && !force && balls.Values.Any(b => Mathf.Abs(b.Plan.y - 400f) < 32f && b.Plan.x > 220f && b.Plan.x < 324f)) continue;
            shield[i].IsDropped = down;
        }
    }

    private void Shoot(HorizonShot shot)
    {
        Rules.Shot(shot, Time.time);
        if (disc != null && (shot == HorizonShot.LoopLeft || shot == HorizonShot.LoopRight)) disc.SpinClockwise = shot == HorizonShot.LoopLeft;
        ShotMade?.Invoke(shot);
    }

    private void Crossed(int id, Tracked ball, HorizonGate gate, bool forward)
    {
        if (gate == HorizonGate.Launched && forward)
        {
            ball.InLane = false;
            // Protection et tirs d'adresse récompensent le lancer du joueur, jamais la relance d'une bille
            // sauvée : sinon elle se réarmerait elle-même et la partie ne finirait pas.
            if (playerLaunch)
            {
                playerLaunch = false;
                if (Rules.Multiball == HorizonMultiball.None) saverEnds = Time.time + ballSaverSeconds;
                Rules.Launched(Time.time);
            }
            game.NotifyBallLaunched();
            return;
        }
        if (!CanScore) return;
        switch (gate)
        {
            case HorizonGate.OrbitLeft when forward && Time.time > ball.Immune: Once(ball, HorizonShot.OrbitLeft); break;
            case HorizonGate.OrbitRight when forward: Once(ball, HorizonShot.OrbitRight); break;
            case HorizonGate.Comet when forward: Once(ball, HorizonShot.Comet); break;
            case HorizonGate.Station when forward:
                if (!Once(ball, HorizonShot.Station)) break;
                int dock = Rules.Locks;
                if (!Rules.TryLock()) break;
                if (dock < dockedBalls.Length && dockedBalls[dock] != null) dockedBalls[dock].SetActive(true);
                Remove(id);
                if (Rules.Multiball == HorizonMultiball.None) StartCoroutine(PlaceInLane(.8f));
                break;
            case HorizonGate.LoopLeft: Loop(ball, gate, forward, HorizonGate.LoopRight, HorizonShot.LoopRight); break;
            case HorizonGate.LoopRight: Loop(ball, gate, forward, HorizonGate.LoopLeft, HorizonShot.LoopLeft); break;
            case HorizonGate.Lane1: case HorizonGate.Lane2: case HorizonGate.Lane3:
                if (!forward) { Rules.Lane(gate - HorizonGate.Lane1); audio?.Play(IndustriesSound.Target); }
                break;
            case HorizonGate.InlaneLeft when !forward: Rules.Inlane(true); break;
            case HorizonGate.InlaneRight when !forward: Rules.Inlane(false); break;
            case HorizonGate.OutlaneLeft when !forward && Rules.TryKickback():
                int kicked = Relocate(id, new Vector3(27.5f, ball.Plan.y, 14f), new Vector3(0f, -2400f, 0f));
                if (balls.TryGetValue(kicked, out var fresh)) fresh.Immune = Time.time + 2f;
                audio?.Play(IndustriesSound.Launch);
                break;
        }
    }

    /// <summary>Une boucle compte quand la bille entrée d'un côté ressort de l'autre.</summary>
    private void Loop(Tracked ball, HorizonGate gate, bool forward, HorizonGate opposite, HorizonShot shot)
    {
        if (forward) { ball.Loop = gate; ball.LoopAt = Time.time; }
        else if (ball.Loop == opposite && Time.time - ball.LoopAt < 3f) { ball.Loop = null; Once(ball, shot); }
        else ball.Loop = null;
    }

    private bool Once(Tracked ball, HorizonShot shot)
    {
        if (Time.time - ball.ShotAt[(int)shot] < 1.2f) return false;
        ball.ShotAt[(int)shot] = Time.time;
        Shoot(shot);
        audio?.Play(IndustriesSound.Bonus);
        return true;
    }

    // ------------------------------------------------------------------ image par image

    private void Update()
    {
        if (!IsInitialized) return;
        bool canPlay = CanPlay && !tilted;
        ReadFlippers(canPlay);
        if (CanPlay)
        {
            if (canPlay) ReadNudge();
            ReadPlunger();
            Rules.Tick(Time.time);
            TrackBalls();
            UpdateMagnet();
            if (shieldRaiseAt < Time.time) SyncShield(false);
        }
        string title = heldBall != 0 ? "FRONDE : APPUYEZ SUR UN FLIPPER" : Rules.Title + " · " + Rules.Objective();
        if (missionTitle != null && missionTitle.text != title) missionTitle.text = title;
        if (missionGoal != null)
        {
            string goal = Rules.Mission == HorizonMission.None ? Rules.PlanetsDone + " / " + HorizonRules.MissionCount
                : Rules.Progress + "/" + Rules.Goal + "  " + Mathf.CeilToInt(Rules.MissionEnds - Time.time) + " s";
            if (missionGoal.text != goal) missionGoal.text = goal;
        }
    }

    private void ReadFlippers(bool canPlay)
    {
        bool l = canPlay && (Pilot.left || input.LeftFlipperHeld || cabinet.GamePlayPF.LeftFlipper.IsPressed());
        // La borne n'a que deux boutons : le flipper du haut suit aussi le bouton droit.
        bool r = canPlay && (Pilot.right || input.RightFlipperHeld || input.UpperFlipperHeld || cabinet.GamePlayPF.RightFlipper.IsPressed());
        if (l != lastLeft)
        {
            if (l) { left.RotateToEnd(); Rules.RotateLanes(false); } else left.RotateToStart();
            audio?.Play(l ? IndustriesSound.FlipperUp : IndustriesSound.FlipperDown);
            if (l) ReleaseFronde();
            lastLeft = l;
        }
        if (r == lastRight) return;
        if (r) { right.RotateToEnd(); upper.RotateToEnd(); Rules.RotateLanes(true); }
        else { right.RotateToStart(); upper.RotateToStart(); }
        audio?.Play(r ? IndustriesSound.FlipperUp : IndustriesSound.FlipperDown);
        if (r) ReleaseFronde();
        lastRight = r;
    }

    private void ReadNudge()
    {
        if (!input.TiltLeftPressed && !input.TiltRightPressed) return;
        player.Nudge(input.TiltLeftPressed ? 75f : 285f, nudgeForce);
        warnings = Time.time - lastNudge < 1.5f ? warnings + 1 : 1;
        lastNudge = Time.time;
        if (warnings == 3) game.ShowMessage("ATTENTION · TILT", 1.5f);
        if (warnings < 5) return;
        tilted = true; saverEnds = 0f;
        ReleaseFronde();
        game.ShowMessage("TILT", 3f);
    }

    private void ReadPlunger()
    {
        bool held = Pilot.launch || input.PlungerHeld || cabinet.GamePlayPF.LaunchBall.IsPressed();
        if (held && !lastLaunch) plunger.PullBack();
        if (!held && lastLaunch) { plunger.Fire(); audio?.Play(IndustriesSound.Launch); }
        lastLaunch = held;
    }

    private void TrackBalls()
    {
        ids.Clear(); ids.AddRange(balls.Keys);
        foreach (int id in ids)
        {
            if (!balls.TryGetValue(id, out var ball) || ball.Ball == null) continue;
            var plan = PlanOf(ball.Ball);
            float dt = Time.time - ball.Seen;
            if (dt > 0f) ball.Velocity = (plan - ball.Plan) / dt;
            ball.Plan = plan; ball.Seen = Time.time;
            ball.InLane = plan.x > 477f && plan.y > 170f;
            crossed.Clear();
            sensors.Track(id, plan, crossed);
            foreach (var (gate, forward) in crossed)
                if (balls.ContainsKey(id)) Crossed(id, ball, gate, forward);
            if (!balls.ContainsKey(id)) continue;
            if (!ball.InLane && plan.y > 1035f) { Drained(id); continue; }
            if (plan.z < -40f || plan.z > 260f || plan.x < -20f || plan.x > 534f || plan.y < -20f || plan.y > 1090f)
            {
                Debug.LogWarning($"[Horizon] Bille sortie de la table en {plan} : replacée dans le lanceur.", this);
                Relocate(id, Lane, Vector3.zero);
                continue;
            }
            SearchBall(id, ball);
        }
    }

    /// <summary>Bille immobile : une pichenette, puis retour au milieu de la table.</summary>
    private void SearchBall(int id, Tracked ball)
    {
        if ((ball.Plan - ball.Rest).sqrMagnitude > 64f) { ball.Rest = ball.Plan; ball.Moved = Time.time; }
        if (ball.Parked || ball.InLane || lastLeft || lastRight) { ball.Moved = Time.time; return; }
        if (Time.time - ball.Moved < 3.5f) return;
        Debug.Log($"[Horizon] Bille immobile en {ball.Plan} : relancée.", this);
        bool again = ball.Searched;
        int fresh = Relocate(id, again ? new Vector3(235f, 600f, 14f) : ball.Plan + Vector3.forward,
            again ? new Vector3(60f, 100f, 0f) : new Vector3(UnityEngine.Random.Range(-500f, 500f), -500f, 0f));
        if (balls.TryGetValue(fresh, out var next)) next.Searched = !again;
    }

    private void UpdateMagnet()
    {
        if (magnet == null) return;
        if (heldBall != 0)
        {
            if (Time.time >= heldUntil) { ReleaseFronde(); return; }
            if (Time.time < sweepNext) return;
            sweep = (sweep + 1) % layout.fronde.Length;
            sweepNext = Time.time + frondeSweepSeconds;
            return;
        }
        // L'aimant ne s'allume que pour une bille qui redescend : il ne gêne jamais un tir.
        bool wanted = false;
        if (Rules.FrondeLit && Time.time > frondeRest && !tilted && Rules.Multiball == HorizonMultiball.None)
            foreach (var ball in balls.Values)
                if (!ball.Parked && ball.Plan.z < 30f && ball.Velocity.y > 0f && ball.Velocity.magnitude < 1700f &&
                    ((Vector2)ball.Plan - new Vector2(layout.magnet[0], layout.magnet[1])).sqrMagnitude < 60f * 60f) wanted = true;
        if (magnet.IsEnabled != wanted) magnet.IsEnabled = wanted;
    }

    private void ResetTable()
    {
        StopAllCoroutines();
        pending = 0; heldBall = 0; saverEnds = 0f; lastLaunch = false; tilted = false;
        foreach (int id in balls.Keys.ToArray()) Remove(id);
        sensors.Clear();
        foreach (var docked in dockedBalls) if (docked != null) docked.SetActive(false);
        Rules.NewGame();
        if (magnet != null) magnet.IsEnabled = false;
    }

    private void OnState(GameManager.GameState state)
    {
        if (state != GameManager.GameState.GameOver) return;
        left.RotateToStart(); right.RotateToStart(); upper.RotateToStart();
        lastLeft = lastRight = false;
        if (disc != null) disc.MotorOn = false;
    }

    private void OnDestroy()
    {
        foreach (var action in unbind) action();
        if (game != null)
        {
            game.ExternalBallRequested -= ServeBall;
            game.NewGameStarted -= ResetTable;
            game.StateChanged -= OnState;
        }
        cabinet?.Dispose();
        if (ReferenceEquals(NativeInputManager.ConfiguredBindings, tableBindings)) NativeInputManager.ConfiguredBindings = previousBindings;
    }
}
