using UnityEngine;

public enum VehicleLightMode
{
    Drive, Drift, Boost, Rush, Damage, Patrol, PolicePressure, PoliceStop, Taxi, TaxiSignal
}

/// <summary>Animates the existing FlashLight sprite; no extra lights/materials.
/// The flash toggle and Reduce Motion both keep lighting steady.</summary>
public sealed class VehicleLightAnimator
{
    private readonly SpriteRenderer _renderer;
    private readonly Color _base;
    private float _clock;
    private static int _nextPhaseSeed;

    public VehicleLightAnimator(SpriteRenderer renderer)
    {
        _renderer = renderer;
        _base = renderer != null ? renderer.color : Color.white;
        // Stagger vehicle lights without Unity object IDs or gameplay RNG.
        _nextPhaseSeed = (_nextPhaseSeed + 37) % 101;
        _clock = _nextPhaseSeed * 0.013f;
    }

    private float Wave(float frequency)
    {
        return 0.5f + 0.5f * Mathf.Sin(_clock * frequency * 2f * Mathf.PI);
    }

    public void Tick(VehicleLightMode mode, float dt)
    {
        if (_renderer == null) return;
        _clock += Mathf.Max(0f, dt);
        bool animate = JuiceSettings.FlashesAllowed;
        Color tint = Color.white;
        float intensity = 0.79f;
        switch (mode)
        {
            case VehicleLightMode.Drift:
                intensity = 0.94f;
                tint = new Color(0.9f, 0.96f, 1f);
                break;
            case VehicleLightMode.Boost:
                intensity = animate ? Mathf.Lerp(0.79f, 1f, Wave(1.0f)) : 0.95f;
                tint = new Color(0.7f, 0.92f, 1f);
                break;
            case VehicleLightMode.Rush:
                intensity = animate ? Mathf.Lerp(0.85f, 1f, Wave(1.35f)) : 1f;
                tint = new Color(0.75f, 1f, 1f);
                break;
            case VehicleLightMode.Damage:
                intensity = animate ? Mathf.Lerp(0.35f, 0.87f, Wave(0.75f)) : 0.67f;
                tint = new Color(1f, 0.69f, 0.35f);
                break;
            case VehicleLightMode.Patrol:
                intensity = animate ? Mathf.Lerp(0.72f, 0.94f, Wave(0.85f)) : 0.85f;
                tint = new Color(0.86f, 0.94f, 1f);
                break;
            case VehicleLightMode.PolicePressure:
            case VehicleLightMode.PoliceStop:
                intensity = animate ? Mathf.Lerp(0.72f, 1f, Wave(1.05f)) : 0.91f;
                tint = animate ? Color.Lerp(new Color(0.57f, 0.75f, 1f),
                    new Color(1f, 0.48f, 0.48f), Wave(mode == VehicleLightMode.PoliceStop ? 1.15f : 0.85f))
                    : new Color(0.86f, 0.94f, 1f);
                break;
            case VehicleLightMode.Taxi:
                intensity = 0.73f;
                tint = new Color(1f, 0.94f, 0.75f);
                break;
            case VehicleLightMode.TaxiSignal:
                intensity = animate ? Mathf.Lerp(0.68f, 0.92f, Wave(0.8f)) : 0.82f;
                tint = new Color(1f, 0.84f, 0.53f);
                break;
        }

        Color target = new Color(_base.r * tint.r, _base.g * tint.g, _base.b * tint.b, _base.a * intensity);
        // Fade all state changes smoothly; no hard flashes, including crash.
        _renderer.color = Color.Lerp(_renderer.color, target, 1f - Mathf.Exp(-8f * dt));
    }
}
