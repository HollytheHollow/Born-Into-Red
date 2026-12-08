using UnityEngine;

[DefaultExecutionOrder(-200)]
public sealed class AudioVolumeSettings : MonoBehaviour
{
    public static AudioVolumeSettings Active { get; private set; }
    public const string MasterKey = "BornIntoRed.MasterVolume";
    public const string MusicKey = "BornIntoRed.MusicVolume";
    public const string SfxKey = "BornIntoRed.SfxVolume";

    [Header("Routing")]
    [SerializeField] private UnityEngine.Audio.AudioMixer mixer;
    [SerializeField] private UnityEngine.Audio.AudioMixerGroup musicGroup;
    [SerializeField] private UnityEngine.Audio.AudioMixerGroup sfxGroup;
    [SerializeField, Min(0f)] private float saveDelay = 0.4f;
    public float Master { get; private set; }
    public float Music { get; private set; }
    public float Sfx { get; private set; }
    public UnityEngine.Audio.AudioMixerGroup MusicGroup => musicGroup;
    public UnityEngine.Audio.AudioMixerGroup SfxGroup => sfxGroup;
    public event System.Action Changed;
    private bool _initialized, _dirty;
    private float _saveAt;

    public static float Sanitize(float value, float fallback = 1f)
    {
        return float.IsNaN(value) || float.IsInfinity(value) ? fallback : Mathf.Clamp01(value);
    }
    public static float ToDecibels(float value) => 20f * Mathf.Log10(Mathf.Max(Sanitize(value), 0.0001f));

    private void Awake()
    {
        if (Active != null && Active != this) { Destroy(gameObject); return; }
        Active = this;
        DontDestroyOnLoad(gameObject);
        Master = Sanitize(PlayerPrefs.GetFloat(MasterKey, AudioListener.volume));
        Music = Sanitize(PlayerPrefs.GetFloat(MusicKey, 0.7f), 0.7f);
        Sfx = Sanitize(PlayerPrefs.GetFloat(SfxKey, 0.85f), 0.85f);
        AudioListener.volume = Master;
    }
    private void Start() { _initialized = true; Apply(); }
    private void Update() { if (_dirty && Time.unscaledTime >= _saveAt) Flush(); }
    public void SetMaster(float value) { SetValues(value, Music, Sfx); }
    public void SetMusic(float value) { SetValues(Master, value, Sfx); }
    public void SetSfx(float value) { SetValues(Master, Music, value); }
    private void SetValues(float master, float music, float sfx)
    {
        master = Sanitize(master); music = Sanitize(music); sfx = Sanitize(sfx);
        if (Master == master && Music == music && Sfx == sfx) return;
        Master = master; Music = music; Sfx = sfx;
        Apply();
        PlayerPrefs.SetFloat(MasterKey, Master);
        PlayerPrefs.SetFloat(MusicKey, Music);
        PlayerPrefs.SetFloat(SfxKey, Sfx);
        _dirty = true; _saveAt = Time.unscaledTime + saveDelay;
        Changed?.Invoke();
    }
    private void Apply()
    {
        // Master is applied exactly once, preserving the existing title-menu preference.
        AudioListener.volume = Master;
        if (!_initialized || mixer == null) return;
        if (!mixer.SetFloat("MusicVolume", ToDecibels(Music)) || !mixer.SetFloat("SfxVolume", ToDecibels(Sfx)))
            Debug.LogError("Volume mixer is missing MusicVolume or SfxVolume exposed parameters.", this);
    }
    public void Flush() { if (!_dirty) return; PlayerPrefs.Save(); _dirty = false; }
    private void OnApplicationPause(bool paused) { if (paused) Flush(); }
    private void OnApplicationQuit() { Flush(); }
    private void OnDestroy() { if (Active == this) { Flush(); Active = null; } }
}
