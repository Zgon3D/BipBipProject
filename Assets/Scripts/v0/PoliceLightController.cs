using UnityEngine;

// Bloc 4 - Police light bar. Starts OFF (dark) and only flashes once armed by
// PoliceObstacle (Begin) - so the car lights up the moment it locks onto the
// player. Alternates red and blue in a canon: one on while the other is off,
// then they swap.
//
// Pool-friendly: OnEnable resets it to dark.
public class PoliceLightController : MonoBehaviour
{
    [Header("Lights")]
    [SerializeField] private Light redLight;
    [SerializeField] private Light blueLight;

    [Header("Timing")]
    // Seconds each color stays on before the pair swaps. Lower = faster strobe.
    [SerializeField] private float flashInterval = 0.2f;

    [Header("Look")]
    // Peak intensity when a light is on; it drops to zero when off.
    [SerializeField] private float onIntensity = 4f;

    private float timer = 0f;
    private bool redPhase = true; // true = red on / blue off, false = the swap
    private bool flashing = false;

    void OnEnable()
    {
        flashing = false;
        timer = 0f;
        redPhase = true;
        AllOff();
    }

    // Called by PoliceObstacle the frame the car detects the player.
    public void Begin()
    {
        flashing = true;
        timer = 0f;
        redPhase = true;
        Apply();
    }

    // Force the bar dark again (not used by the current flow, kept as a hook).
    public void StopAndReset()
    {
        flashing = false;
        AllOff();
    }

    void Update()
    {
        if (!flashing)
            return;

        timer += Time.deltaTime;
        if (timer >= flashInterval)
        {
            timer -= flashInterval;
            redPhase = !redPhase;
            Apply();
        }
    }

    // Drive both lights for the current phase.
    private void Apply()
    {
        if (redLight != null)
        {
            redLight.enabled = redPhase;
            redLight.intensity = redPhase ? onIntensity : 0f;
        }
        if (blueLight != null)
        {
            blueLight.enabled = !redPhase;
            blueLight.intensity = !redPhase ? onIntensity : 0f;
        }
    }

    private void AllOff()
    {
        if (redLight != null)
        {
            redLight.enabled = false;
            redLight.intensity = 0f;
        }
        if (blueLight != null)
        {
            blueLight.enabled = false;
            blueLight.intensity = 0f;
        }
    }
}