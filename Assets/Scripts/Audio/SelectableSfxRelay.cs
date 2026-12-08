using UnityEngine;

[DisallowMultipleComponent]
public sealed class SelectableSfxRelay : MonoBehaviour, UnityEngine.EventSystems.IPointerEnterHandler, UnityEngine.EventSystems.IMoveHandler
{
    private UnityEngine.UI.Selectable selectable;
    private UnityEngine.UI.Button button;
    private float readyAt;
    private void Awake()
    {
        selectable = GetComponent<UnityEngine.UI.Selectable>();
        button = GetComponent<UnityEngine.UI.Button>();
    }
    private void OnEnable()
    {
        readyAt = Time.unscaledTime + 0.15f;
        if (button != null) button.onClick.AddListener(OnClick);
    }
    private void OnDisable() { if (button != null) button.onClick.RemoveListener(OnClick); }
    private void Play(GameSfxCue cue)
    {
        if (GameSfxController.Active != null) GameSfxController.Active.Play(cue, Vector2.zero, true);
    }
    public void OnPointerEnter(UnityEngine.EventSystems.PointerEventData eventData)
    {
        if (Time.unscaledTime >= readyAt && selectable != null && selectable.IsInteractable()) Play(GameSfxCue.Hover);
    }
    public void OnMove(UnityEngine.EventSystems.AxisEventData eventData)
    {
        if (Time.unscaledTime < readyAt || selectable == null || !selectable.IsInteractable()) return;
        UnityEngine.UI.Selectable next = null;
        switch (eventData.moveDir)
        {
            case UnityEngine.EventSystems.MoveDirection.Left: next = selectable.FindSelectableOnLeft(); break;
            case UnityEngine.EventSystems.MoveDirection.Right: next = selectable.FindSelectableOnRight(); break;
            case UnityEngine.EventSystems.MoveDirection.Up: next = selectable.FindSelectableOnUp(); break;
            case UnityEngine.EventSystems.MoveDirection.Down: next = selectable.FindSelectableOnDown(); break;
        }
        if (next != null && next != selectable) Play(GameSfxCue.Hover);
    }
    private void OnClick()
    {
        // Continue already sounds through the authoritative pause-owner event.
        if (name.IndexOf("Continue", System.StringComparison.OrdinalIgnoreCase) >= 0) return;
        bool back = name.IndexOf("Back", System.StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("Return", System.StringComparison.OrdinalIgnoreCase) >= 0;
        Play(back ? GameSfxCue.Back : GameSfxCue.Confirm);
    }
}
