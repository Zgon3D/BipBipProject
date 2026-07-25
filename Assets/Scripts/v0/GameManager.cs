using UnityEngine;
using UnityEngine.SceneManagement;

// Bloc 3 - Game state authority. Single source of truth: Running / GameOver.
// Other systems read IsRunning or subscribe to OnGameOver, without knowing
// each other. Keeps the death system pure and decoupled.
//
// Restart (base version): reload the active scene, everything reinitialises
// on its own. When a persistent session record is needed later, replace the
// body of Restart() with a manual reset, or keep the score in a static field
// / a DontDestroyOnLoad object.
public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    public enum GameState { Running, GameOver }
    public GameState State { get; private set; }
    public bool IsRunning => State == GameState.Running;

    // Seconds the world takes to slide to a stop on the last impact. Set by the
    // colliding obstacle, read by ObstacleSpawner to drive the deceleration.
    public float StopDuration { get; private set; }

    // Hook for later: game over UI, sound, crash animation, score freeze...
    public event System.Action OnGameOver;

    [SerializeField] private KeyCode restartKey = KeyCode.Return;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        State = GameState.Running;
    }

    private void Update()
    {
        if (State == GameState.GameOver && Input.GetKeyDown(restartKey))
            Restart();
    }

    // Idempotent: a single game over per run, even if called several times
    // in the same frame (multiple overlapping colliders, etc).
    // stopDuration = how long the world slides before freezing (0 = instant).
    public void TriggerGameOver(float stopDuration = 0f)
    {
        if (State == GameState.GameOver)
            return;

        StopDuration = stopDuration;
        State = GameState.GameOver;
        OnGameOver?.Invoke();
    }

    private void Restart()
    {
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }
}