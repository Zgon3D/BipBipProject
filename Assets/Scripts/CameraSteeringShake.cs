using UnityEngine;

// CameraSteeringShake.cs
// Bloc 5 (juice) - Camera feedback: steering roll + jump kick.
//
// Two cheap, decoupled feels driven by the player's own motion, composed on top
// of the camera's base transform once per frame:
//   - Steering: Z-axis roll that leans into lane changes (driven by lateral velocity).
//   - Jump: a positional kick that rides the jump arc (driven by vertical velocity),
//     with a firmer, higher-damped spring for a heavy, "stunt" feel.
//
// Design (pure and decoupled):
//  - Modifies no other script. Drop it on the Main Camera and it works on its own.
//  - Both effects share ONE component so a single LateUpdate composes rotation AND
//    position on top of the captured base. Two separate scripts writing the camera
//    transform would overwrite each other.
//  - Signals come from the player transform: X change = steering, Y change = jump.
//    Non-zero while moving, zero at rest. No Euler-angle parsing needed.
//  - Base local rotation and position are captured at Start and preserved: only the
//    roll and the kick are composed on top (base tilt like 25,0,0 stays intact).
//  - Read in LateUpdate: the player is sampled after it moved this frame.
//
// Setup:
//  - Put this component on the Main Camera.
//  - Drag the Player (root) object into Player Transform (the Car1 pivot works too).
//  - Do not touch the camera Rotation/Position: their current values are the base.

[DisallowMultipleComponent]
public class CameraSteeringShake : MonoBehaviour
{
    [Header("Source")]
    [Tooltip("Player transform. X drives the steering roll, Y drives the jump kick. Player root or Car1 pivot both work.")]
    public Transform playerTransform;

    [Header("Steering roll (lane change)")]
    [Tooltip("Degrees of roll per unit of lateral speed (u/s). Higher = saturates sooner.")]
    public float rollPerSpeed = 0.8f;

    [Tooltip("Maximum roll angle in degrees. Main feel knob: keep it small for a subtle lean.")]
    public float maxRoll = 8f;

    [Tooltip("Flip the lean direction if it tilts the wrong way.")]
    public bool invert = false;

    [Tooltip("Roll spring stiffness: higher = snappier.")]
    public float stiffness = 180f;

    [Tooltip("Roll spring damping: lower = more bounce (shake); higher = smoother.")]
    public float damping = 18f;

    [Header("Jump kick (vertical)")]
    [Tooltip("Vertical camera offset (units) per unit of vertical speed (u/s). Higher = saturates sooner.")]
    public float jumpKickPerSpeed = 0.05f;

    [Tooltip("Maximum vertical camera offset in units. Main feel knob for the jump.")]
    public float maxJumpKick = 0.35f;

    [Tooltip("Flip the kick direction: on = camera drops as the player rises (recoil), off = camera rides up with the jump.")]
    public bool invertJump = false;

    [Tooltip("Jump spring stiffness: higher = snappier.")]
    public float jumpStiffness = 150f;

    [Tooltip("Jump spring damping: kept high for a firm, heavy 'stunt' settle with little to no bounce.")]
    public float jumpDamping = 26f;

    // Base local transform captured at Start; roll and kick are composed on top.
    private Quaternion baseRotation;
    private Vector3 basePosition;

    // Roll spring state (angle in degrees and its angular velocity).
    private float currentRoll;
    private float rollVelocity;

    // Jump spring state (vertical offset in units and its velocity).
    private float currentKick;
    private float kickVelocity;

    // Player position tracking.
    private float lastPlayerX;
    private float lastPlayerY;
    private bool hasLast;

    void Start()
    {
        baseRotation = transform.localRotation;
        basePosition = transform.localPosition;

        if (playerTransform != null)
        {
            lastPlayerX = playerTransform.position.x;
            lastPlayerY = playerTransform.position.y;
            hasLast = true;
        }
        else
        {
            Debug.LogWarning("CameraSteeringShake: Player Transform not assigned. No effect while the field is empty.");
        }
    }

    void LateUpdate()
    {
        // LateUpdate: read the player position AFTER its movement this frame.
        float dt = Time.deltaTime;
        if (dt <= 0f)
        {
            return;
        }

        // 1) Measure lateral (X) and vertical (Y) velocities from the player position.
        float lateralVelocity = 0f;
        float verticalVelocity = 0f;
        if (playerTransform != null)
        {
            Vector3 pos = playerTransform.position;
            if (hasLast)
            {
                lateralVelocity = (pos.x - lastPlayerX) / dt;
                verticalVelocity = (pos.y - lastPlayerY) / dt;
            }
            lastPlayerX = pos.x;
            lastPlayerY = pos.y;
            hasLast = true;
        }

        // 2) Steering roll target (clamped, optionally inverted).
        float rollSign = invert ? 1f : -1f;
        float targetRoll = Mathf.Clamp(lateralVelocity * rollPerSpeed * rollSign, -maxRoll, maxRoll);

        // 3) Jump kick target (clamped, optionally inverted).
        float kickSign = invertJump ? -1f : 1f;
        float targetKick = Mathf.Clamp(verticalVelocity * jumpKickPerSpeed * kickSign, -maxJumpKick, maxJumpKick);

        // 4) Two spring-dampers (semi-implicit integration: stable and independent).
        float rollForce = (targetRoll - currentRoll) * stiffness - rollVelocity * damping;
        rollVelocity += rollForce * dt;
        currentRoll += rollVelocity * dt;

        float kickForce = (targetKick - currentKick) * jumpStiffness - kickVelocity * jumpDamping;
        kickVelocity += kickForce * dt;
        currentKick += kickVelocity * dt;

        // 5) Compose: roll on the base rotation (local Z), kick on the base position (up).
        transform.localRotation = baseRotation * Quaternion.Euler(0f, 0f, currentRoll);
        transform.localPosition = basePosition + Vector3.up * currentKick;
    }
}