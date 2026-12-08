using UnityEngine;

public class RoomEntryPoint : MonoBehaviour
{
    [Tooltip("Unique within this room. Exits in other rooms refer to this ID.")]
    [SerializeField] private string entryId = "FromLeft";
    [Tooltip("Marker is the center of the player's collider, not its off-center transform pivot.")]
    [SerializeField] private bool faceRight = true;
    public string EntryId => entryId;
    public bool FaceRight => faceRight;
    private void OnDrawGizmos()
    {
        Gizmos.color = Color.green;
        Gizmos.DrawWireCube(transform.position, new Vector3(1.13f, 2.04f, 0f));
        Gizmos.DrawRay(transform.position, Vector3.right * (faceRight ? 1.5f : -1.5f));
    }
}
