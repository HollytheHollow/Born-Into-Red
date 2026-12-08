using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class BornIntoRedMenuController : MonoBehaviour
{
    public static BornIntoRedMenuController Active { get; private set; }
    [Header("Menu")]
    [SerializeField] private Canvas menuCanvas;
    [SerializeField] private UnityEngine.UI.GraphicRaycaster menuRaycaster;
    [SerializeField] private UnityEngine.UI.Button awakenButton;
    [SerializeField] private UnityEngine.UI.Button resumeButton;
    [SerializeField] private UnityEngine.UI.Button settingsButton;
    [SerializeField] private UnityEngine.EventSystems.EventSystem eventSystem;
    [SerializeField] private TMPro.TMP_Text statusLabel;
    [SerializeField] private string gameplayScenePath = "Assets/Scenes/SampleScene.unity";

    [Header("Crypt Settings")]
    [SerializeField] private GameObject settingsPanel;
    [SerializeField] private UnityEngine.UI.Slider volumeSlider;
    [SerializeField] private TMPro.TMP_Text volumeLabel;
    [SerializeField] private UnityEngine.UI.Toggle fullscreenToggle;
    [SerializeField] private UnityEngine.UI.Button settingsBackButton;
    [SerializeField] private AudioVolumeSettings volumeSettingsPrefab;

    private AudioVolumeSettings audioSettings;
    private const string VolumeKey = AudioVolumeSettings.MasterKey;
    private const string FullscreenKey = "BornIntoRed.Fullscreen";
    private readonly List<GameObject> suspendedRoots = new List<GameObject>();
    private UnityEngine.InputSystem.InputAction menuAction;
    private bool hasSession;
    private bool busy;
    private bool ownsPause;
    private float previousTimeScale;

    public bool HasSession => hasSession;
    public bool IsMenuVisible => menuCanvas.enabled;
    public bool IsBusy => busy || (RoomTransitionManager.Active != null && RoomTransitionManager.Active.IsTransitioning);

    private void Awake()
    {
        Active = this;
        if (AudioVolumeSettings.Active == null && volumeSettingsPrefab != null) Instantiate(volumeSettingsPrefab);
        audioSettings = AudioVolumeSettings.Active;
        menuAction = new UnityEngine.InputSystem.InputAction("ReturnToMenu", UnityEngine.InputSystem.InputActionType.Button, "<Keyboard>/escape");
        UnityEngine.InputSystem.InputActionSetupExtensions.AddBinding(menuAction, "<Gamepad>/start");
        menuAction.performed += OnMenuPerformed;
        awakenButton.onClick.AddListener(Awaken);
        resumeButton.onClick.AddListener(Resume);
        settingsButton.onClick.AddListener(OpenSettings);
        settingsBackButton.onClick.AddListener(CloseSettings);
        volumeSlider.onValueChanged.AddListener(SetVolume);
        fullscreenToggle.onValueChanged.AddListener(SetFullscreen);
    }

    private void OnEnable()
    {
        menuAction.Enable();
        if (audioSettings != null) audioSettings.Changed += RefreshVolume;
    }

    private void Start()
    {
        RefreshVolume();
        bool fullscreen = PlayerPrefs.GetInt(FullscreenKey, Screen.fullScreen ? 1 : 0) == 1;
        fullscreenToggle.SetIsOnWithoutNotify(fullscreen);
        if (PlayerPrefs.HasKey(FullscreenKey)) Screen.fullScreen = fullscreen;
        settingsPanel.SetActive(false);
        if (RoomTransitionManager.Active != null && RoomTransitionManager.Active.IsReturningToTitle)
        {
            menuCanvas.enabled = false;
            menuRaycaster.enabled = false;
        }
        else ShowMenu();
    }

    private void OnDisable()
    {
        menuAction.Disable();
        if (audioSettings != null) { audioSettings.Changed -= RefreshVolume; audioSettings.Flush(); }
        RestoreGameplay();
    }

    private void OnDestroy()
    {
        if (Active == this) Active = null;
        menuAction.performed -= OnMenuPerformed;
        menuAction.Dispose();
        awakenButton.onClick.RemoveListener(Awaken);
        resumeButton.onClick.RemoveListener(Resume);
        settingsButton.onClick.RemoveListener(OpenSettings);
        settingsBackButton.onClick.RemoveListener(CloseSettings);
        volumeSlider.onValueChanged.RemoveListener(SetVolume);
        fullscreenToggle.onValueChanged.RemoveListener(SetFullscreen);
    }

    private void OnMenuPerformed(UnityEngine.InputSystem.InputAction.CallbackContext context)
    {
        if (IsBusy || !menuCanvas.enabled) return;
        if (settingsPanel.activeSelf) CloseSettings();
    }

    public void ShowMenu()
    {
        if (IsBusy) return;
        var session = RoomTransitionManager.Active;
        if (session != null && session.IsReady) hasSession = true;
        if (!ownsPause && (session == null || !session.DeathLocked))
        {
            previousTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            ownsPause = true;
            Scene gameplay = SceneManager.GetSceneByPath(gameplayScenePath);
            var rooms = RoomTransitionManager.Active;
            SuspendScene(gameplay);
            if (rooms != null) SuspendScene(rooms.CurrentRoomScene);
        }
        menuCanvas.enabled = true;
        menuRaycaster.enabled = true;
        if (GameMusicController.Active != null) GameMusicController.Active.SetGameplayMusic(false);
        settingsPanel.SetActive(false);
        RefreshButtons();
        eventSystem.SetSelectedGameObject(hasSession ? resumeButton.gameObject : awakenButton.gameObject);
    }

    private void SuspendScene(Scene scene)
    {
        if (!scene.IsValid() || !scene.isLoaded) return;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (!root.activeSelf) continue;
            suspendedRoots.Add(root);
            root.SetActive(false);
        }
    }

    public void CompleteReturnToTitle(RoomTransitionManager session, float resumeTimeScale)
    {
        if (busy || session == null || !session.IsReturningToTitle) return;
        StartCoroutine(EndSession(session, resumeTimeScale));
    }

    private AsyncOperation TryUnloadSession(Scene scene, out string error)
    {
        error = null;
        try { return SceneManager.UnloadSceneAsync(scene); }
        catch (System.Exception e) { error = "Unable to end session: " + e.Message; return null; }
    }

    private IEnumerator EndSession(RoomTransitionManager session, float resumeTimeScale)
    {
        busy = true;
        hasSession = false;
        menuCanvas.enabled = false;
        menuRaycaster.enabled = false;
        settingsPanel.SetActive(false);
        suspendedRoots.Clear();
        previousTimeScale = resumeTimeScale > 0f ? resumeTimeScale : 1f;
        ownsPause = true;
        Time.timeScale = 0f;
        Scene shell = session.gameObject.scene;
        SceneManager.SetActiveScene(gameObject.scene);
        yield return session.ShutdownSession();
        if (session.CurrentRoomScene.IsValid() && session.CurrentRoomScene.isLoaded)
        {
            busy = false;
            ownsPause = false;
            session.CancelTitleReturn("Room could not be unloaded. Your paused run is still available.");
            yield break;
        }
        var unload = TryUnloadSession(shell, out var error);
        if (unload != null) yield return unload;
        if (shell.isLoaded)
        {
            busy = false;
            if (session != null) session.CancelTitleReturn(error ?? "Shell could not be unloaded. Choose AWAKEN to restart safely.");
            ShowMenu();
            statusLabel.text = error ?? "Session teardown incomplete. Choose AWAKEN to restart safely.";
            yield break;
        }
        // A destroyed manager releases its old freeze; title now takes sole ownership.
        Time.timeScale = 0f;
        CheckpointSaveStore.PendingStart = null;
        busy = false;
        hasSession = false;
        ShowMenu();
        statusLabel.text = string.Empty;
    }

    public void Awaken()
    {
        if (IsBusy) return;
        if (!Application.CanStreamedLevelBeLoaded(gameplayScenePath))
        {
            statusLabel.text = "Gameplay scene is missing from the build scene list.";
            return;
        }
        StartCoroutine(StartFreshGame(false));
    }

    private IEnumerator StartFreshGame(bool continueSave)
    {
        CheckpointSaveStore.Record checkpoint = null;
        if (continueSave && !CheckpointSaveStore.TryRead(out checkpoint, out var readError))
        { statusLabel.text = readError ?? "No saved checkpoint. Choose AWAKEN."; RefreshButtons(); yield break; }
        if (!ownsPause) { previousTimeScale = 1f; ownsPause = true; }
        busy = true;
        hasSession = false;
        statusLabel.text = "AWAKENING...";
        RefreshButtons();
        Scene oldScene = SceneManager.GetSceneByPath(gameplayScenePath);
        var oldRooms = RoomTransitionManager.Active;
        suspendedRoots.Clear();
        SceneManager.SetActiveScene(gameObject.scene);
        if (oldRooms != null) yield return oldRooms.ShutdownSession();
        if (oldScene.IsValid() && oldScene.isLoaded)
        {
            AsyncOperation unload = SceneManager.UnloadSceneAsync(oldScene);
            if (unload != null) yield return unload;
        }
        Time.timeScale = 0f;
        CheckpointSaveStore.PendingStart = checkpoint;
        AsyncOperation load = SceneManager.LoadSceneAsync(gameplayScenePath, LoadSceneMode.Additive);
        if (load == null)
        {
            busy = false;
            statusLabel.text = "Unable to start the game.";
            RefreshButtons();
            yield break;
        }
        yield return load;
        Scene gameplay = SceneManager.GetSceneByPath(gameplayScenePath);
        SceneManager.SetActiveScene(gameplay);
        var rooms = RoomTransitionManager.Active;
        if (rooms != null)
            while (!rooms.HasInitializationFinished) yield return null;
        if (rooms == null || !rooms.IsReady)
        {
            string error = rooms != null ? rooms.LastError : "Room manager is missing.";
            SceneManager.SetActiveScene(gameObject.scene);
            if (rooms != null) yield return rooms.ShutdownSession();
            var discard = SceneManager.UnloadSceneAsync(gameplay);
            if (discard != null) yield return discard;
            busy = false;
            statusLabel.text = "Unable to awaken: " + error;
            RefreshButtons();
            yield break;
        }
        hasSession = true;
        busy = false;
        statusLabel.text = string.Empty;
        if (!continueSave && !CheckpointSaveStore.TryClear(out var clearError))
            Debug.LogWarning(clearError, this);
        HideMenu();
    }

    public void Resume()
    {
        if (IsBusy) return;
        if (!hasSession)
        {
            if (!Application.CanStreamedLevelBeLoaded(gameplayScenePath)) { statusLabel.text = "Gameplay scene unavailable."; return; }
            StartCoroutine(StartFreshGame(true));
            return;
        }
        var manager = RoomTransitionManager.Active;
        if (manager != null && manager.IsDead)
        {
            if (manager.RequestDeathResume()) HideMenu();
            return;
        }
        Scene gameplay = SceneManager.GetSceneByPath(gameplayScenePath);
        if (!gameplay.IsValid() || !gameplay.isLoaded || RoomTransitionManager.Active == null || !RoomTransitionManager.Active.IsReady)
        {
            hasSession = false;
            statusLabel.text = "No running game. Choose AWAKEN.";
            RefreshButtons();
            return;
        }
        HideMenu();
        SceneManager.SetActiveScene(gameplay);
    }

    private void HideMenu()
    {
        settingsPanel.SetActive(false);
        menuCanvas.enabled = false;
        menuRaycaster.enabled = false;
        eventSystem.SetSelectedGameObject(null);
        RestoreGameplay();
        if (GameMusicController.Active != null) GameMusicController.Active.SetGameplayMusic(true);
    }

    private void RestoreGameplay()
    {
        foreach (GameObject root in suspendedRoots) if (root != null) root.SetActive(true);
        suspendedRoots.Clear();
        if (!ownsPause) return;
        Time.timeScale = previousTimeScale;
        ownsPause = false;
    }

    public void OpenSettings()
    {
        if (IsBusy) return;
        settingsPanel.SetActive(true);
        eventSystem.SetSelectedGameObject(volumeSlider.gameObject);
    }

    public void CloseSettings()
    {
        if (audioSettings != null) audioSettings.Flush();
        settingsPanel.SetActive(false);
        eventSystem.SetSelectedGameObject(settingsButton.gameObject);
    }

    private void RefreshButtons()
    {
        bool canResume = hasSession || CheckpointSaveStore.TryRead(out _, out _);
        awakenButton.interactable = !busy;
        resumeButton.interactable = !busy && canResume;
        settingsButton.interactable = !busy;
        UnityEngine.UI.Navigation awakenNavigation = awakenButton.navigation;
        awakenNavigation.selectOnDown = canResume ? resumeButton : settingsButton;
        awakenButton.navigation = awakenNavigation;
        UnityEngine.UI.Navigation settingsNavigation = settingsButton.navigation;
        settingsNavigation.selectOnUp = canResume ? resumeButton : awakenButton;
        settingsButton.navigation = settingsNavigation;
    }

    private void SetVolume(float value)
    {
        if (audioSettings != null) audioSettings.SetMaster(value);
    }

    private void RefreshVolume()
    {
        if (audioSettings == null) return;
        volumeSlider.SetValueWithoutNotify(audioSettings.Master);
        UpdateVolumeLabel(audioSettings.Master);
    }

    private void UpdateVolumeLabel(float value)
    {
        volumeLabel.text = "MASTER VOLUME  " + Mathf.RoundToInt(value * 100f) + "%";
    }

    private void SetFullscreen(bool value)
    {
        Screen.fullScreen = value;
        PlayerPrefs.SetInt(FullscreenKey, value ? 1 : 0);
        PlayerPrefs.Save();
    }
}
