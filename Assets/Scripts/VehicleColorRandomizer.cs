using UnityEngine;

// Picks a random color from a palette and applies it to one material slot
// (the car body) every time the object is enabled. With object pooling,
// enabling happens on every spawn, so each spawned vehicle gets a fresh color.
//
// No custom shader needed: the Standard material already exposes a color
// (_Color / Albedo). This simply swaps that color per instance.
public class VehicleColorRandomizer : MonoBehaviour
{
    [Tooltip("Renderer holding the body material. Falls back to the first child renderer if left empty.")]
    [SerializeField] private Renderer bodyRenderer;

    [Tooltip("Which material slot on that renderer is the car body (0-based).")]
    [SerializeField] private int bodyMaterialIndex = 0;

    [Tooltip("Add slots and set each Diffuse Color. One is picked at random per spawn.")]
    [SerializeField] private Color[] palette;

    private Material bodyMaterial;

    void Awake()
    {
        if (bodyRenderer == null)
            bodyRenderer = GetComponentInChildren<Renderer>();
        if (bodyRenderer == null)
            return;

        // Accessing .materials instances the materials for THIS object only,
        // so changing the color never touches the shared asset or other cars.
        Material[] mats = bodyRenderer.materials;
        if (bodyMaterialIndex >= 0 && bodyMaterialIndex < mats.Length)
            bodyMaterial = mats[bodyMaterialIndex];
    }

    void OnEnable()
    {
        if (bodyMaterial == null || palette == null || palette.Length == 0)
            return;

        bodyMaterial.color = palette[Random.Range(0, palette.Length)];
    }
}