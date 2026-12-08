using UnityEngine;

public class WeaponStatusUI : MonoBehaviour
{
    [System.Serializable]
    private class WeaponSlot
    {
        [SerializeField] private CombatAttackDefinition definition;
        [SerializeField] private Sprite sprite;
        [SerializeField] private UnityEngine.UI.Image frame;
        [SerializeField] private UnityEngine.UI.Image icon;
        [SerializeField] private TMPro.TMP_Text costLabel;
        [SerializeField] private TMPro.TMP_Text equippedLabel;
        public CombatAttackDefinition Definition => definition;
        public Sprite Sprite => sprite;
        public UnityEngine.UI.Image Frame => frame;
        public UnityEngine.UI.Image Icon => icon;
        public TMPro.TMP_Text CostLabel => costLabel;
        public TMPro.TMP_Text EquippedLabel => equippedLabel;
    }

    [SerializeField] private PlayerWeaponSystem weapons;
    [SerializeField] private UnityEngine.UI.Image equippedWeaponImage;
    [SerializeField] private TMPro.TMP_Text weaponLabel;
    [SerializeField] private TMPro.TMP_Text durabilityLabel;
    [SerializeField] private SegmentedDurabilityRing durabilityRing;
    [SerializeField] private TMPro.TMP_Text feedbackLabel;
    [SerializeField] private float feedbackDuration = 3f;
    [Header("Weapon Cards")]
    [SerializeField] private Health health;
    [SerializeField] private WeaponSlot[] slots = new WeaponSlot[0];
    [SerializeField] private Color equippedColor = new Color(1f, 0.8f, 0.4f, 1f);
    [SerializeField] private Color mutedIconColor = new Color(0.35f, 0.35f, 0.42f, 1f);
    [SerializeField] private Color costColor = new Color(0.9f, 0.83f, 0.69f, 1f);
    [SerializeField] private Color unavailableCostColor = new Color(1f, 0.35f, 0.4f, 1f);
    private float clearTime;
    private float lastHealth = float.NaN;
    private bool lastDead;

    private void OnEnable()
    {
        if (weapons == null) return;
        weapons.WeaponChanged += Refresh;
        weapons.DurabilityChanged += RefreshDurability;
        weapons.Feedback += ShowFeedback;
        Refresh(weapons.CurrentAttack);
    }
    private void OnDisable()
    {
        if (weapons == null) return;
        weapons.WeaponChanged -= Refresh;
        weapons.DurabilityChanged -= RefreshDurability;
        weapons.Feedback -= ShowFeedback;
    }
    private void Refresh(CombatAttackDefinition definition)
    {
        if (equippedWeaponImage != null)
        {
            Sprite sprite = null;
            if (definition != null && definition.Kind != CombatAttackKind.Claws && definition.Kind != CombatAttackKind.Bite && slots != null)
            {
                foreach (var slot in slots)
                {
                    if (slot != null && slot.Definition == definition)
                    {
                        sprite = slot.Sprite;
                        break;
                    }
                }
            }
            equippedWeaponImage.sprite = sprite;
            equippedWeaponImage.enabled = sprite != null;
            equippedWeaponImage.color = Color.white;
        }
        if (definition != null && weaponLabel != null)
            weaponLabel.text = definition.Kind == CombatAttackKind.Claws ? string.Empty :
                definition.Kind == CombatAttackKind.Longsword ? "SWORD" : definition.Kind.ToString().ToUpperInvariant();
        RefreshDurability();
        RefreshSlots();
    }
    private void RefreshDurability()
    {
        if (durabilityLabel != null) durabilityLabel.text = string.Empty;
        if (durabilityRing == null) return;
        if (weapons == null)
        {
            durabilityRing.SetDurability(0, 0, true);
            return;
        }
        durabilityRing.SetDurability(weapons.CurrentDurability, weapons.MaximumDurability, weapons.HasUnlimitedDurability);
    }
    private void RefreshSlots()
    {
        var current = weapons != null ? weapons.CurrentAttack : null;
        if (slots == null) return;
        foreach (var slot in slots)
        {
            if (slot == null || slot.Definition == null) continue;
            var definition = slot.Definition;
            bool selected = definition.Kind != CombatAttackKind.Bite && definition == current;
            bool affordable = selected || definition.CreationCost <= 0 || health == null ||
                (!health.IsDead && health.currentHealth - definition.CreationCost >= 1f);
            if (slot.Frame != null) slot.Frame.color = selected ? equippedColor : affordable ? Color.white : new Color(0.6f, 0.6f, 0.68f, 1f);
            if (slot.Icon != null) slot.Icon.color = affordable ? Color.white : mutedIconColor;
            if (slot.CostLabel != null)
            {
                slot.CostLabel.text = definition.CreationCost <= 0 ? "Free" : definition.CreationCost.ToString("0.#") + " HP";
                slot.CostLabel.color = affordable ? costColor : unavailableCostColor;
            }
            if (slot.EquippedLabel != null)
            {
                slot.EquippedLabel.text = "EQUIPPED";
                slot.EquippedLabel.gameObject.SetActive(selected);
            }
        }
        if (health != null) { lastHealth = health.currentHealth; lastDead = health.IsDead; }
    }
    private void ShowFeedback(string message)
    {
        if (message == "Scythe equipped" || message == "Longsword equipped" ||
            message == "Axe equipped" || message == "Claws equipped")
        {
            if (feedbackLabel != null) feedbackLabel.text = string.Empty;
            clearTime = 0f;
            return;
        }
        if (feedbackLabel != null) feedbackLabel.text = message;
        clearTime = Time.time + feedbackDuration;
    }
    private void Update()
    {
        if (health != null && (health.currentHealth != lastHealth || health.IsDead != lastDead)) RefreshSlots();
        if (clearTime > 0 && Time.time >= clearTime)
        {
            if (feedbackLabel != null) feedbackLabel.text = string.Empty;
            clearTime = 0;
        }
    }
}
