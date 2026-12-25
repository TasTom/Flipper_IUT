using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// État de la partie (GDD §Architecture) : cycle de jeu, billes restantes, fin de partie.
///
/// Ce composant ne connaît ni le score (<see cref="ScoreManager"/>), ni la physique des billes
/// (<see cref="BallManager"/>), ni l'affichage (<see cref="HudController"/>). Le GDD interdit
/// un script central unique : chacun de ces rôles vit dans son propre fichier et communique
/// par événements.
/// </summary>
public class GameManager : MonoBehaviour
{
    /// <summary>Étapes du cycle d'une partie.</summary>
    public enum GameState
    {
        /// <summary>Avant la première partie : la table est inerte.</summary>
        Attract,

        /// <summary>Bille en jeu, lanceur disponible.</summary>
        ReadyToLaunch,

        /// <summary>Bille lancée, partie en cours.</summary>
        Playing,

        /// <summary>Bille perdue, attente de la bille suivante.</summary>
        BallDrained,

        /// <summary>Plus de billes : écran de fin.</summary>
        GameOver,

        /// <summary>Partie suspendue (Échap).</summary>
        Paused,
    }

    public static GameManager Instance { get; private set; }

    [Header("Partie")]
    [SerializeField] private int startingBalls = 3;

    [Tooltip("Lance une partie automatiquement au démarrage de la scène.")]
    [SerializeField] private bool autoStartOnPlay = true;

    [Tooltip("Table à ouvrir quand le joueur rejoue après un Game Over. Vide pour rejouer sur cette table.")]
    [SerializeField] private string replayScene;
    private OnlineScoresPanel finalRanking;

    [Tooltip("Le moteur de table (VPE) fournit et retire les billes à la place de PhysX.")]
    [SerializeField] private bool externalBallLifecycle;
    public event Action ExternalBallRequested;
    public event Action NewGameStarted;

    [Tooltip("Délai avant la bille suivante, en secondes.")]
    [SerializeField] private float respawnDelay = 1.2f;

    [Header("Bille")]
    [SerializeField] private GameObject ballPrefab;
    [SerializeField] private Transform ballSpawnPoint;

    [Header("Touches de repli")]
    [Tooltip("Utilisées seulement si la scène n'a pas d'InputRouter.")]
    [SerializeField] private KeyCode restartKey = KeyCode.Return;
    [SerializeField] private KeyCode pauseKey = KeyCode.Escape;

    /// <summary>Émis à chaque changement d'état.</summary>
    public event Action<GameState> StateChanged;

    /// <summary>Émis avec le nombre de billes restantes.</summary>
    public event Action<int> BallsChanged;
    public event Action ExtraBallAwarded;

    /// <summary>Émis avec un message et sa durée d'affichage (0 : permanent).</summary>
    public event Action<string, float> MessageChanged;

    /// <summary>État courant de la partie.</summary>
    public GameState State { get; private set; } = GameState.Attract;

    /// <summary>Billes restantes, bille en jeu comprise.</summary>
    public int BallsRemaining { get; private set; }

    /// <summary>Point d'apparition des billes, utilisé aussi par l'anti-blocage.</summary>
    public Transform BallSpawnPoint => ballSpawnPoint;

    private Coroutine respawnRoutine;
    private float timeScaleBeforePause = 1f;
    private GameState stateBeforePause = GameState.Playing;
    private Bumper[] bumpers;
    private LoopGate[] loopGates;
    private RampGate[] rampGates;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning($"[GameManager] Un second gestionnaire existe sur '{name}' : il est ignoré.", this);
            enabled = false;
            return;
        }

        Instance = this;
        bumpers = FindObjectsByType<Bumper>();
        loopGates = FindObjectsByType<LoopGate>();
        rampGates = FindObjectsByType<RampGate>();
    }

    private void OnEnable()
    {
        if (BallManager.Instance != null)
        {
            BallManager.Instance.BallDrained += OnBallDrained;
        }
    }

    private void OnDisable()
    {
        if (BallManager.Instance != null)
        {
            BallManager.Instance.BallDrained -= OnBallDrained;
        }
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void Start()
    {
        if (externalBallLifecycle) return; // Le Player VPE démarre après l'initialisation de ses API.
        // BallManager a un DefaultExecutionOrder plus bas : son Awake/OnEnable a déjà eu lieu,
        // mais on se réabonne ici par sécurité si l'ordre change.
        if (BallManager.Instance != null)
        {
            BallManager.Instance.BallDrained -= OnBallDrained;
            BallManager.Instance.BallDrained += OnBallDrained;
        }

        if (autoStartOnPlay)
        {
            StartGame();
        }
        else
        {
            SetState(GameState.Attract);
            Broadcast("APPUIE SUR ENTRÉE", 0f);
        }
    }

    private void Update()
    {
        if (SceneTransition.IsPlaying) return;
        if (State == GameState.GameOver && finalRanking != null && finalRanking.HandlingFinalScore) return;
        if (ValidatePressed() && (State == GameState.GameOver || State == GameState.Attract))
        {
            Replay();
            return;
        }

        if (PausePressed())
        {
            TogglePause();
        }
    }

    internal void Replay()
    {
        if (State == GameState.GameOver && SceneTransition.CanLoad(replayScene))
        {
            TableSessionTransfer.Clear();
            if (SceneTransition.Play(replayScene, "NOUVELLE PARTIE")) return;
        }
        StartGame();
    }

    /// <summary>Démarre une nouvelle partie : score à zéro, billes rechargées.</summary>
    public void StartGame()
    {
        if (respawnRoutine != null)
        {
            StopCoroutine(respawnRoutine);
            respawnRoutine = null;
        }

        if (Time.timeScale == 0f)
        {
            TogglePause();
        }

        if (SupportsOnlineScores) StartCoroutine(OnlineScores.BeginRun());

        if (ScoreManager.Instance != null)
        {
            ScoreManager.Instance.ResetScore();
        }

        if (BallManager.Instance != null)
        {
            BallManager.Instance.ClearAll();
        }

        foreach (var gate in loopGates)
        {
            if (gate != null) { gate.ResetCompletions(); }
        }
        foreach (var gate in rampGates)
        {
            if (gate != null) { gate.ResetTracking(); }
        }
        if (MissionManager.Instance != null)
        {
            MissionManager.Instance.ResetMissions();
        }
        foreach (var bumper in bumpers)
        {
            if (bumper != null) { bumper.ResetHits(); }
        }

        BallsRemaining = startingBalls;
        BallsChanged?.Invoke(BallsRemaining);

        NewGameStarted?.Invoke();
        SpawnBall();
        Broadcast("BONNE PARTIE !", 2f);
    }

    public void ResumeExternalSession(int score, int balls, int restoredMultiplier)
    {
        if (!externalBallLifecycle) return;
        BallsRemaining = Mathf.Max(0, balls);
        ScoreManager.Instance?.RestoreSession(score, restoredMultiplier);
        BallsChanged?.Invoke(BallsRemaining);
        if (BallsRemaining > 0) SpawnBall();
        else EndGame();
    }

    public void StartExternalGame(int balls)
    {
        if (!externalBallLifecycle) return;
        startingBalls = Mathf.Max(1, balls);
        StartGame();
    }

    /// <summary>
    /// Point d'entrée historique du score, conservé pour <see cref="MissionManager"/>,
    /// <see cref="MultiballManager"/> et les cibles. Le score vit dans <see cref="ScoreManager"/>.
    /// </summary>
    public void AddScore(int points)
    {
        if (State == GameState.GameOver || ScoreManager.Instance == null)
        {
            return;
        }

        ScoreManager.Instance.Add(points);
    }

    public void AddBonus(int points)
    {
        if (State != GameState.GameOver && ScoreManager.Instance != null)
            ScoreManager.Instance.AddBonus(points);
    }

    /// <summary>
    /// Ajoute une bille supplémentaire (GDD §Modes avancés). Le compteur monte immédiatement :
    /// la bille en jeu n'est pas affectée, c'est la <i>prochaine</i> perte qui ne coûtera rien.
    /// </summary>
    public void AwardExtraBall()
    {
        if (State == GameState.GameOver || State == GameState.Attract)
        {
            return;
        }

        BallsRemaining++;
        BallsChanged?.Invoke(BallsRemaining);
        ExtraBallAwarded?.Invoke();
        Broadcast("BILLE SUPPLÉMENTAIRE !", 2f);
    }

    /// <summary>Appelé par le lanceur quand la bille part réellement.</summary>
    public void NotifyBallLaunched()
    {
        if (State == GameState.ReadyToLaunch)
        {
            SetState(GameState.Playing);
            Broadcast(string.Empty, 0.1f);
        }
    }

    /// <summary>
    /// Appelé par <see cref="BallManager"/> quand il ramène dans le couloir une bille qu'il
    /// n'a pas réussi à débloquer.
    ///
    /// Sans ce retour d'état, la partie resterait en <see cref="GameState.Playing"/> alors que
    /// la bille est immobile dans le couloir — un état pourtant normal à cet endroit. L'anti-
    /// blocage de <see cref="BallManager"/> la relancerait alors indéfiniment, toutes les
    /// <c>stuckDelay</c> secondes, et la partie n'avancerait plus jamais.
    /// </summary>
    public void NotifyBallReturnedToLane()
    {
        // Seule une partie en cours peut revenir en attente de lancement. Dans les autres
        // états, une bille immobile relève d'autre chose : on ne touche pas au cycle de jeu.
        if (State != GameState.Playing)
        {
            return;
        }

        SetState(GameState.ReadyToLaunch);
        Broadcast("BILLE RÉCUPÉRÉE", 2f);
    }

    /// <summary>
    /// Signale la perte d'une bille. Appelé par <see cref="DrainZone"/> quand la scène n'a pas
    /// de <see cref="BallManager"/> ; sinon c'est l'événement de ce dernier qui déclenche.
    /// </summary>
    public void LoseBall()
    {
        HandleBallLoss();
    }

    private void OnBallDrained(Rigidbody ball)
    {
        HandleBallLoss();
    }

    private void HandleBallLoss()
    {
        if (SceneTransition.IsPlaying || State == GameState.Paused || State == GameState.GameOver || State == GameState.Attract || State == GameState.BallDrained)
        {
            return;
        }

        // En multiball, la bille n'est réellement perdue que lorsque la dernière est tombée.
        bool tilted = TiltController.Instance != null && TiltController.Instance.IsTilted;
        if (BallManager.Instance != null && BallManager.Instance.LiveBallCount > 0)
        {
            if (!tilted) return;
            // Le tilt appelle LoseBall sans passer par le drain : terminer aussi un multiball.
            BallManager.Instance.ClearAll();
        }

        if (ScoreManager.Instance != null) ScoreManager.Instance.FinishBall(tilted);

        BallsRemaining--;
        BallsChanged?.Invoke(BallsRemaining);

        if (BallsRemaining > 0)
        {
            SetState(GameState.BallDrained);
            Broadcast("BILLE PERDUE", respawnDelay);

            if (respawnRoutine != null)
            {
                StopCoroutine(respawnRoutine);
            }

            respawnRoutine = StartCoroutine(RespawnAfterDelay());
        }
        else
        {
            EndGame();
        }
    }

    private IEnumerator RespawnAfterDelay()
    {
        yield return new WaitForSeconds(respawnDelay);

        respawnRoutine = null;

        if (State != GameState.GameOver)
        {
            SpawnBall();
        }
    }

    private void EndGame()
    {
        SetState(GameState.GameOver);

        bool isRecord = ScoreManager.Instance != null && ScoreManager.Instance.CommitHighScore();

        Broadcast(isRecord ? "NOUVEAU RECORD ! — ENTRÉE POUR REJOUER"
                           : "GAME OVER — ENTRÉE POUR REJOUER", 0f);

        int score = ScoreManager.Instance != null ? ScoreManager.Instance.Score : 0;
        if (SupportsOnlineScores)
        {
            if (finalRanking == null) finalRanking = gameObject.AddComponent<OnlineScoresPanel>();
            finalRanking.QueueFinalScore(this, score);
        }
    }

    private bool SupportsOnlineScores => gameObject.scene.name == "VosgesMania" || gameObject.scene.name == "Industries" || gameObject.scene.name == "Galaxie" || gameObject.scene.name == "GalaxieHorizon";

    private void SpawnBall()
    {
        if (externalBallLifecycle)
        {
            SetState(GameState.ReadyToLaunch);
            ScoreManager.Instance?.BeginBall();
            ExternalBallRequested?.Invoke();
            return;
        }
        // Une nouvelle bille absout le tilt de la précédente. C'est ICI et pas sur
        // `BallsChanged` : mesuré, ce compteur ne monte jamais en cours de partie (3 → 2 à la
        // perte d'une bille, puis il reste à 2), donc il ne peut pas servir de signal. Sans cette
        // remise à zéro, un seul tilt condamnerait toutes les billes suivantes.
        if (TiltController.Instance != null)
        {
            TiltController.Instance.ResetTilt();
        }

        if (ballSpawnPoint == null)
        {
            Debug.LogError("[GameManager] Aucun point d'apparition de bille : la partie ne peut pas " +
                           "démarrer. Assigne 'Ball Spawn Point' dans l'Inspector.", this);
            return;
        }

        if (ballPrefab == null)
        {
            Debug.LogError("[GameManager] Aucun prefab de bille assigné : la partie ne peut pas démarrer.", this);
            return;
        }

        if (BallManager.Instance != null)
        {
            BallManager.Instance.SpawnBall(ballPrefab, ballSpawnPoint.position, ballSpawnPoint.rotation);
        }
        else
        {
            // Repli sans BallManager : la bille existe mais échappe au plafond de vitesse
            // et à l'anti-blocage. On le signale plutôt que de le taire.
            Debug.LogWarning("[GameManager] Aucun BallManager dans la scène : la bille est créée " +
                             "sans suivi (ni plafond de vitesse, ni anti-blocage).", this);
            Instantiate(ballPrefab, ballSpawnPoint.position, ballSpawnPoint.rotation);
        }

        SetState(GameState.ReadyToLaunch);
        if (ScoreManager.Instance != null) ScoreManager.Instance.BeginBall();

        // Chaque bille repart avec son propre ball saver : sans cette remise à zéro, une bille
        // sauvée consommait la protection de toute la partie (voir BallSaver.OnStateChanged).
        var saver = BallManager.Instance != null ? BallManager.Instance.GetComponent<BallSaver>() : null;
        if (saver != null) saver.PrepareNewBall();
    }

    /// <summary>Suspend ou reprend la partie (Échap, GDD §Contrôles).</summary>
    public void TogglePause()
    {
        if (SceneTransition.IsPlaying) return;
        if (State == GameState.Paused)
        {
            Time.timeScale = timeScaleBeforePause;

            // On restaure l'état d'avant la pause, et non `Playing` en dur : mis en pause
            // pendant l'attente du lancement, on doit y revenir. Sinon la partie se
            // retrouverait en `Playing` avec une bille immobile dans le couloir, et
            // l'anti-blocage la relancerait sans fin.
            SetState(stateBeforePause);
            Broadcast(string.Empty, 0.1f);
        }
        else if (State != GameState.GameOver && State != GameState.Attract)
        {
            stateBeforePause = State;
            timeScaleBeforePause = Time.timeScale > 0f ? Time.timeScale : 1f;
            Time.timeScale = 0f;
            SetState(GameState.Paused);
            Broadcast("PAUSE — ÉCHAP POUR REPRENDRE", 0f);
        }
    }

    private void SetState(GameState next)
    {
        if (State == next)
        {
            return;
        }

        State = next;
        StateChanged?.Invoke(State);
    }

    private void Broadcast(string message, float duration)
    {
        MessageChanged?.Invoke(message, duration);
    }

    /// <summary>
    /// Affiche un message au joueur pendant <paramref name="duration"/> secondes.
    ///
    /// <para>Exposé pour les éléments de table qui récompensent le joueur — rampes, loop, porte —
    /// et qui n'ont aucun autre moyen de parler à l'affichage : <see cref="MessageChanged"/> est
    /// un événement, on ne peut que s'y abonner, pas le déclencher de l'extérieur. Sans cette
    /// porte d'entrée, une rampe réussie ne produirait aucun retour visible.</para>
    ///
    /// <para>⚠ <paramref name="duration"/> = 0 veut dire <b>permanent</b>, pas « durée non
    /// fournie » : c'est la convention déjà en place dans ce script pour `APPUIE SUR ENTRÉE` ou
    /// `GAME OVER`. Un appelant qui veut un message temporaire doit donner une durée.</para>
    /// </summary>
    public void ShowMessage(string message, float duration)
    {
        Broadcast(message, duration);
    }

    private bool ValidatePressed()
    {
        if (InputRouter.Instance != null)
        {
            return InputRouter.Instance.ValidatePressed;
        }

        return Input.GetKeyDown(restartKey);
    }

    private bool PausePressed()
    {
        if (InputRouter.Instance != null)
        {
            return InputRouter.Instance.PausePressed;
        }

        return Input.GetKeyDown(pauseKey);
    }

    private void OnApplicationQuit()
    {
        // Une pause laissée active fausserait la session suivante dans l'éditeur.
        Time.timeScale = 1f;
    }
}
