using UnityEngine;

public enum EnemyMovementKind { Ground, Flying }
public enum EnemyAttackKind { Contact, Scratch, Bite }
public enum EnemyRank { Normal, Elite, Boss }

[CreateAssetMenu(menuName = "Born Into Red/Enemy Definition")]
public class EnemyDefinition : ScriptableObject
{
    [Header("Spreadsheet Stats")]
    [SerializeField] private string enemyName;
    [SerializeField] private EnemyRank rank;
    [SerializeField, Min(1)] private int maxHealth = 15;
    [SerializeField, Min(0)] private int damage = 5;
    [SerializeField, Min(0)] private int killHealing = 2;
    [SerializeField, Min(0)] private int healingOnHit;
    [SerializeField, Min(0)] private float difficultyPoints = 1;
    [Header("Behavior")]
    [SerializeField] private EnemyMovementKind movement;
    [SerializeField] private EnemyAttackKind attack;
    [SerializeField, Min(0.1f)] private float moveSpeed = 2;
    [SerializeField, Min(0.1f)] private float detectionRange = 6;
    [SerializeField, Min(0.1f)] private float patrolDistance = 3;
    [SerializeField, Min(0.1f)] private float attackRange = 1.2f;
    [SerializeField, Min(0.05f)] private float attackWindup = 0.35f;
    [SerializeField, Min(0.05f)] private float attackRecovery = 0.8f;
    [SerializeField, Min(0.05f)] private float contactInterval = 0.8f;
    [Header("Prototype Appearance")]
    [SerializeField] private Color tint = Color.gray;
    public string EnemyName => enemyName;
    public EnemyRank Rank => rank;
    public int MaxHealth => maxHealth;
    public int Damage => damage;
    public int KillHealing => killHealing;
    public int HealingOnHit => healingOnHit;
    public float DifficultyPoints => difficultyPoints;
    public EnemyMovementKind Movement => movement;
    public EnemyAttackKind Attack => attack;
    public float MoveSpeed => moveSpeed;
    public float DetectionRange => detectionRange;
    public float PatrolDistance => patrolDistance;
    public float AttackRange => attackRange;
    public float AttackWindup => attackWindup;
    public float AttackRecovery => attackRecovery;
    public float ContactInterval => contactInterval;
    public Color Tint => tint;
}
