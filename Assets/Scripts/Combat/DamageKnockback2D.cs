using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody2D))]
public class DamageKnockback2D : MonoBehaviour
{
    [Header("Recoil")]
    [Tooltip("Seconds that movement yields to the damage impulse. Uses scaled game time.")]
    [SerializeField, Min(0.01f)] private float recoveryDuration = 0.2f;

    private Rigidbody2D body;
    private SpriteRenderer visual;
    private float recoilUntil;
    private bool fullDirection;
    public bool IsRecoiling => isActiveAndEnabled && Time.time < recoilUntil;

    private void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        visual = GetComponent<SpriteRenderer>();
    }

    public void Apply(Vector2 sourcePosition, float impulse, bool useFullDirection = false)
    {
        if (!isActiveAndEnabled || Time.timeScale <= 0f || body == null || !body.simulated ||
            body.bodyType != RigidbodyType2D.Dynamic || !IsFinite(impulse) || impulse <= 0f ||
            !IsFinite(sourcePosition.x) || !IsFinite(sourcePosition.y)) return;

        Vector2 direction = body.position - sourcePosition;
        bool facingLeft = transform.lossyScale.x < 0f;
        if (visual != null && visual.flipX) facingLeft = !facingLeft;
        float fallback = facingLeft ? 1f : -1f;
        if (useFullDirection)
            direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right * fallback;
        else
            direction = Vector2.right * (Mathf.Abs(direction.x) > 0.0001f ? Mathf.Sign(direction.x) : fallback);

        fullDirection = useFullDirection;
        // A fresh recoil replaces motion on the affected axes instead of stacking endless impulses.
        body.linearVelocity = fullDirection ? Vector2.zero : new Vector2(0f, body.linearVelocity.y);
        body.AddForce(direction * impulse, ForceMode2D.Impulse);
        float duration = IsFinite(recoveryDuration) ? Mathf.Max(0.01f, recoveryDuration) : 0.2f;
        recoilUntil = Time.time + duration;
    }

    public void ClearRecoil()
    {
        if (body != null && Time.time < recoilUntil)
            body.linearVelocity = fullDirection ? Vector2.zero : new Vector2(0f, body.linearVelocity.y);
        recoilUntil = 0f;
    }

    private void OnDisable() { ClearRecoil(); }

    private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
}
