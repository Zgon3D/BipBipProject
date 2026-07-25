using UnityEngine;
using UnityEngine.SceneManagement;

// TEST-ONLY tactile input source for the v0 mobile trial (Config 2c: HOLD lane + TAP jump).
// Fully additive and decoupled: does NOT replace keyboard input, does NOT modify any
// existing script (uses InputHandler.Emit* forwarders). Trivial to remove.
//
// Keep only ONE touch tester active at a time (disable the other tester GameObject).
//
// Mechanic (unified for touch AND mouse, so the mouse faithfully simulates a finger):
//   - QUICK TAP / short click anywhere outside the restart band: JUMP.
//     A tap is a pointer released quickly AND with little movement.
//   - HOLD (press and keep held) in the bottom CONTROL ZONE: lane-control mode.
//     The car follows the pointer's lane (left / middle / right) for as long as the
//     button/finger is held - moving or not. Absolute positioning; the lane is LATCHED
//     on release, so the car stays where you left it.
//   - TAP the top band (score area): RESTART (reload the active scene).
//
// A held press or a moved pointer is classified as a HOLD (never a jump). A short,
// still press is a TAP (jump). Mouse fallback maps button down/hold/up to the same
// logic, so a maintained mouse click drags the lane and a short click jumps.
//
// The tester keeps an internal lane index (0 left, 1 middle, 2 right) starting at the
// middle lane, matching the player's start. It only emits move intentions when the
// target lane differs. PlayerController clamps at the outer lanes.
public class TouchInputSwipeTester : MonoBehaviour
{
    [Header("Input target")]
    [Tooltip("InputHandler to drive. Auto-found if left empty.")]
    public InputHandler inputHandler;

    [Header("Zone layout (screen fractions, 0 = bottom, 1 = top)")]
    [Tooltip("Height of the bottom control zone (hold = lane). Its top edge is the white line.")]
    [Range(0f, 1f)] public float controlZoneHeight = 0.30f;
    [Tooltip("Width of the central (middle-lane) band, as a fraction of screen width.")]
    [Range(0.05f, 0.9f)] public float middleLaneWidth = 0.34f;
    [Tooltip("Height of the top band used for restart tap.")]
    [Range(0f, 1f)] public float restartZoneHeight = 0.18f;

    [Header("Tap vs hold")]
    [Tooltip("Max press duration (seconds) still counted as a quick tap (jump).")]
    [Range(0.03f, 0.5f)] public float tapMaxDuration = 0.18f;
    [Tooltip("Max movement (fraction of screen width) still counted as a tap, not a hold/drag.")]
    [Range(0.005f, 0.25f)] public float dragThreshold = 0.05f;

    [Header("Editor convenience")]
    [Tooltip("Also react to mouse input (held click = lane, short click = jump).")]
    public bool enableMouseFallback = true;

    [Header("Debug overlay")]
    [Tooltip("Draw translucent zone boundaries and labels on screen.")]
    public bool showZones = true;

    // Internal lane the tester believes the car is on. 0 = left, 1 = middle, 2 = right.
    int currentLane = 1;

    // Active pointer tracking (single primary finger / mouse).
    bool active = false;
    int activeFinger = -1;
    Vector2 startPixel;
    float startTime = 0f;
    bool startedInControlZone = false;
    bool classified = false;  // decided tap vs hold; once true it can no longer become a jump
    bool isLaneDrag = false;  // hold that started in the control zone -> follows the lane

    void Awake()
    {
        if (inputHandler == null)
            inputHandler = FindFirstObjectByType<InputHandler>();

        if (inputHandler == null)
            Debug.LogWarning("TouchInputSwipeTester: no InputHandler found in scene.");
    }

    void Update()
    {
        if (Input.touchCount > 0)
        {
            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch t = Input.GetTouch(i);
                ProcessPointer(t.fingerId, t.position, t.phase);
            }
        }
        else if (enableMouseFallback)
        {
            if (Input.GetMouseButtonDown(0))
                ProcessPointer(-99, Input.mousePosition, TouchPhase.Began);
            else if (Input.GetMouseButton(0))
                ProcessPointer(-99, Input.mousePosition, TouchPhase.Moved);
            else if (Input.GetMouseButtonUp(0))
                ProcessPointer(-99, Input.mousePosition, TouchPhase.Ended);
        }
    }

    void ProcessPointer(int fingerId, Vector2 pixelPos, TouchPhase phase)
    {
        float nx = pixelPos.x / Screen.width;
        float ny = pixelPos.y / Screen.height;

        float controlTop = controlZoneHeight;
        float restartBottom = 1f - restartZoneHeight;

        if (phase == TouchPhase.Began)
        {
            // Fresh tap in the top band -> restart, immediately.
            if (ny >= restartBottom)
            {
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
                return;
            }

            if (!active)
            {
                active = true;
                activeFinger = fingerId;
                startPixel = pixelPos;
                startTime = Time.unscaledTime;
                startedInControlZone = (ny <= controlTop);
                classified = false;
                isLaneDrag = false;
                // Do NOT set a lane here: a quick tap must not move the car.
            }
            return;
        }

        if (!active || fingerId != activeFinger)
            return;

        if (phase == TouchPhase.Moved || phase == TouchPhase.Stationary)
        {
            if (!classified)
            {
                float elapsed = Time.unscaledTime - startTime;
                float disp = Vector2.Distance(pixelPos, startPixel) / Screen.width;
                if (elapsed > tapMaxDuration || disp > dragThreshold)
                {
                    classified = true;
                    isLaneDrag = startedInControlZone; // hold in control zone -> lane control
                }
            }

            if (isLaneDrag && ny <= controlTop)
                SetLane(MapXToLane(nx));
        }
        else if (phase == TouchPhase.Ended || phase == TouchPhase.Canceled)
        {
            if (!classified)
            {
                // Short + still press -> tap -> jump.
                if (inputHandler != null)
                    inputHandler.EmitJump();
            }
            active = false;
            activeFinger = -1;
        }
    }

    int MapXToLane(float nx)
    {
        float half = middleLaneWidth * 0.5f;
        if (nx < 0.5f - half) return 0;
        if (nx > 0.5f + half) return 2;
        return 1;
    }

    void SetLane(int target)
    {
        if (inputHandler == null) return;
        while (currentLane < target) { inputHandler.EmitMoveRight(); currentLane++; }
        while (currentLane > target) { inputHandler.EmitMoveLeft(); currentLane--; }
    }

    void OnGUI()
    {
        if (!showZones) return;

        float w = Screen.width;
        float h = Screen.height;

        float topH = restartZoneHeight * h;
        float botH = controlZoneHeight * h;
        float botY = h - botH;

        float half = middleLaneWidth * 0.5f;
        float leftEdge = (0.5f - half) * w;
        float rightEdge = (0.5f + half) * w;

        Color prev = GUI.color;

        // Top band (restart).
        GUI.color = new Color(1f, 0.35f, 0.35f, 0.15f);
        GUI.DrawTexture(new Rect(0, 0, w, topH), Texture2D.whiteTexture);

        // Middle (jump-tap) area between restart band and control zone.
        GUI.color = new Color(0.35f, 1f, 0.45f, 0.10f);
        GUI.DrawTexture(new Rect(0, topH, w, botY - topH), Texture2D.whiteTexture);

        // Control zone thirds (hold = lane).
        GUI.color = new Color(0.4f, 0.6f, 1f, 0.16f);
        GUI.DrawTexture(new Rect(0, botY, leftEdge, botH), Texture2D.whiteTexture);
        GUI.color = new Color(0.6f, 0.6f, 0.6f, 0.14f);
        GUI.DrawTexture(new Rect(leftEdge, botY, rightEdge - leftEdge, botH), Texture2D.whiteTexture);
        GUI.color = new Color(1f, 0.8f, 0.3f, 0.16f);
        GUI.DrawTexture(new Rect(rightEdge, botY, w - rightEdge, botH), Texture2D.whiteTexture);

        // White line = top of the control zone.
        GUI.color = new Color(1f, 1f, 1f, 0.85f);
        GUI.DrawTexture(new Rect(0, botY - 2f, w, 3f), Texture2D.whiteTexture);

        // Vertical lane dividers.
        GUI.color = new Color(1f, 1f, 1f, 0.5f);
        GUI.DrawTexture(new Rect(leftEdge - 1f, botY, 2f, botH), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(rightEdge - 1f, botY, 2f, botH), Texture2D.whiteTexture);

        GUI.color = prev;

        GUIStyle style = new GUIStyle();
        style.alignment = TextAnchor.MiddleCenter;
        style.fontSize = 20;
        style.normal.textColor = new Color(1f, 1f, 1f, 0.6f);

        GUI.Label(new Rect(0, 0, w, topH), "TAP = RESTART", style);
        GUI.Label(new Rect(0, topH, w, botY - topH), "TAP = JUMP", style);
        GUI.Label(new Rect(0, botY, leftEdge, botH), "LEFT", style);
        GUI.Label(new Rect(leftEdge, botY, rightEdge - leftEdge, botH), "MID", style);
        GUI.Label(new Rect(rightEdge, botY, w - rightEdge, botH), "RIGHT", style);
        GUI.Label(new Rect(0, botY - 34f, w, 30f), "HOLD = lane   /   quick TAP = jump", style);
    }
}