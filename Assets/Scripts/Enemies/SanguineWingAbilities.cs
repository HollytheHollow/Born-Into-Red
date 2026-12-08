using UnityEngine;
using System.Collections.Generic;

[RequireComponent(typeof(Enemy), typeof(EnemyBrain))]
public class SanguineWingAbilities : MonoBehaviour
{
    [Header("Summons")]
    [SerializeField] private GameObject feralBatPrefab;
    [SerializeField] private GameObject giantBatPrefab;
    [SerializeField, Min(1)] private int feralBatCount = 4;
    [SerializeField, Min(0.1f)] private float summonCooldown = 12f;
    [SerializeField, Min(0.05f)] private float summonWindup = 1f;
    [SerializeField, Min(0.1f)] private float summonSpacing = 1.5f;
    [Header("Blood Spray")]
    [SerializeField, Min(1)] private int sprayDamage = 12;
    [SerializeField, Min(0.1f)] private float sprayRadius = 2f;
    [SerializeField, Min(0.1f)] private float sprayCooldown = 5f;
    [SerializeField, Min(0.05f)] private float sprayWindup = 0.8f;
    [SerializeField, Min(0.05f)] private float recovery = 1f;
    [SerializeField] private LineRenderer areaIndicator;
    [SerializeField] private LayerMask terrainLayers;
    private Enemy enemy;
    private EnemyBrain brain;
    private readonly List<Enemy> summons = new List<Enemy>();
    private float nextSummon;
    private float nextSpray;
    private Vector2 sprayCenter;
    public int ActiveSummons => summons.Count;

    private void Awake()
    {
        enemy = GetComponent<Enemy>();
        brain = GetComponent<EnemyBrain>();
        if (areaIndicator != null) areaIndicator.enabled = false;
    }
    private void OnEnable() { enemy.Died += OnBossDied; enemy.Damaged += HideIndicator; }
    private void OnDisable()
    {
        enemy.Died -= OnBossDied;
        enemy.Damaged -= HideIndicator;
        HideIndicator();
    }
    private void OnDestroy() { ClearSummons(); }
    private void HideIndicator() { if (areaIndicator != null) areaIndicator.enabled = false; }
    private void Update()
    {
        if (!enemy.IsAlive || Time.timeScale <= 0 || brain.IsBusy || !brain.CanSeeTarget(enemy.Definition.DetectionRange)) return;
        if (Time.time >= nextSummon && summons.Count == 0 && TrySummon()) return;
        if (Time.time >= nextSpray) TryBloodSpray();
    }
    public bool TrySummon()
    {
        if (!isActiveAndEnabled || !enemy.IsAlive || Time.timeScale <= 0 || summons.Count != 0 || Time.time < nextSummon || feralBatPrefab == null || giantBatPrefab == null) return false;
        if (!brain.TryBeginAction(summonWindup, SpawnWave, recovery)) return false;
        nextSummon = Time.time + summonCooldown;
        return true;
    }
    private void SpawnWave()
    {
        bool feralWave = Random.Range(0, 2) == 0;
        var prefab = feralWave ? feralBatPrefab : giantBatPrefab;
        int count = feralWave ? feralBatCount : 1;
        var prefabCollider = prefab.GetComponent<BoxCollider2D>();
        Vector2 size = prefabCollider != null ? Vector2.Scale(prefabCollider.size, prefab.transform.localScale) : Vector2.one;
        for (int i = 0; i < count; i++)
        {
            Vector2 position = (Vector2)transform.position + new Vector2((i - (count - 1) * 0.5f) * summonSpacing, summonSpacing);
            bool space = false;
            for (int probe = 0; probe < 12; probe++)
            {
                if (!Physics2D.OverlapBox(position, size, 0, terrainLayers)) { space = true; break; }
                position.y += summonSpacing;
            }
            if (!space) continue;
            var instance = Instantiate(prefab, position, Quaternion.identity, transform.parent);
            instance.name = prefab.name + " (Summoned)";
            var spawned = instance.GetComponent<Enemy>();
            if (spawned != null) { summons.Add(spawned); spawned.Died += OnSummonDied; }
            instance.GetComponent<EnemyBrain>().Wake();
        }
    }
    private void OnSummonDied(Enemy summon)
    {
        summon.Died -= OnSummonDied;
        summons.Remove(summon);
    }
    public bool TryBloodSpray()
    {
        if (!isActiveAndEnabled || !enemy.IsAlive || Time.timeScale <= 0 || Time.time < nextSpray || brain.Target == null || !brain.Target.IsAvailable) return false;
        sprayCenter = brain.Target.Position;
        if (!brain.TryBeginAction(sprayWindup, ResolveSpray, recovery)) return false;
        nextSpray = Time.time + sprayCooldown;
        if (areaIndicator != null)
        {
            areaIndicator.positionCount = 32;
            for (int i = 0; i < 32; i++)
            {
                float angle = i * Mathf.PI * 2f / 32;
                areaIndicator.SetPosition(i, new Vector3(sprayCenter.x + Mathf.Cos(angle) * sprayRadius, sprayCenter.y + Mathf.Sin(angle) * sprayRadius, 0));
            }
            areaIndicator.enabled = true;
        }
        return true;
    }
    private void ResolveSpray()
    {
        HideIndicator();
        var target = brain.Target;
        if (target == null || !target.IsAvailable || Physics2D.GetIgnoreLayerCollision(gameObject.layer, target.gameObject.layer)) return;
        if (Vector2.Distance(sprayCenter, target.Collider.ClosestPoint(sprayCenter)) > sprayRadius) return;
        if (Physics2D.Linecast(sprayCenter, target.Position, terrainLayers)) return;
        // One hit per cast, no collision/stay damage and no lifesteal from blood spray.
        target.Health.TakeDamage(sprayDamage, transform.position);
    }
    private void OnBossDied(Enemy boss) { HideIndicator(); ClearSummons(); }
    private void ClearSummons()
    {
        foreach (var summon in summons)
        {
            if (summon == null) continue;
            summon.Died -= OnSummonDied;
            Destroy(summon.gameObject);
        }
        summons.Clear();
    }
}
