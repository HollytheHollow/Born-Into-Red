using UnityEngine;
using UnityEngine.UI;

public class CurrentHealth : MonoBehaviour
{
    [SerializeField] private Health health;
    [SerializeField] private Image totalHealthbar;
    [SerializeField] private Image currentHealthbar;

    private void OnEnable()
    {
        if (totalHealthbar != null) totalHealthbar.fillAmount = 1f;
        RefreshFill();
    }

    private void Update()
    {
        RefreshFill();
    }

    private void RefreshFill()
    {
        if (currentHealthbar == null) return;
        currentHealthbar.fillAmount = health != null && health.MaxHealth > 0f
            ? Mathf.Clamp01(health.currentHealth / health.MaxHealth) : 0f;
    }
}
