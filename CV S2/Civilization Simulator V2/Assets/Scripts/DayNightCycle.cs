using UnityEngine;            // core Unity types: MonoBehaviour, Light, Material, Time, RenderSettings, GUI, Color...
using UnityEngine.Rendering;  // gives us AmbientMode (how the scene's ambient light is calculated)

// [System.Serializable] lets Unity show this small class as a foldout in the Inspector
[System.Serializable]
public class PhaseTime
{
    public float normalSeconds = 120f; // how many real-life seconds this phase (a day or a night) lasts at normal speed
    public float fastSeconds = 15f;    // how many real-life seconds the same phase lasts while fast-forward is ON
}

/// <summary>
/// Day/night cycle + medieval calendar + seasons.
/// Attach this to ONE empty GameObject (for example "DayNightCycle").
/// </summary>
public class DayNightCycle : MonoBehaviour
{
    // ------------------------------------------------------------------ THINGS YOU SET IN THE INSPECTOR

    [Header("Skyboxes - drag your two skybox materials here")]
    public Material daySkybox;    // the skybox material that is shown during the day
    public Material nightSkybox;  // the skybox material that is shown during the night

    [Header("Sun / Moon light (leave empty to auto-find the scene's Directional Light)")]
    public Light sunLight;        // ONE directional light: it acts as the sun by day and as the moon by night

    [Header("Calendar (the game starts on this date)")]
    public int startYear = 1400;  // the year the game starts in
    public int startMonth = 1;    // the month the game starts in (1 = January ... 12 = December)
    public int startDay = 1;      // the day of the month the game starts on
    public int daysPerMonth = 30; // how many days every month has (12 x 30 = a 360 day year)

    [Tooltip("12 boxes = months 1 to 12. Ticked = HOT season, unticked = COLD season.")]
    public bool[] hotMonths =     // one true/false per month
        { false, false, false, false, true, true, true, true, true, true, false, false }; // Jan-Apr cold, May-Oct hot, Nov-Dec cold

    [Header("Clock - which in-game hours the daytime covers")]
    public float sunriseHour = 6f;   // the day phase starts at this in-game hour (06:00)
    public float sunsetHour = 18f;   // the day phase ends at this in-game hour (18:00), then the night begins

    [Header("Cold season - real-life seconds per phase")]
    public PhaseTime coldDay = new PhaseTime { normalSeconds = 180f, fastSeconds = 20f };   // cold day: 3 minutes (20 s when fast-forwarding)
    public PhaseTime coldNight = new PhaseTime { normalSeconds = 120f, fastSeconds = 15f }; // cold night: 2 minutes (15 s when fast-forwarding)

    [Header("Hot season - real-life seconds per phase (the opposite of cold)")]
    public PhaseTime hotDay = new PhaseTime { normalSeconds = 120f, fastSeconds = 15f };    // hot day: 2 minutes (15 s when fast-forwarding)
    public PhaseTime hotNight = new PhaseTime { normalSeconds = 180f, fastSeconds = 20f };  // hot night: 3 minutes (20 s when fast-forwarding)

    [Header("Time skipping")]
    public bool fastForward = false;            // true = time is being skipped (you can also toggle it with the button on screen)
    public bool speedUpWholeSimulation = true;  // true = agents, animals and everything else speed up too, false = only the clock and sky

    [Header("Look of the light")]
    public float sunAzimuth = 30f;                                   // compass direction of the sun's path across the sky (degrees)
    public Color horizonColor = new Color(1f, 0.55f, 0.3f);          // orange sunlight when the sun is low (sunrise and sunset)
    public Color noonColor = new Color(1f, 0.96f, 0.88f);           // warm white sunlight when the sun is high
    public Color moonColor = new Color(0.45f, 0.55f, 0.9f);         // bluish moonlight at night
    public float sunIntensity = 1.1f;                                // brightness of the sun
    public float moonIntensity = 0.2f;                               // brightness of the moon
    public Color dayAmbient = new Color(0.55f, 0.6f, 0.7f);         // soft fill light everywhere during the day
    public Color nightAmbient = new Color(0.06f, 0.08f, 0.16f);     // very dark blue fill light at night
    [Range(0.01f, 0.5f)]
    public float skyFadeFraction = 0.1f;                             // part of each phase used to fade a skybox in/out (0.1 = 10%)

    // ------------------------------------------------------------------ CURRENT STATE (other scripts can read these)

    public int Year { get; private set; }         // current year, for example 1400
    public int Month { get; private set; }        // current month number, 1 to 12
    public int Day { get; private set; }          // current day of the month, 1 to daysPerMonth
    public int DaysSpent { get; private set; }    // how many full days have passed since the game started
    public int MonthsSpent { get; private set; }  // how many full months have passed since the game started
    public float Hour { get; private set; }       // in-game hour as a decimal, 0.0 to 23.99 (13.5 = 13:30)
    public bool IsDay { get; private set; }       // true during the day phase, false during the night phase

    // true when the current month is ticked as hot in the hotMonths list
    public bool IsHotSeason { get { return IsMonthHot(Month); } }

    // ------------------------------------------------------------------ PRIVATE WORKING VARIABLES

    float phaseTimer;          // seconds spent so far inside the current day/night phase (counted at normal speed)
    Material dayRuntime;       // our own copy of the day skybox, so we never change your asset file
    Material nightRuntime;     // our own copy of the night skybox
    float dayBaseExposure = 1f;    // the exposure value you set on the day skybox
    float nightBaseExposure = 1f;  // the exposure value you set on the night skybox
    GUIStyle hudStyle;         // text style for the on-screen clock, created the first time it is needed
    const float LineHeight = 24f;  // height in pixels of one line of text in the on-screen clock

    // ------------------------------------------------------------------ SETUP

    void Start()
    {
        Year = startYear;                                                  // begin in the chosen start year
        Month = Mathf.Clamp(startMonth, 1, 12);                            // begin in the chosen month, kept between 1 and 12
        Day = Mathf.Clamp(startDay, 1, Mathf.Max(1, daysPerMonth));        // begin on the chosen day, kept inside the month
        DaysSpent = 0;                                                     // no days have passed yet
        MonthsSpent = 0;                                                   // no months have passed yet
        IsDay = true;                                                      // the game starts in the morning (day phase)
        phaseTimer = 0f;                                                   // we are at the very start of that phase

        if (daySkybox != null)                                             // only if you dragged a day skybox in
        {
            dayRuntime = new Material(daySkybox);                          // make a private copy we are allowed to change while playing
            dayBaseExposure = dayRuntime.HasProperty("_Exposure")          // does this skybox shader have an exposure setting?
                ? dayRuntime.GetFloat("_Exposure") : 1f;                   // yes: remember your value, no: use 1
        }

        if (nightSkybox != null)                                           // only if you dragged a night skybox in
        {
            nightRuntime = new Material(nightSkybox);                      // private copy of the night skybox
            nightBaseExposure = nightRuntime.HasProperty("_Exposure")      // does this skybox shader have an exposure setting?
                ? nightRuntime.GetFloat("_Exposure") : 1f;                 // yes: remember your value, no: use 1
        }

        if (daySkybox == null || nightSkybox == null)                      // one of the two slots is still empty
            Debug.LogWarning("DayNightCycle: drag your day and night skybox materials into the two Skybox slots.");

        RenderSettings.ambientMode = AmbientMode.Flat;                     // use a plain colour for ambient light so we can change it ourselves
    }

    void OnDisable()
    {
        Time.timeScale = 1f;                                               // never leave the game stuck in fast-forward
    }

    void OnDestroy()
    {
        if (dayRuntime != null) Destroy(dayRuntime);                       // clean up our copy of the day skybox
        if (nightRuntime != null) Destroy(nightRuntime);                   // clean up our copy of the night skybox
    }

    // ------------------------------------------------------------------ MAIN LOOP (runs every frame)

    void Update()
    {
        if (sunLight == null)                                              // no light assigned (and none found yet)?
        {
            sunLight = FindSun();                                          // try to find the scene's directional light
            if (sunLight == null) return;                                  // still nothing, so wait for the next frame
        }

        PhaseTime phase = CurrentPhase();                                  // the lengths of the phase we are in right now
        float ratio = fastForward                                          // how many times faster than normal should time run?
            ? phase.normalSeconds / Mathf.Max(0.01f, phase.fastSeconds)    // fast: 120s -> 15s gives x8, 180s -> 20s gives x9
            : 1f;                                                          // normal speed

        float step;                                                        // how much "normal speed" time passed during this frame
        if (speedUpWholeSimulation)                                        // speed up everything in the game
        {
            Time.timeScale = ratio;                                        // Unity runs the whole game this many times faster
            step = Time.deltaTime;                                         // deltaTime is already scaled by timeScale
        }
        else                                                               // speed up only the clock and the sky
        {
            Time.timeScale = 1f;                                           // the rest of the game keeps running normally
            step = Time.deltaTime * ratio;                                 // we scale the time for the clock ourselves
        }

        phaseTimer += step;                                                // add this frame's time to the current phase
        float duration = Mathf.Max(0.1f, phase.normalSeconds);             // how long the current phase lasts (never zero)

        while (phaseTimer >= duration)                                     // the phase is over (a loop in case a big step skipped several)
        {
            phaseTimer -= duration;                                        // keep the leftover time for the next phase
            AdvancePhase();                                                // switch from day to night, or night to a new day
            phase = CurrentPhase();                                        // the new phase may have different lengths (new season)
            duration = Mathf.Max(0.1f, phase.normalSeconds);               // read the new phase length
        }

        float progress = Mathf.Clamp01(phaseTimer / duration);             // how far we are through this phase: 0 = start, 1 = end

        float dayHours = sunsetHour - sunriseHour;                         // how many in-game hours the day phase covers (12)
        float nightHours = 24f - dayHours;                                 // the remaining in-game hours belong to the night (12)
        float hour = IsDay                                                 // work out the in-game hour from the progress
            ? sunriseHour + progress * dayHours                            // day: goes from 06:00 up to 18:00
            : sunsetHour + progress * nightHours;                          // night: goes from 18:00 up past midnight to 06:00
        Hour = hour % 24f;                                                 // wrap values above 24 back to 0 (midnight)

        UpdateEnvironment(progress);                                       // move the sun, set light colours and the skybox
    }

    // ------------------------------------------------------------------ CALENDAR

    // The lengths (normal and fast) of the phase we are in right now
    PhaseTime CurrentPhase()
    {
        if (IsHotSeason) return IsDay ? hotDay : hotNight;                 // hot season: pick the hot day or hot night lengths
        return IsDay ? coldDay : coldNight;                                // cold season: pick the cold day or cold night lengths
    }

    // Is the given month (1 to 12) ticked as hot in the list?
    bool IsMonthHot(int month)
    {
        if (hotMonths == null) return false;                               // no list at all: treat every month as cold
        int index = month - 1;                                             // month 1 is list position 0
        if (index < 0 || index >= hotMonths.Length) return false;          // outside the list: treat as cold
        return hotMonths[index];                                           // read the tick box for that month
    }

    // Called every time a phase ends
    void AdvancePhase()
    {
        if (IsDay)                                                         // the day just ended...
        {
            IsDay = false;                                                 // ...so the night begins
        }
        else                                                               // the night just ended...
        {
            IsDay = true;                                                  // ...so a new day begins
            StartNewDay();                                                 // and the calendar moves forward one day
        }
    }

    // Moves the calendar forward by one day (the date changes at sunrise)
    void StartNewDay()
    {
        DaysSpent++;                                                       // one more day has been spent
        Day++;                                                             // move to the next day of the month

        if (Day > daysPerMonth)                                            // we ran past the last day of the month
        {
            Day = 1;                                                       // start again at day 1
            Month++;                                                       // of the next month
            MonthsSpent++;                                                 // one more month has been spent

            if (Month > 12)                                                // we ran past December
            {
                Month = 1;                                                 // back to January
                Year++;                                                    // of the next year
            }
        }
    }

    // ------------------------------------------------------------------ SUN, MOON, SKY

    void UpdateEnvironment(float progress)
    {
        float elevation = Mathf.Sin(progress * Mathf.PI);                  // 0 at the horizon (start/end of phase), 1 at the highest point (middle)

        sunLight.transform.rotation = Quaternion.Euler(progress * 180f, sunAzimuth, 0f); // tilt the light from one horizon, over our heads, to the other

        if (IsDay)                                                         // daytime: the light is the sun
        {
            sunLight.color = Color.Lerp(horizonColor, noonColor, Mathf.Clamp01(elevation * 2f)); // orange when low, white when high
            sunLight.intensity = sunIntensity * Mathf.Clamp01(elevation * 4f);                   // dim near the horizon, full brightness higher up
        }
        else                                                               // night: the same light is the moon
        {
            sunLight.color = moonColor;                                                          // bluish light
            sunLight.intensity = moonIntensity * Mathf.Clamp01(elevation * 4f);                  // faint, fades in and out near the horizon
        }

        RenderSettings.ambientLight = IsDay                                // the soft light that fills the shadows
            ? Color.Lerp(nightAmbient, dayAmbient, Mathf.Clamp01(elevation * 3f)) // day: blend from dark to bright as the sun rises
            : nightAmbient;                                                // night: always dark blue

        Material sky = IsDay ? dayRuntime : nightRuntime;                  // the skybox that belongs to the current phase
        if (sky == null) return;                                           // that slot is empty, so leave the sky alone

        if (RenderSettings.skybox != sky) RenderSettings.skybox = sky;     // swap the skybox only when it actually changes

        if (sky.HasProperty("_Exposure"))                                  // fade only works if the skybox shader has exposure
        {
            float fade = Mathf.Max(0.001f, skyFadeFraction);               // how much of the phase is used for fading
            float visible = Mathf.Clamp01(Mathf.Min(progress, 1f - progress) / fade); // 0 at the phase edges, 1 once we are past the fade
            float baseExposure = IsDay ? dayBaseExposure : nightBaseExposure;          // the brightness you chose for this skybox
            sky.SetFloat("_Exposure", baseExposure * visible);             // dim it at the edges so the swap is not a hard pop
        }
    }

    // Finds the scene's directional light (the 3D template already has one)
    Light FindSun()
    {
        if (RenderSettings.sun != null) return RenderSettings.sun;         // the light Unity already treats as the sun

        Light[] lights = FindObjectsByType<Light>(FindObjectsSortMode.None); // every light in the scene
        foreach (Light l in lights)                                        // go through them one by one
            if (l.type == LightType.Directional) return l;                 // the first directional light is our sun
        return null;                                                       // there is no directional light yet
    }

    // Other scripts or buttons can call this to turn fast-forward on or off
    public void SetFastForward(bool on)
    {
        fastForward = on;                                                  // store the new state
    }

    // ------------------------------------------------------------------ ON-SCREEN DISPLAY (clock, date, counters)

    void OnGUI()
    {
        if (hudStyle == null)                                              // first time: create the text style
        {
            hudStyle = new GUIStyle(GUI.skin.label);                       // start from Unity's normal label style
            hudStyle.fontSize = 16;                                        // make the text bigger and easier to read
            hudStyle.fontStyle = FontStyle.Bold;                           // bold text
            hudStyle.normal.textColor = Color.white;                       // white text
        }

        float width = 280f;                                                // width of the panel in pixels
        Rect area = new Rect(Screen.width - width - 16f, 16f, width, LineHeight * 8f); // panel sits in the top-right corner
        GUI.Box(new Rect(area.x - 8f, area.y - 8f, area.width + 16f, area.height + 16f), GUIContent.none); // dark background box

        int hh = Mathf.FloorToInt(Hour);                                   // whole hours of the in-game time
        int mm = Mathf.FloorToInt((Hour - hh) * 60f);                      // the leftover part of the hour, converted to minutes

        DrawLine(area, 0, "Time:  " + hh.ToString("00") + ":" + mm.ToString("00") + (IsDay ? "  (Day)" : "  (Night)")); // hour line, e.g. 06:30 (Day)
        DrawLine(area, 1, "Date:  " + Day.ToString("00") + "/" + Month.ToString("00") + "/" + Year);                     // date line, e.g. 01/01/1400
        DrawLine(area, 2, "Year:  " + Year);                               // the current year on its own
        DrawLine(area, 3, "Days spent:  " + DaysSpent);                    // how many days have passed since the start
        DrawLine(area, 4, "Months spent:  " + MonthsSpent);                // how many months have passed since the start
        DrawLine(area, 5, "Season:  " + (IsHotSeason ? "Hot" : "Cold"));   // which season we are in

        PhaseTime phase = CurrentPhase();                                  // current phase lengths, used to show the speed-up factor
        float ratio = phase.normalSeconds / Mathf.Max(0.01f, phase.fastSeconds); // how many times faster fast-forward is right now
        string label = fastForward                                         // text on the button
            ? "Fast forward: ON  (x" + ratio.ToString("0.#") + ")"         // when on, also show the speed factor
            : "Fast forward: OFF";                                         // when off
        Rect button = new Rect(area.x, area.y + LineHeight * 6.3f, area.width, LineHeight * 1.5f); // where the button goes
        fastForward = GUI.Toggle(button, fastForward, label, GUI.skin.button); // clicking flips fastForward on/off
    }

    // Draws one line of text inside the panel; row 0 is the top line
    void DrawLine(Rect area, int row, string text)
    {
        Rect r = new Rect(area.x, area.y + row * LineHeight, area.width, LineHeight); // position of this row
        GUI.Label(r, text, hudStyle);                                      // draw the text with our style
    }
}