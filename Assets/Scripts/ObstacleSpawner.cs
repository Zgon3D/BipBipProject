using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

// Bloc 2/4 - Procedural obstacle generation (flat/linear logic) + progressive
// speed + multiple obstacle types.
//
// Treadmill: player fixed, obstacles travel toward it along -Z, recycled past
// despawnZ. Everything is POOLED (one pool per prefab) so generation stays
// infinite without garbage-collector spikes.
//
// Obstacle types:
//  - Vehicle: occupies one lane, dodged by switching lane. Most rows.
//  - Pickup: a second basic-car model, identical in behavior to the vehicle
//    (one lane, fatal, dodged by a lane change). Rides INSIDE a vehicle row as
//    an alternative to the standard car, chosen at random by pickupChance. Like
//    the vehicle it is just an Obstacle with Kind = Vehicle on the prefab; no
//    dedicated script. Pure visual variety.
//  - Truck: same idea as a vehicle (one lane, fatal, dodged by a lane change)
//    but roughly twice as long in Z. It rides INSIDE a vehicle row, taking a
//    blocked lane in place of a car. Less common than cars, more common than
//    herses (truckChance drives the mix). No dedicated script: on the prefab it
//    is just an Obstacle with Kind = Vehicle and a longer mesh/BoxCollider.
//  - Herse (spike strip): spans all 3 lanes, must be jumped. Rare, owns its
//    whole row (no other obstacle shares a herse row).
//  - Police: a lone vehicle that hunts. Rarest, owns its row, spawns center,
//    telegraphs, then darts onto the player's lane. Its behavior lives on the
//    prefab (PoliceObstacle); this spawner only places and pools it.
//
// Fairness rules:
//  - Two "hard" rows (herse or police) never appear back to back - at high
//    speed the gap between rows drops below the reaction/jump time.
//  - A vehicle row (cars, pickups and/or trucks) always leaves one free lane.
//
// Lane speed feel:
//  - Rolling obstacles (cars, pickups, trucks, police) carry a small per-lane
//    additive speed offset on their Obstacle component. Left lane is a touch
//    slower than the world (takes longer to reach the player), right lane a
//    touch faster (arrives sooner), center is neutral. This is cosmetic traffic
//    flavor, not a fairness lever. The delta is kept small on purpose: rows
//    spawn aligned (no Z stagger), so a tiny delta never lets a later row catch
//    the one ahead within its lifetime. Herses (and any future static kind) are
//    left at 0.
//
// Truck length note: a truck is longer in Z, so keep its TOTAL length below
// spawnInterval. Otherwise a truck tail can still occupy a lane when the next
// row spawns, and the guaranteed-free lane of that next row can get pinched
// against the truck of the previous row - a trap. At spawnInterval 6 a 2x-long
// vehicle has plenty of headroom.
//
// The visual "rolling cylinder" is intentionally NOT part of this system.
public class ObstacleSpawner : MonoBehaviour
{
    [Header("Vehicle obstacle")]
    [FormerlySerializedAs("obstaclePrefab")]
    [SerializeField] private GameObject vehiclePrefab;
    [FormerlySerializedAs("poolSize")]
    [SerializeField] private int vehiclePoolSize = 30;
    [SerializeField] private float obstacleY = 0.5f;

    [Header("Pickup obstacle (basic car variant, one lane)")]
    [SerializeField] private GameObject pickupPrefab;
    [SerializeField] private int pickupPoolSize = 15;
    [SerializeField] private float pickupY = 0.5f;         // match your pickup prefab pivot height
    [Range(0f, 1f)]
    [SerializeField] private float pickupChance = 0.3f;    // share of basic (non-truck) cars that
                                                           // become a pickup instead of the berline

    [Header("Truck obstacle (long vehicle, one lane)")]
    [SerializeField] private GameObject truckPrefab;
    [SerializeField] private int truckPoolSize = 10;
    [SerializeField] private float truckY = 0.5f;          // match your truck prefab pivot height
    [Range(0f, 1f)]
    [SerializeField] private float truckChance = 0.25f;    // share of blocked lanes that become a truck
                                                           // keep it above herseRowChance, below 1

    [Header("Herse obstacle (full-width, jump over)")]
    [SerializeField] private GameObject hersePrefab;
    [SerializeField] private int hersePoolSize = 3;
    [SerializeField] private float herseY = 0.5f;
    [Range(0f, 1f)]
    [SerializeField] private float herseRowChance = 0.1f; // rarity: majority stays vehicles

    [Header("Police obstacle (rare hunter, owns its row)")]
    [SerializeField] private GameObject policePrefab;
    [SerializeField] private int policePoolSize = 2;
    [SerializeField] private float policeY = 0f;          // match your vehicle Y
    [Range(0f, 1f)]
    [SerializeField] private float policeRowChance = 0.04f; // rarer than the herse

    [Header("Lanes (must match PlayerController)")]
    [SerializeField] private float laneOffset = 2f;

    [Header("Speed")]
    [SerializeField] private bool accelerate = true;
    [SerializeField] private float startSpeed = 10f;
    [SerializeField] private float maxSpeed = 30f;
    // Time in seconds to ramp from startSpeed up to maxSpeed, then hold.
    [SerializeField] private float accelerationDuration = 20f;

    // Per-lane cosmetic speed offset (units/second) applied to rolling
    // obstacles. Left lane gets -laneSpeedDelta (arrives slower), right lane
    // +laneSpeedDelta (arrives faster), center 0. Keep it SMALL relative to the
    // world speed: at startSpeed 10 something like 0.5 is plenty visible and
    // can never let a later row catch the row ahead. It is hard-clamped below.
    [Tooltip("Cosmetic per-lane speed offset. Left slower, right faster, center neutral. Keep small.")]
    [SerializeField] private float laneSpeedDelta = 0.5f;

    // Test toggle: when on, each vehicle picks a random magnitude between 0 and
    // laneSpeedDelta instead of the fixed value. The lane still sets the SIGN
    // (left negative, right positive), only the amount is randomized - so a bit
    // of noisy traffic instead of a rigid per-lane offset. Just to feel it out.
    [Tooltip("Randomize each vehicle's offset magnitude between 0 and Lane Speed Delta (sign still from lane).")]
    [SerializeField] private bool laneSpeedVariation = false;

    [Header("Treadmill")]
    [SerializeField] private float spawnZ = 35f;
    [SerializeField] private float despawnZ = -10f;
    [SerializeField] private float spawnInterval = 6f;

    // Current world speed, readable by other systems (ground scroll, police).
    public float CurrentSpeed => currentSpeed;
    // Base speed, so speed-relative systems (e.g. police reactivity) can scale.
    public float StartSpeed => startSpeed;

    private ObstaclePool vehiclePool;
    private ObstaclePool pickupPool;
    private ObstaclePool truckPool;
    private ObstaclePool hersePool;
    private ObstaclePool policePool;
    private readonly List<ActiveObstacle> active = new List<ActiveObstacle>();
    private float distanceSinceLastRow = 0f;
    private float currentSpeed = 0f;
    private float elapsed = 0f;
    private bool lastRowWasHerse = false;
    private bool lastRowWasPolice = false;

    // Deceleration state, captured on the frame the run ends.
    private bool wasRunning = true;
    private float stopFromSpeed = 0f;
    private float stopElapsed = 0f;

    void Start()
    {
        currentSpeed = startSpeed;

        vehiclePool = new ObstaclePool(vehiclePrefab, transform, vehiclePoolSize);
        if (pickupPrefab != null)
            pickupPool = new ObstaclePool(pickupPrefab, transform, pickupPoolSize);
        if (truckPrefab != null)
            truckPool = new ObstaclePool(truckPrefab, transform, truckPoolSize);
        if (hersePrefab != null)
            hersePool = new ObstaclePool(hersePrefab, transform, hersePoolSize);
        if (policePrefab != null)
            policePool = new ObstaclePool(policePrefab, transform, policePoolSize);
    }

    void Update()
    {
        bool running = GameManager.Instance == null || GameManager.Instance.IsRunning;

        if (running)
        {
            UpdateSpeed();
        }
        else
        {
            if (wasRunning)
            {
                // First frame of game over: capture impact speed to slide from.
                stopFromSpeed = currentSpeed;
                stopElapsed = 0f;
            }
            UpdateStop();
        }
        wasRunning = running;

        // Keep obstacles sliding even during the stop lerp - that slide IS the
        // feel we want (short for a vehicle, long for a herse).
        MoveAndRecycle();

        // Emit rows only while the run is alive. Based on distance travelled,
        // not on time, so spacing stays consistent whatever the speed.
        if (running)
        {
            distanceSinceLastRow += currentSpeed * Time.deltaTime;
            while (distanceSinceLastRow >= spawnInterval)
            {
                distanceSinceLastRow -= spawnInterval;
                EmitRow();
            }
        }
    }

    // Linear ramp from startSpeed to maxSpeed over accelerationDuration seconds,
    // then hold at maxSpeed. One duration in seconds - no accel rate to reason
    // about, no separate grace period.
    private void UpdateSpeed()
    {
        if (!accelerate)
        {
            currentSpeed = startSpeed;
            return;
        }

        elapsed += Time.deltaTime;

        if (accelerationDuration <= 0f)
        {
            currentSpeed = maxSpeed;
            return;
        }

        float t = Mathf.Clamp01(elapsed / accelerationDuration);
        currentSpeed = Mathf.Lerp(startSpeed, maxSpeed, t);
    }

    // Slide currentSpeed from the impact speed down to 0 over StopDuration.
    // Ease-out (quick initial drop, gentle settle) reads like a slide to a halt.
    // For a linear stop instead, drop the 'eased' line and use t directly.
    private void UpdateStop()
    {
        float duration = GameManager.Instance != null ? GameManager.Instance.StopDuration : 0f;

        if (duration <= 0f)
        {
            currentSpeed = 0f;
            return;
        }

        stopElapsed += Time.deltaTime;
        float t = Mathf.Clamp01(stopElapsed / duration);
        float eased = 1f - (1f - t) * (1f - t);
        currentSpeed = Mathf.Lerp(stopFromSpeed, 0f, eased);
    }

    private void MoveAndRecycle()
    {
        // Iterate backwards so removing from the list stays safe.
        for (int i = active.Count - 1; i >= 0; i--)
        {
            ActiveObstacle a = active[i];

            // Per-obstacle speed = world speed + its lane modifier. The modifier
            // is 0 for herses and center-lane spawns, so those match the world
            // exactly. It keeps applying during the stop slide, so lanes hold
            // their slight offset while decelerating - consistent, not jarring.
            float step = (currentSpeed + a.speedModifier) * Time.deltaTime;

            Vector3 pos = a.obj.transform.position;
            pos.z -= step;
            a.obj.transform.position = pos;

            if (pos.z < despawnZ)
            {
                a.pool.Return(a.obj);
                active.RemoveAt(i);
            }
        }
    }

    // THE DECISION FUNCTION - this is where patterns live.
    // Priority: a rare police row, else a rare herse row, else a vehicle row.
    // A "hard" row (police or herse) never follows another hard row.
    private void EmitRow()
    {
        bool lastWasHard = lastRowWasHerse || lastRowWasPolice;
        bool canPolice = policePool != null && !lastWasHard;
        bool canHerse = hersePool != null && !lastWasHard;

        if (canPolice && Random.value < policeRowChance)
        {
            EmitPoliceRow();
            lastRowWasPolice = true;
            lastRowWasHerse = false;
        }
        else if (canHerse && Random.value < herseRowChance)
        {
            EmitHerseRow();
            lastRowWasHerse = true;
            lastRowWasPolice = false;
        }
        else
        {
            EmitVehicleRow();
            lastRowWasHerse = false;
            lastRowWasPolice = false;
        }
    }

    // Full-width jump obstacle at lane center. Owns the whole row.
    // A herse is static across the road: no lane speed offset (stays at 0).
    private void EmitHerseRow()
    {
        GameObject obj = hersePool.Get();
        if (obj == null)
            return;
        obj.transform.position = new Vector3(0f, herseY, spawnZ);
        active.Add(new ActiveObstacle { obj = obj, pool = hersePool, speedModifier = 0f });
    }

    // Lone police car, spawned dead center. Owns the whole row: no other
    // vehicle shares it, because the car will slide across lanes to chase.
    // The chase logic lives on the prefab (PoliceObstacle) - the spawner only
    // drops it here and lets its own Update do the hunting.
    // Spawns center, so its lane modifier resolves to 0 (neutral) - a hunting
    // car has no business being off-pace, and it will move across lanes anyway.
    private void EmitPoliceRow()
    {
        GameObject obj = policePool.Get();
        if (obj == null)
            return;
        obj.transform.position = new Vector3(0f, policeY, spawnZ);
        float modifier = LaneSpeedModifier(1); // center lane index -> 0
        ApplyModifier(obj, modifier);
        active.Add(new ActiveObstacle { obj = obj, pool = policePool, speedModifier = modifier });
    }

    // Lane-based obstacles: one guaranteed-free lane, maybe block the others.
    // Each blocked lane holds a car (berline or pickup) or, less often, a long
    // truck. Result: rows of 0, 1 or 2 obstacles, always leaving at least one
    // path.
    private void EmitVehicleRow()
    {
        int freeLane = Random.Range(0, 3);

        for (int lane = 0; lane < 3; lane++)
        {
            if (lane == freeLane)
                continue;

            if (Random.value < 0.5f)
                SpawnLaneObstacle(lane);
        }
    }

    // A blocked lane gets, in order of priority: a truck (truckChance), else a
    // pickup (pickupChance among the remaining basic cars), else the standard
    // berline. Trucks, pickups and berlines are all fatal vehicles (Obstacle
    // Kind = Vehicle). A missing prefab/pool simply falls through to the next
    // option, so removing a prefab never breaks generation.
    private void SpawnLaneObstacle(int lane)
    {
        if (truckPool != null && Random.value < truckChance)
            SpawnTruck(lane);
        else if (pickupPool != null && Random.value < pickupChance)
            SpawnPickup(lane);
        else
            SpawnVehicle(lane);
    }

    private void SpawnVehicle(int lane)
    {
        GameObject obj = vehiclePool.Get();
        if (obj == null)
            return; // pool exhausted: raise vehiclePoolSize if this happens often

        float x = (lane - 1) * laneOffset;
        obj.transform.position = new Vector3(x, obstacleY, spawnZ);
        float modifier = LaneSpeedModifier(lane);
        ApplyModifier(obj, modifier);
        active.Add(new ActiveObstacle { obj = obj, pool = vehiclePool, speedModifier = modifier });
    }

    // A pickup is a plain lane vehicle, identical to the berline in placement
    // and behavior - only the model differs. Same lane speed offset as any car.
    private void SpawnPickup(int lane)
    {
        GameObject obj = pickupPool.Get();
        if (obj == null)
            return; // pool exhausted: raise pickupPoolSize if this happens often

        float x = (lane - 1) * laneOffset;
        obj.transform.position = new Vector3(x, pickupY, spawnZ);
        float modifier = LaneSpeedModifier(lane);
        ApplyModifier(obj, modifier);
        active.Add(new ActiveObstacle { obj = obj, pool = pickupPool, speedModifier = modifier });
    }

    // Same placement as a car - the prefab carries the extra Z length through
    // its mesh and BoxCollider. Centered on spawnZ, the truck tail sits further
    // off-screen (higher Z), so nothing pops in visibly on spawn.
    private void SpawnTruck(int lane)
    {
        GameObject obj = truckPool.Get();
        if (obj == null)
            return; // pool exhausted: raise truckPoolSize if this happens often

        float x = (lane - 1) * laneOffset;
        obj.transform.position = new Vector3(x, truckY, spawnZ);
        float modifier = LaneSpeedModifier(lane);
        ApplyModifier(obj, modifier);
        active.Add(new ActiveObstacle { obj = obj, pool = truckPool, speedModifier = modifier });
    }

    // Lane index -> additive speed offset. 0 = left (slower), 1 = center
    // (neutral), 2 = right (faster). Kept as a single method so the mapping
    // lives in one place. The delta is clamped to a safe fraction of the world
    // speed so a later row can never catch the row ahead within its lifetime.
    private float LaneSpeedModifier(int lane)
    {
        // Safety clamp: cap the delta well below what could close a full
        // spawnInterval gap over an obstacle's on-screen travel. Half the
        // interval per the fastest sensible traversal is already generous;
        // we cap far under that, at a quarter of startSpeed.
        float maxSafe = Mathf.Max(0f, startSpeed * 0.25f);
        float delta = Mathf.Clamp(laneSpeedDelta, 0f, maxSafe);

        // Test mode: random magnitude in [0, delta]. The lane still decides the
        // sign below, so left stays slower and right stays faster - only the
        // amount varies per spawn. Clamp already applied, so still safe.
        float magnitude = laneSpeedVariation ? Random.Range(0f, delta) : delta;

        if (lane == 0)
            return -magnitude; // left: arrives slower
        if (lane == 2)
            return magnitude;  // right: arrives faster
        return 0f;             // center: neutral
    }

    // Writes the modifier onto the obstacle's Obstacle component if present.
    // Non-Vehicle kinds are forced to 0 so only rolling traffic gets the offset,
    // even if a future static type is ever routed through a lane spawn.
    private void ApplyModifier(GameObject obj, float modifier)
    {
        Obstacle o = obj.GetComponent<Obstacle>();
        if (o == null)
            return;
        o.SpeedModifier = (o.Kind == ObstacleKind.Vehicle) ? modifier : 0f;
    }

    // --- Pooling helpers ---

    private struct ActiveObstacle
    {
        public GameObject obj;
        public ObstaclePool pool;
        public float speedModifier; // additive lane offset, resolved at spawn
    }

    // One reusable pool per prefab. Add a new obstacle type = add a new pool.
    private class ObstaclePool
    {
        private readonly Transform parent;
        private readonly Queue<GameObject> queue = new Queue<GameObject>();

        public ObstaclePool(GameObject prefab, Transform parent, int size)
        {
            this.parent = parent;
            for (int i = 0; i < size; i++)
            {
                GameObject obj = Object.Instantiate(prefab, parent);
                obj.SetActive(false);
                queue.Enqueue(obj);
            }
        }

        public GameObject Get()
        {
            if (queue.Count == 0)
                return null;
            GameObject obj = queue.Dequeue();
            obj.SetActive(true);
            return obj;
        }

        public void Return(GameObject obj)
        {
            obj.SetActive(false);
            queue.Enqueue(obj);
        }
    }
}