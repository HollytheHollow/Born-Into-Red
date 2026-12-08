using UnityEngine;
using System.Collections;

[RequireComponent(typeof(Rigidbody2D), typeof(DamageKnockback2D))]
public class Enemy : MonoBehaviour
{
    [SerializeField] private int maxHealth;
    [SerializeField] private EnemyDefinition definition;
    private int currentHealth;
    private bool dead;
    public int CurrentHealth => currentHealth;
    public int MaxHealth => definition != null ? definition.MaxHealth : maxHealth;
    public EnemyDefinition Definition => definition;
    public bool IsAlive => !dead && currentHealth > 0 && isActiveAndEnabled;
    public event System.Action Damaged;
    public event System.Action<Enemy> Died;

    public void RestoreHealth(int amount)
    {
        if (!IsAlive || amount <= 0 || Time.timeScale <= 0) return;
        currentHealth = Mathf.Min(MaxHealth, currentHealth + amount);
    }

    [Header("Knockback Settings")]
    [SerializeField, Min(0f)] private float knockbackForce = 10f;
    [Header("Hit Flash")]
    [SerializeField, Min(0.01f)] private float hitFlashDuration = 0.12f;
    [SerializeField, Range(0f, 1f)] private float hitFlashStrength = 0.35f;
    private DamageKnockback2D knockback;
    private SpriteRenderer visual;
    private Color normalTint;
    private Coroutine flashRoutine;
    public bool IsFlashing => flashRoutine != null;

    void Awake()
    {
        currentHealth = MaxHealth;
        knockback = GetComponent<DamageKnockback2D>();
        visual = GetComponent<SpriteRenderer>();
    }

    public bool TakeDamage(int damage, Vector2 attackerPosition)
    {
        if (!IsAlive || damage <= 0) return false;
        currentHealth = Mathf.Max(0, currentHealth - damage);
        if (knockback != null) knockback.Apply(attackerPosition, knockbackForce,
            Definition != null && Definition.Movement == EnemyMovementKind.Flying);
        Damaged?.Invoke();
        if (currentHealth > 0)
        {
            StartHitFlash();
            return false;
        }
        dead = true;
        Died?.Invoke(this);
        Die();
        return true;
    }

    private void StartHitFlash()
    {
        if (visual == null || Time.timeScale <= 0f || hitFlashStrength <= 0f) return;
        if (flashRoutine != null) StopCoroutine(flashRoutine);
        else normalTint = Definition != null ? Definition.Tint : visual.color;
        flashRoutine = StartCoroutine(HitFlash());
    }

    private IEnumerator HitFlash()
    {
        Color red = new Color(1f, 0f, 0f, normalTint.a);
        float duration = float.IsNaN(hitFlashDuration) || float.IsInfinity(hitFlashDuration) ? 0.12f : Mathf.Max(0.01f, hitFlashDuration);
        float strength = float.IsNaN(hitFlashStrength) || float.IsInfinity(hitFlashStrength) ? 0.35f : Mathf.Clamp01(hitFlashStrength);
        visual.color = Color.Lerp(normalTint, red, strength);
        yield return new WaitForSeconds(duration);
        if (visual != null) visual.color = normalTint;
        flashRoutine = null;
    }

    private void OnDisable()
    {
        if (flashRoutine == null) return;
        StopCoroutine(flashRoutine);
        flashRoutine = null;
        if (visual != null) visual.color = normalTint;
    }

    void Die()
    {
        Destroy(gameObject);
    }
}
