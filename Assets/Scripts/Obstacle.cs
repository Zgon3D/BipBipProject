using UnityEngine;

// Bloc 3/4 - Per-obstacle marker. Carries the data that describes how the world
// reacts on impact, right on the prefab. Adding a new obstacle type = drop this
// component on it and tune its values in the inspector, no code change.
//
//  - Vehicle : near-instant halt (short StopDuration).
//  - Herse   : long slide to a stop (longer StopDuration).
//
// It also carries a per-instance SpeedModifier: a small additive offset to the
// world scroll speed, set by the spawner at spawn time to fake lane-dependent
// traffic speed (left lane a touch slower to arrive, right lane a touch faster).
// It is NOT serialized - it is a live, per-spawn value driven by the spawner,
// and it is reset to 0 in OnEnable so a pooled/recycled obstacle never keeps the
// modifier from its previous life.

public enum ObstacleKind { Vehicle, Herse }

public class Obstacle : MonoBehaviour
{
    [SerializeField] private ObstacleKind kind = ObstacleKind.Vehicle;
    [Tooltip("Seconds for the world to slide from impact speed to a full stop.")]
    [SerializeField] private float stopDuration = 0.08f;

    public ObstacleKind Kind => kind;
    public float StopDuration => stopDuration;

    // Additive scroll-speed offset for this spawn. Positive = arrives faster
    // (rides toward the player quicker than the world), negative = arrives
    // slower. Zero by default and for any non-rolling type (e.g. Herse).
    public float SpeedModifier { get; set; }

    void OnEnable()
    {
        // Pool safety: a recycled obstacle starts neutral. The spawner assigns
        // the real value right after Get(), so this only guards the gap.
        SpeedModifier = 0f;
    }
}