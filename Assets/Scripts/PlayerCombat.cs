using UnityEngine;
using System.Collections;
using System.Collections.Generic;

[RequireComponent(typeof(Health), typeof(PlayerWeaponSystem))]
public class PlayerCombat : MonoBehaviour
{
    public Animator animator;
    [Header("References")]
    public Transform attackPoint;
    public LayerMask enemyLayers;
    [SerializeField] private CombatAttackDefinition bite;
    [SerializeField] private AnimationClip attackClip;
    [Header("Combat Settings")]
    public float attackRange = 0.5f;
    [Header("Debug")]
    [Tooltip("Show the equipped weapon hitbox (red) and bite range (cyan). Enable Gizmos in Scene or Game view to see them.")]
    [SerializeField] private bool showHitboxes;
    private Health health;
    private PlayerWeaponSystem weapons;
    private UnityEngine.InputSystem.InputAction primaryAction;
    private UnityEngine.InputSystem.InputAction biteAction;
    private Coroutine attackRoutine;
    private AttackPrefabInstance activeAttackPrefab;
    private SpriteRenderer restingWeaponVisual;
    private CombatAttackDefinition restingWeaponDefinition;
    private SpriteRenderer spriteRenderer;
    public AttackPrefabInstance ActiveAttackPrefab => activeAttackPrefab;
    private Enemy lockedTarget;
    private float nextPrimaryTime;
    private float nextBiteTime;
    private static readonly int AttackState = Animator.StringToHash("Base Layer.Attack");
    private static readonly int AttackSpeed = Animator.StringToHash("AttackSpeed");
    [Header("Bite Lunge (World Units)")]
    [SerializeField, Min(0.01f)] private float biteSelectionRange = 2.5f;
    [SerializeField, Min(0.01f)] private float biteLungeDistance = 2.5f;
    [SerializeField, Min(0.001f)] private float biteContactSkin = 0.04f;
    private Rigidbody2D biteBody;
    private BoxCollider2D biteCollider;
    private Collider2D biteTargetCollider;
    private DamageKnockback2D biteRecoil;
    private bool biteActionActive;
    private bool biteTravelling;
    private float biteOriginalGravity;
    private float biteTravelRemaining;
    private float biteTravelSpeed;
    private float biteFinishTime;
    private readonly List<RaycastHit2D> biteCastHits = new List<RaycastHit2D>();
    public bool IsBiteMovementLocked => biteActionActive;

    private readonly HashSet<Enemy> hitEnemies = new HashSet<Enemy>();
    public bool IsAttacking => weapons != null && weapons.AttackInProgress;
    public Enemy LockedTarget => lockedTarget;

    void Awake()
    {
        animator = GetComponent<Animator>();
        spriteRenderer = GetComponent<SpriteRenderer>();
        health = GetComponent<Health>();
        weapons = GetComponent<PlayerWeaponSystem>();
        biteBody = GetComponent<Rigidbody2D>();
        biteCollider = GetComponent<BoxCollider2D>();
        biteRecoil = GetComponent<DamageKnockback2D>();
        primaryAction = new UnityEngine.InputSystem.InputAction("PrimaryAttack", UnityEngine.InputSystem.InputActionType.Button, "<Keyboard>/z");
        biteAction = new UnityEngine.InputSystem.InputAction("Bite", UnityEngine.InputSystem.InputActionType.Button, "<Keyboard>/x");
        primaryAction.performed += OnPrimary;
        biteAction.performed += OnBite;
    }

    void OnEnable()
    {
        primaryAction.Enable(); biteAction.Enable();
        health.Damaged += CancelAttack;
        weapons.WeaponChanged += OnWeaponChanged;
    }

    void OnDisable()
    {
        primaryAction.Disable(); biteAction.Disable();
        health.Damaged -= CancelAttack;
        weapons.WeaponChanged -= OnWeaponChanged;
        CancelAttack();
        ClearRestingWeapon();
    }

    void OnDestroy()
    {
        ClearAttackPrefab();
        ClearRestingWeapon();
        primaryAction.performed -= OnPrimary; biteAction.performed -= OnBite;
        primaryAction.Dispose(); biteAction.Dispose();
    }

    private void OnWeaponChanged(CombatAttackDefinition definition) { RefreshRestingWeapon(); }

    private void ClearRestingWeapon()
    {
        if (restingWeaponVisual != null)
        {
            restingWeaponVisual.gameObject.SetActive(false);
            Destroy(restingWeaponVisual.gameObject);
        }
        restingWeaponVisual = null;
        restingWeaponDefinition = null;
    }

    private void RefreshRestingWeapon()
    {
        var definition = weapons.CurrentAttack;
        bool summoned = definition != null && (definition.Kind == CombatAttackKind.Scythe ||
            definition.Kind == CombatAttackKind.Longsword || definition.Kind == CombatAttackKind.Axe);
        if (!isActiveAndEnabled || health.IsDead || !summoned || attackPoint == null || spriteRenderer == null)
        {
            ClearRestingWeapon();
            return;
        }
        if (restingWeaponDefinition != definition)
        {
            ClearRestingWeapon();
            if (definition.AttackPrefab == null) return;
            restingWeaponVisual = definition.AttackPrefab.CreateRestingVisual(spriteRenderer);
            if (restingWeaponVisual == null) return;
            restingWeaponDefinition = definition;
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(restingWeaponVisual.gameObject, gameObject.scene);
        }
        if (restingWeaponVisual == null) return;
        restingWeaponVisual.enabled = !IsAttacking && activeAttackPrefab == null && spriteRenderer.enabled;
        restingWeaponDefinition.AttackPrefab.UpdateRestingVisual(restingWeaponVisual, attackPoint.position,
            transform.lossyScale.x < 0f ? -1 : 1);
    }

    private void LateUpdate() { RefreshRestingWeapon(); }

    private void PlayAttackSound(CombatAttackKind kind)
    {
        GameSfxCue cue;
        switch (kind)
        {
            case CombatAttackKind.Scythe: cue = GameSfxCue.Scythe; break;
            case CombatAttackKind.Longsword: cue = GameSfxCue.Sword; break;
            case CombatAttackKind.Axe: cue = GameSfxCue.Axe; break;
            case CombatAttackKind.Bite: cue = GameSfxCue.BiteLunge; break;
            default: cue = GameSfxCue.Claws; break;
        }
        if (GameSfxController.Active != null) GameSfxController.Active.Play(cue, attackPoint.position, false, gameObject.scene.handle);
    }

    private void OnPrimary(UnityEngine.InputSystem.InputAction.CallbackContext context) { TryPrimaryAttack(); }
    private void OnBite(UnityEngine.InputSystem.InputAction.CallbackContext context) { TryBite(); }
    private bool CanAttack => isActiveAndEnabled && !health.IsDead && Time.timeScale > 0 && !IsAttacking && attackPoint != null;

    public bool TryPrimaryAttack()
    {
        var definition = weapons.CurrentAttack;
        if (!CanAttack || definition == null || Time.time < nextPrimaryTime) return false;
        if (!HasAttackPrefab(definition)) return false;
        SpawnAttackPrefab(definition);
        nextPrimaryTime = Time.time + definition.StartInterval;
        BeginAnimation(definition);
        PlayAttackSound(definition.Kind);
        activeAttackPrefab.CollectTargets(hitEnemies);
        bool damagedEnemy = false;
        foreach (var enemy in hitEnemies)
        {
            if (enemy != null && enemy.IsAlive)
            {
                int healthBefore = enemy.CurrentHealth;
                int reward = enemy.Definition != null ? enemy.Definition.KillHealing : 0;
                if (enemy.TakeDamage(definition.Damage, attackPoint.position)) health.RestoreHealth(reward);
                if (enemy.CurrentHealth < healthBefore) damagedEnemy = true;
            }
        }
        if (damagedEnemy)
        {
            if (GameSfxController.Active != null) GameSfxController.Active.Play(GameSfxCue.Impact, attackPoint.position, false, gameObject.scene.handle);
            weapons.ConsumeSuccessfulHit(definition);
        }
        attackRoutine = StartCoroutine(FinishAnimation(definition, false));
        return true;
    }

    public bool TryBite()
    {
        if (!CanAttack || bite == null || Time.time < nextBiteTime) return false;
        if (!HasAttackPrefab(bite)) return false;
        var body = GetComponent<Rigidbody2D>();
        var playerShape = GetComponent<BoxCollider2D>();
        if (body == null || !body.simulated || body.bodyType != RigidbodyType2D.Dynamic || playerShape == null) return false;
        Enemy nearest = null;
        float distance = float.PositiveInfinity;
        foreach (var collider in AttackPrefabInstance.QueryColliders(bite, attackPoint.position,
            transform.lossyScale.x < 0f ? -1 : 1, enemyLayers, biteSelectionRange))
        {
            var enemy = collider.GetComponentInParent<Enemy>();
            if (enemy == null || !enemy.IsAlive || !BiteTargetVisible(enemy)) continue;
            float candidate = ((Vector2)attackPoint.position - collider.ClosestPoint(attackPoint.position)).sqrMagnitude;
            if (candidate < distance || (Mathf.Approximately(candidate, distance) && nearest != null &&
                string.CompareOrdinal(enemy.GetEntityId().ToString(), nearest.GetEntityId().ToString()) < 0))
            { nearest = enemy; distance = candidate; }
        }
        if (nearest == null) { weapons.Report("No visible living enemy in bite range"); return false; }
        var scale = transform.localScale;
        if (!Mathf.Approximately(nearest.transform.position.x, transform.position.x))
            scale.x = Mathf.Abs(scale.x) * (nearest.transform.position.x < transform.position.x ? -1f : 1f);
        transform.localScale = scale;
        SpawnAttackPrefab(bite);
        lockedTarget = nearest;
        nextBiteTime = Time.time + bite.StartInterval;
        weapons.AttackInProgress = true;
        StartBiteMovement();
        PlayAttackSound(CombatAttackKind.Bite);
        attackRoutine = StartCoroutine(FinishBite(bite));
        return true;
    }

    private IEnumerator FinishBite(CombatAttackDefinition definition)
    {
        float finish = Time.time + definition.AnimationDuration;
        while (Time.time < finish)
        {
            if (health.IsDead || Time.timeScale <= 0f || lockedTarget == null || !lockedTarget.IsAlive || activeAttackPrefab == null)
            { CancelAttack(); yield break; }
            yield return null;
        }
        if (!health.IsDead && Time.timeScale > 0f && lockedTarget != null && lockedTarget.IsAlive && TargetStillInRange())
        {
            float reward = (lockedTarget.Definition != null ? lockedTarget.Definition.KillHealing : 0f) + definition.KillHealing;
            int healthBefore = lockedTarget.CurrentHealth;
            if (lockedTarget.TakeDamage(definition.Damage, attackPoint.position)) health.RestoreHealth(reward);
            if (lockedTarget.CurrentHealth < healthBefore && GameSfxController.Active != null)
                GameSfxController.Active.Play(GameSfxCue.BiteHit, attackPoint.position, false, gameObject.scene.handle);
        }
        EndBiteMovement();
        ClearAttackPrefab();
        lockedTarget = null;
        weapons.AttackInProgress = false;
        attackRoutine = null;
    }

    private bool HasAttackPrefab(CombatAttackDefinition definition)
    {
        if (definition != null && definition.HasValidAttackPrefab && animator != null && attackClip != null && spriteRenderer != null) return true;
        weapons.Report("Attack prefab or animation is not configured");
        return false;
    }

    private void SpawnAttackPrefab(CombatAttackDefinition definition)
    {
        if (restingWeaponVisual != null) restingWeaponVisual.enabled = false;
        activeAttackPrefab = Instantiate(definition.AttackPrefab, attackPoint.position, Quaternion.identity);
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(activeAttackPrefab.gameObject, gameObject.scene);
        activeAttackPrefab.Initialize(this, attackPoint, definition, transform.lossyScale.x < 0f ? -1 : 1,
            enemyLayers, attackRange, spriteRenderer.sortingLayerID, spriteRenderer.sortingOrder);
    }

    private void ClearAttackPrefab()
    {
        if (activeAttackPrefab != null) activeAttackPrefab.Cancel();
        activeAttackPrefab = null;
    }

    void Update()
    {
        if (IsAttacking && Time.timeScale <= 0f) CancelAttack();
    }

    private void OnValidate()
    {
        if (float.IsNaN(biteSelectionRange) || float.IsInfinity(biteSelectionRange)) biteSelectionRange = 2.5f;
        if (float.IsNaN(biteLungeDistance) || float.IsInfinity(biteLungeDistance)) biteLungeDistance = 2.5f;
        if (float.IsNaN(biteContactSkin) || float.IsInfinity(biteContactSkin)) biteContactSkin = 0.04f;
        biteSelectionRange = Mathf.Max(0.01f, biteSelectionRange);
        biteLungeDistance = Mathf.Max(0.01f, biteLungeDistance);
        biteContactSkin = Mathf.Clamp(biteContactSkin, 0.001f, 0.1f);
    }

    private void BeginAnimation(CombatAttackDefinition definition)
    {
        weapons.AttackInProgress = true;
        animator.SetFloat(AttackSpeed, attackClip.length / definition.AnimationDuration);
        animator.ResetTrigger("Attack");
        animator.Play(AttackState, 0, 0f);
        animator.Update(0f);
    }

    private IEnumerator FinishAnimation(CombatAttackDefinition definition, bool isBite)
    {
        float finish = Time.time + definition.AnimationDuration;
        while (Time.time < finish)
        {
            if (health.IsDead || (animator.GetCurrentAnimatorStateInfo(0).fullPathHash != AttackState && Time.time < finish - Time.deltaTime))
            { ClearAttackPrefab(); lockedTarget = null; weapons.AttackInProgress = false; attackRoutine = null; yield break; }
            yield return null;
        }
        if (isBite && !health.IsDead && Time.timeScale > 0 && lockedTarget != null && lockedTarget.IsAlive && TargetStillInRange())
        {
            float reward = (lockedTarget.Definition != null ? lockedTarget.Definition.KillHealing : 0f) + definition.KillHealing;
            int healthBefore = lockedTarget.CurrentHealth;
            if (lockedTarget.TakeDamage(definition.Damage, attackPoint.position)) health.RestoreHealth(reward);
            if (lockedTarget.CurrentHealth < healthBefore && GameSfxController.Active != null)
                GameSfxController.Active.Play(GameSfxCue.BiteHit, attackPoint.position, false, gameObject.scene.handle);
        }
        EndBiteMovement();
        ClearAttackPrefab();
        lockedTarget = null;
        weapons.AttackInProgress = false;
        attackRoutine = null;
    }

    private bool BiteTargetVisible(Enemy enemy)
    {
        if (enemy == null || attackPoint == null) return false;
        var shape = enemy.GetComponent<Collider2D>();
        if (shape == null || !shape.enabled) return false;
        Vector2 origin = biteCollider != null ? (Vector2)biteCollider.bounds.center : (Vector2)transform.position;
        foreach (var hit in Physics2D.LinecastAll(origin, shape.ClosestPoint(origin)))
        {
            var collider = hit.collider;
            if (collider == null || collider.isTrigger || collider.transform == transform || collider.transform.IsChildOf(transform) ||
                collider.GetComponentInParent<Enemy>() == enemy) continue;
            return false;
        }
        return true;
    }

    private void StartBiteMovement()
    {
        biteBody = GetComponent<Rigidbody2D>();
        biteCollider = GetComponent<BoxCollider2D>();
        biteRecoil = GetComponent<DamageKnockback2D>();
        biteTargetCollider = lockedTarget.GetComponent<Collider2D>();
        biteActionActive = true;
        biteTravelling = true;
        biteOriginalGravity = biteBody.gravityScale;
        biteTravelRemaining = Mathf.Max(0.01f, biteLungeDistance);
        biteTravelSpeed = biteTravelRemaining / bite.AnimationDuration;
        biteFinishTime = Time.time + bite.AnimationDuration;
        biteBody.gravityScale = 0f;
        biteBody.linearVelocity = Vector2.zero;
    }

    private void StopBiteTravel()
    {
        if (!biteTravelling) return;
        biteTravelling = false;
        if (biteBody == null) return;
        biteBody.gravityScale = biteOriginalGravity;
        if (biteRecoil == null || !biteRecoil.IsRecoiling) biteBody.linearVelocity = Vector2.zero;
    }

    private void EndBiteMovement()
    {
        if (!biteActionActive) return;
        bool travelling = biteTravelling;
        StopBiteTravel();
        if (!travelling && biteBody != null && (biteRecoil == null || !biteRecoil.IsRecoiling))
            biteBody.linearVelocity = new Vector2(0f, biteBody.linearVelocity.y);
        biteActionActive = false;
    }

    private float BiteClearDistance(Vector2 direction, float distance, out bool floorBlocked)
    {
        floorBlocked = false;
        var filter = new ContactFilter2D();
        filter.useTriggers = false;
        filter.SetLayerMask(Physics2D.GetLayerCollisionMask(gameObject.layer));
        biteCastHits.Clear();
        biteCollider.Cast(direction, filter, biteCastHits, distance + biteContactSkin);
        float clear = distance;
        foreach (var hit in biteCastHits)
        {
            if (hit.collider == null || hit.collider.transform == transform || hit.collider.transform.IsChildOf(transform) ||
                Vector2.Dot(direction, hit.normal) >= -0.001f) continue;
            if (hit.normal.y > 0.5f && direction.y < 0f) floorBlocked = true;
            clear = Mathf.Min(clear, Mathf.Max(0f, hit.distance - biteContactSkin));
        }
        return clear;
    }

    private void FixedUpdate()
    {
        if (!biteActionActive) return;
        if (health.IsDead || Time.timeScale <= 0f || lockedTarget == null || !lockedTarget.IsAlive || activeAttackPrefab == null ||
            biteBody == null || !biteBody.simulated)
        { CancelAttack(); return; }
        if (!biteTravelling)
        {
            if (biteRecoil == null || !biteRecoil.IsRecoiling) biteBody.linearVelocity = new Vector2(0f, biteBody.linearVelocity.y);
            return;
        }
        if (Time.time >= biteFinishTime || biteTravelRemaining <= biteContactSkin)
        { StopBiteTravel(); return; }
        if (biteTargetCollider == null || !biteTargetCollider.enabled) { CancelAttack(); return; }
        Vector2 delta = (Vector2)biteTargetCollider.bounds.center - (Vector2)biteCollider.bounds.center;
        if (delta.sqrMagnitude < biteContactSkin * biteContactSkin) { StopBiteTravel(); return; }
        Vector2 direction = delta.normalized;
        float distance = Mathf.Min(biteTravelSpeed * Time.fixedDeltaTime, biteTravelRemaining, delta.magnitude);
        float clear = BiteClearDistance(direction, distance, out bool floorBlocked);
        // A grounded player can close horizontally to a shorter enemy without trying to tunnel into the floor.
        if (floorBlocked && clear < distance && Mathf.Abs(direction.x) > 0.01f)
        {
            direction = Vector2.right * Mathf.Sign(direction.x);
            clear = BiteClearDistance(direction, distance, out _);
        }
        if (clear <= 0.001f) { StopBiteTravel(); return; }
        biteBody.linearVelocity = direction * (clear / Time.fixedDeltaTime);
        biteTravelRemaining -= clear;
    }

    private bool TargetStillInRange()
    {
        return activeAttackPrefab != null && activeAttackPrefab.ContainsTarget(lockedTarget) && BiteTargetVisible(lockedTarget);
    }

    private void CancelAttack()
    {
        EndBiteMovement();
        if (attackRoutine != null) StopCoroutine(attackRoutine);
        ClearAttackPrefab();
        attackRoutine = null;
        lockedTarget = null;
        weapons.AttackInProgress = false;
        if (animator != null && !health.IsDead && animator.GetCurrentAnimatorStateInfo(0).fullPathHash == AttackState)
            animator.Play("Base Layer.Idle", 0, 0f);
    }

    public Bounds GetPrimaryHitbox(CombatAttackDefinition definition)
    {
        if (definition == null || attackPoint == null) return new Bounds();
        return AttackPrefabInstance.CalculatePrimaryHitbox(definition, attackPoint.position, transform.lossyScale.x < 0f ? -1 : 1);
    }

    private void OnDrawGizmos()
    {
        if (!showHitboxes || attackPoint == null) return;
        var equipment = weapons != null ? weapons : GetComponent<PlayerWeaponSystem>();
        var definition = equipment != null ? equipment.CurrentAttack : null;
        Gizmos.color = Color.red;
        if (activeAttackPrefab != null && activeAttackPrefab.IsInitialized && activeAttackPrefab.Style != CombatAttackKind.Bite)
        {
            if (activeAttackPrefab.TryGetPrimaryHitbox(out var center, out var size, out var angle))
                AttackPrefabInstance.DrawPrimaryHitbox(center, size, angle);
        }
        else if (definition != null && AttackPrefabInstance.TryCalculatePrimaryHitbox(definition, attackPoint.position,
            transform.lossyScale.x < 0f ? -1 : 1, 0f, out var center, out var size, out var angle))
        {
            AttackPrefabInstance.DrawPrimaryHitbox(center, size, angle);
        }
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(attackPoint.position, attackRange);
        Gizmos.color = new Color(0f, 0.5f, 1f, 0.5f);
        Gizmos.DrawWireSphere(attackPoint.position, biteSelectionRange);
    }
}

