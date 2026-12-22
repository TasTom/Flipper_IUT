using System;
using UnityEngine;

/// <summary>
/// Mécanique originale de Galaxie : les trois soleils (bumpers doré, cyan et magenta) chargent
/// chacun une balise autour de la planète. Quand les trois sont alignés, une SUPERNOVA éclate :
/// bonus immédiat, multiplicateur en hausse et chaque nouveau coup de bumper rapporte un bonus
/// pendant quelques secondes. Purement événementiel : aucun collider ni changement de physique.
/// </summary>
[DisallowMultipleComponent]
public class GalaxySupernova : MonoBehaviour
{
    [Header("Soleils et balises")]
    [SerializeField] private Bumper[] suns;
    [SerializeField] private Renderer[] beacons;
    [SerializeField] private Color[] beaconColors =
    {
        new Color(1.00f, 0.62f, 0.20f),
        new Color(0.18f, 0.78f, 1.00f),
        new Color(1.00f, 0.28f, 0.66f)
    };

    [Header("Récompenses")]
    [SerializeField] private int alignmentBonus = 30000;
    [SerializeField] private int supernovaHitBonus = 5000;
    [SerializeField] private float supernovaDuration = 12f;
    [SerializeField] private int hitsRequiredPerSun = 1;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
    private static readonly string[] SunNames = { "SOLEIL DORÉ", "NÉBULEUSE CYAN", "COMÈTE ROSE" };

    private int[] charges = Array.Empty<int>();
    private MaterialPropertyBlock[] blocks = Array.Empty<MaterialPropertyBlock>();
    private Vector3[] beaconBaseScales = Array.Empty<Vector3>();
    private GameManager game;
    private bool sunsSubscribed;
    private bool gameSubscribed;
    private bool supernovaActive;
    private float supernovaEndTime;
    private int supernovaHits;

    /// <summary>La supernova est-elle en cours ?</summary>
    public bool IsSupernova => supernovaActive;

    /// <summary>Nombre de soleils actuellement chargés.</summary>
    public int AlignmentCount
    {
        get
        {
            int count = 0;
            int required = Mathf.Max(1, hitsRequiredPerSun);
            for (int i = 0; i < charges.Length; i++)
            {
                if (charges[i] >= required)
                {
                    count++;
                }
            }

            return count;
        }
    }

    /// <summary>Nombre de coups de bumper marqués pendant la supernova en cours.</summary>
    public int SupernovaHits => supernovaHits;

    public int SunCount => suns != null ? suns.Length : 0;

    /// <summary>Émis au moment où les trois soleils s'alignent.</summary>
    public event Action SupernovaTriggered;

    private void Awake()
    {
        if (suns == null)
        {
            suns = Array.Empty<Bumper>();
        }

        charges = new int[suns.Length];
        blocks = new MaterialPropertyBlock[beacons != null ? beacons.Length : 0];
        beaconBaseScales = new Vector3[beacons != null ? beacons.Length : 0];
        for (int i = 0; i < blocks.Length; i++)
        {
            blocks[i] = new MaterialPropertyBlock();
            beaconBaseScales[i] = beacons[i] != null ? beacons[i].transform.localScale : Vector3.one;
        }
    }

    private void OnEnable()
    {
        SubscribeSuns();
        SubscribeGame();
    }

    private void Start()
    {
        SubscribeGame();
        AnimateBeacons();
    }

    private void SubscribeGame()
    {
        if (game == null)
        {
            game = GameManager.Instance != null ? GameManager.Instance : FindAnyObjectByType<GameManager>();
        }

        if (game != null && !gameSubscribed)
        {
            game.NewGameStarted += ResetMechanics;
            gameSubscribed = true;
        }
    }

    private void OnDisable()
    {
        if (sunsSubscribed && suns != null)
        {
            foreach (Bumper sun in suns)
            {
                if (sun != null)
                {
                    sun.Hit -= OnBumperHit;
                }
            }

            sunsSubscribed = false;
        }

        if (gameSubscribed && game != null)
        {
            game.NewGameStarted -= ResetMechanics;
            gameSubscribed = false;
        }
    }

    private void SubscribeSuns()
    {
        if (sunsSubscribed || suns == null)
        {
            return;
        }

        foreach (Bumper sun in suns)
        {
            if (sun != null)
            {
                sun.Hit += OnBumperHit;
            }
        }

        sunsSubscribed = true;
    }

    private void OnBumperHit(Bumper bumper, Rigidbody ball)
    {
        int index = suns != null ? Array.IndexOf(suns, bumper) : -1;
        if (index >= 0)
        {
            RegisterSunHit(index);
        }
    }

    /// <summary>
    /// Enregistre un coup sur le soleil d'index donné. Pendant une supernova, chaque coup
    /// supplémentaire verse le bonus de supernova ; sinon il charge le soleil correspondant.
    /// </summary>
    public void RegisterSunHit(int index)
    {
        if (index < 0 || index >= charges.Length)
        {
            return;
        }

        if (game == null)
        {
            game = GameManager.Instance;
        }

        if (game != null && game.State != GameManager.GameState.Playing && game.State != GameManager.GameState.ReadyToLaunch)
        {
            return;
        }

        if (supernovaActive)
        {
            supernovaHits++;
            if (game != null)
            {
                game.AddBonus(supernovaHitBonus);
                game.ShowMessage($"SUPERNOVA  +{supernovaHitBonus:N0}", 0.8f);
            }

            AudioManager.Instance?.Play(PinballSound.TargetValidated);
            return;
        }

        int required = Mathf.Max(1, hitsRequiredPerSun);
        if (charges[index] >= required)
        {
            return;
        }

        charges[index] = required;
        int aligned = AlignmentCount;

        if (game != null)
        {
            string sunName = index < SunNames.Length ? SunNames[index] : "SOLEIL";
            game.ShowMessage($"{sunName} CHARGÉ — ALIGNEMENT {aligned}/{charges.Length}", 1.4f);
        }

        AudioManager.Instance?.Play(PinballSound.TargetValidated);
        AnimateBeacons();

        if (aligned >= charges.Length)
        {
            TriggerSupernova();
        }
    }

    private void TriggerSupernova()
    {
        supernovaActive = true;
        supernovaHits = 0;
        supernovaEndTime = Time.time + Mathf.Max(1f, supernovaDuration);

        if (game != null)
        {
            game.AddBonus(alignmentBonus);
            game.ShowMessage($"ALIGNEMENT PLANÉTAIRE ! SUPERNOVA +{alignmentBonus:N0}", 2.5f);
        }

        if (ScoreManager.Instance != null)
        {
            ScoreManager.Instance.RaiseMultiplierTo(ScoreManager.Instance.Multiplier + 1);
        }

        AudioManager.Instance?.Play(PinballSound.ExtraBall);
        MissionManager.Instance?.NotifySupernovaTriggered();
        SupernovaTriggered?.Invoke();
        AnimateBeacons();
    }

    private void Update()
    {
        if (supernovaActive && Time.time >= supernovaEndTime)
        {
            supernovaActive = false;
            supernovaHits = 0;
            for (int i = 0; i < charges.Length; i++)
            {
                charges[i] = 0;
            }

            if (game != null)
            {
                game.ShowMessage("SUPERNOVA TERMINÉE", 1.2f);
            }
        }

        AnimateBeacons();
    }

    private void ResetMechanics()
    {
        supernovaActive = false;
        supernovaHits = 0;
        for (int i = 0; i < charges.Length; i++)
        {
            charges[i] = 0;
        }

        AnimateBeacons();
    }

    private void AnimateBeacons()
    {
        if (beacons == null || blocks == null || blocks.Length != beacons.Length)
        {
            return;
        }

        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 5f);
        int required = Mathf.Max(1, hitsRequiredPerSun);

        for (int i = 0; i < beacons.Length; i++)
        {
            Renderer beacon = beacons[i];
            if (beacon == null)
            {
                continue;
            }

            bool charged = i < charges.Length && charges[i] >= required;
            bool lit = supernovaActive || charged;
            Color color = supernovaActive
                ? new Color(1f, 0.92f, 0.66f)
                : (i < beaconColors.Length ? beaconColors[i] : Color.white);
            float intensity = lit ? (supernovaActive ? 3.2f + 2.2f * pulse : 2.4f) : 0.18f;

            MaterialPropertyBlock block = blocks[i];
            beacon.GetPropertyBlock(block);
            block.SetColor(BaseColorId, lit ? color : color * 0.18f);
            block.SetColor(EmissionColorId, color * intensity);
            beacon.SetPropertyBlock(block);

            if (i < beaconBaseScales.Length)
            {
                float scale = lit ? 1f + (supernovaActive ? 0.22f * pulse : 0.07f) : 0.72f;
                beacon.transform.localScale = beaconBaseScales[i] * scale;
            }
        }
    }
}
