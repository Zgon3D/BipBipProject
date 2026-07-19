using UnityEngine;

// Consumes directional intentions from an InputHandler.
// Never reads UnityEngine.Input directly - fully decoupled from the input source.
//
// Bloc 1 scope: lane switching (3 lanes) + jump. Movement is transform-based
// (no Rigidbody) for full deterministic control during prototyping.
public class PlayerController : MonoBehaviour
{
    [Header("Input")]
    [SerializeField] private InputHandler inputHandler;

    [Header("Lanes")]
    [SerializeField] private float laneOffset = 2f;        // distance between lane centers
    [SerializeField] private float laneChangeSpeed = 12f;  // units per second (snappiness)

    [Header("Jump")]
    [SerializeField] private float jumpVelocity = 8f;      // initial upward speed
    [SerializeField] private float gravity = 25f;          // fall acceleration
    [SerializeField] private float groundY = 0.5f;         // cube half-height above the plane

    [Header("Banking (steering feel)")]
    // Yaw the body toward the travel direction during a lane change, then snap back.
    [SerializeField] private float maxTurnAngle = 30f;     // full lean angle while sliding (degrees)
    [SerializeField] private float turnLerpSpeed = 18f;    // higher = sharper turn / faster re-straighten
    // Optional. Leave empty to rotate the root (visually rotates the cube itself).
    // Assign a child that holds the mesh if PlayerCollision's OverlapBox uses
    // transform.rotation - keeps the collision box axis-aligned while the visual tilts.
    [SerializeField] private Transform visualPivot;

    private int currentLane = 1;        // 0 = left, 1 = middle, 2 = right
    private float verticalVelocity = 0f;
    private bool isGrounded = true;
    private float currentBankAngle = 0f;

    void OnEnable()
    {
        if (inputHandler == null)
            inputHandler = GetComponent<InputHandler>();

        if (inputHandler == null)
            return;

        inputHandler.OnMoveLeft += MoveLeft;
        inputHandler.OnMoveRight += MoveRight;
        inputHandler.OnJump += Jump;
        inputHandler.OnDrift += Drift;
    }

    void OnDisable()
    {
        if (inputHandler == null)
            return;

        inputHandler.OnMoveLeft -= MoveLeft;
        inputHandler.OnMoveRight -= MoveRight;
        inputHandler.OnJump -= Jump;
        inputHandler.OnDrift -= Drift;
    }

    void Start()
    {
        if (visualPivot == null)
            visualPivot = transform;

        Vector3 pos = transform.position;
        pos.x = 0f;         // start on the middle lane
        pos.y = groundY;
        transform.position = pos;
        currentLane = 1;
    }

    void Update()
    {
        // Frozen on game over: no lane change, no jump physics, no banking.
        if (GameManager.Instance != null && !GameManager.Instance.IsRunning)
            return;

        UpdateLanePosition();
        UpdateJump();
        UpdateBank();
    }

    // --- Intentions (event handlers) ---

    private void MoveLeft()
    {
        // Lateral moves are locked while airborne. An already-engaged change
        // keeps finishing its lerp; only new requests are ignored mid-jump.
        if (!isGrounded)
            return;

        currentLane = Mathf.Max(0, currentLane - 1);
    }

    private void MoveRight()
    {
        if (!isGrounded)
            return;

        currentLane = Mathf.Min(2, currentLane + 1);
    }

    private void Jump()
    {
        if (!isGrounded)
            return;

        verticalVelocity = jumpVelocity;
        isGrounded = false;
    }

    private void Drift()
    {
        // Bloc 4: implement drift here.
    }

    // --- Movement ---

    private void UpdateLanePosition()
    {
        float targetX = (currentLane - 1) * laneOffset;
        Vector3 pos = transform.position;
        pos.x = Mathf.MoveTowards(pos.x, targetX, laneChangeSpeed * Time.deltaTime);
        transform.position = pos;
    }

    private void UpdateJump()
    {
        if (isGrounded)
            return;

        verticalVelocity -= gravity * Time.deltaTime;

        Vector3 pos = transform.position;
        pos.y += verticalVelocity * Time.deltaTime;

        if (pos.y <= groundY)
        {
            pos.y = groundY;
            verticalVelocity = 0f;
            isGrounded = true;
        }

        transform.position = pos;
    }

    // --- Banking ---
    // Full lean toward the travel direction while a lane change is in progress,
    // then re-straighten. turnLerpSpeed controls how sharp the snap feels.
    private void UpdateBank()
    {
        float targetX = (currentLane - 1) * laneOffset;
        float dx = targetX - transform.position.x;   // signed remaining distance to target lane

        float dir = 0f;
        if (Mathf.Abs(dx) > 0.001f)
            dir = Mathf.Sign(dx);                     // +1 sliding right, -1 sliding left, 0 settled

        float targetAngle = dir * maxTurnAngle;
        currentBankAngle = Mathf.Lerp(currentBankAngle, targetAngle, turnLerpSpeed * Time.deltaTime);

        visualPivot.localRotation = Quaternion.Euler(0f, currentBankAngle, 0f);
    }
}