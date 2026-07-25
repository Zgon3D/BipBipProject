using UnityEngine;

// V1 - the visible board.
//
// Two independent jobs in one component:
//   1. OPTIONAL mesh treadmill. One strip of repeating cell segments per lane,
//      scrolled toward the player. Leave Segment Prefab empty to skip it entirely
//      and work from the gizmo grid alone.
//   2. ALWAYS ON gizmo grid. Lane edges, cell boundaries lane by lane, player
//      line and spawn line. This draws the LOGICAL grid, independent of any mesh.
//      Enable the Gizmos button in the Game view toolbar to see it while playing.
//
// THE BOARD
//   The three lanes are ALIGNED on the spawn line and ARRIVE STAGGERED by one cell
//   (left late, right early), because each lane runs at its own speed ratio. Ratio
//   and phase both come from v1_Board - this component owns no geometry constant.
//
// WHAT THE SHEAR MEANS, DIEGETICALLY
//   Ratio < 1 is traffic driving FASTER than the reference, so it takes longer to
//   reach the player: the overtaking lane. Ratio > 1 is slower traffic the player
//   closes on.
//
// WHAT THE SHEAR DOES NOT DO
//   On the cell lattice a whole cell of phase is a no-op: boundaries sit on
//   multiples of cellSize either way, so the three lanes' cells ARRIVE AT THE SAME
//   ODOMETER. The shear buys look and readability, never an arrival stagger. The
//   solvability brick bond is therefore a GENERATION rule (offsetting cell indices
//   between neighbouring lanes), not a geometric side effect.
//
// HOW THE SHEAR IS BUILT
//   Segments are laid out in PROGRESS SPACE (p), the same aligned lattice for every
//   lane, where p = arrivalOdometer - odometer in meters of master odometer. The
//   lane phase shifts that lattice. The lane root then carries
//   localScale.z = laneSpeedMultiplier, which maps p to world Z and squashes the
//   mesh by the same ratio - one transform does the whole shear, no seam.
//
// Positioning is analytic: every p is recomputed from the odometer each frame and
// folded with a modulo. Segments hold no state, so nothing drifts and nothing needs
// resetting. The mesh is instantiated once in Start, never during play.
[DisallowMultipleComponent]
public class v1_ScrollingGround : MonoBehaviour
{
    [Header("Segment mesh (optional)")]
    [Tooltip("Repeating ground piece. LEAVE EMPTY to work from the gizmo grid only. Its two cells need contrasting materials to read on screen.")]
    [SerializeField] private Transform segmentPrefab;

    [Tooltip("Length of one segment, in cells. The mesh must match: 2 cells = 6 m with the default cell size.")]
    [SerializeField] private int segmentCells = 2;

    [Tooltip("Check if the mesh pivot sits at the middle of the segment instead of on its near edge.")]
    [SerializeField] private bool pivotAtSegmentCenter = false;

    [Header("Coverage")]
    [Tooltip("How far the board still extends behind the player, in cells.")]
    [SerializeField] private int behindCells = 6;

    [Header("Debug")]
    [Tooltip("Uncheck to align every lane (ratio 1, phase 0) and compare against the staggered layout. Affects mesh and gizmos alike.")]
    [SerializeField] private bool useLaneStagger = true;

    [Tooltip("Player line, spawn line and lane edges.")]
    [SerializeField] private bool drawGizmos = true;

    [Tooltip("Cell boundaries, lane by lane, with each lane's own shear. This is the logical grid, not the mesh.")]
    [SerializeField] private bool drawCellGizmos = true;

    private const int MaxGizmoCellsPerLane = 600;

    private v1_Board board;
    private v1_Odometer odometer;

    private Transform[] segments;      // flattened, index = lane * segmentsPerLane + i
    private float[] lanePhase;         // meters of odometer, per lane
    private bool meshReady;
    private int laneCount;
    private int segmentsPerLane;
    private float segmentLengthP;
    private float nearP;
    private float spanP;
    private float pivotOffsetP;
    private float segmentLocalY;

    private void Start()
    {
        board = v1_Board.Get();
        odometer = v1_Odometer.Get();

        // Never disable the component on a missing piece: a disabled component
        // stops receiving OnDrawGizmos, and the gizmo grid is the whole point when
        // there is no mesh.
        if (board == null)
        {
            Debug.LogWarning("v1_ScrollingGround: no v1_Board found in the scene.");
            return;
        }

        if (odometer == null)
        {
            Debug.LogWarning("v1_ScrollingGround: no v1_Odometer found in the scene.");
            return;
        }

        if (segmentPrefab == null)
            return;   // gizmo-only mode, on purpose

        if (segmentCells <= 0 || behindCells < 0 || board.RunwayCells <= 0)
        {
            Debug.LogWarning("v1_ScrollingGround: Segment Cells and the Board runway must be positive.");
            return;
        }

        laneCount = Mathf.Max(1, board.LaneCount);
        segmentLengthP = segmentCells * board.CellSize;
        segmentLocalY = segmentPrefab.localPosition.y;
        pivotOffsetP = pivotAtSegmentCenter ? segmentLengthP * 0.5f : 0f;

        CacheLaneData();
        ComputeWindow();
        Build();

        meshReady = true;
        Reposition();
    }

    private void CacheLaneData()
    {
        lanePhase = new float[laneCount];

        for (int lane = 0; lane < laneCount; lane++)
            lanePhase[lane] = LanePhaseOf(board, lane);
    }

    private void ComputeWindow()
    {
        // A slower lane needs MORE progress space to cover the same world distance,
        // so size the shared window on the slowest lane. Faster lanes just get a
        // little spare coverage past the spawn line.
        float slowest = 1f;

        for (int lane = 0; lane < laneCount; lane++)
        {
            float m = LaneMultiplierOf(board, lane);
            if (m < slowest)
                slowest = m;
        }

        float inv = slowest > 0.001f ? 1f / slowest : 1f;

        float farP = board.RunwayMeters * inv;
        float behindP = behindCells * board.CellSize * inv;

        // Snap the near edge to a whole segment so the pattern stays aligned on the
        // player line, and keep the span a whole number of segments so a wrapping
        // segment never reappears misaligned.
        nearP = -Mathf.Ceil(behindP / segmentLengthP) * segmentLengthP;
        segmentsPerLane = Mathf.CeilToInt((farP - nearP) / segmentLengthP);
        spanP = segmentsPerLane * segmentLengthP;
    }

    // Both helpers honour the debug toggle, so mesh and gizmos always agree.
    private float LaneMultiplierOf(v1_Board b, int lane)
    {
        return useLaneStagger ? b.LaneSpeedMultiplier(lane) : 1f;
    }

    private float LanePhaseOf(v1_Board b, int lane)
    {
        return useLaneStagger ? b.LanePhaseMeters(lane) : 0f;
    }

    private void Build()
    {
        segments = new Transform[laneCount * segmentsPerLane];

        for (int lane = 0; lane < laneCount; lane++)
        {
            GameObject laneRoot = new GameObject("Lane_" + lane);
            laneRoot.transform.SetParent(transform, false);

            // X places the lane. Z scale maps progress space to world and squashes
            // the mesh by the same ratio, so the strip stays seamless.
            laneRoot.transform.localPosition = new Vector3(board.LaneToX(lane), 0f, 0f);
            laneRoot.transform.localScale = new Vector3(1f, 1f, LaneMultiplierOf(board, lane));

            for (int i = 0; i < segmentsPerLane; i++)
            {
                Transform seg = Instantiate(segmentPrefab, laneRoot.transform);
                seg.name = "Segment_" + i;
                segments[lane * segmentsPerLane + i] = seg;
            }
        }
    }

    private void Update()
    {
        if (meshReady)
            Reposition();
    }

    private void Reposition()
    {
        // Fold the odometer once per frame: keeps the arithmetic inside float range
        // however long the run has been going.
        float wrapped = odometer.OdometerWrapped(spanP);
        float sign = board.ForwardSign;

        for (int lane = 0; lane < laneCount; lane++)
        {
            float phase = lanePhase[lane];
            int baseIndex = lane * segmentsPerLane;

            for (int i = 0; i < segmentsPerLane; i++)
            {
                float raw = (i * segmentLengthP) + phase - wrapped;
                float p = nearP + Mod(raw, spanP) + pivotOffsetP;

                // Local Z is progress space; the lane root scale turns it into world
                // Z, so nothing here needs to know the lane ratio.
                segments[baseIndex + i].localPosition =
                    new Vector3(0f, segmentLocalY, p * sign);
            }
        }
    }

    // Positive modulo. The C# '%' operator keeps the sign of the dividend, which
    // would push segments behind the strip instead of wrapping them ahead.
    private static float Mod(float a, float m)
    {
        float r = a % m;
        return r < 0f ? r + m : r;
    }

    // ----- Scene and Game view debug -----
    //
    // Yellow = player front contact line, Z = 0, absolute origin of the system.
    // Cyan   = spawn line, where the three lanes are aligned.
    // Gray   = far edge behind the player.
    // White  = lane edges, along Z.
    // Faint  = cell boundaries, lane by lane, each with its own shear.
    private void OnDrawGizmos()
    {
        v1_Board b = v1_Board.Get();
        if (b == null)
            return;

        float cellSize = b.CellSize;
        float half = cellSize * 0.5f;
        float halfRoad = b.LaneCount * half;
        float sign = b.ForwardSign;
        float far = b.RunwayMeters * sign;
        float near = -behindCells * cellSize * sign;
        float y = 0.05f;

        if (drawCellGizmos)
            DrawCellBoundaries(b, cellSize, half, sign, y);

        if (!drawGizmos)
            return;

        // Lane edges, one more line than lanes, so the grid closes on both sides.
        Gizmos.color = Color.white;
        for (int edge = 0; edge <= b.LaneCount; edge++)
        {
            float x = b.LaneToX(0) - half + edge * cellSize;
            Gizmos.DrawLine(new Vector3(x, y, near), new Vector3(x, y, far));
        }

        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(new Vector3(-halfRoad, y, far), new Vector3(halfRoad, y, far));

        Gizmos.color = Color.gray;
        Gizmos.DrawLine(new Vector3(-halfRoad, y, near), new Vector3(halfRoad, y, near));

        // Player line last, so it draws over everything, with shoulder ticks and a
        // marker on the origin itself.
        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(new Vector3(-halfRoad - cellSize, y, 0f),
                        new Vector3(halfRoad + cellSize, y, 0f));
        Gizmos.DrawLine(new Vector3(-halfRoad - cellSize, y, -half),
                        new Vector3(-halfRoad - cellSize, y, half));
        Gizmos.DrawLine(new Vector3(halfRoad + cellSize, y, -half),
                        new Vector3(halfRoad + cellSize, y, half));
        Gizmos.DrawSphere(new Vector3(0f, y, 0f), cellSize * 0.12f);
    }

    private void DrawCellBoundaries(v1_Board b, float cellSize, float half, float sign, float y)
    {
        // Live odometer while playing, frozen at zero while editing.
        double odo = 0.0;
        v1_Odometer clock = v1_Odometer.Get();
        if (clock != null && Application.isPlaying)
            odo = clock.Odometer;

        float limitNear = -behindCells * cellSize;
        float limitFar = b.RunwayMeters + cellSize;

        Gizmos.color = new Color(1f, 1f, 1f, 0.28f);

        for (int lane = 0; lane < b.LaneCount; lane++)
        {
            float x = b.LaneToX(lane);
            float m = LaneMultiplierOf(b, lane);
            float phase = LanePhaseOf(b, lane);
            float invM = m > 0.001f ? 1f / m : 1f;

            // Derive the visible cell index range FROM THE ODOMETER. Fixing it on
            // constant indices is what made the grid stop after a few seconds:
            // the cells crossing the road carry ever higher indices as the run goes.
            double lowArrival = limitNear * invM + odo - phase;
            double highArrival = limitFar * invM + odo - phase;

            int cellMin = Mathf.FloorToInt((float)(lowArrival / cellSize)) - 1;
            int cellMax = Mathf.CeilToInt((float)(highArrival / cellSize)) + 1;

            if (cellMax - cellMin > MaxGizmoCellsPerLane)
                cellMax = cellMin + MaxGizmoCellsPerLane;

            for (int cell = cellMin; cell <= cellMax; cell++)
            {
                float progress = m * (float)(cell * (double)cellSize + phase - odo);

                if (progress < limitNear || progress > limitFar)
                    continue;

                float z = progress * sign;
                Gizmos.DrawLine(new Vector3(x - half, y, z), new Vector3(x + half, y, z));
            }
        }
    }
}