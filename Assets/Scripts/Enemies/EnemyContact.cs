using UnityEngine;

public class EnemyContact : MonoBehaviour
{
    [SerializeField] private float damage;
    [SerializeField, Min(0.01f)] private float contactInterval = 1f;
    private Enemy enemy;
    private float nextContactTime;

    private void Awake() { enemy = GetComponent<Enemy>(); }
    private void OnCollisionEnter2D(Collision2D collision) { TryContact(collision); }
    private void OnCollisionStay2D(Collision2D collision) { TryContact(collision); }

    private void TryContact(Collision2D collision)
    {
        var target = EnemyPlayerTarget.Active;
        if (!isActiveAndEnabled || Time.timeScale <= 0f || Time.time < nextContactTime ||
            damage <= 0f || float.IsNaN(damage) || float.IsInfinity(damage) ||
            enemy == null || !enemy.IsAlive || target == null || !target.IsAvailable ||
            collision.collider != target.Collider ||
            Physics2D.GetIgnoreLayerCollision(gameObject.layer, target.gameObject.layer)) return;

        float interval = float.IsNaN(contactInterval) || float.IsInfinity(contactInterval) ? 1f : Mathf.Max(0.01f, contactInterval);
        nextContactTime = Time.time + interval;
        target.Health.TakeDamage(damage, transform.position);
    }
}

