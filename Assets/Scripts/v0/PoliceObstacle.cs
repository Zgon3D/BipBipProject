using UnityEngine;

// Bloc 4 - Police vehicle hunt behavior.
//
// Distance-triggered single strike (no loop):
//   1. approach dormant, lights off
//   2. when the player comes within triggerDistance -> lights on + start delay
//   3. at the end of the delay -> slide onto the player's CURRENT lane, then hold
//
// It commits to where the player is at that instant, not to a stale recording.
// Each car arms independently off its own distance, so two on screen never sync.
//
// The delay is measured at the spawner's StartSpeed and shrinks as the world
// speeds up (moveDelay * StartSpeed / CurrentSpeed). moveDelay = 0 = instant.
//
// Drives ONLY X (lane) + visual banking; Z is owned by ObstacleSpawner. State
// resets in OnEnable for pooling.
public class PoliceObstacle : MonoBehaviour
{
    [Header("Lanes (MUST match PlayerController / ObstacleSpawner)")]
    [SerializeField] private float laneOffset = 1.2f;
    [SerializeField] private float laneChangeSpeed = 12f;

    [Header("Detection")]
    // Player-to-car distance (ground plane) that arms the car: lights + delay.
    [SerializeField] private float triggerDistance = 20f;

    [Header("Strike")]
    // Delay between arming and moving, measured at the spawner's StartSpeed;
    // it scales down as the world speeds up. 0 = instant.
    [SerializeField] private float moveDelay = 1f;

    [Header("Banking (same feel as the player)")]
    [SerializeField] private float maxTurnAngle = 30f;
    [SerializeField] private float turnLerpSpeed = 18f;
    // Assign the child holding the mesh + light bar. Leave empty to rotate root.
    [SerializeField] private Transform visualPivot;

    [Header("Lights (auto-found in children if left empty)")]
    [SerializeField] private PoliceLightController lights;

    private enum Phase { Dormant, Armed, Committed }
    private Phase phase = Phase.Dormant;

    private Transform player;
    private ObstacleSpawner spawner;
    private bool warned = false;
    private float timer = 0f;
    private float targetLaneX = 0f;
    private float currentBankAngle = 0f;

    private const float bankEpsilon = 0.01f;

    void OnEnable()
    {
        phase = Phase.Dormant;
        timer = 0f;
        currentBankAngle = 0f;

        if (visualPivot == null)
            visualPivot = transform;
        visualPivot.localRotation = Quaternion.identity;

        if (lights == null)
            lights = GetComponentInChildren<PoliceLightController>(true);
    }

    void Update()
    {
        // Frozen on game over, like every other moving system.
        if (GameManager.Instance != null && !GameManager.Instance.IsRunning)
            return;

        EnsureRefs();
        if (player == null)
        {
            UpdateBank(0f);
            return;
        }

        switch (phase)
        {
            case Phase.Dormant:
                if (PlanarDistanceToPlayer() <= triggerDistance)
                {
                    phase = Phase.Armed;
                    timer = 0f;
                    if (lights != null)
                        lights.Begin();
                }
                UpdateBank(0f);
                break;

            case Phase.Armed:
                timer += Time.deltaTime;
                if (timer >= EffectiveDelay())
                {
                    targetLaneX = SamplePlayerLaneX(); // player's lane right now
                    phase = Phase.Committed;
                }
                UpdateBank(0f); // stay straight; the lights are the tell
                break;

            case Phase.Committed:
                {
                    Vector3 pos = transform.position;
                    pos.x = Mathf.MoveTowards(pos.x, targetLaneX, laneChangeSpeed * Time.deltaTime);
                    transform.position = pos;
                    UpdateBank(targetLaneX - pos.x);
                    break;
                }
        }
    }

    // Find the real player root (carries PlayerController, moves in X) and the
    // spawner (for its live speed). No tag dependency.
    private void EnsureRefs()
    {
        if (spawner == null)
            spawner = Object.FindFirstObjectByType<ObstacleSpawner>();

        if (player != null)
            return;

        PlayerController pc = Object.FindFirstObjectByType<PlayerController>();
        if (pc != null)
        {
            player = pc.transform;
            return;
        }

        if (!warned)
        {
            Debug.LogWarning("PoliceObstacle: no PlayerController found in the scene - the police car cannot hunt.");
            warned = true;
        }
    }

    // Distance in the ground plane, so a player jump does not affect it.
    private float PlanarDistanceToPlayer()
    {
        float dx = transform.position.x - player.position.x;
        float dz = transform.position.z - player.position.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    // moveDelay is the value at StartSpeed; it shrinks proportionally as the
    // world speeds up. Guarded against missing spawner / zero speed.
    private float EffectiveDelay()
    {
        if (spawner == null)
            return moveDelay;

        float cur = spawner.CurrentSpeed;
        float start = spawner.StartSpeed;
        if (cur <= 0.01f || start <= 0.01f)
            return moveDelay;

        return moveDelay * start / cur;
    }

    // Nearest lane center to the player's current world X.
    private float SamplePlayerLaneX()
    {
        float snapped = Mathf.Round(player.position.x / laneOffset) * laneOffset;
        return Mathf.Clamp(snapped, -laneOffset, laneOffset);
    }

    // Yaw the body toward its movement, then snap back. Same feel as the player.
    // Swap to Euler(0,0,-angle) for a motorcycle-style roll instead of a steer.
    private void UpdateBank(float dx)
    {
        float direction = (Mathf.Abs(dx) > bankEpsilon) ? Mathf.Sign(dx) : 0f;
        float targetAngle = direction * maxTurnAngle;
        currentBankAngle = Mathf.Lerp(currentBankAngle, targetAngle, turnLerpSpeed * Time.deltaTime);
        visualPivot.localRotation = Quaternion.Euler(0f, currentBankAngle, 0f);
    }
}