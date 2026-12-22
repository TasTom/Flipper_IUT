using UnityEngine;

/// <summary>
/// Mécanique originale de Galaxie : chaque impact sur le spinner allume la comète de feu et
/// fait avancer la mission dédiée. Le compteur repart à zéro à chaque nouvelle partie.
/// </summary>
[DisallowMultipleComponent]
public class GalaxyCometTracker : MonoBehaviour
{
    [SerializeField] private Spinner spinner;

    private GameManager game;
    private bool spinnerSubscribed;
    private bool gameSubscribed;
    private int hits;

    /// <summary>Nombre d'impacts comptés depuis le début de la partie.</summary>
    public int Hits => hits;

    private void OnEnable()
    {
        if (!spinnerSubscribed && spinner != null)
        {
            spinner.Hit += OnSpinnerHit;
            spinnerSubscribed = true;
        }

        SubscribeGame();
    }

    private void Start()
    {
        SubscribeGame();
    }

    private void SubscribeGame()
    {
        if (game == null)
        {
            game = GameManager.Instance != null ? GameManager.Instance : FindAnyObjectByType<GameManager>();
        }

        if (game != null && !gameSubscribed)
        {
            game.NewGameStarted += ResetHits;
            gameSubscribed = true;
        }
    }

    private void OnDisable()
    {
        if (spinnerSubscribed && spinner != null)
        {
            spinner.Hit -= OnSpinnerHit;
            spinnerSubscribed = false;
        }

        if (gameSubscribed && game != null)
        {
            game.NewGameStarted -= ResetHits;
            gameSubscribed = false;
        }
    }

    private void OnSpinnerHit(Spinner source, Collider ball)
    {
        hits++;
        MissionManager.Instance?.NotifySpinnerHit();
    }

    private void ResetHits()
    {
        hits = 0;
    }
}
