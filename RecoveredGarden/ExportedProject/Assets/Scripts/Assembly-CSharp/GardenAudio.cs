using UnityEngine;

// Volume controls apply only to the user's existing sources and clips.
[RequireComponent(typeof(AudioSource))]
public sealed class GardenAudio : MonoBehaviour
{
    private const string MusicKey = "Garden.Audio.Music";
    private const string EffectsKey = "Garden.Audio.Effects";
    private static GardenAudio instance;
    private AudioSource ambience;
    private float originalLevel;
    public static float Music { get; private set; } = 1;
    public static float Effects { get; private set; } = 1;

    private void Awake()
    {
        instance = this;
        ambience = GetComponent<AudioSource>();
        originalLevel = ambience.volume;
        Music = Mathf.Clamp01(PlayerPrefs.GetFloat(MusicKey, 1));
        Effects = Mathf.Clamp01(PlayerPrefs.GetFloat(EffectsKey, 1));
        ambience.volume = Music * originalLevel;
    }

    public static void SetMusic(float value)
    {
        Music = Mathf.Clamp01(value);
        if (instance && instance.ambience) instance.ambience.volume = Music * instance.originalLevel;
        PlayerPrefs.SetFloat(MusicKey, Music);
    }

    public static void SetEffects(float value)
    {
        Effects = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(EffectsKey, Effects);
    }
}
