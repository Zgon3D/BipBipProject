using UnityEngine;

// Scrolls the ground material texture in lockstep with the world speed, so the
// checkerboard flows toward the player exactly like the obstacles do.
// Reads CurrentSpeed from the ObstacleSpawner -> floor and obstacles stay in
// sync, acceleration included. Doubles as a visual speed / jump ruler.
[RequireComponent(typeof(Renderer))]
public class GroundScroller : MonoBehaviour
{
    [Header("Speed source")]
    [SerializeField] private ObstacleSpawner speedSource;

    [Header("Scroll")]
    // World distance covered by one full texture repeat.
    // Unity default Plane = 10 world units; with 4x tiling: 10 / 4 = 2.5.
    [SerializeField] private float worldUnitsPerTile = 2.5f;
    // Which UV axis scrolls, and its sign. (0,1) suits a Plane in the XZ plane.
    // If the floor scrolls the wrong way, flip the sign (e.g. (0,-1)).
    [SerializeField] private Vector2 scrollDirection = new Vector2(0f, 1f);

    private Material mat;
    private Vector2 offset;

    void Start()
    {
        // Instance the material so we animate a copy, not the shared asset.
        mat = GetComponent<Renderer>().material;
        offset = mat.mainTextureOffset;
    }

    void Update()
    {
        if (speedSource == null || worldUnitsPerTile <= 0f)
            return;

        float uvPerSecond = speedSource.CurrentSpeed / worldUnitsPerTile;
        offset += scrollDirection * (uvPerSecond * Time.deltaTime);

        // Keep the offset bounded to avoid float precision drift over long runs.
        offset.x = Mathf.Repeat(offset.x, 1f);
        offset.y = Mathf.Repeat(offset.y, 1f);

        mat.mainTextureOffset = offset;
    }
}