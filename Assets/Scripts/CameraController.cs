using UnityEngine;

public class CameraController : MonoBehaviour
{
    [SerializeField] private float speed;
    [SerializeField] private float aheadDistance;
    [SerializeField] private float cameraSpeed;
    private float lookAhead;
    
    //room camera
    private float currentposX;
    private Vector3 velocity = Vector3.zero;

    //follow player camera
    [SerializeField] private Transform player;
    
    [Header("Camera Bounds")]
    [SerializeField] private float minY; // The lowest the camera can go
    [SerializeField] private float maxY; // The highest the camera can go

    private Camera roomCamera;
    private bool hasRoomBounds;
    private float roomMinX;
    private float roomMaxX;

    private void Awake() { roomCamera = GetComponent<Camera>(); }

    private float ClampRoomX(float x)
    {
        if (!hasRoomBounds || roomCamera == null) return x;
        float halfWidth = roomCamera.orthographicSize * roomCamera.aspect;
        if (roomMaxX - roomMinX <= halfWidth * 2f) return (roomMinX + roomMaxX) * 0.5f;
        return Mathf.Clamp(x, roomMinX + halfWidth, roomMaxX - halfWidth);
    }

    public void SetRoomBounds(float minX, float maxX)
    {
        roomMinX = minX;
        roomMaxX = maxX;
        hasRoomBounds = maxX > minX;
        SnapToPlayer();
    }

    public void SnapToPlayer()
    {
        lookAhead = 0f;
        if (player == null) return;
        transform.position = new Vector3(ClampRoomX(player.position.x), Mathf.Clamp(player.position.y, minY, maxY), transform.position.z);
    }

    private void Update()
    {
        if (player == null) return;
        float clampedY = Mathf.Clamp(player.position.y, minY, maxY);
        transform.position = new Vector3(ClampRoomX(player.position.x + lookAhead), clampedY, transform.position.z);
        lookAhead = Mathf.Lerp(lookAhead, aheadDistance * Mathf.Sign(player.localScale.x), Time.deltaTime * cameraSpeed);
    }

    public void MoveToNewRoom(Transform newRoom)
    {
        currentposX = newRoom.position.x;
    }
}