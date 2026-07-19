// HarrowObstacle.cs
// Bloc 4 - Harrow v2: deployment animation.
//
// Additive component on the harrow root (centered at x = 0, carries the
// full-width collider on layer Obstacle and Obstacle.cs / Kind = Herse).
//
// Deployment is driven by ONE scale axis only. The two child anchors are
// authored in the editor: each sits on one side of the road, oriented in
// opposite directions, so scaling the SAME local axis grows the strip across
// the road from its side. The script only picks one anchor at random on each
// spawn and lerps its chosen local-scale axis from scaleStart to scaleEnd. All
// position/rotation lives in the authored transforms; the other two scale axes
// keep their authored values, untouched.

using UnityEngine;

[DisallowMultipleComponent]
public class HarrowObstacle : MonoBehaviour
{
    private enum Phase { Dormant, Deploying, Deployed }
    private enum ScaleAxis { X, Y, Z }

    [Header("Deploy anchors")]
    [Tooltip("The child empties, one per side of the road, oriented opposite. One is picked at random on each spawn.")]
    [SerializeField] private Transform[] deployAnchors;

    [Header("Scale animation")]
    [Tooltip("Which local axis of the chosen anchor gets animated. The other two axes keep their authored values.")]
    [SerializeField] private ScaleAxis scaleAxis = ScaleAxis.Z;

    [Tooltip("Axis scale at rest, before deploying.")]
    [SerializeField] private float scaleStart = 1f;

    [Tooltip("Axis scale once fully deployed.")]
    [SerializeField] private float scaleEnd = 2f;

    [Header("Trigger and pace")]
    [Tooltip("Ground distance (Z) player<->harrow under which the deploy starts.")]
    [SerializeField] private float triggerDistance = 25f;

    [Tooltip("Seconds to deploy at Start Speed. Shrinks as the world accelerates (pace proportional to CurrentSpeed).")]
    [SerializeField] private float baseDeployDuration = 0.6f;

    private ObstacleSpawner spawner;
    private PlayerController player;

    private Phase phase;
    private float progress;          // 0..1
    private Transform active;         // chosen anchor for this spawn
    private Vector3 activeBaseScale;  // its authored scale (other two axes preserved)
    private Vector3[] baseScales;     // authored scale of each anchor, captured once

    private void Awake()
    {
        spawner = FindFirstObjectByType<ObstacleSpawner>();
        player = FindFirstObjectByType<PlayerController>();

        if (deployAnchors != null)
        {
            baseScales = new Vector3[deployAnchors.Length];
            for (int i = 0; i < deployAnchors.Length; i++)
            {
                if (deployAnchors[i] != null) baseScales[i] = deployAnchors[i].localScale;
            }
        }
    }

    private void OnEnable()
    {
        // Pool-friendly reset: pick a random anchor, hide the others, rest scale.
        phase = Phase.Dormant;
        progress = 0f;

        if (spawner == null) spawner = FindFirstObjectByType<ObstacleSpawner>();
        if (player == null) player = FindFirstObjectByType<PlayerController>();

        PickAnchor();
        ApplyScale(scaleStart);
    }

    private void Update()
    {
        switch (phase)
        {
            case Phase.Dormant:
                if (IsArmed()) phase = Phase.Deploying;
                break;

            case Phase.Deploying:
                progress += DeployRate() * Time.deltaTime;
                if (progress >= 1f)
                {
                    progress = 1f;
                    phase = Phase.Deployed;
                }
                ApplyScale(Mathf.Lerp(scaleStart, scaleEnd, progress));
                break;

            case Phase.Deployed:
                // Fully deployed; the spawner keeps scrolling the root in Z.
                break;
        }
    }

    private void PickAnchor()
    {
        active = null;
        if (deployAnchors == null || deployAnchors.Length == 0) return;

        int chosen = Random.Range(0, deployAnchors.Length);
        for (int i = 0; i < deployAnchors.Length; i++)
        {
            if (deployAnchors[i] != null) deployAnchors[i].gameObject.SetActive(i == chosen);
        }
        active = deployAnchors[chosen];
        activeBaseScale = (baseScales != null) ? baseScales[chosen] : active.localScale;
    }

    private bool IsArmed()
    {
        if (player == null) return false;
        // Ground distance along Z (insensitive to jump), harrow ahead of player.
        float gap = transform.position.z - player.transform.position.z;
        return gap <= triggerDistance;
    }

    private float DeployRate()
    {
        // Pace proportional to CurrentSpeed. At Start Speed the deploy lasts
        // baseDeployDuration; twice as fast at 2x speed. At speed 0 (game over
        // slide) the rate is 0, so the deploy freezes on its own.
        float dur = Mathf.Max(baseDeployDuration, 0.0001f);
        if (spawner == null) return 1f / dur;
        float start = Mathf.Max(spawner.StartSpeed, 0.0001f);
        return (spawner.CurrentSpeed / start) / dur;
    }

    private void ApplyScale(float value)
    {
        if (active == null) return;

        // Keep the two authored axes, override only the chosen one.
        Vector3 s = activeBaseScale;
        switch (scaleAxis)
        {
            case ScaleAxis.X: s.x = value; break;
            case ScaleAxis.Y: s.y = value; break;
            case ScaleAxis.Z: s.z = value; break;
        }
        active.localScale = s;
    }
}