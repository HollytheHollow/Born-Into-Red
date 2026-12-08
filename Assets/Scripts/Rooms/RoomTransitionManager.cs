using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(-100)]
public class RoomTransitionManager : MonoBehaviour
{
    public static RoomTransitionManager Active { get; private set; }
    [Header("Session shell references")]
    [SerializeField] private Transform player;
    [SerializeField] private CameraController cameraController;
    [SerializeField] private CanvasGroup fade;
    [Header("Starting room")]
    [SerializeField] private string initialScenePath = "Assets/Scenes/Rooms/GraveyardRoom01.unity";
    [SerializeField] private string initialEntryId = "Start";
    [Header("Transition")]
    [Min(0f)] [SerializeField] private float fadeDuration = 0.25f;
    [Tooltip("Inset for contact tolerance during spawn collision validation, in world units.")]
    [Min(0f)] [SerializeField] private float spawnInset = 0.02f;
    [Header("Spike recovery")]
    [SerializeField] private LayerMask safeGroundLayers = 1 << 6;
    [SerializeField, Min(0.01f)] private float footingProbeDistance = 0.15f;
    [SerializeField, Min(0f)] private float hazardRecoilDuration = 0.2f;
    [SerializeField, Min(0f)] private float respawnControlDelay = 1f;
    private Vector3 lastSafePosition;
    private bool lastSafeFaceRight, hasSafeFooting;
    private Collider2D safeSupport;
    private RoomEntryPoint arrivalEntry;
    public Vector3 LastSafePosition => lastSafePosition;
    private Rigidbody2D body;
    private BoxCollider2D playerCollider;
    private Health health;
    private PlayerMovement movement;
    private PlayerCombat combat;
    private PlayerWeaponSystem weapons;
    private bool movementEnabled, combatEnabled, weaponsEnabled, simulated, ownsFreeze;
    private float previousTimeScale;
    private Scene currentRoom, pendingRoom;
    private bool quitting;
    public bool IsTransitioning { get; private set; }
    public bool IsReady { get; private set; }
    public bool HasInitializationFinished { get; private set; }
    public string LastError { get; private set; }
    public Scene CurrentRoomScene => currentRoom;
    public float FadeAlpha => fade != null ? fade.alpha : 0f;
    [Header("Death recovery")]
    [SerializeField, Min(0f)] private float deathPresentationDuration = 1f;
    public bool IsDead => health != null && health.IsDead;
    public bool DeathLocked { get; private set; }
    public event System.Action DeathReady;
    public event System.Action<bool> DeathRecoveryFinished;
    public bool IsUserPaused { get; private set; }
    public bool IsReturningToTitle { get; private set; }
    public float ResumeTimeScale => ownsFreeze ? previousTimeScale : Time.timeScale;
    public event System.Action<bool> UserPauseChanged;
    public event System.Action<string> TitleReturnFailed;

    public void CancelTitleReturn(string error)
    {
        IsReturningToTitle = false;
        IsTransitioning = false;
        SetFade(0f);
        if (!IsReady) { IsUserPaused = false; UserPauseChanged?.Invoke(false); }
        Fail(error);
        TitleReturnFailed?.Invoke(error);
    }

    public bool RequestPause()
    {
        if (!isActiveAndEnabled || !IsReady || IsTransitioning || IsUserPaused || DeathLocked || IsDead || ownsFreeze || Time.timeScale <= 0f) return false;
        IsUserPaused = true;
        Freeze();
        // The pause backdrop, not the transparent room fade, owns UI raycasts.
        fade.blocksRaycasts = false;
        UserPauseChanged?.Invoke(true);
        return true;
    }

    public bool RequestContinue()
    {
        if (!IsReady || !IsUserPaused || IsTransitioning || IsReturningToTitle || DeathLocked || IsDead) return false;
        IsUserPaused = false;
        Release();
        UserPauseChanged?.Invoke(false);
        return true;
    }

    private void OnPlayerDied()
    {
        if (DeathLocked) return;
        DeathLocked = true;
        IsTransitioning = true;
        Freeze(false);
        movementEnabled = health.MovementWasEnabledBeforeDeath;
        body.linearVelocity = Vector2.zero;
        body.simulated = false;
        StartCoroutine(PresentDeath());
    }

    private IEnumerator PresentDeath()
    {
        // Keep the existing animator running long enough to present Die.
        yield return new WaitForSecondsRealtime(deathPresentationDuration);
        PauseSimulation();
        fade.blocksRaycasts = false;
        IsTransitioning = false;
        DeathReady?.Invoke();
    }

    public bool RequestDeathResume()
    {
        if (!DeathLocked || !IsDead || IsTransitioning || !isActiveAndEnabled) return false;
        IsTransitioning = true;
        StartCoroutine(ResumeFromDeath());
        return true;
    }

    private IEnumerator ResumeFromDeath()
    {
        yield return FadeTo(1f);
        string path = initialScenePath;
        string id = initialEntryId;
        if (CheckpointSaveStore.TryRead(out var checkpoint, out var readError))
        { path = checkpoint.scenePath; id = checkpoint.entryId; }
        else if (!string.IsNullOrEmpty(readError)) Debug.LogWarning(readError, this);
        yield return Swap(path, id, false, true);
        if (LastError != null && (path != initialScenePath || id != initialEntryId))
        {
            Debug.LogWarning("Checkpoint unavailable; retrying initial spawn.", this);
            yield return Swap(initialScenePath, initialEntryId, false, true);
        }
        bool success = LastError == null;
        if (success)
        {
            health.Revive();
            weapons.ResetToClaws();
            DeathLocked = false;
        }
        yield return FadeTo(0f);
        if (success) Release();
        else { PauseSimulation(); fade.blocksRaycasts = false; }
        IsTransitioning = false;
        DeathRecoveryFinished?.Invoke(success);
    }

    private void Awake()
    {
        if (Active != null && Active != this) { Debug.LogError("Only one room session manager is allowed.", this); enabled = false; return; }
        Active = this;
        if (player != null)
        {
            body = player.GetComponent<Rigidbody2D>();
            playerCollider = player.GetComponent<BoxCollider2D>();
            health = player.GetComponent<Health>();
            movement = player.GetComponent<PlayerMovement>();
            combat = player.GetComponent<PlayerCombat>();
            weapons = player.GetComponent<PlayerWeaponSystem>();
            if (health != null) health.Died += OnPlayerDied;
        }
        SetFade(0f);
    }

    private IEnumerator Start()
    {
        // Wait until player components have executed Awake before disabling their actions.
        yield return null;
        if (body == null || playerCollider == null || health == null || movement == null || combat == null || weapons == null || cameraController == null || fade == null)
        {
            Fail("Room manager is missing shell player/camera/fade references.");
            HasInitializationFinished = true;
            yield break;
        }
        var savedStart = CheckpointSaveStore.PendingStart;
        CheckpointSaveStore.PendingStart = null;
        string startPath = savedStart != null ? savedStart.scenePath : initialScenePath;
        string startEntry = savedStart != null ? savedStart.entryId : initialEntryId;
        IsTransitioning = true;
        Freeze();
        SetFade(1f);
        // Room scenes may be open additively for authoring. They are not session preloads.
        for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
        {
            Scene preview = SceneManager.GetSceneAt(i);
            if (preview.path == initialScenePath || RoomSceneInfo.Get(preview) == null) continue;
            var unload = Unload(preview);
            if (unload != null) yield return unload;
            if (preview.isLoaded)
            {
                Fail("Unable to unload an authoring room: " + preview.path);
                SetFade(0f);
                Release();
                IsTransitioning = false;
                HasInitializationFinished = true;
                yield break;
            }
        }
        yield return Swap(startPath, startEntry, true);
        yield return FadeTo(0f);
        Release();
        IsTransitioning = false;
        HasInitializationFinished = true;
        if (IsReady && BornIntoRedMenuController.Active == null && GameMusicController.Active != null)
            GameMusicController.Active.SetGameplayMusic(true);
    }

    public bool RequestTransition(Scene sourceRoom, string scenePath, string entryId)
    {
        if (!IsReady || IsTransitioning || !isActiveAndEnabled || health == null || health.IsDead || Time.timeScale <= 0f || sourceRoom != currentRoom) return false;
        if (string.IsNullOrWhiteSpace(entryId) || scenePath == currentRoom.path || !Application.CanStreamedLevelBeLoaded(scenePath))
        { Fail("Exit destination is invalid or not enabled in Build Profiles: " + scenePath + " / " + entryId); return false; }
        IsTransitioning = true;
        StartCoroutine(Travel(scenePath, entryId));
        return true;
    }

    private IEnumerator Travel(string path, string entryId)
    {
        Freeze();
        yield return FadeTo(1f);
        yield return Swap(path, entryId, false);
        yield return FadeTo(0f);
        Release();
        IsTransitioning = false;
    }

    private void FixedUpdate()
    {
        if (!IsReady || IsTransitioning || health == null || health.IsDead || !movement.isActiveAndEnabled ||
            !body.simulated || body.linearVelocity.y > 0.1f) return;
        Bounds bounds = playerCollider.bounds;
        float inset = Mathf.Min(spawnInset, bounds.extents.x * 0.1f);
        var left = Physics2D.Raycast(new Vector2(bounds.min.x + inset, bounds.min.y + spawnInset),
            Vector2.down, footingProbeDistance, safeGroundLayers);
        var right = Physics2D.Raycast(new Vector2(bounds.max.x - inset, bounds.min.y + spawnInset),
            Vector2.down, footingProbeDistance, safeGroundLayers);
        if (!IsSupport(left) || !IsSupport(right)) return;
        bool faceRight = player.lossyScale.x >= 0f;
        if (!IsClearRespawn(player.position, faceRight)) return;
        lastSafePosition = player.position;
        lastSafeFaceRight = faceRight;
        safeSupport = left.collider;
        hasSafeFooting = true;
    }

    private bool IsSupport(RaycastHit2D hit)
    {
        return hit.collider != null && !hit.collider.isTrigger && hit.normal.y > 0.5f && hit.collider.gameObject.scene == currentRoom;
    }

    private bool IsClearRespawn(Vector3 position, bool faceRight)
    {
        if (float.IsNaN(position.x) || float.IsNaN(position.y) || float.IsInfinity(position.x) || float.IsInfinity(position.y)) return false;
        Vector3 scale = player.lossyScale;
        scale.x = Mathf.Abs(scale.x) * (faceRight ? 1f : -1f);
        Vector3 center = position + player.rotation * Vector3.Scale(playerCollider.offset, scale);
        Vector2 size = Vector2.Scale(playerCollider.size, new Vector2(Mathf.Abs(scale.x), Mathf.Abs(scale.y)));
        size -= Vector2.one * Mathf.Min(spawnInset * 2f, Mathf.Min(size.x, size.y) * 0.1f);
        foreach (var hit in Physics2D.OverlapBoxAll(center, size, player.eulerAngles.z))
        {
            if (hit.transform == player || hit.transform.IsChildOf(player) || hit.gameObject.scene != currentRoom) continue;
            if (!hit.isTrigger || hit.gameObject.layer == 8) return false;
        }
        return true;
    }

    private bool TryGetRespawn(out Vector3 position, out bool faceRight)
    {
        position = lastSafePosition;
        faceRight = lastSafeFaceRight;
        if (hasSafeFooting && safeSupport != null && safeSupport.gameObject.scene == currentRoom && IsClearRespawn(position, faceRight)) return true;
        if (arrivalEntry == null || arrivalEntry.gameObject.scene != currentRoom) return false;
        position = SpawnPosition(arrivalEntry);
        faceRight = arrivalEntry.FaceRight;
        return IsClearRespawn(position, faceRight);
    }

    public bool RequestSpikeRespawn(Health victim, Scene sourceRoom, float damage, Vector2 sourcePosition)
    {
        if (!IsReady || IsTransitioning || !isActiveAndEnabled || victim != health || health == null || health.IsDead ||
            health.HazardRecoveryProtected || Time.timeScale <= 0f || sourceRoom != currentRoom ||
            damage <= 0f || float.IsNaN(damage) || float.IsInfinity(damage)) return false;
        if (!TryGetRespawn(out var position, out var faceRight))
        { Fail("No safe spike respawn position in " + currentRoom.path); return false; }
        IsTransitioning = true; // Reject duplicate contacts and competing menu/room operations before applying damage.
        health.TakeDamage(damage, sourcePosition);
        if (health.IsDead) { if (!DeathLocked) IsTransitioning = false; return true; }
        health.HazardRecoveryProtected = true;
        StartCoroutine(RecoverFromSpikes(position, faceRight));
        return true;
    }

    private IEnumerator RecoverFromSpikes(Vector3 position, bool faceRight)
    {
        Freeze(false);
        // Controls are disabled, but physics runs briefly so the existing damage impulse visibly moves the player.
        yield return new WaitForSecondsRealtime(hazardRecoilDuration);
        PauseSimulation();
        yield return FadeTo(1f);
        yield return null;
        Physics2D.SyncTransforms();
        if (!IsClearRespawn(position, faceRight) && !TryGetRespawn(out position, out faceRight))
        {
            Fail("Spike respawn became obstructed in " + currentRoom.path);
            yield return FadeTo(0f);
            Release();
            IsTransitioning = false;
            yield break;
        }
        var scale = player.localScale;
        scale.x = Mathf.Abs(scale.x) * (faceRight ? 1f : -1f);
        player.localScale = scale;
        player.position = position;
        body.position = position;
        body.linearVelocity = Vector2.zero;
        body.angularVelocity = 0f;
        Physics2D.SyncTransforms();
        cameraController.SnapToPlayer();
        float regainControlAt = Time.realtimeSinceStartup + respawnControlDelay;
        yield return FadeTo(0f);
        while (Time.realtimeSinceStartup < regainControlAt) yield return null;
        Release();
        IsTransitioning = false;
    }

    private AsyncOperation Load(string path)
    {
        try { return SceneManager.LoadSceneAsync(path, LoadSceneMode.Additive); }
        catch (System.Exception e) { Fail("Unable to load room: " + path + " — " + e.Message); return null; }
    }
    private AsyncOperation Unload(Scene scene)
    {
        try { return SceneManager.UnloadSceneAsync(scene); }
        catch (System.Exception e) { Fail("Unable to unload room: " + scene.path + " — " + e.Message); return null; }
    }

    private IEnumerator Swap(string path, string entryId, bool initial, bool reload = false)
    {
        LastError = null;
        if (!Application.CanStreamedLevelBeLoaded(path)) { Fail("Room is not enabled in Build Profiles: " + path); yield break; }
        Scene destination = SceneManager.GetSceneByPath(path);
        if (reload || !destination.IsValid() || !destination.isLoaded)
        {
            var load = Load(path);
            if (load == null) yield break;
            yield return load;
            destination = default(Scene);
            for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
            {
                var candidate = SceneManager.GetSceneAt(i);
                if (candidate.path == path && candidate != currentRoom) { destination = candidate; break; }
            }
        }
        pendingRoom = destination;
        var info = RoomSceneInfo.Get(destination);
        RoomEntryPoint entry = null;
        string error = "Destination needs exactly one RoomSceneInfo: " + path;
        Physics2D.SyncTransforms();
        bool valid = info != null && info.TryGetEntry(entryId, out entry, out error);
        if (valid) valid = ValidateSpawn(destination, entry, out error);
        if (!valid)
        {
            Fail(error);
            if (destination.IsValid() && destination.isLoaded) { var discard = Unload(destination); if (discard != null) yield return discard; }
            pendingRoom = default(Scene);
            yield break;
        }
        if (currentRoom.IsValid() && currentRoom.isLoaded && currentRoom != destination)
        {
            var unload = Unload(currentRoom);
            if (unload != null) yield return unload;
            if (currentRoom.isLoaded)
            {
                Fail("Source room could not be unloaded; travel rolled back.");
                var discard = Unload(destination); if (discard != null) yield return discard;
                pendingRoom = default(Scene);
                yield break;
            }
        }
        currentRoom = destination;
        pendingRoom = default(Scene);
        SceneManager.SetActiveScene(gameObject.scene);
        var scale = player.localScale;
        scale.x = Mathf.Abs(scale.x) * (entry.FaceRight ? 1f : -1f);
        player.localScale = scale;
        player.position = SpawnPosition(entry);
        body.position = player.position;
        body.linearVelocity = Vector2.zero;
        body.angularVelocity = 0f;
        Physics2D.SyncTransforms();
        cameraController.SetRoomBounds(info.MinX, info.MaxX);
        arrivalEntry = entry;
        lastSafePosition = player.position;
        lastSafeFaceRight = entry.FaceRight;
        hasSafeFooting = false;
        safeSupport = null;
        IsReady = true;
    }

    private Vector3 SpawnPosition(RoomEntryPoint entry)
    {
        var scale = player.localScale;
        scale.x = Mathf.Abs(scale.x) * (entry.FaceRight ? 1f : -1f);
        Vector3 offset = player.rotation * Vector3.Scale(new Vector3(playerCollider.offset.x, playerCollider.offset.y), scale);
        return new Vector3(entry.transform.position.x - offset.x, entry.transform.position.y - offset.y, player.position.z);
    }

    private bool ValidateSpawn(Scene destination, RoomEntryPoint entry, out string error)
    {
        error = null;
        Vector2 center = entry.transform.position;
        if (float.IsNaN(center.x) || float.IsNaN(center.y) || float.IsInfinity(center.x) || float.IsInfinity(center.y))
        { error = "Entry has invalid coordinates: " + entry.EntryId; return false; }
        Vector2 size = Vector2.Scale(playerCollider.size, new Vector2(Mathf.Abs(player.lossyScale.x), Mathf.Abs(player.lossyScale.y)));
        size -= Vector2.one * Mathf.Min(spawnInset * 2f, Mathf.Min(size.x, size.y) * 0.1f);
        foreach (var hit in Physics2D.OverlapBoxAll(center, size, player.eulerAngles.z))
        {
            if (hit.gameObject.scene != destination) continue;
            error = "Unsafe entry overlaps " + hit.name + ": " + entry.EntryId;
            return false;
        }
        return true;
    }

    private void Freeze(bool pauseSimulation = true)
    {
        if (ownsFreeze) return;
        ownsFreeze = true;
        previousTimeScale = Time.timeScale;
        movementEnabled = movement.enabled;
        combatEnabled = combat.enabled;
        weaponsEnabled = weapons.enabled;
        simulated = body.simulated;
        movement.enabled = false;
        combat.enabled = false; // existing OnDisable cancels attacks without resetting cooldowns
        weapons.enabled = false;
        fade.blocksRaycasts = true;
        if (pauseSimulation) PauseSimulation();
    }

    private void PauseSimulation()
    {
        Time.timeScale = 0f;
        body.simulated = false;
    }

    private void Release()
    {
        if (!ownsFreeze) return;
        ownsFreeze = false;
        if (health != null) health.HazardRecoveryProtected = false;
        bool alive = health != null && !health.IsDead;
        if (movement != null) movement.enabled = movementEnabled && alive;
        if (combat != null) combat.enabled = combatEnabled && alive;
        if (weapons != null) weapons.enabled = weaponsEnabled && alive;
        if (body != null) body.simulated = simulated;
        Time.timeScale = previousTimeScale;
        if (fade != null) fade.blocksRaycasts = false;
    }

    private IEnumerator FadeTo(float target)
    {
        float start = fade.alpha;
        float elapsed = 0f;
        while (elapsed < fadeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            SetFade(Mathf.Lerp(start, target, Mathf.Clamp01(elapsed / fadeDuration)));
            yield return null;
        }
        SetFade(target);
    }
    private void SetFade(float alpha) { if (fade != null) { fade.alpha = alpha; fade.blocksRaycasts = alpha > 0f; } }
    private void Fail(string error)
    {
        LastError = error;
        Debug.LogError(error, this);
        if (weapons != null) weapons.Report(error);
    }

    public bool RequestReturnToTitle(string titleScenePath)
    {
        if (!isActiveAndEnabled || IsTransitioning || IsReturningToTitle || (!IsUserPaused && !DeathLocked)) return false;
        if (!Application.CanStreamedLevelBeLoaded(titleScenePath))
        { TitleReturnFailed?.Invoke("Title scene is unavailable."); return false; }
        IsReturningToTitle = true;
        IsTransitioning = true;
        StartCoroutine(PrepareTitle(titleScenePath));
        return true;
    }

    private IEnumerator PrepareTitle(string path)
    {
        yield return FadeTo(1f);
        Scene title = SceneManager.GetSceneByPath(path);
        if (!title.IsValid() || !title.isLoaded)
        {
            var load = Load(path);
            if (load == null) { CancelTitleReturn(LastError ?? "Unable to load title."); yield break; }
            yield return load;
            title = SceneManager.GetSceneByPath(path);
        }
        BornIntoRedMenuController menu = null;
        if (title.IsValid() && title.isLoaded)
            foreach (var root in title.GetRootGameObjects())
                foreach (var candidate in root.GetComponentsInChildren<BornIntoRedMenuController>(true))
                    if (candidate.isActiveAndEnabled) menu = candidate;
        if (menu == null) { CancelTitleReturn("Title menu controller is missing or disabled."); yield break; }
        IsTransitioning = false;
        menu.CompleteReturnToTitle(this, ResumeTimeScale);
    }

    public IEnumerator ShutdownSession()
    {
        if (IsTransitioning) yield break; // menu prevents reset/transition races
        IsTransitioning = true;
        bool wasReady = IsReady;
        IsReady = false;
        if (currentRoom.IsValid() && currentRoom.isLoaded)
        {
            var unload = Unload(currentRoom);
            if (unload != null) yield return unload;
            if (currentRoom.isLoaded)
            {
                IsReady = wasReady;
                IsTransitioning = false;
                Fail("Unable to unload active room; session has been retained.");
                yield break;
            }
        }
        currentRoom = default(Scene);
        IsTransitioning = false;
    }

    private void OnDisable()
    {
        if (Active != this) return;
        if (ownsFreeze) { StopAllCoroutines(); Release(); SetFade(0f); IsTransitioning = false; }
    }
    private void OnApplicationQuit() { quitting = true; }
    private void OnDestroy()
    {
        if (Active != this) return;
        if (health != null) health.Died -= OnPlayerDied;
        Release();
        Active = null;
        if (quitting || !Application.isPlaying) return;
        if (pendingRoom.IsValid() && pendingRoom.isLoaded) Unload(pendingRoom);
        if (currentRoom.IsValid() && currentRoom.isLoaded) Unload(currentRoom);
    }
}
