using UnityEngine;

// Bloc 3 - Distance score: the last piece of the core loop.
//
// Score = distance travelled. The rate is the world speed, whose single source
// of truth lives in ObstacleSpawner (CurrentSpeed). Distance accumulates only
// while the run is alive, so it freezes at the crash point and keeps showing
// the final distance until restart. Scene reload on restart resets it to 0 for
// free - nothing to clear by hand.
//
// PROTOTYPE UI: drawn with OnGUI on purpose - zero scene setup, no Canvas, no
// Text object, no scaler. This is the primitive placeholder, same spirit as the
// grey-cube visuals. The real on-screen counter is a Bloc 5 (visual polish)
// concern: swap this OnGUI block for a Canvas + label then, and keep reading
// the Distance property as the data source. The logic here does not change.
public class ScoreDisplay : MonoBehaviour
{
    [Header("Source")]
    [Tooltip("World speed = distance rate. Drag the ObstacleSpawner here.")]
    [SerializeField] private ObstacleSpawner spawner;

    [Header("Display")]
    [Tooltip("Converts raw world units into the displayed unit (1 = raw units).")]
    [SerializeField] private float unitsPerMeter = 1f;
    [SerializeField] private string suffix = " m";

    // Exposed so a future high-score / persistence system can read it.
    public float Distance => distance;

    private float distance = 0f;
    private GUIStyle style;

    void Update()
    {
        if (spawner == null)
            return;

        bool running = GameManager.Instance == null || GameManager.Instance.IsRunning;
        if (running)
            distance += spawner.CurrentSpeed * Time.deltaTime;
    }

    void OnGUI()
    {
        // Build the style once, sized relative to screen height so it stays
        // readable at 1080x1920 portrait as well as any other resolution.
        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label);
            style.alignment = TextAnchor.UpperCenter;
            style.fontStyle = FontStyle.Bold;
        }
        style.fontSize = Mathf.RoundToInt(Screen.height * 0.04f);

        int shown = Mathf.FloorToInt(distance * unitsPerMeter);
        string text = shown.ToString() + suffix;

        float y = Screen.height * 0.04f;
        float h = style.fontSize * 1.6f;
        GUI.Label(new Rect(0f, y, Screen.width, h), text, style);
    }
}