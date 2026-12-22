using TMPro;
using UnityEngine;

/// <summary>
/// Écran de fin de partie (GDD §UI) : score final, record, invitation à rejouer.
///
/// <para>S'abonne à <see cref="GameManager.StateChanged"/> et n'apparaît qu'en
/// <see cref="GameManager.GameState.GameOver"/>. Le panneau est un objet séparé du HUD
/// permanent : masquer un overlay est plus simple que de vider cinq textes.</para>
///
/// <para>Le prompt de rejeu est déjà diffusé par <see cref="GameManager"/> sur le
/// <c>MessageText</c> du HUD (« ENTRÉE POUR REJOUER ») ; le texte du prompt ici est donc
/// facultatif, laissé vide pour éviter un doublon à l'écran.</para>
/// </summary>
public class GameOverScreen : MonoBehaviour
{
    [Header("Panneau")]
    [Tooltip("Panneau à montrer en fin de partie. Désactivé partout ailleurs.")]
    [SerializeField] private GameObject panel;

    [Header("Textes (TMP)")]
    [Tooltip("Score final. Vide = pas d'affichage.")]
    [SerializeField] private TMP_Text scoreText;

    [Tooltip("Record battu ou à battre. Vide = pas d'affichage.")]
    [SerializeField] private TMP_Text highScoreText;

    private void OnEnable()
    {
        Subscribe();

        // L'écran ne doit pas traîner au démarrage.
        if (panel != null && GameManager.Instance == null)
        {
            panel.SetActive(false);
        }
    }

    private void Start()
    {
        // All manager Awakes have completed, independent of scene object ordering.
        Subscribe();
    }

    private void Subscribe()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.StateChanged -= OnStateChanged;
            GameManager.Instance.StateChanged += OnStateChanged;
            OnStateChanged(GameManager.Instance.State);
        }
        if (ScoreManager.Instance != null)
        {
            ScoreManager.Instance.HighScoreChanged -= OnHighScoreChanged;
            ScoreManager.Instance.HighScoreChanged += OnHighScoreChanged;
        }
    }

    private void OnDisable()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.StateChanged -= OnStateChanged;
        }
        if (ScoreManager.Instance != null)
        {
            ScoreManager.Instance.HighScoreChanged -= OnHighScoreChanged;
        }
    }

    // Le record est validé juste après le passage en GameOver : sans cet abonnement,
    // le panneau afficherait encore l'ancien record au moment où il s'ouvre.
    private void OnHighScoreChanged(int highScore)
    {
        if (panel != null && panel.activeSelf)
        {
            Rafraichir();
        }
    }

    private void OnStateChanged(GameManager.GameState state)
    {
        if (panel == null)
        {
            return;
        }

        // Avec un fronton, la fin de partie s'affiche sur l'ecran du cabinet (score en grand +
        // message GAME OVER) : aucun panneau ne se superpose a l'ecran.
        bool surFronton = FindAnyObjectByType<BackglassDisplay>(FindObjectsInactive.Include) != null;
        bool fin = state == GameManager.GameState.GameOver && !surFronton;
        panel.SetActive(fin);

        if (fin)
        {
            Rafraichir();
        }
    }

    private void Rafraichir()
    {
        if (ScoreManager.Instance == null)
        {
            return;
        }

        if (scoreText != null)
        {
            scoreText.text = $"SCORE : {ScoreManager.Instance.Score:N0}";
        }

        if (highScoreText != null)
        {
            highScoreText.text = $"RECORD : {ScoreManager.Instance.HighScore:N0}";
        }
    }
}
