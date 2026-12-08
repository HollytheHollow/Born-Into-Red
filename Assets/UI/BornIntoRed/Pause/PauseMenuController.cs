using UnityEngine;

public sealed class PauseMenuController : MonoBehaviour
{
    [Header("Session")]
    [SerializeField] private RoomTransitionManager manager;
    [SerializeField] private DeathOverlayController gameplayUI;
    [SerializeField] private Canvas overlayCanvas;
    [SerializeField] private UnityEngine.UI.GraphicRaycaster raycaster;
    [Header("Audio")]
    [SerializeField] private UnityEngine.UI.Slider masterSlider;
    [SerializeField] private UnityEngine.UI.Slider musicSlider;
    [SerializeField] private UnityEngine.UI.Slider sfxSlider;
    [SerializeField] private TMPro.TMP_Text masterValue;
    [SerializeField] private TMPro.TMP_Text musicValue;
    [SerializeField] private TMPro.TMP_Text sfxValue;
    [Header("Actions")]
    [SerializeField] private UnityEngine.UI.Button continueButton;
    [SerializeField] private UnityEngine.UI.Button titleButton;
    [SerializeField] private UnityEngine.UI.Image[] actionFrames;
    [SerializeField] private GameObject[] actionDiamonds;
    [SerializeField] private TMPro.TMP_Text[] actionLabels;
    [SerializeField] private TMPro.TMP_Text status;
    private UnityEngine.InputSystem.InputAction _pauseAction;
    private AudioVolumeSettings _audio;
    private bool _confirmNoCheckpoint;
    public bool IsVisible => overlayCanvas != null && overlayCanvas.enabled;

    private void Awake()
    {
        _pauseAction = new UnityEngine.InputSystem.InputAction("Pause", UnityEngine.InputSystem.InputActionType.Button, "<Keyboard>/escape");
        UnityEngine.InputSystem.InputActionSetupExtensions.AddBinding(_pauseAction, "<Gamepad>/start");
        _pauseAction.performed += OnPause;
        continueButton.onClick.AddListener(Continue);
        titleButton.onClick.AddListener(ReturnToTitle);
        masterSlider.onValueChanged.AddListener(SetMaster);
        musicSlider.onValueChanged.AddListener(SetMusic);
        sfxSlider.onValueChanged.AddListener(SetSfx);
        var buttons = new[] { continueButton, titleButton };
        for (int i = 0; i < buttons.Length; i++)
        {
            int index = i;
            var trigger = buttons[i].gameObject.AddComponent<UnityEngine.EventSystems.EventTrigger>();
            AddEntry(trigger, UnityEngine.EventSystems.EventTriggerType.Select, () => Highlight(index));
            AddEntry(trigger, UnityEngine.EventSystems.EventTriggerType.Deselect, RefreshHighlight);
            AddEntry(trigger, UnityEngine.EventSystems.EventTriggerType.PointerEnter, () => Highlight(index));
            AddEntry(trigger, UnityEngine.EventSystems.EventTriggerType.PointerExit, RefreshHighlight);
        }
        SetVisible(false);
    }
    private static void AddEntry(UnityEngine.EventSystems.EventTrigger trigger, UnityEngine.EventSystems.EventTriggerType type, System.Action action)
    {
        var entry = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = type };
        entry.callback.AddListener(_ => action());
        trigger.triggers.Add(entry);
    }
    private void OnEnable()
    {
        _pauseAction.Enable();
        if (manager != null) { manager.UserPauseChanged += PauseChanged; manager.TitleReturnFailed += ShowTitleError; }
    }
    private void Start()
    {
        _audio = AudioVolumeSettings.Active;
        if (_audio != null) _audio.Changed += RefreshAudio;
        RefreshAudio();
    }
    private void OnDisable()
    {
        _pauseAction.Disable();
        if (manager != null) { manager.UserPauseChanged -= PauseChanged; manager.TitleReturnFailed -= ShowTitleError; if (manager.IsUserPaused) manager.RequestContinue(); }
        SetVisible(false);
        if (_audio != null) _audio.Flush();
    }
    private void OnDestroy()
    {
        _pauseAction.performed -= OnPause;
        _pauseAction.Dispose();
        if (_audio != null) _audio.Changed -= RefreshAudio;
        continueButton.onClick.RemoveListener(Continue);
        titleButton.onClick.RemoveListener(ReturnToTitle);
        masterSlider.onValueChanged.RemoveListener(SetMaster);
        musicSlider.onValueChanged.RemoveListener(SetMusic);
        sfxSlider.onValueChanged.RemoveListener(SetSfx);
    }
    private void OnPause(UnityEngine.InputSystem.InputAction.CallbackContext context)
    {
        if (BornIntoRedMenuController.Active != null && BornIntoRedMenuController.Active.IsMenuVisible) return;
        if (manager == null) return;
        if (manager.IsUserPaused) Continue(); else manager.RequestPause();
    }
    private void PauseChanged(bool paused)
    {
        SetVisible(paused);
        _confirmNoCheckpoint = false;
        status.text = string.Empty;
        if (!paused) return;
        gameplayUI.EnsureInput();
        RefreshAudio();
        continueButton.interactable = true;
        titleButton.interactable = true;
        var events = UnityEngine.EventSystems.EventSystem.current;
        if (events != null) events.SetSelectedGameObject(continueButton.gameObject);
        Highlight(0);
    }
    private void SetVisible(bool visible)
    {
        overlayCanvas.enabled = visible;
        raycaster.enabled = visible;
    }
    public void Continue()
    {
        if (manager == null || !manager.RequestContinue()) return;
        if (_audio != null) _audio.Flush();
        var events = UnityEngine.EventSystems.EventSystem.current;
        if (events != null) events.SetSelectedGameObject(null);
    }
    public void ReturnToTitle()
    {
        if (manager == null || !manager.IsUserPaused || manager.IsTransitioning) return;
        if (!_confirmNoCheckpoint && !CheckpointSaveStore.TryRead(out _, out _))
        {
            _confirmNoCheckpoint = true;
            status.text = "NO COFFIN SAVE. RETURN AGAIN TO END THIS RUN.";
            return;
        }
        if (_audio != null) _audio.Flush();
        gameplayUI.ReturnToTitle();
    }
    public void ShowTitleError(string message) { status.text = message; continueButton.interactable = true; titleButton.interactable = true; }
    private void SetMaster(float value) { if (_audio != null) _audio.SetMaster(value); }
    private void SetMusic(float value) { if (_audio != null) _audio.SetMusic(value); }
    private void SetSfx(float value) { if (_audio != null) _audio.SetSfx(value); }
    private void RefreshAudio()
    {
        if (_audio == null) return;
        masterSlider.SetValueWithoutNotify(_audio.Master);
        musicSlider.SetValueWithoutNotify(_audio.Music);
        sfxSlider.SetValueWithoutNotify(_audio.Sfx);
        masterValue.SetText("{0}%", Mathf.RoundToInt(_audio.Master * 100f));
        musicValue.SetText("{0}%", Mathf.RoundToInt(_audio.Music * 100f));
        sfxValue.SetText("{0}%", Mathf.RoundToInt(_audio.Sfx * 100f));
    }
    private void RefreshHighlight()
    {
        var events = UnityEngine.EventSystems.EventSystem.current;
        var selected = events != null ? events.currentSelectedGameObject : null;
        Highlight(selected == continueButton.gameObject ? 0 : selected == titleButton.gameObject ? 1 : -1);
    }
    private void Highlight(int selected)
    {
        for (int i = 0; i < actionFrames.Length; i++)
        {
            bool focused = i == selected;
            actionFrames[i].enabled = true;
            actionFrames[i].gameObject.SetActive(focused);
            actionDiamonds[i].SetActive(focused);
            actionLabels[i].color = focused ? new Color32(255, 229, 146, 255) : new Color32(210, 168, 91, 255);
        }
    }
}
