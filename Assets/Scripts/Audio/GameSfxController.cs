using UnityEngine;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(-140)]
[RequireComponent(typeof(AudioVolumeSettings))]
public sealed class GameSfxController : MonoBehaviour
{
    public static GameSfxController Active { get; private set; }
    [SerializeField] private GameSfxCatalog catalog;
    [SerializeField, Min(1)] private int gameplayVoices = 8;
    [SerializeField, Min(1)] private int uiVoices = 2;
    [SerializeField, Min(1f)] private float audibleDistance = 24f;
    private AudioVolumeSettings settings;
    private AudioSource[] sources;
    private int[] priorities;
    private int[] roomHandles;
    private float[] releaseTimes;
    private bool[] criticalVoices;
    private readonly System.Random variation = new System.Random();
    private readonly float[] nextCue = new float[System.Enum.GetValues(typeof(GameSfxCue)).Length];
    private RoomTransitionManager session;
    private bool suppressed;
    public int PlayedCount { get; private set; }
    public int VoiceCount => sources != null ? sources.Length : 0;
    public bool GameplaySuppressed => session == null || !session.IsReady || session.IsTransitioning || session.IsUserPaused || session.DeathLocked || Time.timeScale <= 0f;

    private void Awake()
    {
        settings = GetComponent<AudioVolumeSettings>();
        if (AudioVolumeSettings.Active != settings) { enabled = false; return; }
        Active = this;
    }
    private void Start()
    {
        if (Active != this) return;
        int count = gameplayVoices + uiVoices;
        sources = new AudioSource[count]; priorities = new int[count]; roomHandles = new int[count]; releaseTimes = new float[count]; criticalVoices = new bool[count];
        for (int i = 0; i < count; i++)
        {
            var child = new GameObject(i < gameplayVoices ? "Gameplay SFX Voice" : "UI SFX Voice");
            child.transform.SetParent(transform, false);
            var source = child.AddComponent<AudioSource>();
            source.playOnAwake = false; source.loop = false; source.spatialBlend = 0f;
            source.outputAudioMixerGroup = settings.SfxGroup;
            sources[i] = source;
        }
        SceneManager.sceneUnloaded += OnRoomUnloaded;
    }
    private void Update()
    {
        var current = RoomTransitionManager.Active;
        if (session != current)
        {
            if (session != null) session.UserPauseChanged -= OnPause;
            session = current;
            if (session != null) session.UserPauseChanged += OnPause;
        }
        bool stop = GameplaySuppressed;
        if (stop && !suppressed) StopGameplay();
        suppressed = stop;
    }
    private void OnPause(bool paused)
    {
        if (paused) StopGameplay();
        Play(paused ? GameSfxCue.Pause : GameSfxCue.Continue, transform.position, true);
    }
    public bool Play(GameSfxCue cue, Vector2 position, bool ui = false, int sceneHandle = 0, bool critical = false)
    {
        if (Active != this || sources == null || catalog == null || settings.SfxGroup == null ||
            (!ui && GameplaySuppressed && !critical) || !catalog.TryGet(cue, out var entry)) return false;
        int id = (int)cue;
        if (Time.unscaledTime < nextCue[id]) return false;
        float gain = entry.Gain;
        float pan = 0f;
        if (!ui && !critical)
        {
            var camera = Camera.main;
            if (camera != null)
            {
                float distance = Vector2.Distance(position, camera.transform.position);
                if (distance > audibleDistance) return false;
                gain *= Mathf.Lerp(1f, 0.15f, distance / audibleDistance);
                pan = Mathf.Clamp((position.x - camera.transform.position.x) / audibleDistance, -0.6f, 0.6f);
            }
        }
        int first = ui ? gameplayVoices : 0, last = ui ? sources.Length : gameplayVoices;
        int voice = -1;
        for (int i = first; i < last; i++) if (Time.unscaledTime >= releaseTimes[i]) { voice = i; break; }
        if (voice < 0)
            for (int i = first; i < last; i++) if (priorities[i] <= entry.Priority && (voice < 0 || releaseTimes[i] < releaseTimes[voice])) voice = i;
        if (voice < 0) return false;
        var source = sources[voice]; source.Stop(); source.clip = entry.Clip;
        source.volume = gain; source.pitch = Mathf.Clamp(entry.Pitch + ((float)variation.NextDouble() * 2f - 1f) * entry.Variation, 0.5f, 2f);
        source.panStereo = pan; source.outputAudioMixerGroup = settings.SfxGroup;
        source.Play(); priorities[voice] = entry.Priority; roomHandles[voice] = sceneHandle; criticalVoices[voice] = critical;
        releaseTimes[voice] = Time.unscaledTime + entry.Clip.length / source.pitch;
        nextCue[id] = Time.unscaledTime + entry.Cooldown; PlayedCount++;
        return true;
    }
    private void StopGameplay()
    {
        if (sources == null) return;
        for (int i = 0; i < gameplayVoices; i++)
        {
            if (criticalVoices[i] && Time.unscaledTime < releaseTimes[i]) continue;
            sources[i].Stop(); releaseTimes[i] = 0f;
        }
    }
    private void OnRoomUnloaded(Scene scene)
    {
        if (sources == null) return;
        for (int i = 0; i < gameplayVoices; i++) if (roomHandles[i] == scene.handle) { sources[i].Stop(); releaseTimes[i] = 0f; }
    }
    private void OnDestroy()
    {
        if (session != null) session.UserPauseChanged -= OnPause;
        SceneManager.sceneUnloaded -= OnRoomUnloaded;
        if (Active == this) Active = null;
    }
}
