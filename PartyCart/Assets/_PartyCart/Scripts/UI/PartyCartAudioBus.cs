using UnityEngine;

/// <summary>Assign Music for music sources; unassigned scene audio defaults to Effects.</summary>
[DisallowMultipleComponent, RequireComponent(typeof(AudioSource))]
public sealed class PartyCartAudioBus : MonoBehaviour
{
    public enum Channel { Effects, Music }
    [SerializeField] private Channel channel;
    private AudioSource[] sources;
    private float[] authoredVolumes;
    private float[] mixWeights;
    private void Awake()
    {
        sources = GetComponents<AudioSource>();
        authoredVolumes = new float[sources.Length];
        mixWeights = new float[sources.Length];
        for (int i = 0; i < sources.Length; i++)
        {
            authoredVolumes[i] = sources[i].volume;
            mixWeights[i] = 1f;
        }
    }
    private void OnEnable() { PartyCartGameSettings.AudioChanged += Apply; Apply(); }
    private void OnDisable()
    {
        PartyCartGameSettings.AudioChanged -= Apply;
        if (sources != null) for (int i = 0; i < sources.Length; i++) if (sources[i] != null) sources[i].volume = authoredVolumes[i];
    }
    public void SetChannel(Channel value)
    {
        channel = value;
        Apply();
    }
    public void SetMixWeight(int index, float weight)
    {
        if (sources == null || mixWeights == null || index < 0 || index >= mixWeights.Length) return;
        mixWeights[index] = Mathf.Clamp01(weight);
        var settings = PartyCartGameSettings.Current;
        if (settings != null && sources[index] != null)
            sources[index].volume = authoredVolumes[index] * mixWeights[index] * (channel == Channel.Music ? settings.music : settings.effects);
    }
    private void Apply()
    {
        var settings = PartyCartGameSettings.Current;
        if (sources == null || settings == null) return;
        for (int i = 0; i < sources.Length; i++)
            if (sources[i] != null)
            {
                float weight = mixWeights != null && i < mixWeights.Length ? mixWeights[i] : 1f;
                sources[i].volume = authoredVolumes[i] * weight * (channel == Channel.Music ? settings.music : settings.effects);
            }
    }
}
