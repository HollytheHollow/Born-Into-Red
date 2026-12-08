using UnityEngine;

[RequireComponent(typeof(BoxCollider2D))]
public class RoomTransitionZone : MonoBehaviour
{
    [Tooltip("Full enabled scene path, e.g. Assets/Scenes/Rooms/GraveyardRoom02.unity.")]
    [SerializeField] private string destinationScenePath;
    [Tooltip("Unique RoomEntryPoint ID in the destination scene.")]
    [SerializeField] private string destinationEntryId = "FromLeft";
    [Tooltip("1 = exit to right, -1 = exit to left, 0 = either direction. Resize the BoxCollider2D for the passage.")]
    [Range(-1, 1)] [SerializeField] private int exitDirection = 1;
    private bool attempted;
    public string DestinationScenePath => destinationScenePath;
    public string DestinationEntryId => destinationEntryId;
    public int ExitDirection => exitDirection;

    private void OnEnable() { attempted = false; }
    private void OnTriggerEnter2D(Collider2D other) { TryCross(other); }
    private void OnTriggerStay2D(Collider2D other) { TryCross(other); }
    private void OnTriggerExit2D(Collider2D other)
    {
        var target = EnemyPlayerTarget.Active;
        if (target != null && other == target.Collider) attempted = false;
    }
    private void TryCross(Collider2D other)
    {
        var target = EnemyPlayerTarget.Active;
        var manager = RoomTransitionManager.Active;
        if (attempted || target == null || other != target.Collider || !target.IsAvailable || manager == null || manager.IsTransitioning || Time.timeScale <= 0f) return;
        var body = other.attachedRigidbody;
        if (body == null || (exitDirection != 0 && body.linearVelocity.x * exitDirection <= 0f)) return;
        attempted = true;
        manager.RequestTransition(gameObject.scene, destinationScenePath, destinationEntryId);
    }
    private void Reset() { GetComponent<BoxCollider2D>().isTrigger = true; }
    private void OnDrawGizmos()
    {
        var box = GetComponent<BoxCollider2D>();
        if (box == null) return;
        Gizmos.color = new Color(0.5f, 0.2f, 1f, 0.8f);
        var old = Gizmos.matrix;
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawWireCube(box.offset, box.size);
        Gizmos.DrawRay(box.offset, Vector3.right * exitDirection * 2f);
        Gizmos.matrix = old;
    }
}
