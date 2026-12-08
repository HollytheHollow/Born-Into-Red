using UnityEngine;
using System.Collections;

[RequireComponent(typeof(Enemy), typeof(Rigidbody2D), typeof(Collider2D))]
public class EnemyBrain : MonoBehaviour
{
    [SerializeField] private LayerMask terrainLayers;
    [SerializeField, Min(0.01f)] private float edgeProbeDistance = 0.25f;
    [SerializeField, Min(0.01f)] private float groundProbeDepth = 0.5f;
    [SerializeField, Min(0)] private float knockbackRecovery = 0.3f;
    private Enemy enemy;
    private Rigidbody2D body;
    private DamageKnockback2D knockback;
    private Collider2D shape;
    private SpriteRenderer visual;
    private Vector2 home;
    private float direction = 1;
    private float nextAttack;
    private float staggerUntil;
    private bool awake;
    private Coroutine action;
    public EnemyDefinition Definition => enemy != null ? enemy.Definition : null;
    public EnemyPlayerTarget Target => EnemyPlayerTarget.Active;
    public bool IsBusy => action != null || Time.time < staggerUntil ||
        (knockback != null && knockback.IsRecoiling) || (enemy != null && enemy.IsFlashing);
    public bool IsAwake => awake;
    public event System.Action<EnemyAttackKind> AttackStarted;

    private void Awake()
    {
        enemy = GetComponent<Enemy>();
        body = GetComponent<Rigidbody2D>();
        knockback = GetComponent<DamageKnockback2D>();
        shape = GetComponent<Collider2D>();
        visual = GetComponent<SpriteRenderer>();
        home = body.position;
        if (Definition != null && visual != null) visual.color = Definition.Tint;
    }
    private void Start()
    {
        if (Definition == null || Definition.Movement != EnemyMovementKind.Flying || awake) return;
        var bounds = shape.bounds;
        Vector2 origin = new Vector2(bounds.center.x, bounds.max.y + 0.02f);
        var ceiling = Physics2D.Raycast(origin, Vector2.up, Definition.DetectionRange, terrainLayers);
        if (!ceiling) return;
        body.position += Vector2.up * (ceiling.point.y - bounds.max.y - 0.02f);
        home = body.position;
    }
    private void OnEnable() { enemy.Damaged += OnDamaged; }
    private void OnDisable()
    {
        enemy.Damaged -= OnDamaged;
        CancelAction();
        if (body != null) body.linearVelocity = Vector2.zero;
    }
    private void OnDamaged()
    {
        CancelAction();
        staggerUntil = Time.time + knockbackRecovery;
        awake = true;
    }
    private void CancelAction()
    {
        if (action != null) StopCoroutine(action);
        action = null;
        if (visual != null && Definition != null) visual.color = Definition.Tint;
    }
    public void Wake() { awake = true; }
    private bool HasTarget => Target != null && Target.IsAvailable;
    public bool CanSeeTarget(float range)
    {
        if (!HasTarget || Vector2.Distance(shape.bounds.center, Target.Position) > range) return false;
        return !Physics2D.Linecast(shape.bounds.center, Target.Position, terrainLayers);
    }
    private void FixedUpdate()
    {
        var data = Definition;
        if (data == null || !enemy.IsAlive || Time.timeScale <= 0) return;
        if (Time.time < staggerUntil || (knockback != null && knockback.IsRecoiling)) return;
        if (action != null)
        {
            body.linearVelocity = data.Movement == EnemyMovementKind.Flying ? Vector2.zero : new Vector2(0, body.linearVelocity.y);
            return;
        }
        bool chase = CanSeeTarget(data.DetectionRange);
        if (data.Movement == EnemyMovementKind.Ground)
        {
            if (chase && Mathf.Abs(Target.Position.y - shape.bounds.center.y) < 2f)
                direction = Target.Position.x >= shape.bounds.center.x ? 1 : -1;
            else if (Mathf.Abs(body.position.x - home.x) > data.PatrolDistance)
                direction = home.x >= body.position.x ? 1 : -1;
            var bounds = shape.bounds;
            Vector2 wallOrigin = (Vector2)bounds.center + Vector2.right * direction * (bounds.extents.x + 0.02f);
            bool wall = Physics2D.Raycast(wallOrigin, Vector2.right * direction, edgeProbeDistance, terrainLayers);
            Vector2 foot = new Vector2(bounds.center.x, bounds.min.y + 0.1f);
            bool grounded = Physics2D.Raycast(foot, Vector2.down, groundProbeDepth, terrainLayers);
            Vector2 edge = foot + Vector2.right * direction * (bounds.extents.x + edgeProbeDistance);
            bool ledge = grounded && !Physics2D.Raycast(edge, Vector2.down, groundProbeDepth, terrainLayers);
            if (wall || ledge) direction = -direction;
            body.linearVelocity = new Vector2(direction * data.MoveSpeed, body.linearVelocity.y);
        }
        else
        {
            if (chase) awake = true;
            if (!awake) { body.linearVelocity = Vector2.zero; return; }
            Vector2 destination = chase ? Target.Position : home;
            Vector2 delta = destination - body.position;
            if (!chase && delta.sqrMagnitude < 0.04f)
            { awake = false; body.linearVelocity = Vector2.zero; return; }
            // Collider-based flight: walls remain solid rather than teleporting through them.
            body.linearVelocity = delta.normalized * data.MoveSpeed;
            direction = delta.x >= 0 ? 1 : -1;
        }
        if (visual != null) visual.flipX = direction < 0;
    }
    private void Update()
    {
        var data = Definition;
        if (data == null || !enemy.IsAlive || !HasTarget || Time.timeScale <= 0 || IsBusy || Time.time < nextAttack) return;
        if (data.Attack != EnemyAttackKind.Contact && CanSeeTarget(data.AttackRange))
        {
            AttackStarted?.Invoke(data.Attack);
            TryBeginAction(data.AttackWindup, () => DealDamage(data.Damage, data.AttackRange, data.HealingOnHit), data.AttackRecovery);
        }
    }
    public bool TryBeginAction(float windup, System.Action hit, float recovery)
    {
        if (!isActiveAndEnabled || !enemy.IsAlive || Time.timeScale <= 0 || IsBusy || Time.time < nextAttack) return false;
        nextAttack = Time.time + windup + recovery;
        action = StartCoroutine(PerformAction(windup, hit, recovery));
        return true;
    }
    private IEnumerator PerformAction(float windup, System.Action hit, float recovery)
    {
        if (visual != null) visual.color = Color.Lerp(Definition.Tint, Color.white, 0.7f);
        yield return new WaitForSeconds(windup);
        if (enemy.IsAlive && HasTarget && Time.timeScale > 0) hit?.Invoke();
        if (visual != null) visual.color = Definition.Tint;
        yield return new WaitForSeconds(recovery);
        action = null;
    }
    public bool DealDamage(int damage, float range, int selfHealing)
    {
        if (!enemy.IsAlive || !HasTarget || damage <= 0 || !CanSeeTarget(range)) return false;
        if (Physics2D.GetIgnoreLayerCollision(gameObject.layer, Target.gameObject.layer)) return false;
        float before = Target.Health.currentHealth;
        Target.Health.TakeDamage(damage, body.position);
        bool hit = Target.Health.currentHealth < before;
        if (hit && selfHealing > 0) enemy.RestoreHealth(selfHealing);
        return hit;
    }
    private void OnCollisionEnter2D(Collision2D collision) { Contact(collision); }
    private void OnCollisionStay2D(Collision2D collision) { Contact(collision); }
    private void Contact(Collision2D collision)
    {
        var data = Definition;
        if (data == null || data.Attack != EnemyAttackKind.Contact || !enemy.IsAlive || !HasTarget || Time.timeScale <= 0 || IsBusy || Time.time < nextAttack) return;
        if (collision.collider != Target.Collider && collision.transform.root != Target.transform.root) return;
        nextAttack = Time.time + data.ContactInterval;
        DealDamage(data.Damage, Mathf.Max(data.AttackRange, shape.bounds.extents.magnitude + Target.Collider.bounds.extents.magnitude), data.HealingOnHit);
    }
    private void OnDrawGizmosSelected()
    {
        var component = GetComponent<Enemy>();
        if (component == null || component.Definition == null) return;
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, component.Definition.DetectionRange);
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, component.Definition.AttackRange);
    }
}
