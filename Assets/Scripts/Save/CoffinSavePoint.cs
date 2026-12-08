using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider2D))]
public class CoffinSavePoint : MonoBehaviour
{
    [Tooltip("Unique safe arrival marker beside the coffin, outside its activation trigger.")]
    [SerializeField] private RoomEntryPoint entry;
    private bool visited;
    public RoomEntryPoint Entry => entry;
    private void OnEnable() { visited = false; }
    private void OnTriggerEnter2D(Collider2D other) { TryVisit(other); }
    private void OnTriggerStay2D(Collider2D other) { TryVisit(other); }
    private void OnTriggerExit2D(Collider2D other)
    {
        var target = EnemyPlayerTarget.Active;
        if (target != null && other == target.Collider) visited = false;
    }
    public bool TryVisit(Collider2D other)
    {
        var target = EnemyPlayerTarget.Active;
        var manager = RoomTransitionManager.Active;
        if (visited || target == null || other != target.Collider || !target.IsAvailable || manager == null ||
            !manager.IsReady || manager.IsTransitioning || Time.timeScale <= 0f || entry == null ||
            entry.gameObject.scene != gameObject.scene || manager.CurrentRoomScene != gameObject.scene) return false;
        visited = true;
        target.Health.RestoreHealth(target.Health.MaxHealth);
        var record = new CheckpointSaveStore.Record { scenePath = gameObject.scene.path, entryId = entry.EntryId };
        bool saved = CheckpointSaveStore.TryWrite(record, out string error);
        var weapons = target.GetComponent<PlayerWeaponSystem>();
        if (weapons != null) weapons.Report(saved ? "Checkpoint saved" : error);
        if (!saved) Debug.LogWarning(error, this);
        return saved;
    }
    private void Reset() { GetComponent<BoxCollider2D>().isTrigger = true; }
}
