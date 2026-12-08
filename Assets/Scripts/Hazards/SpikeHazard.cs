using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(Collider2D))]
public class SpikeHazard : MonoBehaviour
{
    [SerializeField, Min(0f)] private float damage = 10f;
    private Collider2D spikeCollider;

    private void Awake() { spikeCollider = GetComponent<Collider2D>(); }

    private void OnCollisionEnter2D(Collision2D collision) { TryHit(collision.collider); }
    private void OnTriggerEnter2D(Collider2D other) { TryHit(other); }

    private void TryHit(Collider2D other)
    {
        var target = EnemyPlayerTarget.Active;
        var manager = RoomTransitionManager.Active;
        if (target == null || !target.IsAvailable || manager == null || other != target.Collider) return;
        manager.RequestSpikeRespawn(target.Health, gameObject.scene, damage, spikeCollider.bounds.center);
    }

    private void FixedUpdate()
    {
        // Existing player iFrames ignore Player/Enemy layer collisions. Spikes share that layer,
        // so a geometric contact check keeps hazards working without changing global collision settings.
        var target = EnemyPlayerTarget.Active;
        var manager = RoomTransitionManager.Active;
        if (spikeCollider == null || !spikeCollider.enabled || target == null || !target.IsAvailable ||
            target.Collider == null || manager == null || manager.IsTransitioning || Time.timeScale <= 0f) return;
        if (!spikeCollider.bounds.Intersects(target.Collider.bounds)) return;
        var contact = spikeCollider.Distance(target.Collider);
        if (contact.isOverlapped || contact.distance <= 0.001f) TryHit(target.Collider);
    }
}
