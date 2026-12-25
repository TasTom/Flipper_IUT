using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;

public class MainMenuController : MonoBehaviour
{
    [Header("Scène de jeu")]
    [Tooltip("Nom exact de la scène du premier niveau.")]
    [SerializeField] private string firstLevelScene = "VosgesMania";

    [Tooltip("Nom exact de la scène de la table Galaxie.")]
    [SerializeField] private string galaxyScene = "GalaxieHorizon";

    [Header("Affichage Record")]
    [SerializeField] private TMP_Text highScoreText;

    [Header("Panneau d'aide / Contrôles")]
    [SerializeField] private GameObject controlsPanel;
    [SerializeField] private PauseMenu options;
    [SerializeField] private OnlineScoresPanel ranking;
    [SerializeField] private RectTransform menuLayout;
    [SerializeField] private RectTransform background;
    [SerializeField] private GameObject startButton;
    private Vector2 lastSize;

    private const string HighScoreKey = "VosgesTilt_HighScore";

    private void Start()
    {
        // Rétablit le temps normal au cas où une partie précédente aurait quitté en pause
        Time.timeScale = 1f;

        // Affiche le meilleur score enregistré sur la machine
        int highScore = PlayerPrefs.GetInt(HighScoreKey, 0);
        if (highScoreText != null)
        {
            highScoreText.text = highScore.ToString("N0");
        }

        if (controlsPanel != null)
        {
            controlsPanel.SetActive(false);
        }
        FitMenu();
        if (startButton != null)
            UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(startButton);
    }

    private void LateUpdate() => FitMenu();

    private void FitMenu()
    {
        if (menuLayout == null || !(menuLayout.parent is RectTransform canvas)) return;
        Vector2 size = canvas.rect.size;
        if (size == lastSize) return;
        lastSize = size;
        bool landscape = size.x > size.y;
        menuLayout.localRotation = landscape ? Quaternion.Euler(0f, 0f, -90f) : Quaternion.identity;
        if (background == null) return;
        background.localRotation = menuLayout.localRotation;
        // L'illustration d'origine est en portrait et couvre tout l'écran.
        Vector2 rotatedSize = landscape ? new Vector2(size.y, size.x) : size;
        float aspect = 1536f / 2752f;
        float width = Mathf.Max(rotatedSize.x, rotatedSize.y * aspect);
        background.sizeDelta = new Vector2(width, width / aspect);
    }

    /// <summary>Lance la table principale.</summary>
    public void PlayGame()
    {
        if (SceneTransition.IsPlaying) return;
        Time.timeScale = 1f;
        TableSessionTransfer.Clear();

        // Utilise la transition animée du projet si disponible, sinon LoadScene classique
        if (SceneTransition.CanLoad(firstLevelScene))
        {
            SceneTransition.Play(firstLevelScene, "VOSGES MANIA", "Ligne 1 — Campus & Forêt");
        }
        else
        {
            SceneManager.LoadScene(firstLevelScene);
        }
    }

    /// <summary>Lance la table Galaxie (thème espace / étoiles).</summary>
    public void PlayGalaxy()
    {
        if (SceneTransition.IsPlaying) return;
        Time.timeScale = 1f;
        TableSessionTransfer.Clear();

        string target = string.IsNullOrWhiteSpace(galaxyScene) ? "GalaxieHorizon" : galaxyScene;
        if (SceneTransition.CanLoad(target))
        {
            SceneTransition.Play(target, "GALAXIE", "Ligne 3 — Horizon");
        }
        else
        {
            Debug.LogError($"[MainMenuController] La scène '{target}' n'est pas dans les Build Settings.", this);
        }
    }

    /// <summary>Ouvre les mêmes réglages que le menu de pause.</summary>
    public void ToggleControlsPanel()
    {
        if (!SceneTransition.IsPlaying && options != null && (ranking == null || !ranking.IsOpen))
        {
            options.ShowOptions(MenuRotation);
        }
    }

    public void ShowScores()
    {
        if (!SceneTransition.IsPlaying) ranking?.ShowRanking(MenuRotation);
    }

    private Quaternion MenuRotation => menuLayout != null ? menuLayout.localRotation : Quaternion.identity;

    /// <summary>Quitte le jeu ou le mode Play dans l'éditeur.</summary>
    public void QuitGame() => ExitApplication();

    internal static bool ReturnToMainMenu()
    {
        if (!SceneTransition.Play("MainMenu", "MENU PRINCIPAL")) return false;
        TableSessionTransfer.Clear();
        return true;
    }

    internal static void ExitApplication()
    {
        PlayerPrefs.Save();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
