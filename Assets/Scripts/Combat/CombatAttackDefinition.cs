using UnityEngine;

public enum CombatAttackKind { Claws, Scythe, Longsword, Axe, Bite }

[CreateAssetMenu(menuName = "Born Into Red/Combat Attack")]
public class CombatAttackDefinition : ScriptableObject
{
    [SerializeField] private CombatAttackKind kind;
    [SerializeField, Min(0)] private int damage;
    [SerializeField, Min(0.01f)] private float animationDuration;
    [SerializeField, Min(0)] private float recoveryDelay;
    [SerializeField, Min(0)] private float creationCost;
    [Tooltip("For bite: extra HP added to the defeated enemy's normal kill-healing reward, capped at player maximum HP.")]
    [SerializeField, Min(0)] private float killHealing;

    [Header("Primary Hitbox (Sprite-Matched)")]
    [Tooltip("Legacy world-unit size retained for compatibility. Primary hitbox dimensions now come from the prefab's main sprite and its visual transforms, not this value.")]
    [SerializeField] private Vector2 hitboxSize = new Vector2(2f, 2f);
    [Tooltip("World-unit offset of the whole attack anchor from AttackPoint. Positive X is forward and mirrors with player facing; the fitted sprite center can have an additional visual offset.")]
    [SerializeField] private Vector2 hitboxOffset;
    [Header("Durability")]
    [Tooltip("Successful-hit attacks before breaking. Zero means unlimited. Claws and bite are always unlimited.")]
    [SerializeField, Min(0)] private int maxDurability;

    [Header("Attack Prefab")]
    [Tooltip("Weapon-specific visual and hit-area prefab. Primary attacks need a box; bite needs a circle.")]
    [SerializeField] private AttackPrefabInstance attackPrefab;
    public AttackPrefabInstance AttackPrefab => attackPrefab;
    public bool HasValidAttackPrefab => attackPrefab != null && attackPrefab.IsValidFor(kind);

    public CombatAttackKind Kind => kind;
    public int Damage => damage;
    public float AnimationDuration => animationDuration;
    public float RecoveryDelay => recoveryDelay;
    public float CreationCost => creationCost;
    public float KillHealing => killHealing;
    public float StartInterval => animationDuration + recoveryDelay;
    public Vector2 HitboxSize => new Vector2(ValidSize(hitboxSize.x), ValidSize(hitboxSize.y));
    public Vector2 HitboxOffset => new Vector2(ValidOffset(hitboxOffset.x), ValidOffset(hitboxOffset.y));
    public int MaxDurability => kind == CombatAttackKind.Claws || kind == CombatAttackKind.Bite ? 0 : Mathf.Max(0, maxDurability);
    public bool HasUnlimitedDurability => MaxDurability == 0;

    private static float ValidSize(float value) => float.IsNaN(value) || float.IsInfinity(value) ? 2f : Mathf.Max(0.01f, value);
    private static float ValidOffset(float value) => float.IsNaN(value) || float.IsInfinity(value) ? 0f : value;

    private void OnValidate()
    {
        damage = Mathf.Max(0, damage);
        animationDuration = Mathf.Max(0.01f, animationDuration);
        recoveryDelay = Mathf.Max(0, recoveryDelay);
        creationCost = Mathf.Max(0, creationCost);
        killHealing = Mathf.Max(0, killHealing);
        hitboxSize = HitboxSize;
        hitboxOffset = HitboxOffset;
        maxDurability = Mathf.Max(0, maxDurability);
    }
}
