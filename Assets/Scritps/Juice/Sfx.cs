using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Pooled 2D one-shot cues for UI and gameplay feedback. Clips live in
/// Resources/Sfx; if a clip is missing the call fails silently.
/// </summary>
public static class Sfx
{
    private const int VoiceCount = 10;
    private const float MinPitch = 0.5f;
    private const float MaxPitch = 2.4f;

    private class Voice
    {
        public AudioSource source;
        public float startedAt;
    }

    private static Voice[] _voices;
    private static int _nextVoice;
    private static readonly Dictionary<string, AudioClip> ClipCache = new Dictionary<string, AudioClip>();
    private static readonly HashSet<string> MissingClips = new HashSet<string>();

    private static AudioClip GetClip(string name)
    {
        if (ClipCache.TryGetValue(name, out AudioClip cached)) return cached;
        if (MissingClips.Contains(name)) return null;
        AudioClip clip = Resources.Load<AudioClip>("Sfx/" + name);
        if (clip == null)
        {
            MissingClips.Add(name);
            return null;
        }
        ClipCache[name] = clip;
        return clip;
    }

    private static void EnsureVoices()
    {
        if (_voices != null && _voices.Length == VoiceCount && _voices[0] != null && _voices[0].source != null) return;

        _voices = new Voice[VoiceCount];
        Transform host = JuiceRuntime.Instance.transform;
        for (int i = 0; i < VoiceCount; i++)
        {
            GameObject go = new GameObject("SfxVoice_" + i);
            go.transform.SetParent(host, false);
            AudioSource source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.loop = false;
            source.volume = 1f;
            source.priority = 64;
            source.ignoreListenerPause = true;
            _voices[i] = new Voice { source = source };
        }
        _nextVoice = 0;
    }

    private static void PlayRaw(string clipName, float volume, float pitch, bool varyPitch = true)
    {
        if (!JuiceSettings.SoundEnabled) return;
        AudioClip clip = GetClip(clipName);
        if (clip == null) return;

        EnsureVoices();
        Voice picked = null;
        // Prefer a free voice, otherwise steal the oldest/round-robin one.
        for (int i = 0; i < _voices.Length; i++)
        {
            int index = (_nextVoice + i) % _voices.Length;
            if (!_voices[index].source.isPlaying)
            {
                picked = _voices[index];
                _nextVoice = (index + 1) % _voices.Length;
                break;
            }
        }
        if (picked == null)
        {
            picked = _voices[_nextVoice];
            _nextVoice = (_nextVoice + 1) % _voices.Length;
        }

        float p = varyPitch ? pitch + Random.Range(-0.045f, 0.045f) : pitch;
        picked.source.pitch = Mathf.Clamp(p, MinPitch, MaxPitch);
        picked.source.volume = Mathf.Clamp01(volume);
        picked.source.clip = clip;
        picked.startedAt = Time.unscaledTime;
        picked.source.Play();
    }

    public static void PlayCoin(int chain) => PlayRaw("gemSoundFX", .48f, 1f + Mathf.Min(chain, 4) * .08f, false);
    public static void PlayClick() => PlayRaw("click", 0.48f, 1f);
    public static void PlayBack() => PlayRaw("click", 0.4f, 0.78f);
    public static void PlaySelect() => PlayRaw("charSelect", 0.72f, 1f);
    public static void PlayDeny() => PlayRaw("wrongClick", 0.5f, 1.05f);
    public static void PlayPause() => PlayRaw("click", 0.45f, 0.9f);
    public static void PlayResume() => PlayRaw("click", 0.45f, 1.08f);
    public static void PlayStart() => PlayRaw("startGame", 0.55f, 1f, false);

    public static void PlayImpact()
    {
        PlayRaw("boom", 0.58f, 0.98f);
    }

    public static void PlayCrash()
    {
        PlayRaw("boom", 0.82f, 0.86f);
        PlayRaw("wrongClick", 0.32f, 0.7f);
    }

    public static void PlayBank(int combo)
    {
        float pitch = 1f + Mathf.Min(combo, 8) * 0.045f;
        PlayRaw("pop", 0.72f, pitch);
        if (combo >= 3)
        {
            PlayRaw("gemSoundFX", 0.26f + Mathf.Min(combo, 8) * 0.015f, 1.22f, false);
        }
    }

    public static void PlayComboBreak()
    {
        PlayRaw("wrongClick", 0.48f, 0.82f);
    }

    public static void PlayRefuel()
    {
        PlayRaw("pop", 0.8f, 0.95f);
        PlayRaw("shield", 0.42f, 1.22f, false);
    }

    public static void PlayNearMiss()
    {
        PlayRaw("pop", 0.55f, 1.65f);
    }

    public static void PlayUnlock()
    {
        PlayRaw("unlockChar", 0.85f, 1f, false);
        PlayRaw("gemSoundFX", 0.34f, 1.12f, false);
    }

    public static void PlayPhaseUp()
    {
        PlayRaw("unlockChar", 0.72f, 1.04f, false);
        PlayRaw("pop", 0.68f, 1.18f);
    }

    public static void PlayNitro()
    {
        PlayRaw("startGame", 0.5f, 1.14f, false);
        PlayRaw("shield", 0.38f, 1.3f, false);
    }

    public static void PlayPothole()
    {
        PlayRaw("boom", 0.62f, 1.1f);
        PlayRaw("wrongClick", 0.4f, 0.78f);
    }

    public static void PlayEdgeBonus()
    {
        PlayRaw("gemSoundFX", 0.42f, 1.24f, false);
        PlayRaw("pop", 0.68f, 1.28f);
    }
}
