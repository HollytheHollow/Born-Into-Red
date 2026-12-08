using UnityEngine;

[DisallowMultipleComponent]
public sealed class ActorSfxFeedback : MonoBehaviour
{
    [SerializeField, Min(0.1f)] private float stepDistance = 1.7f;
    [SerializeField, Min(0.01f)] private float groundProbeDistance = 0.15f;
    [SerializeField] private LayerMask groundLayers = 64;
    private Health health;
    private Enemy enemy;
    private PlayerMovement movement;
    private PlayerCombat combat;
    private DamageKnockback2D recoil;
    private Rigidbody2D body;
    private Collider2D shape;
    private Vector2 lastPosition;
    private float distanceWalked;
    private bool primed, wasGrounded;

    private void Awake()
    {
        health = GetComponent<Health>(); enemy = GetComponent<Enemy>();
        movement = GetComponent<PlayerMovement>(); combat = GetComponent<PlayerCombat>();
        recoil = GetComponent<DamageKnockback2D>(); body = GetComponent<Rigidbody2D>(); shape = GetComponent<Collider2D>();
    }
    private void OnEnable()
    {
        primed = false;
        if (health != null) { health.Damaged += OnPlayerHurt; health.Died += OnPlayerDeath; }
        if (enemy != null) { enemy.Damaged += OnEnemyHurt; enemy.Died += OnEnemyDeath; }
    }
    private void OnDisable()
    {
        primed = false;
        if (health != null) { health.Damaged -= OnPlayerHurt; health.Died -= OnPlayerDeath; }
        if (enemy != null) { enemy.Damaged -= OnEnemyHurt; enemy.Died -= OnEnemyDeath; }
    }
    private void Play(GameSfxCue cue, bool critical = false)
    {
        if (GameSfxController.Active != null) GameSfxController.Active.Play(cue, transform.position, false, gameObject.scene.handle, critical);
    }
    private void OnPlayerHurt() { if (!health.IsDead) Play(GameSfxCue.PlayerHurt); }
    private void OnPlayerDeath() { Play(GameSfxCue.PlayerDeath, true); }
    private void OnEnemyHurt() { if (enemy.IsAlive) Play(GameSfxCue.EnemyHurt); }
    private void OnEnemyDeath(Enemy victim) { Play(GameSfxCue.EnemyDeath); }

    private void FixedUpdate()
    {
        if (health == null || movement == null || body == null || shape == null) return;
        var sfx = GameSfxController.Active;
        if (sfx == null || sfx.GameplaySuppressed || health.IsDead || !movement.isActiveAndEnabled || !body.simulated)
        { primed = false; distanceWalked = 0f; return; }
        var bounds = shape.bounds;
        Vector2 origin = new Vector2(bounds.center.x, bounds.min.y + 0.03f);
        var ground = Physics2D.Raycast(origin, Vector2.down, groundProbeDistance + 0.03f, groundLayers);
        bool grounded = ground.collider != null && !ground.collider.isTrigger && ground.normal.y > 0.5f;
        Vector2 position = body.position;
        if (!primed || Vector2.Distance(position, lastPosition) > 2f)
        { primed = true; wasGrounded = grounded; lastPosition = position; distanceWalked = 0f; return; }
        bool movingAuthority = (recoil == null || !recoil.IsRecoiling) && (combat == null || !combat.IsBiteMovementLocked);
        if (grounded && !wasGrounded && movingAuthority) Play(GameSfxCue.Landing);
        if (grounded && movingAuthority && Mathf.Abs(body.linearVelocity.x) > 0.1f)
        {
            distanceWalked += Mathf.Abs(position.x - lastPosition.x);
            if (distanceWalked >= stepDistance)
            {
                distanceWalked = 0f;
                string name = ground.collider.name;
                Play(name.Contains("Rock") || name.Contains("Stone") ? GameSfxCue.FootstepRock : GameSfxCue.FootstepGrass);
            }
        }
        else distanceWalked = 0f;
        wasGrounded = grounded; lastPosition = position;
    }
}
