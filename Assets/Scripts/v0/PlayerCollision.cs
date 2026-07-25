using UnityEngine;

// Bloc 3 - Collision detection without a Rigidbody, consistent with the
// transform-based movement. Each frame: an OverlapBox at the player collider
// dimensions, tested against the Obstacle layer.
//
// OverlapBoxNonAlloc = zero allocation per frame (no garbage-collector
// pressure), same discipline as the pooling in ObstacleSpawner.
//
// Because the box follows the player transform, a jump lifts it: a low herse
// will not register while airborne. This is the hook point for the later
// distinction (vehicle = always fatal, herse = fatal only when grounded).
[RequireComponent(typeof(Collider))]
public class PlayerCollision : MonoBehaviour
{
    [Header("Detection")]
    [SerializeField] private LayerMask obstacleMask;

    [Tooltip("Shrinks the test box to avoid false positives on a mere graze.")]
    [SerializeField] private float shrink = 0.05f;

    [Tooltip("Fallback stop duration if the hit obstacle has no Obstacle component.")]
    [SerializeField] private float defaultStopDuration = 0.08f;

    private Collider col;
    private readonly Collider[] hits = new Collider[8];

    private void Awake()
    {
        col = GetComponent<Collider>();
    }

    private void Update()
    {
        if (GameManager.Instance == null || !GameManager.Instance.IsRunning)
            return;

        Bounds b = col.bounds;
        Vector3 half = b.extents - Vector3.one * shrink;

        int count = Physics.OverlapBoxNonAlloc(
            b.center, half, hits, Quaternion.identity, obstacleMask);

        if (count == 0)
            return;

        // Read the stop duration from whatever was hit. If several colliders
        // overlap at once, keep the longest (a herse slide beats a vehicle's
        // near-instant halt). GetComponentInParent tolerates the collider
        // sitting on a child mesh while the marker is on the prefab root.
        float stopDuration = defaultStopDuration;
        bool found = false;
        for (int i = 0; i < count; i++)
        {
            Obstacle obstacle = hits[i].GetComponentInParent<Obstacle>();
            if (obstacle == null)
                continue;

            if (!found || obstacle.StopDuration > stopDuration)
            {
                stopDuration = obstacle.StopDuration;
                found = true;
            }
        }

        GameManager.Instance.TriggerGameOver(stopDuration);
    }
}