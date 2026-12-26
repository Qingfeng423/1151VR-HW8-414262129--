using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>UI callback for returning to the game.</summary>
public sealed class ClearSceneController : MonoBehaviour
{
    [SerializeField] private string gameSceneName = "GameScene";

    public void PlayAgain()
    {
        SceneManager.LoadScene(gameSceneName);
    }
}
