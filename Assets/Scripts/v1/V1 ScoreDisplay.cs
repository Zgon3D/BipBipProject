using UnityEngine;

// V1 - prototype HUD.
//
// The odometer IS the score. With 1 Unity unit = 1 meter the raw counter reads
// literal meters, and everything on this HUD derives from that single value.
//
// DISPLAY MULTIPLIER
//   One cosmetic scale for the WHOLE dashboard: distance and speed pass through
//   it together. That coherence is the point - showing 216 km/h while the counter
//   crawls at the true 30 m/s reads as a lie, because a player watching both
//   numbers can feel the mismatch. At multiplier m the counter advances m times
//   faster and the speed reads m times higher, so the two always agree.
//
//   It is display only. Nothing in the simulation reads it: not the scroll, not
//   the grid, not the solvability math. The raw odometer stays the source of
//   truth for every geometric guarantee.
//
//   Anything that must AGREE WITH THIS HUD reads DisplayMultiplier from here and
//   converts. A roadside "1000 m" marker belongs at raw odometer
//   1000 / DisplayMultiplier, so it crosses the player line at the exact frame
//   the counter shows 1000. If this multiplier survives prototyping it should
//   move to v1_Board as a board level display scale, so there is a single place
//   that owns the conversion.
//
// UNITS
//   km/h is the player facing readout. m/s is the unit every design inequality
//   uses (lane change cost, jump distance, the K inequality). Show Raw Speed
//   appends the unscaled m/s when you need to check one of those against Max
//   Speed without touching the multiplier.
//
// OnGUI on purpose: zero scene setup, no Canvas, no scaler. Same spirit as the
// grey-cube visuals. Real UI is a Bloc 5 concern - only the display layer will
// change, the data source stays this odometer.
public class v1_ScoreDisplay : MonoBehaviour
{
    private const float MetersPerSecondToKmh = 3.6f;

    [Header("Display")]
    [SerializeField] private bool showSpeed = true;

    [Tooltip("Checked: km/h readout. Unchecked: m/s.")]
    [SerializeField] private bool showSpeedInKmh = true;

    [Tooltip("Cosmetic scale for the whole HUD - distance AND speed together. 1 = true values, 1.5 or 3.2 = exaggerated for feel. Changes nothing in the simulation.")]
    [SerializeField] private float displayMultiplier = 1f;

    [Tooltip("Appends the raw, unscaled m/s. Use it to check a design inequality against Max Speed while the multiplier stays where you like it.")]
    [SerializeField] private bool showRawSpeed = false;

    // Raw truth, in meters. What every geometric guarantee is built on.
    public double Distance => odometer != null ? odometer.Odometer : 0.0;

    // The cosmetic scale, clamped to something sane. Read this from anything that
    // has to line up with what the HUD shows.
    public float DisplayMultiplier => Mathf.Max(0.0001f, displayMultiplier);

    // What the counter currently reads.
    public double DisplayedDistance => Distance * DisplayMultiplier;

    // Raw odometer at which the counter will read displayedValue. This is the hook
    // the odometer keyed markers will use.
    public double RawOdometerForDisplayed(double displayedValue)
    {
        return displayedValue / DisplayMultiplier;
    }

    private v1_Odometer odometer;
    private GUIStyle style;

    private void Start()
    {
        odometer = v1_Odometer.Get();

        if (odometer == null)
            Debug.LogWarning("v1_ScoreDisplay: no v1_Odometer found in the scene.");
    }

    private void OnGUI()
    {
        if (odometer == null)
            return;

        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label);
            style.alignment = TextAnchor.UpperCenter;
            style.fontStyle = FontStyle.Bold;
        }

        // Sized relative to screen height so it stays readable in 1080x1920
        // portrait as well as any other resolution.
        style.fontSize = Mathf.RoundToInt(Screen.height * 0.035f);

        int lines = 1;
        string text = ((int)DisplayedDistance).ToString() + " m";

        if (showSpeed)
        {
            text += "\n" + FormatSpeed();
            lines++;
        }

        if (showRawSpeed)
        {
            text += "\n" + odometer.CurrentSpeed.ToString("0.0") + " m/s raw";
            lines++;
        }

        float y = Screen.height * 0.04f;
        float h = style.fontSize * 1.7f * lines;

        GUI.Label(new Rect(0f, y, Screen.width, h), text, style);
    }

    private string FormatSpeed()
    {
        float scaled = odometer.CurrentSpeed * DisplayMultiplier;

        if (!showSpeedInKmh)
            return scaled.ToString("0.0") + " m/s";

        return Mathf.RoundToInt(scaled * MetersPerSecondToKmh).ToString() + " km/h";
    }
}