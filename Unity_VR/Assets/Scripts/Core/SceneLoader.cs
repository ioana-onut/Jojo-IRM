using UnityEngine;
using UnityEngine.SceneManagement;

public class SceneLoader : MonoBehaviour
{
    [Header("Scene Settings")]
    [SerializeField] private string lobbySceneName = "LobbyScene";

    private static AsyncOperation loadingOperation;

    private bool IsLoading()
    {
        return loadingOperation != null &&
               !loadingOperation.isDone;
    }

    public void LoadNextScene()
    {
        if (IsLoading())
            return;

        int currentIndex =
            SceneManager.GetActiveScene().buildIndex;

        int nextIndex = currentIndex + 1;

        if (currentIndex < 0 ||
            nextIndex >= SceneManager.sceneCountInBuildSettings)
        {
            Debug.LogWarning(
                "[Jojo] Nu exista o scena urmatoare disponibila."
            );

            return;
        }

        Debug.Log(
            "[Jojo] Se incarca scena cu indexul: " + nextIndex
        );

        loadingOperation = SceneManager.LoadSceneAsync(
            nextIndex,
            LoadSceneMode.Single
        );
    }

    public void LoadSceneByName(string sceneName)
    {
        if (IsLoading())
            return;

        if (string.IsNullOrWhiteSpace(sceneName) ||
            !Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogError(
                "[Jojo] Scena nu este disponibila: " + sceneName
            );

            return;
        }

        Debug.Log(
            "[Jojo] Se incarca scena: " + sceneName
        );

        loadingOperation = SceneManager.LoadSceneAsync(
            sceneName,
            LoadSceneMode.Single
        );
    }

    public void LoadLobby()
    {
        LoadSceneByName(lobbySceneName);
    }
}