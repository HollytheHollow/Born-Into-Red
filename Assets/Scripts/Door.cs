using UnityEngine;

public class Door : MonoBehaviour
{
    [SerializeField] private Transform nextRoom;
    [SerializeField] private Transform previousRoom;
    [SerializeField] private CameraController cameraController;

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if(collision.transform.position.x < transform.position.x)
        {
            cameraController.MoveToNewRoom(previousRoom);
        }
        else
        {
            cameraController.MoveToNewRoom(nextRoom);
        }
    }
}