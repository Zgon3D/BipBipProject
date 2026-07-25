using UnityEngine;

// V1 core - master clock.
//
// Two values and one integral: currentSpeed (world speed, m/s) and the odometer
// (its integral, in meters). The odometer is the single source of truth for the
// beat cadence, the ground scroll, the score, and the Z of every scrolling
// object in the game.
//
// KEY PRINCIPLE - analytic positioning.
// Anything that scrolls with the world knows its ARRIVAL ODOMETER: the odometer
// value at which it reaches the player line. Its Z is then derived every frame:
//
//     z = arrivalOdometer - odometer
//
// No incremental translation anywhere, therefore no accumulated float drift, and
// the result is exactly invariant under acceleration. This is the same mechanism
// that will place the roadside distance markers ("1000 m" crosses the line when
// the odometer reads exactly 1000).
//
// The odometer is a double on purpose. Every world position is derived from it,
// and a float would lose centimeter precision after a few kilometers of run.
[DisallowMultipleComponent]
public class v1_Odometer : MonoBehaviour
{
    public static v1_Odometer Instance { get; private set; }

    [Header("Speed model (meters per second)")]
    [Tooltip("Uncheck for a constant speed equal to Start Speed.")]
    [SerializeField] private bool accelerate = true;

    [SerializeField] private float startSpeed = 12f;
    [SerializeField] private float maxSpeed = 30f;

    [Tooltip("Seconds to ramp linearly from Start Speed to Max Speed, then plateau.")]
    [SerializeField] private float accelerationDuration = 40f;

    public float CurrentSpeed { get; private set; }
    public float StartSpeed => startSpeed;
    public float MaxSpeed => maxSpeed;

    // Cumulated reference distance, in meters. Monotonic, never reset during play.
    public double Odometer { get; private set; }

    private float elapsed;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }

        Instance = this;

        Odometer = 0.0;
        elapsed = 0f;
        CurrentSpeed = startSpeed;
    }

    private void Update()
    {
        float dt = Time.deltaTime;

        elapsed += dt;
        CurrentSpeed = ComputeSpeed(elapsed);
        Odometer += CurrentSpeed * dt;
    }

    private float ComputeSpeed(float t)
    {
        if (!accelerate || accelerationDuration <= 0f)
            return startSpeed;

        float k = Mathf.Clamp01(t / accelerationDuration);
        return Mathf.Lerp(startSpeed, maxSpeed, k);
    }

    // Core primitive of the realization layer: current Z of an object that must
    // reach the player line when the odometer hits arrivalOdometer.
    public float ZForArrival(double arrivalOdometer)
    {
        return (float)(arrivalOdometer - Odometer);
    }

    // Odometer folded into [0, period). Lets a repeating treadmill wrap without
    // holding any state of its own, and without casting a large double to float.
    public float OdometerWrapped(float period)
    {
        if (period <= 0f)
            return 0f;

        double p = period;
        double m = Odometer - System.Math.Floor(Odometer / p) * p;
        return (float)m;
    }

    // Tolerant accessor: works whatever the script execution order happens to be.
    public static v1_Odometer Get()
    {
        if (Instance == null)
            Instance = FindFirstObjectByType<v1_Odometer>();

        return Instance;
    }
}