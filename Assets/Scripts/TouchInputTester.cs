using UnityEngine;
using UnityEngine.SceneManagement;

// TEST-ONLY tactile input source for the v0 mobile trial (Config 1: TAP zones, no swipe).
// Fully additive and decoupled: does NOT replace keyboard input, does NOT modify any
// existing script. Drop it on an empty GameObject and press Play. Trivial to remove.
//
// Screen bands (origin bottom-left, like Input.touch / Input.mousePosition):
//   - Bottom band, split into LEFT / RIGHT halves:
//       one tap = one lane change. Two taps on the right = left -> middle -> right.
//       If already on the outermost lane, PlayerController clamps and nothing happens.
//   - Middle band: tap = jump.
//   - Top band (score / restart area): tap = restart (reload the active scene).
//
// Works over Unity Remote (touch is streamed to the editor) and on a real build.
// Mouse fallback lets you also test in the editor without a device.
public class TouchInputTester : MonoBehaviour
{
    [Header("Input target")]
    [Tooltip("InputHandler to drive. Auto-found if left empty.")]
    public InputHandler inputHandler;

    [Header("Zone layout (screen fractions, 0 = bottom, 1 = top)")]
    [Range(0f, 1f)] public float moveZoneHeight = 0.30f;    // bottom band height (left/right)
    [Range(0f, 1f)] public float restartZoneHeight = 0.18f; // top band height (restart)
    [Range(0f, 1f)] public float leftRightSplit = 0.5f;     // X split of the bottom band

    [Header("Editor convenience")]
    [Tooltip("Also react to mouse clicks (handy for testing in the editor without a device).")]
    public bool enableMouseFallback = true;

    [Header("Debug overlay")]
    [Tooltip("Draw translucent zone boundaries and labels on screen.")]
    public bool showZones = true;

    void Awake()
    {
        if (inputHandler == null)
            inputHandler = FindFirstObjectByType<InputHandler>();

        if (inputHandler == null)
            Debug.LogWarning("TouchInputTester: no InputHandler found in scene.");
    }

    void Update()
    {
        if (Input.touchCount > 0)
        {
            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch t = Input.GetTouch(i);
                if (t.phase == TouchPhase.Began)
                    HandleTap(t.position);
            }
        }
        else if (enableMouseFallback && Input.GetMouseButtonDown(0))
        {
            HandleTap(Input.mousePosition);
        }
    }

    void HandleTap(Vector2 pixelPos)
    {
        float nx = pixelPos.x / Screen.width;
        float ny = pixelPos.y / Screen.height;

        // Top band -> restart (works regardless of running / game over state).
        if (ny >= 1f - restartZoneHeight)
        {
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            return;
        }

        // Bottom band -> lane change (left / right half).
        if (ny <= moveZoneHeight)
        {
            if (inputHandler == null) return;
            if (nx < leftRightSplit)
                inputHandler.EmitMoveLeft();
            else
                inputHandler.EmitMoveRight();
            return;
        }

        // Middle band -> jump.
        if (inputHandler != null)
            inputHandler.EmitJump();
    }

    void OnGUI()
    {
        if (!showZones) return;

        float w = Screen.width;
        float h = Screen.height;

        // GUI uses a top-left origin (y grows downward).
        float topH = restartZoneHeight * h;   // top band, drawn at y = 0
        float botH = moveZoneHeight * h;       // bottom band
        float botY = h - botH;
        float midY = topH;
        float midH = h - topH - botH;

        Color prev = GUI.color;

        // Top band (restart).
        GUI.color = new Color(1f, 0.35f, 0.35f, 0.15f);
        GUI.DrawTexture(new Rect(0, 0, w, topH), Texture2D.whiteTexture);

        // Middle band (jump).
        GUI.color = new Color(0.35f, 1f, 0.45f, 0.12f);
        GUI.DrawTexture(new Rect(0, midY, w, midH), Texture2D.whiteTexture);

        // Bottom band left.
        GUI.color = new Color(0.4f, 0.6f, 1f, 0.16f);
        GUI.DrawTexture(new Rect(0, botY, w * leftRightSplit, botH), Texture2D.whiteTexture);

        // Bottom band right.
        GUI.color = new Color(1f, 0.8f, 0.3f, 0.16f);
        GUI.DrawTexture(new Rect(w * leftRightSplit, botY, w * (1f - leftRightSplit), botH), Texture2D.whiteTexture);

        GUI.color = prev;

        GUIStyle style = new GUIStyle();
        style.alignment = TextAnchor.MiddleCenter;
        style.fontSize = 22;
        style.normal.textColor = new Color(1f, 1f, 1f, 0.6f);

        GUI.Label(new Rect(0, 0, w, topH), "TAP = RESTART", style);
        GUI.Label(new Rect(0, midY, w, midH), "TAP = JUMP", style);
        GUI.Label(new Rect(0, botY, w * leftRightSplit, botH), "LEFT", style);
        GUI.Label(new Rect(w * leftRightSplit, botY, w * (1f - leftRightSplit), botH), "RIGHT", style);
    }
}