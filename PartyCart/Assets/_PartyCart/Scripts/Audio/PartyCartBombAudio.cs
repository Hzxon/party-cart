using UnityEngine;

/// <summary>
/// Plays Bob-omb explosion SFX routed through PartyCartAudioBus (Channel.Effects).
/// Uses Resources/PartyCart/Audio/SFX_Bomb_Explosion if present, otherwise synthesizes
/// and caches a punchy cartoon explosion clip at runtime.
/// </summary>
public static class PartyCartBombAudio
{
    private const string OverrideResourcePath = "PartyCart/Audio/SFX_Bomb_Explosion";
    private const int SampleRate = 44100;
    private const float ClipDuration = 0.65f;

    private static AudioClip cachedClip;
    private static bool overrideLookupAttempted;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        if (cachedClip != null && !overrideLookupAttempted)
        {
            Object.Destroy(cachedClip);
        }
        cachedClip = null;
        overrideLookupAttempted = false;
    }

    public static void PlayExplosion(Vector3 worldPos, bool directHit)
    {
        AudioClip clip = ResolveClip();
        if (clip == null) return;

        var host = new GameObject("BobOmb Explosion SFX");
        host.transform.position = worldPos;

        var source = host.AddComponent<AudioSource>();
        source.clip = clip;
        source.playOnAwake = false;
        source.loop = false;
        source.spatialBlend = 0.65f;
        source.minDistance = 8f;
        source.maxDistance = 60f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.dopplerLevel = 0f;
        source.priority = 48;
        source.volume = directHit ? 0.92f : 0.76f;
        source.pitch = Random.Range(0.95f, 1.05f);

        var bus = host.AddComponent<PartyCartAudioBus>();
        bus.SetChannel(PartyCartAudioBus.Channel.Effects);

        source.Play();
        Object.Destroy(host, clip.length + 0.15f);
    }

    public static AudioClip ResolveClip()
    {
        if (!overrideLookupAttempted)
        {
            overrideLookupAttempted = true;
            cachedClip = Resources.Load<AudioClip>(OverrideResourcePath);
            if (cachedClip != null) return cachedClip;
        }

        if (cachedClip == null)
        {
            cachedClip = SynthesizeCartoonExplosion();
        }
        return cachedClip;
    }

    private static AudioClip SynthesizeCartoonExplosion()
    {
        int sampleCount = Mathf.RoundToInt(SampleRate * ClipDuration);
        float[] samples = new float[sampleCount];

        // Deterministic PRNG for clean repeatable noise shaping
        uint seed = 0x5A17C0DEu;
        float lowPassedNoise = 0f;
        float subPhase = 0f;
        float popPhase = 0f;
        float peak = 0.001f;

        for (int i = 0; i < sampleCount; i++)
        {
            float t = i / (float)SampleRate;

            // 1. Punchy sub-bass boom sweeping 145 Hz -> 34 Hz
            float subFreq = 34f + 111f * Mathf.Exp(-t * 14f);
            subPhase += 2f * Mathf.PI * subFreq / SampleRate;
            float subEnv = Mathf.Exp(-t * 5.8f) * Mathf.Clamp01(t / 0.004f);
            float sub = Mathf.Sin(subPhase) * subEnv * 0.9f;

            // 2. Crisp cartoon pop transient in the first 28 ms
            float popFreq = 520f * Mathf.Exp(-t * 48f) + 120f;
            popPhase += 2f * Mathf.PI * popFreq / SampleRate;
            float popEnv = Mathf.Exp(-t * 85f);
            float pop = Mathf.Sin(popPhase) * popEnv * 0.65f;

            // 3. Warm low-passed crackle noise tail
            seed = seed * 1664525u + 1013904223u;
            float white = ((seed >> 8) / 8388608f) - 1f;
            float cutoff = Mathf.Lerp(0.38f, 0.06f, Mathf.Clamp01(t / ClipDuration));
            lowPassedNoise = Mathf.Lerp(lowPassedNoise, white, cutoff);
            float noiseEnv = Mathf.Exp(-t * 6.5f) * Mathf.Clamp01(t / 0.003f);
            float rumble = lowPassedNoise * noiseEnv * 0.85f;

            // Soft saturation for warm arcade punch
            float raw = sub + pop + rumble;
            float shaped = (float)System.Math.Tanh(raw * 1.45f);
            samples[i] = shaped;

            float absVal = Mathf.Abs(shaped);
            if (absVal > peak) peak = absVal;
        }

        // Normalize to -0.7 dBFS and apply 12 ms tail fade
        float norm = 0.92f / peak;
        int fadeSamples = Mathf.Min(sampleCount, Mathf.RoundToInt(SampleRate * 0.015f));
        for (int i = 0; i < sampleCount; i++)
        {
            float fade = i >= sampleCount - fadeSamples
                ? (sampleCount - i) / (float)fadeSamples
                : 1f;
            samples[i] *= norm * fade;
        }

        var clip = AudioClip.Create("SFX_Bomb_Explosion_Procedural", sampleCount, 1, SampleRate, false);
        clip.SetData(samples, 0);
        clip.hideFlags = HideFlags.DontSave;
        return clip;
    }
}
