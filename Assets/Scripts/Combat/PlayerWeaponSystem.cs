using UnityEngine;

[RequireComponent(typeof(Health))]
public class PlayerWeaponSystem : MonoBehaviour
{
    [SerializeField] private CombatAttackDefinition claws;
    [SerializeField] private CombatAttackDefinition scythe;
    [SerializeField] private CombatAttackDefinition longsword;
    [SerializeField] private CombatAttackDefinition axe;
    private Health health;
    private CombatAttackDefinition currentAttack;
    private int currentDurability;
    private UnityEngine.InputSystem.InputAction[] actions;
    public CombatAttackDefinition CurrentAttack => currentAttack == null ? claws : currentAttack;
    public int CurrentDurability => currentDurability;
    public int MaximumDurability => CurrentAttack != null ? CurrentAttack.MaxDurability : 0;
    public bool HasUnlimitedDurability => CurrentAttack == null || CurrentAttack.HasUnlimitedDurability;
    public bool AttackInProgress { get; set; }
    public event System.Action<CombatAttackDefinition> WeaponChanged;
    public event System.Action DurabilityChanged;
    public event System.Action<string> Feedback;

    private void Awake()
    {
        health = GetComponent<Health>();
        currentAttack = claws;
        actions = new UnityEngine.InputSystem.InputAction[4];
        var definitions = new[] { scythe, longsword, axe, claws };
        for (int i = 0; i < actions.Length; i++)
        {
            CombatAttackDefinition definition = definitions[i];
            actions[i] = new UnityEngine.InputSystem.InputAction("Equip" + (i + 1), UnityEngine.InputSystem.InputActionType.Button, "<Keyboard>/" + (i + 1));
            actions[i].performed += context => TryEquip(definition);
        }
    }

    private void OnEnable() { foreach (var action in actions) action.Enable(); }
    private void OnDisable() { foreach (var action in actions) action.Disable(); }
    private void OnDestroy() { foreach (var action in actions) action.Dispose(); }

    public bool TryEquip(CombatAttackDefinition definition)
    {
        if (!isActiveAndEnabled || health.IsDead || Time.timeScale <= 0 || definition == null || definition.Kind == CombatAttackKind.Bite) return false;
        if (AttackInProgress) { Report("Cannot change during attack"); return false; }
        if (CurrentAttack == definition) return true;
        if (definition.CreationCost > 0 && !health.TrySpendHealth(definition.CreationCost))
        {
            Report("Need " + (definition.CreationCost + 1f).ToString("0.#") + " HP to create " + definition.Kind);
            if (GameSfxController.Active != null) GameSfxController.Active.Play(GameSfxCue.Denied, transform.position, false, gameObject.scene.handle);
            return false;
        }
        currentAttack = definition;
        currentDurability = definition.MaxDurability;
        WeaponChanged?.Invoke(definition);
        DurabilityChanged?.Invoke();
        Report(definition.Kind + " equipped");
        if (GameSfxController.Active != null) GameSfxController.Active.Play(definition.Kind == CombatAttackKind.Claws ? GameSfxCue.Unequip : GameSfxCue.Forge, transform.position, false, gameObject.scene.handle);
        return true;
    }

    // Called once by PlayerCombat, only after its complete primary damage pass.
    internal void ConsumeSuccessfulHit(CombatAttackDefinition definition)
    {
        if (!isActiveAndEnabled || health.IsDead || Time.timeScale <= 0 || !AttackInProgress ||
            definition == null || definition != CurrentAttack || HasUnlimitedDurability || currentDurability <= 0) return;
        currentDurability--;
        if (currentDurability > 0)
        {
            DurabilityChanged?.Invoke();
            return;
        }
        currentAttack = claws;
        currentDurability = 0;
        WeaponChanged?.Invoke(CurrentAttack);
        DurabilityChanged?.Invoke();
        Report(definition.Kind + " broke — claws equipped");
        if (GameSfxController.Active != null) GameSfxController.Active.Play(GameSfxCue.Break, transform.position, false, gameObject.scene.handle);
        // The initiating attack still owns its original animation and recovery.
    }

    internal void ResetToClaws()
    {
        AttackInProgress = false;
        currentAttack = claws;
        currentDurability = 0;
        WeaponChanged?.Invoke(CurrentAttack);
        DurabilityChanged?.Invoke();
        Report(string.Empty);
    }

    public void Report(string message) { Feedback?.Invoke(message); }
}
