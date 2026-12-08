using UnityEngine;

[DisallowMultipleComponent]
public sealed class MenuSfxFeedback : MonoBehaviour
{
    private void Awake()
    {
        foreach (var selectable in GetComponentsInChildren<UnityEngine.UI.Selectable>(true))
            if (selectable.GetComponent<SelectableSfxRelay>() == null)
                selectable.gameObject.AddComponent<SelectableSfxRelay>();
    }
}
