using UnityEngine;

[RequireComponent(typeof(Health), typeof(Collider2D))]
public class EnemyPlayerTarget : MonoBehaviour
{
    public static EnemyPlayerTarget Active { get; private set; }
    public Health Health { get; private set; }
    public Collider2D Collider { get; private set; }
    public Vector2 Position => Collider != null ? (Vector2)Collider.bounds.center : (Vector2)transform.position;
    public bool IsAvailable => isActiveAndEnabled && Health != null && !Health.IsDead;
    private void Awake()
    {
        Health = GetComponent<Health>();
        Collider = GetComponent<Collider2D>();
    }
    private void OnEnable() { Active = this; }
    private void OnDisable() { if (Active == this) Active = null; }
}
