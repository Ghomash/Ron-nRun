using System;
using UnityEngine;

/// <summary>
/// Persistent, user-facing game-feel toggles. Everything in the juice layer
/// (camera shake, flashes, hit-stop, haptics, UI audio) asks this class first.
/// </summary>
public static class JuiceSettings
{
    private const string KeyShakeScale = "Juice.ShakeScale";
    private const string KeyReduceMotion = "Juice.ReduceMotion";
    private const string KeyHitStop = "Juice.HitStop";
    private const string KeyFlashes = "Juice.Flashes";
    private const string KeyHaptics = "Juice.Haptics";
    private const string KeySound = "Juice.Sound";

    private const float HapticCooldownLight = 0.14f;
    private const float HapticCooldownHeavy = 0.28f;

    private static float _shakeScale = -1f;
    private static int _reduceMotion = -1;
    private static int _hitStop = -1;
    private static int _flashes = -1;
    private static int _haptics = -1;
    private static int _sound = -1;
    private static float _lastHapticTime = -10f;

    public static event Action OnChanged;

    /// <summary>0 = no camera shake, 1 = full composed shake.</summary>
    public static float ShakeScale
    {
        get
        {
            if (_shakeScale < 0f) _shakeScale = Mathf.Clamp01(PlayerPrefs.GetFloat(KeyShakeScale, 1f));
            return _shakeScale;
        }
        set
        {
            float clamped = Mathf.Clamp01(value);
            if (Mathf.Approximately(_shakeScale, clamped) && _shakeScale >= 0f) return;
            _shakeScale = clamped;
            PlayerPrefs.SetFloat(KeyShakeScale, clamped);
            OnChanged?.Invoke();
        }
    }

    public static bool ReduceMotion
    {
        get
        {
            if (_reduceMotion < 0) _reduceMotion = PlayerPrefs.GetInt(KeyReduceMotion, 0);
            return _reduceMotion == 1;
        }
        set
        {
            int v = value ? 1 : 0;
            if (_reduceMotion == v) return;
            _reduceMotion = v;
            PlayerPrefs.SetInt(KeyReduceMotion, v);
            OnChanged?.Invoke();
        }
    }

    public static bool HitStopEnabled
    {
        get
        {
            if (_hitStop < 0) _hitStop = PlayerPrefs.GetInt(KeyHitStop, 1);
            return _hitStop == 1;
        }
        set
        {
            int v = value ? 1 : 0;
            if (_hitStop == v) return;
            _hitStop = v;
            PlayerPrefs.SetInt(KeyHitStop, v);
            OnChanged?.Invoke();
        }
    }

    /// <summary>Master switch for screen flashes. Reduce Motion also disables flashes.</summary>
    public static bool Flashes
    {
        get
        {
            if (_flashes < 0) _flashes = PlayerPrefs.GetInt(KeyFlashes, 1);
            return _flashes == 1;
        }
        set
        {
            int v = value ? 1 : 0;
            if (_flashes == v) return;
            _flashes = v;
            PlayerPrefs.SetInt(KeyFlashes, v);
            OnChanged?.Invoke();
        }
    }

    public static bool Haptics
    {
        get
        {
            if (_haptics < 0) _haptics = PlayerPrefs.GetInt(KeyHaptics, 1);
            return _haptics == 1;
        }
        set
        {
            int v = value ? 1 : 0;
            if (_haptics == v) return;
            _haptics = v;
            PlayerPrefs.SetInt(KeyHaptics, v);
            OnChanged?.Invoke();
        }
    }

    public static bool SoundEnabled
    {
        get
        {
            if (_sound < 0) _sound = PlayerPrefs.GetInt(KeySound, 1);
            return _sound == 1;
        }
        set
        {
            int v = value ? 1 : 0;
            if (_sound == v) return;
            _sound = v;
            PlayerPrefs.SetInt(KeySound, v);
            OnChanged?.Invoke();
        }
    }

    /// <summary>Effective shake multiplier: Reduce Motion turns shake off entirely.</summary>
    public static float EffectiveShakeScale => ReduceMotion ? 0f : ShakeScale;

    /// <summary>Flashes respect both the flash toggle and Reduce Motion.</summary>
    public static bool FlashesAllowed => Flashes && !ReduceMotion;

    public static void Save()
    {
        PlayerPrefs.Save();
    }

    public static void HapticLight()
    {
        Vibrate(HapticCooldownLight);
    }

    public static void HapticHeavy()
    {
        Vibrate(HapticCooldownHeavy);
    }

    private static void Vibrate(float cooldown)
    {
        if (!Haptics || ReduceMotion) return;
        if (!Application.isMobilePlatform) return;
        float now = Time.unscaledTime;
        if (now - _lastHapticTime < cooldown) return;
        _lastHapticTime = now;
        try
        {
            Handheld.Vibrate();
        }
        catch (Exception)
        {
            // Haptics are optional feedback; never let a device quirk break the run.
        }
    }
}
