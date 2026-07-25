using UnityEngine;

// V1 core - single source of truth for board geometry.
//
// Every V1 script reads its constants from here instead of keeping its own copy.
// This removes the v0 failure mode where laneOffset had to be kept rigorously
// identical by hand in PlayerController, ObstacleSpawner and PoliceObstacle,
// with a silent misalignment as the only symptom when it drifted.
//
// ORIGIN CONVENTIONS
//   Z = 0        player front contact line. Absolute origin of the system.
//   Z = runway   spawn line, runwayCells * cellSize ahead of the player.
//   Lane index   0 = left, 1 = center, 2 = right. Lane 1 sits on x = 0.
//   1 Unity unit = 1 meter. The cell is square: cellSize x cellSize, and a lane
//                is exactly one cell wide, so laneOffset == cellSize by
//                construction (no second value to keep in sync).
//
// THE PHASE RULE (the base of the board, not an option)
//   All three lanes are ALIGNED on the spawn line and ARRIVE STAGGERED by
//   exactly one cell: the left lane one cell late, the right lane one cell
//   early. Each lane therefore runs at its own speed.
//
//   That speed is a RATIO of the master speed, never an additive difference:
//
//       m = runway / (runway + phaseMeters)
//
//   Because it is a ratio and because all positions are derived from the
//   odometer, the alignment at spawn and the one-cell stagger at arrival are
//   exact forever, acceleration included. An additive speed difference would
//   accumulate and drift - that is the trap this formula avoids.
//
//   Consequence to know: a slower lane has shorter cells in world space
//   (2.88 / 3 / 3.13 m at runway 72). Four percent, invisible, but it means the
//   world length of a cell is lane dependent. In ODOMETER terms the cadence is
//   identical in all three lanes and the arrival stagger is exactly one cell,
//   so the logical grid stays clean.
//
// PLAYER FOOTPRINT
//   Because the reference is the player NOSE and not its center, footprint
//   inflation is one sided: a vehicle of n cells forbids cells c to c+n+1, that
//   is its own n cells plus the playerCells that arrive after it. Nothing before.
[DisallowMultipleComponent]
public class v1_Board : MonoBehaviour
{
    public static v1_Board Instance { get; private set; }

    [Header("Geometry (meters)")]
    [Tooltip("Side of one square grid cell. Also the lane width and the beat step.")]
    [SerializeField] private float cellSize = 3f;

    [SerializeField] private int laneCount = 3;

    [Header("Runway")]
    [Tooltip("Spawn distance ahead of the player, in cells. 24 cells = 72 m. Drives the per lane speed ratios.")]
    [SerializeField] private int runwayCells = 24;

    [Tooltip("Uncheck if the road ahead of the player extends toward negative Z instead of positive Z.")]
    [SerializeField] private bool roadAheadIsPositiveZ = true;

    [Header("Phase offset (in cells, per lane)")]
    [Tooltip("Left lane. Positive = arrives later, so this lane runs slower.")]
    [SerializeField] private float leftPhaseCells = 1f;

    [SerializeField] private float centerPhaseCells = 0f;

    [Tooltip("Right lane. Negative = arrives earlier, so this lane runs faster.")]
    [SerializeField] private float rightPhaseCells = -1f;

    [Header("Player footprint")]
    [Tooltip("Player length in cells. Inflates every obstacle footprint in the logical grid.")]
    [SerializeField] private int playerCells = 2;

    [Tooltip("Odometer cost of one lane change, in cells. Generation assumes this value.")]
    [SerializeField] private int laneChangeCells = 2;

    public float CellSize => cellSize;
    public int LaneCount => laneCount;
    public int RunwayCells => runwayCells;
    public int PlayerCells => playerCells;
    public int LaneChangeCells => laneChangeCells;

    // A lane is one cell wide, so the distance between lane centers is cellSize.
    public float LaneOffset => cellSize;

    // Spawn distance in meters.
    public float RunwayMeters => runwayCells * cellSize;

    // +1 if the road ahead runs toward positive Z, -1 otherwise. Applied at the
    // very last step, when a progress value becomes a world Z.
    public float ForwardSign => roadAheadIsPositiveZ ? 1f : -1f;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }

        Instance = this;
    }

    // World X of a lane center. Lane 1 (center) sits on x = 0.
    public float LaneToX(int laneIndex)
    {
        return (laneIndex - 1) * LaneOffset;
    }

    // Fixed phase offset of a lane, in cells.
    public float LanePhaseCells(int laneIndex)
    {
        if (laneIndex == 0)
            return leftPhaseCells;

        if (laneIndex == 2)
            return rightPhaseCells;

        return centerPhaseCells;
    }

    // Same offset in meters of odometer.
    public float LanePhaseMeters(int laneIndex)
    {
        return LanePhaseCells(laneIndex) * cellSize;
    }

    // Speed ratio of a lane relative to the master speed. Derived, never tuned:
    // it is exactly what makes the lanes align on the spawn line and arrive one
    // cell apart. Also the Z scale of anything living in that lane.
    public float LaneSpeedMultiplier(int laneIndex)
    {
        float r = RunwayMeters;
        float d = r + LanePhaseMeters(laneIndex);

        if (r <= 0f || d <= 0.001f)
            return 1f;

        return r / d;
    }

    // World length of one cell in a given lane. Lane dependent by construction.
    public float LaneCellLength(int laneIndex)
    {
        return LaneSpeedMultiplier(laneIndex) * cellSize;
    }

    // Odometer value at which cell cellIndex of a lane crosses the player line.
    // The lane phase is what staggers the arrivals by exactly one cell.
    public double ArrivalOdometer(int laneIndex, int cellIndex)
    {
        return (cellIndex * (double)cellSize) + LanePhaseMeters(laneIndex);
    }

    // Core primitive of the realization layer: world Z of something in a given
    // lane that must reach the player line at arrivalOdometer.
    public float LaneWorldZ(int laneIndex, double arrivalOdometer, double currentOdometer)
    {
        float progress = (float)(arrivalOdometer - currentOdometer);
        return ForwardSign * LaneSpeedMultiplier(laneIndex) * progress;
    }

    // Tolerant accessor: works whatever the script execution order happens to be.
    public static v1_Board Get()
    {
        if (Instance == null)
            Instance = FindFirstObjectByType<v1_Board>();

        return Instance;
    }
}