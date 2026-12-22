using System;
using UnityEngine;

/// <summary>
/// Mécanique originale de Galaxie : le trou de ver. Quand la bille franchit l'entrée du loop,
/// elle est instantanément projetée vers la sortie avec une vitesse orbitale. Deux anneaux
/// lumineux marquent les deux bouches du portail ; ils sont purement visuels et ne portent
/// aucun collider.
/// </summary>
[DisallowMultipleComponent]
public class GalaxyWormhole : MonoBehaviour
{
    [Header("Portail")]
    [SerializeField] private LoopGate entryGate;
    [SerializeField] private LoopGate exitGate;
    [SerializeField] private Renderer entryRing;
    [SerializeField] private Renderer exitRing;

    [Header("Réglages")]
    [SerializeField] private float exitSpeed = 48f;
    [SerializeField] private float cooldown = 1.2f;
    [SerializeField] private int points = 15000;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
    private static readonly Color EntryColor = new Color(0.22f, 0.86f, 1.00f);
    private static readonly Color ExitColor = new Color(1.00f, 0.30f, 0.70f);

    private MaterialPropertyBlock entryBlock;
    private MaterialPropertyBlock exitBlock;
    private Vector3 entryBaseScale;
    private Vector3 exitBaseScale;
    private float nextAllowedTime;
    private float flashUntil;
    private bool subscribed;

    public Transform ExitGate => exitGate != null ? exitGate.transform : null;

    /// <summary>Émis quand une bille vient d'être téléportée par le portail.</summary>
    public event Action<Rigidbody> Warped;

    private void Awake()
    {
        entryBlock = new MaterialPropertyBlock();
        exitBlock = new MaterialPropertyBlock();
        entryBaseScale = entryRing != null ? entryRing.transform.localScale : Vector3.one;
        exitBaseScale = exitRing != null ? exitRing.transform.localScale : Vector3.one;
    }

    private void OnEnable()
    {
        if (!subscribed && entryGate != null)
        {
            entryGate.EntryPassed += OnEntryPassed;
            subscribed = true;
        }
    }

    private void OnDisable()
    {
        if (subscribed && entryGate != null)
        {
            entryGate.EntryPassed -= OnEntryPassed;
            subscribed = false;
        }
    }

    private void Start()
    {
        if (entryGate == null || exitGate == null)
        {
            Debug.LogWarning("[GalaxyWormhole] Entrée ou sortie du portail manquante : trou de ver inactif.", this);
        }

        AnimateRings();
    }

    private void OnEntryPassed(LoopGate gate, Collider ball)
    {
        Rigidbody body = ball != null ? ball.attachedRigidbody : null;
        TryWarp(body);
    }

    /// <summary>
    /// Téléporte la bille vers la sortie du portail avec une impulsion vers le plateau.
    /// Renvoie vrai si le saut a eu lieu.
    /// </summary>
    public bool TryWarp(Rigidbody body)
    {
        if (body == null || body.isKinematic || entryGate == null || exitGate == null || entryGate == exitGate)
        {
            return false;
        }

        if (Time.time < nextAllowedTime)
        {
            return false;
        }

        GameManager game = GameManager.Instance;
        if (game != null && game.State != GameManager.GameState.Playing)
        {
            return false;
        }

        nextAllowedTime = Time.time + Mathf.Max(0.1f, cooldown);
        flashUntil = Time.time + 0.45f;

        Vector3 exitPosition = exitGate.transform.position;
        Vector3 exitDirection = exitGate.transform.forward;
        if (exitDirection.sqrMagnitude < 0.001f)
        {
            exitDirection = Vector3.back;
        }

        body.position = exitPosition;
        body.linearVelocity = exitDirection.normalized * Mathf.Max(1f, exitSpeed);
        body.angularVelocity = Vector3.zero;
        body.WakeUp();

        if (game != null)
        {
            game.AddBonus(points);
            game.ShowMessage($"TROU DE VER — SAUT ORBITAL +{points:N0}", 1.8f);
        }

        AudioManager.Instance?.Play(PinballSound.LoopCompleted);
        MissionManager.Instance?.NotifyWormholeCompleted();
        Warped?.Invoke(body);
        return true;
    }

    private void Update()
    {
        AnimateRings();
    }

    private void AnimateRings()
    {
        float dt = Time.deltaTime;
        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 4.2f);
        bool flashing = Time.time < flashUntil;

        if (entryRing != null)
        {
            if (dt > 0f)
            {
                entryRing.transform.Rotate(Vector3.up, 70f * dt, Space.Self);
            }

            float scale = 1f + 0.06f * pulse + (flashing ? 0.18f : 0f);
            entryRing.transform.localScale = entryBaseScale * scale;
            ApplyRing(entryRing, entryBlock, EntryColor, 2.2f + 1.8f * pulse + (flashing ? 3f : 0f));
        }

        if (exitRing != null)
        {
            if (dt > 0f)
            {
                exitRing.transform.Rotate(Vector3.up, -70f * dt, Space.Self);
            }

            float scale = 1f + 0.06f * (1f - pulse) + (flashing ? 0.18f : 0f);
            exitRing.transform.localScale = exitBaseScale * scale;
            ApplyRing(exitRing, exitBlock, ExitColor, 2.2f + 1.8f * (1f - pulse) + (flashing ? 3f : 0f));
        }
    }

    private static void ApplyRing(Renderer ring, MaterialPropertyBlock block, Color color, float intensity)
    {
        if (ring == null || block == null)
        {
            return;
        }

        ring.GetPropertyBlock(block);
        block.SetColor(BaseColorId, color);
        block.SetColor(EmissionColorId, color * intensity);
        ring.SetPropertyBlock(block);
    }
}
