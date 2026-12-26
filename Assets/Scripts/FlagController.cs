using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Loads the clear screen when the player reaches the goal.</summary>
[RequireComponent(typeof(Collider2D))]
public sealed class FlagController : MonoBehaviour
{
    [SerializeField] private string clearSceneName = "ClearScene";
    private bool cleared;

    private void Awake() => GetComponent<Collider2D>().isTrigger = true;

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (cleared || !other.CompareTag("Player")) return;
        cleared = true;
        SceneManager.LoadScene(clearSceneName);
    }
}
