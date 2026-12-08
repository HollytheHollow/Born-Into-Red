using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections.Generic;

public class RoomSceneInfo : MonoBehaviour
{
    [Header("Camera limits (world X edges)")]
    [SerializeField] private float minX;
    [SerializeField] private float maxX = 50f;
    public float MinX => minX;
    public float MaxX => maxX;

    public static RoomSceneInfo Get(Scene scene)
    {
        if (!scene.IsValid() || !scene.isLoaded) return null;
        RoomSceneInfo found = null;
        foreach (var root in scene.GetRootGameObjects())
            foreach (var info in root.GetComponentsInChildren<RoomSceneInfo>(true))
            {
                if (found != null) return null;
                found = info;
            }
        return found;
    }

    public bool TryGetEntry(string id, out RoomEntryPoint entry, out string error)
    {
        entry = null;
        error = null;
        if (float.IsNaN(minX) || float.IsInfinity(minX) || float.IsNaN(maxX) || float.IsInfinity(maxX) || maxX <= minX)
        { error = "Room camera bounds must be finite and minX < maxX."; return false; }
        var ids = new HashSet<string>();
        foreach (var root in gameObject.scene.GetRootGameObjects())
            foreach (var candidate in root.GetComponentsInChildren<RoomEntryPoint>(true))
            {
                if (string.IsNullOrWhiteSpace(candidate.EntryId) || !ids.Add(candidate.EntryId))
                { error = "Room contains an empty or duplicate entry ID: " + candidate.EntryId; return false; }
                if (candidate.EntryId == id) entry = candidate;
            }
        if (entry == null) { error = "Room entry not found: " + id; return false; }
        if (entry.transform.position.x < minX || entry.transform.position.x > maxX)
        { error = "Entry is outside room bounds: " + id; return false; }
        return true;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(new Vector3(minX, -10f), new Vector3(minX, 15f));
        Gizmos.DrawLine(new Vector3(maxX, -10f), new Vector3(maxX, 15f));
    }
}
