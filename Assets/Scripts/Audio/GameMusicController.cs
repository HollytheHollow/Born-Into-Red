using UnityEngine;

[DefaultExecutionOrder(-150)]
[RequireComponent(typeof(AudioVolumeSettings))]
public sealed class GameMusicController : MonoBehaviour
{
    public static GameMusicController Active { get; private set; }

    [Header("Music Sources")]
    [SerializeField] private AudioSource titleSource;
    [SerializeField] private AudioSource gameplaySource;
    [Header("Mix")]
    [SerializeField, Range(0f, 1f)] private float musicGain = 0.45f;
    [SerializeField, Min(0.01f)] private float crossfadeDuration = 1f;
    [SerializeField, Range(0f, 1f)] private float pausedGain = 0.55f;

    private AudioVolumeSettings settings;
    private float blend;
    private float pauseBlend = 1f;
    private bool gameplay;
    private bool paused;
    private bool initialized;
    public bool IsGameplayMusic => gameplay;
    public bool IsPaused => paused;

    private void Awake()
    {
        settings = GetComponent<AudioVolumeSettings>();
        // The settings owner destroys duplicate hosts in its earlier Awake.
        if (AudioVolumeSettings.Active != settings) { enabled = false; return; }
        Active = this;
    }

    private void Start()
    {
        if (Active != this) return;
        if (titleSource == null || gameplaySource == null || titleSource.clip == null || gameplaySource.clip == null)
        {
            Debug.LogError("Background music needs both assigned sources and clips.", this);
            return;
        }
        titleSource.outputAudioMixerGroup = settings.MusicGroup;
        gameplaySource.outputAudioMixerGroup = settings.MusicGroup;
        titleSource.loop = gameplaySource.loop = true;
        titleSource.playOnAwake = gameplaySource.playOnAwake = false;
        titleSource.spatialBlend = gameplaySource.spatialBlend = 0f;
        titleSource.volume = gameplaySource.volume = 0f;
        initialized = true;
        // Start after AudioVolumeSettings.Start has applied persisted mixer gain.
        var menu = BornIntoRedMenuController.Active;
        var session = RoomTransitionManager.Active;
        if (menu != null && menu.IsMenuVisible) SetGameplayMusic(false);
        else if (session != null && session.IsReady) SetGameplayMusic(true);
        else if (menu != null || session == null) SetGameplayMusic(false);
    }

    public void SetGameplayMusic(bool value)
    {
        gameplay = value;
        paused = false;
        if (!initialized) return;
        var source = gameplay ? gameplaySource : titleSource;
        if (!source.isPlaying) source.Play();
    }

    public void SetPaused(bool value) { paused = value && gameplay; }

    private void Update()
    {
        if (!initialized) return;
        // No object discovery: the session already exposes its authoritative singleton state.
        var session = RoomTransitionManager.Active;
        SetPaused(session != null && session.IsUserPaused);
        float step = Time.unscaledDeltaTime / Mathf.Max(0.01f, crossfadeDuration);
        blend = Mathf.MoveTowards(blend, gameplay ? 1f : 0f, step);
        pauseBlend = Mathf.MoveTowards(pauseBlend, paused ? pausedGain : 1f, step);
        titleSource.volume = musicGain * (1f - blend);
        gameplaySource.volume = musicGain * blend * pauseBlend;
        if (gameplay && blend >= 1f && titleSource.isPlaying) titleSource.Stop();
        if (!gameplay && blend <= 0f && gameplaySource.isPlaying) gameplaySource.Stop();
    }

    private void OnDestroy()
    {
        if (Active == this) Active = null;
    }
}
