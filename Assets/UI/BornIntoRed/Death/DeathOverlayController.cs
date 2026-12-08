using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class DeathOverlayController : MonoBehaviour
{
    [SerializeField] private RoomTransitionManager manager;
    [SerializeField] private Canvas overlayCanvas;
    [SerializeField] private UnityEngine.UI.Button resumeButton;
    [SerializeField] private UnityEngine.UI.Button titleButton;
    [SerializeField] private TMPro.TMP_Text status;
    [SerializeField] private string titleScenePath = "Assets/Scenes/BornIntoRedMainMenu.unity";
    private GameObject localEventSystem;
    public bool IsVisible => overlayCanvas != null && overlayCanvas.enabled;

    private void Awake()
    {
        resumeButton.onClick.AddListener(Resume);
        titleButton.onClick.AddListener(ReturnToTitle);
        overlayCanvas.enabled = false;
    }
    private void OnEnable()
    {
        if (manager != null) { manager.DeathReady += Show; manager.DeathRecoveryFinished += Recovered; manager.TitleReturnFailed += TitleError; }
        SceneManager.sceneLoaded += SceneLoaded;
    }
    private void Start() { EnsureInput(); }
    private void OnDisable()
    {
        if (manager != null) { manager.DeathReady -= Show; manager.DeathRecoveryFinished -= Recovered; manager.TitleReturnFailed -= TitleError; }
        SceneManager.sceneLoaded -= SceneLoaded;
    }
    private void OnDestroy()
    {
        resumeButton.onClick.RemoveListener(Resume);
        titleButton.onClick.RemoveListener(ReturnToTitle);
    }
    private void SceneLoaded(Scene scene, LoadSceneMode mode) { EnsureInput(); }
    public void EnsureInput()
    {
        bool external = false;
        for (int i = 0; i < SceneManager.sceneCount; i++)
            foreach (var root in SceneManager.GetSceneAt(i).GetRootGameObjects())
                foreach (var e in root.GetComponentsInChildren<UnityEngine.EventSystems.EventSystem>(true))
                    if (e.gameObject != localEventSystem && e.isActiveAndEnabled) external = true;
        if (external) { if (localEventSystem != null) localEventSystem.SetActive(false); return; }
        if (localEventSystem == null)
        {
            localEventSystem = new GameObject("GameplayEventSystem");
            localEventSystem.transform.SetParent(transform, false);
            localEventSystem.AddComponent<UnityEngine.EventSystems.EventSystem>();
            var module = localEventSystem.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
            module.AssignDefaultActions();
        }
        else localEventSystem.SetActive(true);
    }
    public void Show()
    {
        titleConfirmed = false;
        EnsureInput();
        overlayCanvas.enabled = true;
        resumeButton.interactable = true;
        titleButton.interactable = true;
        status.text = string.Empty;
        var e = UnityEngine.EventSystems.EventSystem.current;
        if (e != null) e.SetSelectedGameObject(resumeButton.gameObject);
    }
    public void Resume()
    {
        if (manager == null || !manager.RequestDeathResume()) return;
        resumeButton.interactable = false;
        titleButton.interactable = false;
        status.text = "RESUMING...";
    }
    private void Recovered(bool success)
    {
        if (success) { overlayCanvas.enabled = false; status.text = string.Empty; }
        else { Show(); status.text = manager.LastError; }
    }
    private bool titleConfirmed;
    public void ReturnToTitle()
    {
        if (manager == null || manager.IsTransitioning || manager.IsReturningToTitle) return;
        if (!manager.IsUserPaused && !titleConfirmed && !CheckpointSaveStore.TryRead(out _, out _))
        {
            titleConfirmed = true;
            status.text = "NO COFFIN SAVE. RETURN AGAIN TO END THIS RUN.";
            return;
        }
        // Title's EventSystem activates during scene loading, before sceneLoaded callbacks.
        if (localEventSystem != null) localEventSystem.SetActive(false);
        if (!manager.RequestReturnToTitle(titleScenePath)) EnsureInput();
    }
    private void TitleError(string message)
    {
        EnsureInput();
        if (manager != null && (!manager.IsDead || manager.IsUserPaused)) return;
        Show();
        status.text = message;
    }
}
