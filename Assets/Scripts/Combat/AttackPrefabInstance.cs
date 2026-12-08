using UnityEngine;
using System.Collections.Generic;

public class AttackPrefabInstance : MonoBehaviour
{
    [Header("Attack Style")]
    [SerializeField] private CombatAttackKind style;
    [SerializeField] private BoxCollider2D boxHitbox;
    [SerializeField] private CircleCollider2D circleHitbox;
    [Tooltip("Multiplier on the sprite-matched primary hitbox's local X/Y dimensions. Does not resize the weapon artwork.")]
    [SerializeField] private Vector2 primaryHitboxScale = Vector2.one;
    private Vector2 PrimaryHitboxScale => new Vector2(ValidHitboxScale(primaryHitboxScale.x), ValidHitboxScale(primaryHitboxScale.y));
    private static float ValidHitboxScale(float value) => float.IsNaN(value) || float.IsInfinity(value) ? 1f : Mathf.Max(0.01f, value);
    [Header("Visuals (Facing-Relative World Units)")]
    [SerializeField] private Transform visualRoot;
    [SerializeField] private SpriteRenderer weaponVisual;
    [SerializeField] private SpriteRenderer slashVisual;
    [SerializeField] private Vector2 visualOffset;
    [SerializeField, Min(0.01f)] private float visualScale = 1f;
    [SerializeField] private float startAngle = 65f;
    [SerializeField] private float endAngle = -65f;
    [SerializeField] private Vector2 startTranslation;
    [SerializeField] private Vector2 endTranslation;
    [SerializeField] private Color weaponTint = Color.white;
    [SerializeField] private Color slashTint = new Color(1f, 0.35f, 0.4f, 0.8f);

    [Header("Equipped Resting Pose")]
    [SerializeField] private Vector2 restingOffset = new Vector2(0f, -0.25f);
    [SerializeField] private float restingAngle = -15f;
    [SerializeField, Min(0.01f)] private float restingScale = 1f;

    private MonoBehaviour owner;
    private Transform point;
    private CombatAttackDefinition definition;
    private LayerMask enemyMask;
    private int facing;
    private float radius;
    private float started;
    private bool initialized;
    public CombatAttackKind Style => style;
    public CombatAttackDefinition Definition => definition;
    public bool IsInitialized => initialized;

    public bool IsValidFor(CombatAttackKind kind)
    {
        if (style != kind || visualRoot == null || weaponVisual == null || weaponVisual.sprite == null) return false;
        if (kind == CombatAttackKind.Bite)
            return circleHitbox != null && boxHitbox == null && circleHitbox.isTrigger && !circleHitbox.enabled;
        if (boxHitbox == null || circleHitbox != null || !boxHitbox.isTrigger || boxHitbox.enabled ||
            !weaponVisual.enabled || weaponVisual.drawMode != SpriteDrawMode.Simple ||
            boxHitbox.transform != weaponVisual.transform || !weaponVisual.transform.IsChildOf(visualRoot)) return false;
        return TryGetVisualMatrix(weaponVisual.transform, 0f, 1, out var matrix) &&
            TryGetSpriteGeometry(weaponVisual, matrix, out _, out _, out _);
    }

    public SpriteRenderer CreateRestingVisual(SpriteRenderer playerSprite)
    {
        if (style != CombatAttackKind.Scythe && style != CombatAttackKind.Longsword && style != CombatAttackKind.Axe)
            return null;
        if (visualRoot == null || weaponVisual == null || weaponVisual.sprite == null) return null;
        var restingObject = new GameObject(style + " Resting Weapon");
        var renderer = restingObject.AddComponent<SpriteRenderer>();
        renderer.sprite = weaponVisual.sprite;
        renderer.sharedMaterial = weaponVisual.sharedMaterial;
        renderer.color = weaponTint;
        renderer.flipX = weaponVisual.flipX;
        renderer.flipY = weaponVisual.flipY;
        renderer.sortingLayerID = playerSprite.sortingLayerID;
        renderer.sortingOrder = playerSprite.sortingOrder + 2;
        return renderer;
    }

    public void UpdateRestingVisual(SpriteRenderer renderer, Vector3 origin, int direction)
    {
        if (renderer == null || visualRoot == null || weaponVisual == null) return;
        direction = direction < 0 ? -1 : 1;
        Vector2 offset = restingOffset;
        offset.x *= direction;
        // Preserve the sprite's authored handle/pivot alignment, but not the attack's swing pose or hitbox offset.
        Matrix4x4 spriteLocal = visualRoot.worldToLocalMatrix * weaponVisual.transform.localToWorldMatrix;
        Matrix4x4 pose = Matrix4x4.TRS(origin + (Vector3)offset,
            Quaternion.Euler(0f, 0f, restingAngle * direction),
            new Vector3(visualScale * restingScale * direction, visualScale * restingScale, 1f)) * spriteLocal;
        renderer.transform.position = pose.MultiplyPoint3x4(Vector3.zero);
        Vector3 xAxis = pose.MultiplyVector(Vector3.right);
        Vector3 yAxis = pose.MultiplyVector(Vector3.up);
        float angle = Mathf.Atan2(xAxis.y, xAxis.x) * Mathf.Rad2Deg;
        renderer.transform.rotation = Quaternion.Euler(0f, 0f, angle);
        renderer.transform.localScale = new Vector3(xAxis.magnitude, yAxis.magnitude * direction, 1f);
    }

    private void FitPrimaryCollider()
    {
        if (boxHitbox == null || weaponVisual == null || weaponVisual.sprite == null) return;
        Bounds bounds = weaponVisual.sprite.bounds;
        Vector2 offset = bounds.center;
        if (weaponVisual.flipX) offset.x = -offset.x;
        if (weaponVisual.flipY) offset.y = -offset.y;
        boxHitbox.size = Vector2.Scale(bounds.size, PrimaryHitboxScale);
        boxHitbox.offset = offset;
        boxHitbox.enabled = false;
    }

    public void Initialize(MonoBehaviour attackOwner, Transform attackPoint, CombatAttackDefinition attack,
        int attackFacing, LayerMask layers, float biteRadius, int sortingLayer, int sortingOrder)
    {
        owner = attackOwner; point = attackPoint; definition = attack;
        facing = attackFacing < 0 ? -1 : 1; enemyMask = layers;
        radius = Mathf.Max(0.01f, biteRadius); started = Time.time; initialized = true;
        transform.localScale = Vector3.one;
        transform.rotation = Quaternion.identity;
        FitPrimaryCollider();
        if (circleHitbox != null) { circleHitbox.radius = radius; circleHitbox.offset = Vector2.zero; circleHitbox.enabled = false; }
        weaponVisual.sortingLayerID = sortingLayer; weaponVisual.sortingOrder = sortingOrder + 2;
        if (slashVisual != null) { slashVisual.sortingLayerID = sortingLayer; slashVisual.sortingOrder = sortingOrder + 1; }
        SyncOrigin(); SetVisualProgress(0f);
    }

    public static Bounds CalculatePrimaryHitbox(CombatAttackDefinition attack, Vector2 origin, int attackFacing)
    {
        if (!TryCalculatePrimaryHitbox(attack, origin, attackFacing, 0f, out var center, out var size, out var angle))
            return new Bounds();
        float radians = angle * Mathf.Deg2Rad;
        float c = Mathf.Abs(Mathf.Cos(radians)), s = Mathf.Abs(Mathf.Sin(radians));
        return new Bounds(center, new Vector3(size.x * c + size.y * s, size.x * s + size.y * c, 0f));
    }

    public static bool TryCalculatePrimaryHitbox(CombatAttackDefinition attack, Vector2 origin, int attackFacing,
        float progress, out Vector2 center, out Vector2 size, out float angle)
    {
        center = size = Vector2.zero; angle = 0f;
        if (attack == null || attack.Kind == CombatAttackKind.Bite || attack.AttackPrefab == null) return false;
        var prefab = attack.AttackPrefab;
        if (prefab.weaponVisual == null || prefab.weaponVisual.sprite == null || prefab.visualRoot == null) return false;
        int direction = attackFacing < 0 ? -1 : 1;
        Vector2 offset = attack.HitboxOffset; offset.x *= direction;
        if (!prefab.TryGetVisualMatrix(prefab.weaponVisual.transform, progress, direction, out var localMatrix)) return false;
        Matrix4x4 worldMatrix = Matrix4x4.Translate(origin + offset) * localMatrix;
        if (!TryGetSpriteGeometry(prefab.weaponVisual, worldMatrix, out center, out size, out angle)) return false;
        size = Vector2.Scale(size, prefab.PrimaryHitboxScale);
        return true;
    }

    public bool TryGetPrimaryHitbox(out Vector2 center, out Vector2 size, out float angle)
    {
        center = size = Vector2.zero; angle = 0f;
        if (style == CombatAttackKind.Bite || weaponVisual == null || weaponVisual.sprite == null ||
            !TryGetSpriteGeometry(weaponVisual, weaponVisual.transform.localToWorldMatrix, out center, out size, out angle)) return false;
        size = Vector2.Scale(size, PrimaryHitboxScale);
        return true;
    }

    private bool TryGetVisualMatrix(Transform child, float progress, int direction, out Matrix4x4 matrix)
    {
        matrix = Matrix4x4.identity;
        if (child == transform) return true;
        if (child == null || child.parent == null || !child.IsChildOf(transform)) return false;
        if (!TryGetVisualMatrix(child.parent, progress, direction, out var parentMatrix)) return false;
        Matrix4x4 local;
        if (child == visualRoot)
        {
            GetVisualPose(progress, direction, out var position, out var rotation, out var scale);
            local = Matrix4x4.TRS(position, rotation, scale);
        }
        else local = Matrix4x4.TRS(child.localPosition, child.localRotation, child.localScale);
        matrix = parentMatrix * local;
        return true;
    }

    private void GetVisualPose(float progress, float direction, out Vector3 position, out Quaternion rotation, out Vector3 scale)
    {
        float eased = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(progress));
        Vector2 offset = visualOffset + Vector2.Lerp(startTranslation, endTranslation, eased);
        offset.x *= direction;
        position = offset;
        rotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(startAngle, endAngle, eased) * direction);
        scale = new Vector3(visualScale * direction, visualScale, 1f);
    }

    private static bool TryGetSpriteGeometry(SpriteRenderer renderer, Matrix4x4 matrix,
        out Vector2 center, out Vector2 size, out float angle)
    {
        center = size = Vector2.zero; angle = 0f;
        Bounds bounds = renderer.sprite.bounds;
        Vector3 localCenter = bounds.center;
        if (renderer.flipX) localCenter.x = -localCenter.x;
        if (renderer.flipY) localCenter.y = -localCenter.y;
        Vector3 xAxis = matrix.MultiplyVector(Vector3.right), yAxis = matrix.MultiplyVector(Vector3.up);
        center = matrix.MultiplyPoint3x4(localCenter);
        size = new Vector2(bounds.size.x * xAxis.magnitude, bounds.size.y * yAxis.magnitude);
        angle = Mathf.Atan2(xAxis.y, xAxis.x) * Mathf.Rad2Deg;
        // An oriented rectangle cannot represent sheared or out-of-plane visual hierarchies.
        return IsFinite(center.x) && IsFinite(center.y) && IsFinite(size.x) && IsFinite(size.y) && IsFinite(angle) &&
            size.x > 0.00001f && size.y > 0.00001f && Mathf.Abs(xAxis.z) < 0.0001f && Mathf.Abs(yAxis.z) < 0.0001f &&
            Mathf.Abs(Vector3.Dot(xAxis.normalized, yAxis.normalized)) < 0.001f;
    }

    private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

    public static void DrawPrimaryHitbox(Vector2 center, Vector2 size, float angle)
    {
        Matrix4x4 previous = Gizmos.matrix;
        Gizmos.matrix = Matrix4x4.TRS(center, Quaternion.Euler(0f, 0f, angle), Vector3.one);
        Gizmos.DrawWireCube(Vector3.zero, new Vector3(size.x, size.y, 0f));
        Gizmos.matrix = previous;
    }

    // Also used before bite acceptance, so a rejected bite never spawns an object.
    public static Collider2D[] QueryColliders(CombatAttackDefinition attack, Vector2 origin, int attackFacing,
        LayerMask layers, float biteRadius)
    {
        if (attack == null) return new Collider2D[0];
        if (attack.Kind == CombatAttackKind.Bite) return Physics2D.OverlapCircleAll(origin, biteRadius, layers);
        if (!TryCalculatePrimaryHitbox(attack, origin, attackFacing, 0f, out var center, out var size, out var angle))
            return new Collider2D[0];
        return Physics2D.OverlapBoxAll(center, size, angle, layers);
    }

    private Collider2D[] QueryCurrentColliders()
    {
        if (definition.Kind == CombatAttackKind.Bite)
            return Physics2D.OverlapCircleAll(point.position, radius, enemyMask);
        if (!TryGetPrimaryHitbox(out var center, out var size, out var angle)) return new Collider2D[0];
        return Physics2D.OverlapBoxAll(center, size, angle, enemyMask);
    }

    public void CollectTargets(HashSet<Enemy> targets)
    {
        targets.Clear();
        if (!initialized || point == null) return;
        SyncOrigin();
        foreach (var collider in QueryCurrentColliders())
        {
            var enemy = collider.GetComponentInParent<Enemy>();
            if (enemy != null && enemy.IsAlive) targets.Add(enemy);
        }
    }

    public bool ContainsTarget(Enemy target)
    {
        if (!initialized || point == null || target == null || !target.IsAlive) return false;
        SyncOrigin();
        foreach (var collider in QueryCurrentColliders())
            if (collider.GetComponentInParent<Enemy>() == target) return true;
        return false;
    }

    private void Update()
    {
        if (!initialized) return;
        if (owner == null || !owner.isActiveAndEnabled || point == null || Time.timeScale <= 0f)
        { Cancel(); return; }
        SyncOrigin();
        SetVisualProgress((Time.time - started) / definition.AnimationDuration);
    }

    private void SyncOrigin()
    {
        Vector2 offset = definition.Kind == CombatAttackKind.Bite ? Vector2.zero : definition.HitboxOffset;
        offset.x *= facing;
        transform.position = point.position + (Vector3)offset;
    }

    // Public for deterministic editor previews; this changes visuals, never damage timing.
    public void SetVisualProgress(float normalizedTime)
    {
        if (visualRoot == null || weaponVisual == null) return;
        float progress = Mathf.Clamp01(normalizedTime);
        float direction = initialized ? facing : 1;
        GetVisualPose(progress, direction, out var position, out var rotation, out var scale);
        visualRoot.localPosition = position;
        visualRoot.localRotation = rotation;
        visualRoot.localScale = scale;
        FitPrimaryCollider();
        float alpha = progress < 0.65f ? 1f : 1f - Mathf.InverseLerp(0.65f, 1f, progress);
        Color color = weaponTint; color.a *= alpha; weaponVisual.color = color;
        if (slashVisual != null)
        {
            color = slashTint; color.a *= alpha; slashVisual.color = color;
        }
    }

    public void Cancel()
    {
        initialized = false;
        gameObject.SetActive(false);
        Destroy(gameObject);
    }

    private void OnDrawGizmosSelected()
    {
        // Spawned attacks are drawn by PlayerCombat's Show Hitboxes toggle.
        if (initialized) return;
        Gizmos.color = style == CombatAttackKind.Bite ? Color.cyan : Color.red;
        if (circleHitbox != null) Gizmos.DrawWireSphere(transform.position, circleHitbox.radius);
        else if (TryGetPrimaryHitbox(out var center, out var size, out var angle)) DrawPrimaryHitbox(center, size, angle);
    }
}
