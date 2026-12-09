using Godot;

public partial class DayNightCycle : Node3D
{
    [Export] public DirectionalLight3D SunLight;
    [Export] public WorldEnvironment WorldEnv;

    [ExportGroup("Rain & Audio")]
    [Export] public GpuParticles3D RainParticles;
    [Export] public AudioStreamPlayer RainAudioPlayer;

    // If true, rain audio fades down when paused; if false, it stays at its current rain volume while paused
    [Export] public bool FadeRainOnPause = true;

    [Export(PropertyHint.Range, "0.1,10.0,0.1")]
    public float PauseFadeSpeed = 2.5f;

    // Follow a target (like the Player) so rain always covers the visible area
    [Export] public Node3D FollowTarget;
    [Export] public float RainHeightOffset = 14.0f;

    // 0.0 = never rains, 1.0 = rains during peak night
    [Export(PropertyHint.Range, "0.0,1.0,0.05")]
    public float RainNightThreshold = 0.65f;

    [Export(PropertyHint.Range, "0.1,10.0,0.1")]
    public float RainFadeSpeed = 1.5f;

    [Export(PropertyHint.Range, "-60.0,6.0,0.5")]
    public float RainMaxVolumeDb = -10.0f;

    [ExportGroup("Day / Night Cycle")]
    // 3 minutes = 180 seconds
    [Export(PropertyHint.Range, "10.0,1800.0,1.0")]
    public float CycleDurationSeconds = 180.0f;

    // 0.25 = noon, 0.75 = peak night (midnight)
    [Export(PropertyHint.Range, "0.0,1.0,0.01")]
    public float StartTimeOfDay = 0.75f;

    // Set > 1.0 (e.g., 10 or 30) while testing to watch the cycle fast-forward; set to 1.0 for normal speed
    [Export(PropertyHint.Range, "0.1,120.0,0.1")]
    public float TimeScale = 1.0f;

    [Export] public Color DayLightColor = new Color(1.0f, 0.96f, 0.88f);
    [Export] public Color SunsetLightColor = new Color(1.0f, 0.52f, 0.25f);
    [Export] public Color NightLightColor = new Color(0.32f, 0.44f, 0.75f);

    [Export(PropertyHint.Range, "0.0,8.0,0.05")]
    public float DayEnergy = 2.2f;

    [Export(PropertyHint.Range, "0.0,8.0,0.05")]
    public float NightEnergy = 0.25f;

    // Saturation: 1.0 = normal color, < 1.0 = desaturated at night
    [Export(PropertyHint.Range, "0.0,1.5,0.01")]
    public float DaySaturation = 1.0f;

    [Export(PropertyHint.Range, "0.0,1.5,0.01")]
    public float NightSaturation = 0.35f;

    // How much of the 0..1 cycle counts as "night" (0.0..1.0)
    [Export(PropertyHint.Range, "0.05,0.8,0.01")]
    public float NightSpan = 0.35f;

    private float _timeOfDay;
    private float _rainIntensity;
    private float _pauseAudioFactor = 1.0f;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        if (RainAudioPlayer != null)
        {
            RainAudioPlayer.ProcessMode = ProcessModeEnum.Always;
            RainAudioPlayer.VolumeDb = -60.0f;
        }

        _timeOfDay = Mathf.PosMod(StartTimeOfDay, 1.0f);
        _rainIntensity = 0.0f;
        _pauseAudioFactor = 1.0f;

        UpdateCycle(0.0f, isPaused: false);
    }

    public override void _Process(double delta)
    {
        float unscaledDelta = (float)delta;
        bool isPaused = GetTree().Paused;

        if (!isPaused && CycleDurationSeconds > 0.0f)
        {
            float scaledDelta = unscaledDelta * TimeScale;
            _timeOfDay = (_timeOfDay + (scaledDelta / CycleDurationSeconds)) % 1.0f;
        }

        UpdateCycle(unscaledDelta, isPaused);
    }

    private void UpdateCycle(float unscaledDelta, bool isPaused)
    {
        float distFromNight = Mathf.Abs(Mathf.Wrap(_timeOfDay - 0.75f, -0.5f, 0.5f));
        float halfNight = NightSpan * 0.5f;
        float transitionWidth = 0.12f;

        float nightFactor = 1.0f - Mathf.SmoothStep(halfNight, halfNight + transitionWidth, distFromNight);

        float duskFactor = 1.0f - Mathf.Clamp(
            Mathf.Abs(nightFactor - 0.5f) * 2.0f,
            0.0f,
            1.0f
        );

        if (!isPaused)
        {
            // 1. Rotate DirectionalLight3D
            if (SunLight != null)
            {
                float pitchDegrees = -Mathf.Sin((_timeOfDay - 0.25f) * Mathf.Tau) * 75.0f;
                Vector3 rot = SunLight.RotationDegrees;
                rot.X = pitchDegrees;
                SunLight.RotationDegrees = rot;

                Color dayOrDusk = DayLightColor.Lerp(SunsetLightColor, duskFactor * 0.75f);
                SunLight.LightColor = dayOrDusk.Lerp(NightLightColor, nightFactor);

                float baseEnergy = Mathf.Lerp(DayEnergy, NightEnergy, nightFactor);
                SunLight.LightEnergy = Mathf.Lerp(baseEnergy, baseEnergy * 0.75f, duskFactor * 0.5f);
            }

            // 2. Desaturate environment as night falls
            if (WorldEnv != null && WorldEnv.Environment != null)
            {
                Environment env = WorldEnv.Environment;

                env.AdjustmentEnabled = true;
                env.AdjustmentSaturation = Mathf.Lerp(DaySaturation, NightSaturation, nightFactor);
            }
        }

        // 3. Rain particles & sound (always runs so pause fading works cleanly)
        UpdateRain(unscaledDelta, nightFactor, isPaused);
    }

    private void UpdateRain(float unscaledDelta, float nightFactor, bool isPaused)
    {
        float targetIntensity = nightFactor >= RainNightThreshold ? 1.0f : 0.0f;
        _rainIntensity = Mathf.MoveToward(_rainIntensity, targetIntensity, RainFadeSpeed * unscaledDelta);

        float targetPauseFactor = (isPaused && FadeRainOnPause) ? 0.0f : 1.0f;
        _pauseAudioFactor = Mathf.MoveToward(_pauseAudioFactor, targetPauseFactor, PauseFadeSpeed * unscaledDelta);

        if (RainParticles != null)
        {
            if (FollowTarget != null && !isPaused)
            {
                Vector3 targetPos = FollowTarget.GlobalPosition;
                RainParticles.GlobalPosition = new Vector3(targetPos.X, targetPos.Y + RainHeightOffset, targetPos.Z);
            }

            RainParticles.Emitting = !isPaused && _rainIntensity > 0.02f;
        }

        if (RainAudioPlayer != null)
        {
            float effectiveAudioLevel = _rainIntensity * _pauseAudioFactor;

            if (effectiveAudioLevel > 0.01f)
            {
                if (!RainAudioPlayer.Playing)
                {
                    RainAudioPlayer.Play();
                }

                float db = Mathf.Lerp(-60.0f, RainMaxVolumeDb, effectiveAudioLevel);
                RainAudioPlayer.VolumeDb = db;
            }
            else if (RainAudioPlayer.Playing && _pauseAudioFactor <= 0.01f && !FadeRainOnPause)
            {
                RainAudioPlayer.VolumeDb = -60.0f;
            }
            else if (RainAudioPlayer.Playing && effectiveAudioLevel <= 0.01f && !isPaused)
            {
                RainAudioPlayer.VolumeDb = -60.0f;
                RainAudioPlayer.Stop();
            }
            else if (RainAudioPlayer.Playing && effectiveAudioLevel <= 0.01f)
            {
                RainAudioPlayer.VolumeDb = -60.0f;
            }
        }
    }
}