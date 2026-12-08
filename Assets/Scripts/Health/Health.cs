using UnityEngine;
using System.Collections;

public class Health : MonoBehaviour
{
    [Header("Health")]
    [SerializeField] private float startingHealth = 100; 
    public float currentHealth { get; private set; }
    public float MaxHealth => startingHealth;
    public bool IsDead => dead || currentHealth <= 0;
    internal bool HazardRecoveryProtected { get; set; }
    public event System.Action Damaged;

    public bool TrySpendHealth(float cost)
    {
        if (IsDead || !isActiveAndEnabled || Time.timeScale <= 0 ||
            float.IsNaN(cost) || float.IsInfinity(cost) || cost < 0 || currentHealth - cost < 1f)
            return false;
        currentHealth -= cost;
        return true;
    }

    public void RestoreHealth(float amount)
    {
        if (IsDead || !isActiveAndEnabled || Time.timeScale <= 0 ||
            float.IsNaN(amount) || float.IsInfinity(amount) || amount <= 0) return;
        float before = currentHealth;
        currentHealth = Mathf.Min(startingHealth, currentHealth + amount);
        if (currentHealth > before && GameSfxController.Active != null)
            GameSfxController.Active.Play(GameSfxCue.Heal, transform.position, false, gameObject.scene.handle);
    }

    private Animator anim;
    private bool dead;

    [Header("iFrames")]
    [SerializeField] private float iFramesDuration;
    [SerializeField] private int numberOfFlashes;
    private SpriteRenderer spriteRend;
    [Header("Knockback")]
    [Tooltip("Horizontal damage impulse. Movement yields briefly through DamageKnockback2D.")]
    [SerializeField, Min(0f)] private float knockbackForce = 5f;
    private DamageKnockback2D knockback;
    private void Awake()
    {
        currentHealth = startingHealth;
        anim = GetComponent<Animator>();
        spriteRend = GetComponent<SpriteRenderer>();
        baselineTint = spriteRend != null ? spriteRend.color : Color.white;
        knockback = GetComponent<DamageKnockback2D>();
    }

    public void TakeDamage(float damage) => TakeDamage(damage, transform.position);

    public void TakeDamage(float damage, Vector2 attackerPosition)
    {
        if (HazardRecoveryProtected || IsDead || damage <= 0 || float.IsNaN(damage) || float.IsInfinity(damage)) return;
currentHealth = Mathf.Clamp(currentHealth - damage, 0, startingHealth);
        Damaged?.Invoke();
        if (knockback != null) knockback.Apply(attackerPosition, knockbackForce);

        if (currentHealth > 0)
        {
            anim.SetTrigger("Hurt");
            StartCoroutine(Invunerability());
        }
        else if (!dead)
        {
            anim.SetTrigger("Die");
            dead = true;
            movementWasEnabled = GetComponent<PlayerMovement>().enabled;
            GetComponent<PlayerMovement>().enabled = false;
            Died?.Invoke();
        }
    }

    public event System.Action Died;
    private bool movementWasEnabled;
    private bool ownsCollisionIgnore;
    private bool previousCollisionIgnore;
    private Color baselineTint;
    public bool MovementWasEnabledBeforeDeath => movementWasEnabled;

    internal void Revive()
    {
        StopAllCoroutines();
        RestoreCollisionPolicy();
        HazardRecoveryProtected = false;
        dead = false;
        currentHealth = startingHealth;
        if (spriteRend != null) spriteRend.color = baselineTint;
        if (knockback != null) knockback.ClearRecoil();
        if (anim != null)
        {
            anim.ResetTrigger("Die");
            anim.ResetTrigger("Hurt");
            anim.ResetTrigger("Jump");
            anim.ResetTrigger("Attack");
            anim.SetBool("Running", false);
            anim.Play("Idle", 0, 0f);
        }
    }

    private void RestoreCollisionPolicy()
    {
        if (!ownsCollisionIgnore) return;
        Physics2D.IgnoreLayerCollision(7, 8, previousCollisionIgnore);
        ownsCollisionIgnore = false;
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        RestoreCollisionPolicy();
        if (spriteRend != null) spriteRend.color = baselineTint;
    }

    private IEnumerator Invunerability()
    {
        if (!ownsCollisionIgnore)
        {
            previousCollisionIgnore = Physics2D.GetIgnoreLayerCollision(7, 8);
            ownsCollisionIgnore = true;
        }
        Physics2D.IgnoreLayerCollision(7,8,true);
        for (int i = 0; i < numberOfFlashes; i++)
        {
            spriteRend.color = new Color(1, 0, 0);
            yield return new WaitForSeconds(iFramesDuration / (numberOfFlashes * 2));
            spriteRend.color = baselineTint;
            yield return new WaitForSeconds(iFramesDuration / (numberOfFlashes * 2));
        }
        RestoreCollisionPolicy();
    }

}
