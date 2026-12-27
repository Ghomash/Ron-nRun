using System.Globalization;
using UnityEngine;

/// <summary>One presentation stat derived from CarData.</summary>
public struct CarStatInfo
{
    public string label;
    public float normalized;
    public float rawValue;
    public string displayValue;
}

/// <summary>Friendly names, taglines and normalized stat read-outs for the garage.</summary>
public static class CarCatalog
{
    private static readonly string[] Names =
    {
        "City Hatch",
        "Street Bruiser",
        "Turbo Bolt",
        "Night Runner",
        "Drift King",
        "Alley Fox",
        "Iron Comet",
        "Apex GT"
    };

    private static readonly string[] Taglines =
    {
        "Light and forgiving. Easy to flick into a slide.",
        "Heavy body with stable lines and planted cornering.",
        "Explosive acceleration built for short, sharp bursts.",
        "High top speed for long, sweeping drifts.",
        "Sharp steering for long drift chains.",
        "Light and nimble. Quick to change direction.",
        "Heavy and fast. Turn in early for tight bends.",
        "Balanced steering with strong acceleration."
    };

    private static readonly string[] ShortNames =
    {
        "City",
        "Bruiser",
        "Bolt",
        "Runner",
        "King",
        "Fox",
        "Comet",
        "Apex"
    };

    private static readonly string[] FallbackTaglines =
    {
        "A trusty drift machine.",
        "Built for the long run.",
        "Ready for the next corner."
    };

    public static int KnownCount => Names.Length;

    public static string Name(int index)
    {
        if (index >= 0 && index < Names.Length) return Names[index];
        return "Car " + (index + 1).ToString(CultureInfo.InvariantCulture);
    }

    public static string ShortName(int index)
    {
        if (index >= 0 && index < ShortNames.Length) return ShortNames[index];
        return Name(index);
    }

    public static string Tagline(int index)
    {
        if (index >= 0 && index < Taglines.Length) return Taglines[index];
        return FallbackTaglines[Mathf.Abs(index) % FallbackTaglines.Length];
    }

    /// <summary>Returns Top Speed, Acceleration, Handling and Fuel Economy in that order.</summary>
    public static CarStatInfo[] BuildStats(CarData data)
    {
        float maxSpeed = data != null ? data.MovementMaxSpeed : 8f;
        float accel = data != null ? data.MovemetAcceleration : 2500f;
        float rotation = data != null ? data.RotationMaxSpeed : 300f;
        float fuelUse = data != null ? data.FuelConsumption : 0.05f;

        float speedRaw = maxSpeed * 10f;
        float ecoNormalized = Mathf.Clamp01(1f - fuelUse / CarData.MaxFuelConsumption);

        CarStatInfo[] stats = new CarStatInfo[4];
        stats[0] = MakeStat("TOP SPEED", maxSpeed / CarData.MaxMovementSpeed, speedRaw,
            speedRaw.ToString("0", CultureInfo.InvariantCulture) + " km/h");
        stats[1] = MakeStat("ACCELERATION", accel / CarData.MaxMovemetAcceleration, accel,
            accel.ToString("0", CultureInfo.InvariantCulture));
        stats[2] = MakeStat("HANDLING", rotation / CarData.MaxRotationSpeed, rotation,
            rotation.ToString("0", CultureInfo.InvariantCulture) + " deg/s");
        stats[3] = MakeStat("FUEL ECO", ecoNormalized, ecoNormalized * 100f,
            Mathf.RoundToInt(ecoNormalized * 100f).ToString(CultureInfo.InvariantCulture) + "%");
        return stats;
    }

    private static CarStatInfo MakeStat(string label, float normalized, float raw, string display)
    {
        return new CarStatInfo
        {
            label = label,
            normalized = Mathf.Clamp01(normalized),
            rawValue = raw,
            displayValue = display
        };
    }
}
